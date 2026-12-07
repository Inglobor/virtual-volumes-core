using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    public struct VOIQueryResult
    {
#warning TODO: 'init', not 'set'
        public bool Succesfull { get; set; }
        public bool IsDeleted { get; set; }

        /// <summary>
        /// VOI could not be located - file/dir not there.
        /// </summary>
        public bool PathError { get; set; }
        /// <summary>
        /// VOI could not be located but its parent was found.
        /// </summary>
        public bool ParentFound { get; set; }
        public SystemErrorCode SystemErrorCode { get; set; }
        public bool AccessUnsupportedOnLayer { get; set; }
        public bool ObjectFound { get; set; }
        public bool ObjectIsFile { get; set; }
        public uint Depth { get; set; }
        public bool UpgradeLock { get; set; }
        public uint UpgradeLockDepth { get; set; }
    }
}