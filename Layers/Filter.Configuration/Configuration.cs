using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Common.Configuration;

namespace WW.VV.Layers.Filter
{
    /// <summary>
    /// Configuration for layer filtering out content of lower layers.
    /// </summary>
    public class Configuration : Common.Configuration.LayerBase, IEquatable<Configuration>
    {
        /// <summary>
        /// Json constructor.
        /// </summary>
        [JsonConstructor]
        public Configuration()
        {
        }

        public DirectoryConfiguration? Content { get; set; }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="name">Name of the layer.</param>
        /// <param name="mountPath">Location of the layer root within the volume.</param>
        public Configuration(string name, string? mountPath) :
            base(name, mountPath)
        {
        }

        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration();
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

            clone.Content = Content?.Clone();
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

            if (base.Equals(other) == false)
            {
                return false;
            }

            if (Content == null)
            {
                if (other.Content != null)
                {
                    return false;
                }
            }
            else if (Content.Equals(other.Content) == false)
            {
                return false;
            }

            return true;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(base.GetHashCode(), Content?.GetHashCode());
        }
    }
}
