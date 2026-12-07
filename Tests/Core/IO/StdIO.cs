using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

using System.Runtime.InteropServices;

namespace WW.VV.Core.Tests.IO
{
    /// <summary>
    /// Test case(s) working with stdio library for IO.
    /// </summary>
    [TestClass]
    public class StdIO: TestCaseBase
    {
        [TestCase(Label = "Read a file using fget")]
        [TestCaseEnvironment(OS = TargetOS.Windows)]
        [SetupRequirement(SetupRequirements.File_ABC_Textual)]
        [SetupRequirement(SetupRequirements.IsWinAPICompatible)]
        public static void ReadFileContent(IFileSystemWrapper fileSystem)
        {
            string fullPath = $"{fileSystem.Root}\\a\\b\\c";
            string[] lines = File.ReadAllLines(fullPath);

            var openResult = fopen_s(out IntPtr handle, fullPath, "r");

            Assert.IsTrue(openResult == 0);
            Assert.IsTrue(handle.ToInt64() != 0);

            int lineIndex = 0;

            while (lineIndex < lines.Length)
            {
                string line = lines[lineIndex++];
                int bufferLength = 16;

                IntPtr mem = Marshal.AllocHGlobal(bufferLength);
                var readResult = fgets(mem, bufferLength, handle);

                Assert.IsTrue(readResult.ToInt64() != 0);

                string? readLine = Marshal.PtrToStringAnsi(mem);

                Marshal.FreeHGlobal(mem);

                Assert.IsNotNull(readLine);
                Assert.AreEqual(line.TrimEnd(), readLine.TrimEnd(), false);
            }

            if (lines.Length == 0)
            {
                // This read is necessary to trigger EOF flag
                int bufferLength = 16;

                IntPtr mem = Marshal.AllocHGlobal(bufferLength);
                var readResult = fgets(mem, bufferLength, handle);

                Marshal.FreeHGlobal(mem);

                Assert.IsTrue(readResult.ToInt64() == 0);
            }

            var isEof = feof(handle);

            Assert.IsTrue(isEof > 0);

            int postReadBufferLength = 16;
            IntPtr postReadMem = Marshal.AllocHGlobal(postReadBufferLength);
            var postReadResult = fgets(postReadMem, 16, handle);

            Assert.IsTrue(postReadResult.ToInt64() == 0);

            Marshal.FreeHGlobal(postReadMem);

            var closeResult = fclose(handle);

            Assert.IsTrue(closeResult == 0);
        }

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi, SetLastError = true)]
        public static extern Int32 fopen_s(out IntPtr pFile, String filename, String mode);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern Int32 fclose(IntPtr stream);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern IntPtr fgets(IntPtr buffer, int length, IntPtr stream);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern int feof(IntPtr stream);

        /*
         *     FILE * mtab = fopen(fstab, "r");
    if (mtab) {
      while (fgets(linebuf, sizeof linebuf, mtab)) {
      }
      fclose(mtab);
    }
         */
    }
}
