using System;

using WW.VV.Tests.Common;

namespace WW.VV.Tests.Generator;

public class ConfigEntry
{
    public string? LogicalPath { get; set; }

    public string VolumeIo { get; set; } = String.Empty;
    public string VolumeIoName
    {
        get
        {
            return VolumeIo;
        }
        set
        {
            VolumeIo = value;
        }
    }

    public string NamespacePrefix { get; set; } = string.Empty;
    public TargetOS OS { get; set; } = TargetOS.Any;
    public string OsName
    {
        get
        {
            return OS.ToString();
        }
        set
        {
            OS = (TargetOS)Enum.Parse(typeof(TargetOS), value);
        }
    }

    public OsIoAdapter OsIo { get; set; } = OsIoAdapter.None;
    public string OsIoName
    {
        get
        {
            return OsIo.ToString();
        }
        set
        {
            OsIo = (OsIoAdapter)Enum.Parse(typeof(OsIoAdapter), value);
        }
    }

    public ContentSource ContentSource { get; set; } = ContentSource.Unknown;
    public string ContentSourceName
    {
        get
        {
            return ContentSource.ToString();
        }
        set
        {
            ContentSource = (ContentSource)Enum.Parse(typeof(ContentSource), value);
        }
    }

    public bool Validate()
    {


        return true;
    }
}