namespace WW.VV.Core.APIs
{
    /// <summary>
    /// System error codes in Windows Kernel numbering
    /// </summary>
    public enum SystemErrorCode
    {
        Success = 0,
        InvalidFunction = 1,
        FileNotFound = 2,
        PathNotFound = 3,
        AccessDenied = 5,
        InvalidHandle = 6,
        WriteFault = 29,
        ReadFault = 30,
        SharingViolation = 32,
        HandleEOF = 38,
        NotSupported = 50,
        FileExists = 80,
        InvalidParameter = 87,
        DiskFull = 112,
        DirectoryNotEmpty = 145,
        AlreadyExists = 183,
        //EndOfFile = 184,
    }
}