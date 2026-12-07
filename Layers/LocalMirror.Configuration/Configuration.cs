using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Layers.LocalMirror
{
    /// <summary>
    /// Implements configuration for read-only layer providing static content mirroring given local directory structure.
    /// </summary>
    public class Configuration: Common.Configuration.LayerBase, IEquatable<Configuration>
    {
        /// <summary>
        /// Local directory (~accesible using regular local file IO) to mirror as the layer.
        /// </summary>
        public string ContentRoot { get; set; }

        public Configuration(string name, string path, string contentRoot):
            base(name, path)
        {
            ContentRoot = contentRoot;
        }
        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath, ContentRoot);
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

            if (string.Equals(LogicalPath, other.LogicalPath) == false)
            {
                return false;
            }

            if (string.Equals(ContentRoot, other.ContentRoot) == false)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            return (LogicalPath?.GetHashCode() ?? 0) + (Name?.GetHashCode() ?? 0) + (ContentRoot?.GetHashCode() ?? 0);
        }
    }
}
