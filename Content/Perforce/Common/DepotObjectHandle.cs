using WW.VV.Content.Perforce.Common;


namespace WW.VV.Content.Perforce.ContentServer
{
    public class DepotObjectHandle : IP4ObjectHandle
    {
        public ConnectionConfiguration ConnectionConfiguration { get; init; }
        public string DepotPath { get; init; }

        public string Path => DepotPath;

        /// <summary>
        /// Revision the handle pertains to. This is CL# for dirs and file revision # for files!
        /// </summary>
        public uint Revision { get; init; }

        public uint Changelist { get; init; }
        public bool IsSubjectToLineEndTreatment { get; init; }

        public bool IsFile { get; set; }
        public bool IsStream { get; set; }
        public ContentKey? ContentKey { get; set; }
    }

    public class ContentKey
    {
        public string Path { get; set; }
        public string Rev { get; set; }
    }
}
