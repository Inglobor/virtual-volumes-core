using WW.VV.Tests.Common;

namespace WW.VV.Tests.Generator;

public class GeneratorConfiguration
{
    public GeneratorConfiguration()
    {
    }
    public GeneratorConfiguration(ConfigEntry[] configEntries)
    {
        Entries = configEntries;
    }

    public ConfigEntry[] Entries { get; init; }

    public static GeneratorConfiguration Default => new(new[]
        {
            new ConfigEntry()
            {
                LogicalPath = "/Windows/NTFS",
                VolumeIo = string.Empty
            },
            new ConfigEntry()
            {
                LogicalPath = "/Agnostic/VV",
                VolumeIo = "VV"
            },
            new ConfigEntry()
            {
                LogicalPath = "/Linux/FUSE",
                VolumeIo = "FUSE"
            }
        });
}