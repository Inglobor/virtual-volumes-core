using System.Diagnostics;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;

namespace Default
{
    [TestClass]
    public class HelloWorld: TestCaseBase
    {
        [TestMethod("[NTFS] Create, build, and run dotnet 'HelloWorld' application")]
        public void HelloWorld_NTFS()
        {
            RunTest(CreateAndBuildSampleApplication, WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper);
        }

        [TestCase(Label = "Create, build, and run dotnet 'HelloWorld' application")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAndBuildSampleApplication(IFileSystemWrapper fileSystem)
        {
            if (string.IsNullOrWhiteSpace(fileSystem.Root))
            {
                // Not supported here
                return;
            }

            // Create the project
            {
                ProcessStartInfo info = new("dotnet", "new console -o MyApp")
                {
                    WorkingDirectory = fileSystem.Root,
                };

                var projectCreation = Process.Start(info);

                projectCreation!.WaitForExit();

                Assert.IsTrue(projectCreation.ExitCode == 0);
            }

            // Validate project content
            {
                string fullPath = Path.Combine(fileSystem.Root, "MyApp", "Program.cs");
                string content = File.ReadAllText(fullPath);

                Assert.IsTrue(content.Contains("Console.WriteLine(\"Hello, World!\");"));
            }

            // Build & run the project
            {
                ProcessStartInfo info = new("dotnet", "run")
                {
                    WorkingDirectory = Path.Combine(fileSystem.Root, "MyApp"),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                var projectBuildAndExec = Process.Start(info);

                projectBuildAndExec!.WaitForExit();

                string stdout = projectBuildAndExec.StandardOutput.ReadToEnd();
                string stderr = projectBuildAndExec.StandardError.ReadToEnd();

                Assert.IsTrue(projectBuildAndExec.ExitCode == 0);
                Assert.IsTrue(stdout.Contains("Hello, World!"));
                Assert.IsTrue(string.IsNullOrWhiteSpace(stderr));
            }
        }

        [TestCase(Label = "Create, build, restart filesystem, and run dotnet 'HelloWorld' application")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAndBuildSampleApplication2(IFileSystemWrapper fileSystem)
        {
            if (string.IsNullOrWhiteSpace(fileSystem.Root))
            {
                // Not supported here
                return;
            }

            // Create the project
            {
                ProcessStartInfo info = new("dotnet", "new console -o MyApp")
                {
                    WorkingDirectory = fileSystem.Root,
                };

                var projectCreation = Process.Start(info);

                projectCreation!.WaitForExit();

                Assert.IsTrue(projectCreation.ExitCode == 0);
            }

            // Validate project content
            {
                string fullPath = Path.Combine(fileSystem.Root, "MyApp", "Program.cs");
                string content = File.ReadAllText(fullPath);

                Assert.IsTrue(content.Contains("Console.WriteLine(\"Hello, World!\");"));
            }

            // Build & run the project
            {
                ProcessStartInfo info = new("dotnet", "run")
                {
                    WorkingDirectory = Path.Combine(fileSystem.Root, "MyApp"),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                var projectBuildAndExec = Process.Start(info);

                projectBuildAndExec!.WaitForExit();

                string stdout = projectBuildAndExec.StandardOutput.ReadToEnd();
                string stderr = projectBuildAndExec.StandardOutput.ReadToEnd();

                Assert.IsTrue(projectBuildAndExec.ExitCode == 0);
                Assert.IsTrue(stdout.Contains("Hello, World!"));
                Assert.IsTrue(string.IsNullOrWhiteSpace(stderr));
            }

            fileSystem.Restart();

            // Build & run the project
            {
                ProcessStartInfo info = new("dotnet", "run")
                {
                    WorkingDirectory = Path.Combine(fileSystem.Root, "MyApp"),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                var projectBuildAndExec = Process.Start(info);

                projectBuildAndExec!.WaitForExit();

                string stdout = projectBuildAndExec.StandardOutput.ReadToEnd();
                string stderr = projectBuildAndExec.StandardOutput.ReadToEnd();

                Assert.IsTrue(projectBuildAndExec.ExitCode == 0);
                Assert.IsTrue(stdout.Contains("Hello, World!"));
                Assert.IsTrue(string.IsNullOrWhiteSpace(stderr));
            }
        }
    }
}