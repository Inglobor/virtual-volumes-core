using System.Text.Json.Serialization;

namespace WW.VV.Common.Configuration
{
    /// <summary>
    /// Base configuration of a layer.
    /// </summary>
    public abstract class LayerBase: IEquatable<LayerBase>
    {
        public string? LogicalPath { get; set; }
        public string Name { get; set; }

        // TODO: This should be part of internal serialization model, not external one ~ time to split models
        public uint? ID { get; set; }

        /// <summary>
        /// Json constructor.
        /// </summary>
        [JsonConstructor]
        public LayerBase()
        {
            #warning TODO: Is this one still needed for deserialization?
        }

        public LayerBase(string name, string? logicalPath)
        {
            Name = name;
            LogicalPath = logicalPath;
        }

        internal LayerBase Clone()
        {
            var clone = CreateCloneInstance();

            FillCloneInstance(clone);

            return clone;
        }

        protected abstract LayerBase CreateCloneInstance();
        protected virtual void FillCloneInstance(LayerBase clone)
        {
            clone.LogicalPath = LogicalPath;
            clone.Name = Name;
            clone.ID = ID;
        }
        public override bool Equals(object? obj)
        {
            throw new InvalidOperationException("The method has to be overridden in derived type.");
        }
        public override int GetHashCode()
        {
            return ((Name?.GetHashCode() ?? 0) + (LogicalPath?.GetHashCode() ?? 0));
        }

        public bool Equals(LayerBase? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(LogicalPath, other.LogicalPath) == false)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
            {
                return false;
            }

            return true;
        }
    }
}