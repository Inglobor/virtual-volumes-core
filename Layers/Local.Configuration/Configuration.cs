using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Layers.Local
{
    /// <summary>
    /// Implements configuration for local read/write layer providing dynamic content.
    /// </summary>
    public class Configuration: Common.Configuration.LayerBase, IEquatable<Configuration>
    {
        public Configuration()
        {
        }

        public Configuration(string name, string path):
            base(name, path)
        {
        }

        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath);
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

            return true;
        }
        public override int GetHashCode()
        {
            return (LogicalPath?.GetHashCode() ?? 0) + (Name?.GetHashCode() ?? 0);
        }
    }
}
