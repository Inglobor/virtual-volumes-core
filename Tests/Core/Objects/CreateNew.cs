using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using WW.VV.Tests.Common;
using WW.VV.Api.Tests.Factories;
using Microsoft.Extensions.Logging;
using WW.VV.Content.Perforce.ContentServer.Debug;
using WW.VV.Api.InProc;
using WW.VV.Core.APIs;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass()]
    public class CreateNew : TestCaseBase
    {
        [TestMethod(DisplayName = "[VV] CreateNew directly on volume with invalid flags")]
        public void CreateNew_ReadOnlyFile_InvalidFlags()
        {
            var volume = InvalidFlags_ConstructTestVolume();

            IIoRequestContext ioRequestContext = volume.Volume.CreateIRequestContext();
            CanonicObjectPath? objectPath = null;

            try
            {
                VOAQueryResult result = new();

                objectPath = CanonicObjectPath.CreatePath(volume.Volume.ObjectNameProvider, "/a/b/c", ioRequestContext.CanonicObjectNameCache);

                var accessor = volume.Volume.GetVolumeObjectAccessor(objectPath!, VoAccessFlags.GenericRead | VoAccessFlags.GenericWrite, VoShareModeX.Any, VoCreationDispositionX.CreateNew, VoAccessorOptions.OpenDirectory, ref result, context: ioRequestContext);

                if (accessor != null)
                {
                    accessor.Release(ioRequestContext);

                    Assert.Fail();
                }
            }
            catch (Exception error)
            {
                Logger.LogError("HandleCallback_Unlink: exception: {Message}", error.Message);

                throw;
            }
            finally
            {
                ioRequestContext.CanonicObjectNameCache.Release(objectPath);
            }
        }

        private static WW.VV.Adapters.Raw.VirtualVolume InvalidFlags_ConstructTestVolume()
        {
            DebugContentServer contentServer = new(Constants.LocalP4Server);

            contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_1/a/b/c", 1, Encoding.Default.GetBytes("sample content")) });

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
                .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
                .WithPerforceMirrorLayer("cfg1", "", "//test/sample_content_1", 100, readOnly: false)
                .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
                .WithTestCaseStorageRoot()
                .WithRawAdapter()
                .WithDevContentSource(contentServer.GetDebugSource())
                .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

            return builder
                .UseContentServer(contentServer)
                .BuildVolume() as WW.VV.Adapters.Raw.VirtualVolume;
        }
    }
}