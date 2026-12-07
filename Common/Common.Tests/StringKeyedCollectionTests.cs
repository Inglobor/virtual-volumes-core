using Microsoft.VisualStudio.TestTools.UnitTesting;
using WW.VV.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WW.VV.Tests.Common;
using WW.VV.Common;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public partial class DictionaryTests : TestCaseBase
    {
        [TestMethod]
        public void Test_Add()
        {
            StringKeyedDictionary<uint> instance = new();

            instance.Add("A", 1);

            Assert.IsTrue(instance.ContainsKey("A"));
        }
        [TestMethod]
        public void Test_Contains()
        {
            StringKeyedDictionary<uint> instance = new();

            instance.Add("A", 1);

            Assert.IsTrue(instance.ContainsKey("A"));
            Assert.IsFalse(instance.ContainsKey("B"));
        }
        [TestMethod]
        public void Test_TryGet()
        {
            StringKeyedDictionary<uint> instance = new();

            instance.Add("A", 1);

            Assert.IsTrue(instance.TryGetValue("A", out uint valA) && (valA == 1));
            Assert.IsFalse(instance.TryGetValue("B", out uint valB));

            Assert.IsTrue(instance.TryGetValue("ABB".AsSpan().Slice(0, 1), out uint valA1) && (valA1 == 1));
            Assert.IsFalse(instance.TryGetValue("BBBB".AsSpan().Slice(0, 1), out uint valB1));
        }
    }
}