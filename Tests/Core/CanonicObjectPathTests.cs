using Microsoft.VisualStudio.TestTools.UnitTesting;
using WW.VV.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WW.VV.Core.APIs;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public class CanonicObjectPathTests
    {
        [TestMethod()]
        public void GetSubPathTest()
        {
            DefaultObjectNameProvider manager = new();

            const string name1 = "a";
            const string name2 = "b";
            const string name3 = "c";
            const string name4 = "d";

            var on1 = manager.GetName(name1);
            var on2 = manager.GetName(name2);
            var on3 = manager.GetName(name3);
            var on4 = manager.GetName(name4);

            var cn1 = manager.GetCanonicName(on1);
            var cn2 = manager.GetCanonicName(on2);
            var cn3 = manager.GetCanonicName(on3);
            var cn4 = manager.GetCanonicName(on4);

            Assert.IsTrue(string.Equals(cn1.Canonic.Name, "a"));
            Assert.IsTrue(string.Equals(cn2.Canonic.Name, "b"));
            Assert.IsTrue(string.Equals(cn3.Canonic.Name, "c"));
            Assert.IsTrue(string.Equals(cn4.Canonic.Name, "d"));

            CanonicObjectPath path = CanonicObjectPath.CreatePath(manager, "/a/b/c/d")!;

            var sp1 = path.GetSubPath(1);
            var sp2 = path.GetSubPath(2);
            var sp3 = path.GetSubPath(3);

            Assert.IsNotNull(sp1);
            Assert.IsNotNull(sp2);
            Assert.IsNotNull(sp3);

            Assert.IsTrue(string.Equals(sp1.ToPureString(), "/b/c/d"));
            Assert.IsTrue(string.Equals(sp2.ToPureString(), "/c/d"));
            Assert.IsTrue(string.Equals(sp3.ToPureString(), "/d"));
            Assert.IsTrue(path.GetSubPath(4) == null);
        }

        [TestMethod()]
        public void CloneTest()
        {
            DefaultObjectNameProvider manager = new();
            CanonicObjectPath path = CanonicObjectPath.CreatePath(manager, "/a/b/c/d")!;
            CanonicObjectPath path2 = path.Clone();

            Assert.IsTrue(string.Equals(path.ToPureString(), "/a/b/c/d"));
            Assert.IsTrue(string.Equals(path2.ToPureString(), "/a/b/c/d"));

            Assert.IsFalse(object.ReferenceEquals(path, path2));
            Assert.IsFalse(object.ReferenceEquals(path.Root, path2.Root));
            Assert.IsTrue(object.ReferenceEquals(path.Root!.Content, path2.Root!.Content));
            Assert.IsFalse(object.ReferenceEquals(path.Root.Next, path2.Root.Next));
        }

        [TestMethod()]
        public void AppendTest()
        {
            DefaultObjectNameProvider manager = new();

            {
                CanonicObjectPath path = CanonicObjectPath.CreatePath(manager, "/a/b/c/d")!;
                CanonicObjectPath path2 = path.Clone();

                path.Append(manager.GetCanonicName("e"));
                path2.Append(manager.GetCanonicName("f"));

                Assert.IsTrue(string.Equals(path.ToPureString(), "/a/b/c/d/e"));
                Assert.IsTrue(string.Equals(path2.ToPureString(), "/a/b/c/d/f"));

                path2.Append(manager.GetCanonicName("e"));
                path2.Append(manager.GetCanonicName("e"));

                Assert.IsTrue(string.Equals(path2.ToPureString(), "/a/b/c/d/f/e/e"));
            }

            {
                CanonicObjectPath? path = CanonicObjectPath.CreatePath(manager, null);

                Assert.IsTrue(string.Equals(path?.ToPureString(), null));

                path = CanonicObjectPath.Append(path, manager.GetCanonicName("b"));
                path = CanonicObjectPath.Append(path, manager.GetCanonicName("a"));

                Assert.IsTrue(string.Equals(path.ToPureString(), "/b/a"));
            }
        }
    }
}