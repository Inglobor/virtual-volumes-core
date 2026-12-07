namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public class Core
    {
        [TestMethod]
        public void InitializeAndTerminate()
        {
            Assert.IsTrue(WW.VV.Content.Perforce.Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(WW.VV.Content.Perforce.Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }
    }
}