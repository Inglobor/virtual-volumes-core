using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Content.Perforce.Common;
using WW.VV.Layers.PerforceMirror;

namespace WW.VV.Layers.PerforceShelve
{
    /// <summary>
    /// Defines the source of file's _last written_ timestamp.
    /// </summary>
    public enum FileTimeStampMode
    {
        /// <summary>
        /// File's last write time represents the time the file was last shelved.
        /// </summary>
        Shelve,
        /// <summary>
        /// File's last write time represents the time the file was last written in workspace.
        /// </summary>
        File,
        /// <summary>
        /// File's last write time represents the time the layer was created.
        /// </summary>
        Mount
    }

    /// <summary>
    /// Implements configuration for read-only layer providing static content mirroring given Perforce shelve.
    /// </summary>
    public class Configuration: WW.VV.Layers.PerforceMirror.Configuration0, IEquatable<Configuration>
    {
        /// <summary>
        /// Json constructor.
        /// </summary>
        [JsonConstructor]
        public Configuration()
        {
        }

        public FileTimeStampMode TimeStampMode { get; set; } = FileTimeStampMode.Shelve;

        public string StoreRoot { get; set; }

        public Configuration(string layerName, string? layerLogicalPath, string depotPath, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath, depotPath, changeList, server, readOnlyFiles)
        {
        }
        public Configuration(SourceType type, string layerName, string? layerLogicalPath, string? streamName, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(type, layerName, layerLogicalPath, streamName, changeList, server, readOnlyFiles)
        {
            DepotPath = streamName;
        }
        public Configuration(string layerName, string? layerLogicalPath, WW.VV.Content.Perforce.Common.StreamDescriptor descriptor, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath, descriptor, changeList, server, readOnlyFiles)
        {
            DepotPath = descriptor.StreamPath;
        }

        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath, DepotPath, ChangeListRevision, Server, ReadOnlyFiles);
        }

        protected override void FillCloneInstance(Common.Configuration.LayerBase clone)
        {
            base.FillCloneInstance(clone);

            if (clone is not Configuration typed)
            {
                throw new InvalidOperationException("Unexpected configuration type");
            }

            typed.StoreRoot = StoreRoot;
            typed.TimeStampMode = TimeStampMode;
            typed.StreamName = StreamName;
            typed.Type = Type;
            typed.Descriptor = Descriptor?.Clone();
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as Configuration);
        }
        public bool Equals(Configuration? other)
        {
            if (other == null)
            {
                return false;
            }

            // TODO Use comparison on the base as well!
            if (string.Equals(StoreRoot, other.StoreRoot) == false)
            {
                return false;
            }

            if (string.Equals(LogicalPath, other.LogicalPath) == false)
            {
                return false;
            }

            if (string.Equals(DepotPath, other.DepotPath) == false)
            {
                return false;
            }

            if (string.Equals(ChangeListRevision, other.ChangeListRevision) == false)
            {
                return false;
            }

            if (string.Equals(ReadOnlyFiles, other.ReadOnlyFiles) == false)
            {
                return false;
            }

            if (string.Equals(Server, other.Server) == false)
            {
                return false;
            }

            if (string.Equals(StreamName, other.StreamName) == false)
            {
                return false;
            }

            if (string.Equals(TimeStampMode, other.TimeStampMode) == false)
            {
                return false;
            }

            if (Descriptor != null)
            {
                throw new NotImplementedException();
            }

            if (Type != other.Type)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            // TODO: Get hash from the base as well
            return (LogicalPath?.GetHashCode() ?? 0) + (Name?.GetHashCode() ?? 0) + (DepotPath?.GetHashCode() ?? 0)
                 + Server.GetHashCode() + ChangeListRevision.GetHashCode() + ReadOnlyFiles.GetHashCode() + Type.GetHashCode() + (StreamName?.GetHashCode() ?? 0);
        }
    }
}
