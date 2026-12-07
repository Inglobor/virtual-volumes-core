using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common.Configuration
{
    /// <summary>
    /// Represents volume configuration as defined to assemble a volume on demand.
    /// </summary>
    public class Volume : IEquatable<Volume>
    {
        public PerforceCredentials? Perforce { get; set; }

        public void WithPerforceConfiguration(string serverUrl, string user, string? ticketPath)
        {
            Perforce = new(serverUrl, user, ticketPath);
        }

        public Volume()
        {
        }

        public Volume(IEnumerable<LayerBase> layers)
        {
            if (layers == null)
            {
                throw new ArgumentNullException(nameof(layers));
            }

            Layers = layers.ToList();
        }

        /// <summary>
        /// Defines layers comprising the volume.
        /// </summary>
        public List<LayerBase> Layers { get; init; } = new();

        /// <summary>
        /// Defines cache-related configurables.
        /// </summary>
        public Cache Cache { get; init; } = new();

        /// <summary>
        /// Defines store-related configurables.
        /// </summary>
        public Store Store { get; init; } = new();

        /// <summary>
        /// Defines volume label to provide to OS.
        /// </summary>
#warning TODO: use it properly, expose in API, ...
        public string Label { get; set; } = "Test dummy";

        public bool Equals(Volume? other)
        {
            if (other == null)
            {
                return false;
            }

            if (Layers.Count != other.Layers.Count)
            {
                return false;
            }

            for (int layerIndex = 0; layerIndex < Layers.Count; ++layerIndex)
            {
                if (Layers[layerIndex].Equals(other.Layers[layerIndex]) == false)
                {
                    return false;
                }
            }

            return true;
        }

        public Volume Clone()
        {
            return new Volume(Layers.Select(layer => layer.Clone()));
        }
        public override bool Equals(object? obj)
        {
            return Equals(obj as Volume);
        }
        public override int GetHashCode()
        {
            return Layers.Sum(l => l.GetHashCode());
        }
    }
}
