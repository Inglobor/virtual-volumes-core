using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Layers.PerforceMirror
{
    public enum SourceType
    {
        Path,
        Stream,
        StreamDescriptor
    }

    /// <summary>
    /// Common P4 layer configurables.
    /// </summary>
    public abstract class ConfigurationBase : Common.Configuration.LayerBase
    {
        /// <summary>
        /// Json constructor.
        /// </summary>
        [JsonConstructor]
        public ConfigurationBase()
        {
        }

        public ConfigurationBase(string name, string? logicalPath)
            : base(name, logicalPath)
        {
        }

        public ConfigurationBase(string name, string? logicalPath, ConnectionConfiguration server, bool readOnlyFiles) : this(name, logicalPath)
        {
            Server = server;
            ReadOnlyFiles = readOnlyFiles;
        }

        public ConnectionConfiguration? Server { get; set; }

        public bool ReadOnlyFiles { get; set; }

        protected override void FillCloneInstance(LayerBase clone)
        {
            base.FillCloneInstance(clone);

            if (clone is not ConfigurationBase typed)
            {
                throw new InvalidOperationException("Unexpected clone instance type");
            }

            typed.Server = Server?.Clone();
            typed.ReadOnlyFiles = ReadOnlyFiles;
        }
    }

    public abstract class Configuration0 : ConfigurationBase
    {
        [JsonConstructor]
        public Configuration0()
        {
        }

        public Configuration0(string name, string? logicalPath) : base(name, logicalPath)
        {
        }

        public Configuration0(string name, string? logicalPath, string depotPath, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) : this(name, logicalPath)
        {
            Server = server;

            DepotPath = depotPath;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;
        }

        public Configuration0(string name, string? logicalPath, StreamDescriptor descriptor, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) : this(name, logicalPath)
        {
            Type = SourceType.StreamDescriptor;
            Server = server;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;

            Descriptor = descriptor;
        }

        protected Configuration0(SourceType type, string layerName, string? layerLogicalPath, string? streamName, uint changeList, ConnectionConfiguration server, bool readOnlyFiles): this(layerName, layerLogicalPath)
        {
            if (type != SourceType.Stream)
            {
                throw new NotSupportedException();
            }

            Type = type;
            Server = server;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;

            StreamName = streamName;
        }

        /// <summary>
        /// Perforce depot _directory_ to mirror as the layer.
        /// </summary>
        public string? DepotPath { get; set; }
#warning TODO: I should split configs for stream and path

        public uint ChangeListRevision { get; set; }
        // public ConnectionConfiguration Server { get; set; }

        // public bool ReadOnlyFiles { get; set; }

        public SourceType Type { get; set; } = SourceType.Path;
        public string? StreamName { get; set; }
        public WW.VV.Content.Perforce.Common.StreamDescriptor? Descriptor { get; set; }
    }

    /// <summary>
    /// Implements configuration for read-only layer providing static content mirroring given Perforce directory structure.
    /// </summary>
    public class Configuration: Configuration0, IEquatable<Configuration>
    {
        /// <summary>
        /// Json constructor.
        /// </summary>
        [JsonConstructor]
        public Configuration()
        {
        }

        public Configuration(string layerName, string? layerLogicalPath, string depotPath, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath)
        {
            Server = server;

            DepotPath = depotPath;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;
        }
        public Configuration(SourceType type, string layerName, string? layerLogicalPath, string? streamName, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath)
        {
            if (type != SourceType.Stream)
            {
                throw new NotSupportedException();
            }

            Type = type;
            Server = server;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;
            
            StreamName = streamName;
        }
        public Configuration(string layerName, string? layerLogicalPath, WW.VV.Content.Perforce.Common.StreamDescriptor descriptor, uint changeList, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath)
        {
            Type = SourceType.StreamDescriptor;
            Server = server;
            ChangeListRevision = changeList;
            ReadOnlyFiles = readOnlyFiles;

            Descriptor = descriptor;
        }

        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath, DepotPath, ChangeListRevision, Server, ReadOnlyFiles);
        }
        protected override void FillCloneInstance(Common.Configuration.LayerBase clone)
        {
            if (clone is not Configuration typed)
            {
                throw new InvalidOperationException();
            }

            FillCloneInstance(typed);
        }
        protected void FillCloneInstance(Configuration clone)
        {
            base.FillCloneInstance(clone);

            clone.ChangeListRevision = ChangeListRevision;
            clone.DepotPath = DepotPath;
            clone.Server = Server;
            clone.ReadOnlyFiles = ReadOnlyFiles;
            clone.StreamName = StreamName;
            clone.Type = Type;
            clone.Descriptor = Descriptor?.Clone();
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

    //public class StreamDescriptor
    //{
    //}
}
