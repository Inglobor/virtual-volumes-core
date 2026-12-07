using System.Text;

using WW.VV.Api.Factories;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;

namespace WW.VV.Layers.PerforceMirror.Tests;

public static class Constants
{
    public static readonly string TestContentRoot = GetTestContentRoot();

    private static string GetTestContentRoot()
    {
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            return @"c:\p4cs";
        }
        else
        {
            return "/opt/p4cs";
        }
    }

    public static string LocalP4Server => WW.VV.Tests.Common.Constants.LocalP4Server;
    public static string LocalP4User => WW.VV.Tests.Common.Constants.LocalP4User;
}