namespace WW.VV.Content.Perforce.Common
{
    // TODO These types suck a bit
    public enum ChangeType
    {
        Unknown = 0,
        Add = 1,
        Update = 2,
        Delete = 3
    }

    [Flags]
    public enum ChangeTypes
    {
        Unknown = 0,
        Add = 1,
        Update = 2,
        Delete = 4
    }
}
