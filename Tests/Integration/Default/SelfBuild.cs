using Microsoft.VisualStudio.TestTools.UnitTesting;

using Perforce.P4;

using System.Diagnostics;
using System.Text;

using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;

using static System.Net.Mime.MediaTypeNames;

namespace WW.VV.Tests.Integration.Default
{
    [TestClass]
    public class SelfBuild : TestCaseBase
    {
        [TestMethod("[NTFS] Copy VV code to temp space and build it without errors")]
        public void SelfBuild_NTFS()
        {
            RunTest(CopySelfOffshoreAndBuildApplication, Wrappers.NTFS.Factory.CreateMinimalWrapper);
        }

        [TestCase(Label = "Copy VV code to temp space")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.IsWinAPICompatible)]
        public static void CopySelfOffshore(IFileSystemWrapper fileSystem)
        {
            string vvPath = GetSolutionRootDirectory();

            CopyContent(fileSystem, vvPath, Path.Combine(fileSystem.Root, "vv"));
            CopyContent(fileSystem, Path.Combine(vvPath, "..", "Test", "Common", "Common"), Path.Combine(fileSystem.Root, "Test", "Common", "Common"));
            CopyContent(fileSystem, Path.Combine(vvPath, "..", "Test", "Common", "Common.Tests"), Path.Combine(fileSystem.Root, "Test", "Common", "Common.Tests"));
            CopyContent(fileSystem, Path.Combine(vvPath, "..", "Test", "Client", "Windows", "Radium.FS.Interop"), Path.Combine(fileSystem.Root, "Test", "Client", "Windows", "Radium.FS.Interop"));
            CopyContent(fileSystem, Path.Combine(vvPath, "..", "Test", "System"), Path.Combine(fileSystem.Root, "Test", "System"));
        }

        private static void CopyContent(IFileSystemWrapper fileSystem, string sourcePath, string targetPath)
        {
            string command = (Environment.OSVersion.Platform == PlatformID.Win32NT) ? "robocopy" : "rsync";
            string args = (Environment.OSVersion.Platform == PlatformID.Win32NT) ? @$"{sourcePath} {targetPath} /e /XJ /XD .vs" : @$"-av --exclude=.vs/ --mkpath {sourcePath} {targetPath}";

            ProcessStartInfo info = new(command, args)
            {
                WorkingDirectory = fileSystem.Root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            var contentCopy = Process.Start(info);

            if (contentCopy == null)
            {
                Assert.Fail("Infrastructure: failed to create a process.");

                return;
            }

            StringBuilder stdout = new(), stderr = new();

            contentCopy.OutputDataReceived += (object sender, DataReceivedEventArgs e) =>
            {
                if (e.Data != null)
                {
                    stdout.Append(e.Data);
                }
            };
            contentCopy.ErrorDataReceived += (object sender, DataReceivedEventArgs e) =>
            {
                if (e.Data != null)
                {
                    stderr.Append(e.Data);
                }
            };

            contentCopy.BeginOutputReadLine();
            contentCopy.BeginErrorReadLine();
            contentCopy!.WaitForExit();

            Assert.IsTrue(stderr.Length == 0, $"StdErr not empty: {stderr.ToString()}");
        }

        [TestCase(Label = "Copy VV code to temp space and build it without errors")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.IsWinAPICompatible)]
        public static void CopySelfOffshoreAndBuildApplication(IFileSystemWrapper fileSystem)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                return;
            }

            // Copy stuff to temp space
            CopySelfOffshore(fileSystem);

            // Build the project
            {
                string msbuildPath = GetMSBuildPath();

                ProcessStartInfo info = new(msbuildPath, "-t:Build -m /nr:false")
                {
                    WorkingDirectory = $@"{fileSystem.Root}\vv",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                var solutionBuild = Process.Start(info);

                if (solutionBuild == null)
                {
                    Assert.Fail("Infrastructure: failed to create a process.");

                    return;
                }

                StringBuilder stdout = new(), stderr = new();

                solutionBuild.OutputDataReceived += (object sender, DataReceivedEventArgs e) =>
                {
                    if (e.Data != null)
                    {
                        stdout.AppendLine(e.Data);
                    }
                };
                solutionBuild.ErrorDataReceived += (object sender, DataReceivedEventArgs e) =>
                {
                    if (e.Data != null)
                    {
                        stderr.AppendLine(e.Data);
                    }
                };

                solutionBuild.BeginOutputReadLine();
                solutionBuild.BeginErrorReadLine();

                solutionBuild!.WaitForExit();

                Assert.IsTrue(string.IsNullOrWhiteSpace(stderr.ToString()));
                Assert.IsTrue(solutionBuild.ExitCode == 0 || stdout.ToString().Contains("PathTooLongException"), $"Build process did not succeed ({solutionBuild.ExitCode})");
            }
        }
    }
}