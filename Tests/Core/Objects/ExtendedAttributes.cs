using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

using System.Text;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass]
    public partial class ExtendedAttributes : TestCaseBase
    {
        [TestCase(Label = "List attributes on new file without attributes")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        public static void ListEAsOnNewFile(IFileSystemWrapper wrapper)
        {
            if (wrapper.ExtendedAttributesSupported == false)
            {
                return;
            }

            var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            if (Environment.OSVersion.Platform == PlatformID.Unix)
            {
                bool retVal = accessor.GetExtendedAttributeNames(out IEnumerable<string>? names, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(names);
                Assert.IsFalse(names.Any());
            }

            accessor.Dispose();
        }

        [TestCase(Label = "Get attribute on new file without attributes")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        public static void GetNonExistentEA(IFileSystemWrapper wrapper)
        {
            if (wrapper.ExtendedAttributesSupported == false)
            {
                return;
            }

            var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            if (Environment.OSVersion.Platform == PlatformID.Unix)
            {
                bool retVal = accessor.GetExtendedAttributeValue("user.random", out byte[]? value, out result);

                Assert.IsFalse(retVal);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
                Assert.IsNull(value);
            }

            accessor.Dispose();
        }

        [TestCase(Label = "Set attribute on new file without attributes")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        public static void AddEA(IFileSystemWrapper wrapper)
        {
            if (wrapper.ExtendedAttributesSupported == false)
            {
                return;
            }

            var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            if (Environment.OSVersion.Platform == PlatformID.Unix)
            {
                bool retVal = accessor.SetExtendedAttributeValue("user.random", UTF8Encoding.Default.GetBytes("test!"), false, false, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);

                retVal = accessor.SetExtendedAttributeValue("user.random", UTF8Encoding.Default.GetBytes("test2!"), false, false, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);

                retVal = accessor.SetExtendedAttributeValue("user.random2", UTF8Encoding.Default.GetBytes("test2!"), false, true, out result);

                Assert.IsFalse(retVal);
                Assert.IsTrue(result == ErrorCode.FileNotFound);

                retVal = accessor.SetExtendedAttributeValue("user.random", UTF8Encoding.Default.GetBytes("test2!"), true, false, out result);

                Assert.IsFalse(retVal);
                Assert.IsTrue(result == ErrorCode.FileExists);

                retVal = accessor.SetExtendedAttributeValue("user.random2", UTF8Encoding.Default.GetBytes("test3!"), false, false, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);

                retVal = accessor.GetExtendedAttributeNames(out IEnumerable<string>? names, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(names);
                Assert.IsTrue(names.Count() == 2);
                Assert.IsTrue(names.First() == "user.random");
                Assert.IsTrue(names.Last() == "user.random2");

                retVal = accessor.GetExtendedAttributeValue("user.random", out byte[]? value, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(value);
                Assert.IsTrue("test2!" == UTF8Encoding.Default.GetString(value));

                retVal = accessor.GetExtendedAttributeValue("user.random2", out value, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(value);
                Assert.IsTrue("test3!" == UTF8Encoding.Default.GetString(value));

                retVal = accessor.RemoveExtendedAttributeValue("user.random4", out result);

                Assert.IsFalse(retVal);
                Assert.IsTrue(result == ErrorCode.FileNotFound);

                retVal = accessor.RemoveExtendedAttributeValue("user.random", out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);

                retVal = accessor.GetExtendedAttributeNames(out names, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(names);
                Assert.IsTrue(names.Count() == 1);
                Assert.IsTrue(names.Last() == "user.random2");

                retVal = accessor.GetExtendedAttributeValue("user.random2", out value, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsNotNull(value);
                Assert.IsTrue("test3!" == UTF8Encoding.Default.GetString(value));
            }

            accessor.Dispose();
        }
    }
}