using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Content.Perforce.Common;
using WW.VV.Layers.PerforceMirror;

namespace WW.VV.Layers.Perforce.Workspace.Configuration
{
    /// <summary>
    /// Implements configuration for read-only layer providing static content mirroring given Perforce workspace.
    /// </summary>
    public class Configuration: WW.VV.Layers.PerforceMirror.ConfigurationBase, IEquatable<Configuration>
    {
        /// <summary>
        /// Name of the workspace to mirror.
        /// </summary>
        public string WorkspaceName { get; set; }

        /// <summary>
        /// Path within the workspace to map to root of the layer.
        /// </summary>
        public string? WorkspacePrefix { get; set; }

        /// <summary>
        /// Path to use to store directory cache, if any.
        /// </summary>
        public string? StoreRoot { get; set; }
#warning TODO: ^ should be used for continuously-saved "lazy" tree, not just dumb "dispose-time serialization"

        public string? ProxyUrl { get; set; }
        public TimeSpan? PerforceRequestTimeout { get; set; } = TimeSpan.FromMinutes(15);

        [JsonConstructor]
        public Configuration()
        {
        }
 
        public Configuration(string layerName, string? layerLogicalPath, ConnectionConfiguration server, bool readOnlyFiles) :
            base(layerName, layerLogicalPath, server, readOnlyFiles)
        {
        }
        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath, Server, ReadOnlyFiles);
        }

        protected override void FillCloneInstance(Common.Configuration.LayerBase clone)
        {
            base.FillCloneInstance(clone);

            if (clone is not Configuration typed)
            {
                throw new InvalidOperationException("Unexpected clone instance type");
            }

            typed.WorkspacePrefix = WorkspacePrefix;
            typed.WorkspaceName = WorkspaceName;
            typed.StoreRoot = StoreRoot;
            typed.ProxyUrl = ProxyUrl;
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

            if (string.Equals(WorkspaceName, other.WorkspaceName) == false)
            {
                return false;
            }

            if (string.Equals(WorkspacePrefix, other.WorkspacePrefix) == false)
            {
                return false;
            }

            if (string.Equals(ProxyUrl, other.ProxyUrl) == false)
            {
                return false;
            }

            if (ReadOnlyFiles != other.ReadOnlyFiles)
            {
                return false;
            }

            if (string.Equals(Server, other.Server) == false)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            // TODO: Get hash from the base as well
            return (LogicalPath?.GetHashCode() ?? 0) + (Name?.GetHashCode() ?? 0) + (WorkspaceName?.GetHashCode() ?? 0)
                 + Server.GetHashCode() + WorkspacePrefix.GetHashCode() + ReadOnlyFiles.GetHashCode();
        }
    }
}
