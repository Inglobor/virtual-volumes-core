using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;

namespace WW.VV.Tests.Core.Objects;

/// <summary>
/// Test cases working with larger-than-cache content & "more advanced" features.
/// </summary>
[TestClass]
public class CreateDirectories// : TestCaseBase
{
    [TestCase(Label = "Creates directories")]
    [SetupRequirement(SetupRequirements.EmptyWorkspace)]
    [SetupRequirement(SetupRequirements.WriteableWorkspace)]
    public static void CreateDirectory(IFileSystemWrapper fileSystem)
    {
        var handle = fileSystem.CreateDirectory("/a", out ErrorCode error);

        Assert.IsNotNull(handle);
        Assert.IsTrue(error == ErrorCode.Success);

        handle.Dispose();

        handle = fileSystem.CreateDirectory("/a", out error);

        Assert.IsNull(handle);
        Assert.IsTrue(error == ErrorCode.AlreadyExists);

        handle = fileSystem.CreateDirectory("/a/b", out error);

        Assert.IsNotNull(handle);
        Assert.IsTrue(error == ErrorCode.Success);

        handle.Dispose();

        handle = fileSystem.CreateDirectory("/a/b/c/d", out error);

        Assert.IsNull(handle);
        Assert.IsTrue(error == ErrorCode.PathNotFound);

        handle = fileSystem.CreateDirectory("/b/c", out error);

        Assert.IsNull(handle);
        Assert.IsTrue(error == ErrorCode.PathNotFound);

        handle = fileSystem.CreateDirectory("/b/c/d", out error);

        Assert.IsNull(handle);
        Assert.IsTrue(error == ErrorCode.PathNotFound);
    }
}
