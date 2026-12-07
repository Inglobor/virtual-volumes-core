namespace WW.VV.Content.Perforce.Api.Managed
{
    public interface IWriteCallback
    {
        void ProcessData(IntPtr buffer, int length, bool expandLfToCrLf, bool writeFromBeginning);
    }
}

