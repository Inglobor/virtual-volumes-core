using Microsoft.VisualStudio.TestTools.UnitTesting;
using WW.VV.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public class DefaultObjectNameManagerTests
    {
        [TestMethod()]
        public void GetCanonicNameTest_String()
        {
            DefaultObjectNameProvider manager = new DefaultObjectNameProvider();

            const string name1 = "abcd";
            const string name2 = "abcD";
            const string name3 = "abce";

            var cn1 = manager.GetCanonicName(name1);
            var cn2 = manager.GetCanonicName(name2);
            var cn3 = manager.GetCanonicName(name3);

            Assert.AreEqual(cn1, cn2);
            Assert.AreNotEqual(cn1, cn3);
            Assert.AreNotEqual(cn2, cn3);
        }

        [TestMethod()]
        public void GetNameTest()
        {
            DefaultObjectNameProvider manager = new DefaultObjectNameProvider();

            const string name1 = "abcd";
            const string name2 = "abcD";
            const string name3 = "abcde";
            const string name4 = "abcd";

            var on1 = manager.GetName(name1);
            var on2 = manager.GetName(name2);
            var on3 = manager.GetName(name3);
            var on4 = manager.GetName(name4);

            Assert.AreNotEqual(on1, on2);
            Assert.AreNotEqual(on2, on3);
            Assert.AreEqual(on1, on4);
        }

        [TestMethod()]
        public void GetCanonicNameTest_ObjectName()
        {
            DefaultObjectNameProvider manager = new DefaultObjectNameProvider();

            const string name1 = "abcd";
            const string name2 = "abcD";
            const string name3 = "abcde";
            const string name4 = "abcd";

            var on1 = manager.GetName(name1);
            var on2 = manager.GetName(name2);
            var on3 = manager.GetName(name3);
            var on4 = manager.GetName(name4);

            var cn1 = manager.GetCanonicName(on1);
            var cn2 = manager.GetCanonicName(on2);
            var cn3 = manager.GetCanonicName(on3);
            var cn4 = manager.GetCanonicName(on4);

            Assert.AreEqual(cn1, cn2);
            Assert.AreEqual(cn1, cn4);
            Assert.AreNotEqual(cn1, cn3);
            Assert.AreNotEqual(cn2, cn3);
        }
    }
}