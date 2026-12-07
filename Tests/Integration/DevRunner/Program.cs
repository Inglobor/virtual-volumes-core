using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Integration.Default;

namespace VV.Tests.Integration.DevRunner
{
    [TestClass]
    public static class EntryPoint
    {
        [TestMethod]
        public static async Task Main(string[] _)
        {
            TestCaseBase.EnableLogging();

            RunPlatformTests();
        }

        private static void RunPlatformTests()
        {
        }
    }
}
