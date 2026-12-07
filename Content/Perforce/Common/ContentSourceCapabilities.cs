namespace WW.VV.Content.Perforce.ContentServer
{
    [Flags]
    public enum ContentSourceCapabilities
    {
        None = 0,
        /// <summary>
        /// The source provides structural information - directory structure, file type, time information.
        /// </summary>
        StructuralInformation = 1,
        /// <summary>
        /// The source provides _actual_ file size information (pertaining to specific client situation - CRLF expansion, charset etc.).
        /// </summary>
        FileSizeInformation = 2,
        /// <summary>
        /// The source provides information on file keys.
        /// </summary>
        ContentKeys = 4,
        /// <summary>
        /// The source provides file content.
        /// </summary>
        FileContent = 8
    }
}
