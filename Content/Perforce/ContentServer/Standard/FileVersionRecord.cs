namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    /// <summary>
    /// Describes single revision of a file - #, status/action, size, cl range...?
    /// </summary>
    //public class FileVersionRecord
    //{
    //    public uint Version { get; set; }
    //    public uint Changelist { get; set; }
    //    public FileAction Action { get; set; }
    //    public ulong? Size { get; set; }
    //}

    public enum FileAction
    {
        None = 0,
        Add = 1,
        Change = 2,
        Delete = 4,
        Integrate = 8,
    }
}
