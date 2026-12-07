namespace WW.VV.Core.APIs
{
    [Flags]
    public enum VoAccessFlags
    {
        ReadData = 0x00000001,
        WriteData = 0x00000002,
        FileAppendData = 0x00000004,
        ReadEA = 0x8,
        WriteEA = 0x10,
        Traverse = 0x20,
        Read,
        ReadAttributes = 0x80,
        FileWriteAttributes = 0x100,
        GenericRead = ReadData | ReadControl | ReadAttributes | ReadEA | Synchronize,
        Delete = 0x10000,
        ReadControl = 0x20000,
        Synchronize = 0x100000,
        AnyContentRead = ReadData | Traverse | GenericRead,
        AnyContentWrite = Delete | GenericWrite | WriteData | WriteEA | FileAppendData | FileWriteAttributes,

        GenericWrite = 0x40000000,
    }
}