using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Content.Perforce.ContentServer.Standard.Model.Storage.V1
{
    public class ContentNodeStorageDescriptor
    {
        public string Name { get; set; }
        public List<ContentNodeStorageDescriptor> ChildNodes { get; set; }
        public List<NodeContentVersionRecordStorageDescriptor> Versions { get; set; }
    }

    public class NodeContentVersionRecordStorageDescriptor
    {
        public uint CanonicChangelist { get; set; }
        public uint LastKnownChangelist { get; set; }
        public List<FileObjectVersionRecordStorageDescriptor> Files { get; set; }
        public List<DirectoryObjectVersionRecordStorageDescriptor> Directories { get; set; }
    }

    public class FileObjectVersionRecordStorageDescriptor
    {
        public uint Revision { get; set; }
        public uint Changelist { get; set; }
        public ulong? FileSize { get; set; }
        public string Name { get; set; }
        public DateTime LastWriteTime { get; set; }
        public DateTime ChangelistTime { get; set; }

#warning TODO: How is this going to serialize, text?
        public FileTypeFlags TypeFlags { get; set; }
        public string DepotPath { get; set; }

        public string? KeyPath { get; set; }
        public string? KeyVersion { get; set; }

    }

    public class DirectoryObjectVersionRecordStorageDescriptor
    {
        public string Name { get; set; }
    }
}
