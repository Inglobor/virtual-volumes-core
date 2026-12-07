using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;

using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    public static class Constants
    {
        public static string LocalP4Server => WW.VV.Tests.Common.Constants.LocalP4Server;
        public static string LocalP4User => WW.VV.Tests.Common.Constants.LocalP4User;
        public static string LocalP4TestWorkspace => "vv-test_localhost_TEST";
        public static string LocalP4TestStreamWorkspace => "vv-test_localhost_test-stream";
    }

    [TestClass]
    public class Print : TestCaseBase
    {
        [TestMethod]
        public void Print_Local()
        {
            using MemoryStream stream = new();
            Api.Managed.BufferHelper helper = new(stream);

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.PrintFile(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/a/b/c", 2, helper._onBufferReadyInst, PrintLineEndingFormat.Windows) == PInvoke.ApiResult.Success);

            stream.Position = 0;

            string printedContents = (new StreamReader(stream)).ReadToEnd();

            Assert.AreEqual("sample content", printedContents);

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }
        [TestMethod]
        public void Print_Local_Binary()
        {
            using MemoryStream stream = new();
            Api.Managed.BufferHelper helper = new(stream);

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.PrintFile(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/binary.exe", 3, helper._onBufferReadyInst, PrintLineEndingFormat.Windows) == PInvoke.ApiResult.Success);

            // Compare the external print and API one on byte level
            stream.Position = 0;

            byte[] fullContent = new byte[stream.Length];
            int streamBytesRead = stream.Read(fullContent.AsSpan());

            Assert.AreEqual(streamBytesRead, stream.Length);
            Assert.IsTrue(ByteArrayMatch(fullContent, GetFileBytesExternally("//test/stream/binary.exe", "_binary.exe")));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        private static byte[] GetFileBytesExternally(string depotPath, string suffix)
        {
            string testPayloadDirectoryPath = $@"{Path.GetTempPath()}{System.IO.Path.DirectorySeparatorChar}VV_Debug{System.IO.Path.DirectorySeparatorChar}P4API{System.IO.Path.DirectorySeparatorChar}{GetTestSpecificPath()}";
            string testPayloadFilePath = $@"{testPayloadDirectoryPath}{System.IO.Path.DirectorySeparatorChar}payload{suffix}";

            PrepareDirectory(testPayloadDirectoryPath);

            using Process fetch = Process.Start("p4", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} print -o \"{testPayloadFilePath}\" {depotPath} ");

            fetch.WaitForExit();

            Assert.IsTrue(fetch.ExitCode == 0, $"Exit code '0' expected, seen '{fetch.ExitCode}'");

            return File.ReadAllBytes(testPayloadFilePath);
        }

        [TestMethod]
        public void Print_Local_Text()
        {
            using MemoryStream stream = new();
            Api.Managed.BufferHelper helper = new(stream);

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle, new PInvoke.HandleTraceCallback((message, severity) => Logger?.LogInformation(message))) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.PrintFile(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/large.txt", 4, helper._onBufferReadyInst, PrintLineEndingFormat.Windows) == PInvoke.ApiResult.Success);

            // Compare the external print and API one on byte level
            stream.Position = 0;

            byte[] fullContent = new byte[stream.Length];
            int streamBytesRead = stream.Read(fullContent.AsSpan());

            Assert.AreEqual(streamBytesRead, stream.Length);
            Assert.IsTrue(ByteArrayMatch(fullContent, GetFileBytesExternally("//test/stream/large.txt", "_large.txt")));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void Print_Local_Text2()
        {
            using MemoryStream stream = new();
            Api.Managed.BufferHelper helper = new(stream);

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.PrintFile(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/shortText", 5, helper._onBufferReadyInst, PrintLineEndingFormat.Windows) == PInvoke.ApiResult.Success);

            // Compare the external print and API one on byte level
            stream.Position = 0;

            byte[] fullContent = new byte[stream.Length];
            int streamBytesRead = stream.Read(fullContent.AsSpan());

            Assert.AreEqual(streamBytesRead, stream.Length);
            Assert.IsTrue(ByteArrayMatch(fullContent, GetFileBytesExternally("//test/stream/shortText", "_shortText")));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }
    }
}