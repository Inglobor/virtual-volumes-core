using System.Drawing.Drawing2D;

namespace WW.VV.Layers.Filter
{
    public enum FilterMode
    {
        None,
        Include,
        /// <summary>
        /// Exclude the object itself unconditionally.
        /// </summary>
        Exclude,
// #error TODO: Does it make sense? When should I enter "that mode"? If it has sub-objects?
        /// <summary>
        /// Excludes child objects without explicit setting.
        /// </summary>
        ExcludeChildren
    }

    public class DirectoryConfiguration : ObjectConfigurationBase, IEquatable<DirectoryConfiguration>
    {
        public List<ObjectConfigurationBase>? Children { get; set; }

        public bool Equals(DirectoryConfiguration? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
            {
                return false;
            }

            if (Mode != other.Mode)
            {
                return false;
            }

            if (Children != null)
            {
                if (other.Children == null)
                {
                    return false;
                }

                if (Children.Count != other.Children.Count)
                {
                    return false;
                }

                for (int childIndex = 0; childIndex < Children.Count; ++childIndex)
                {
                    if (Children[childIndex].Equals(other.Children[childIndex]) == false)
                    {
                        return false;
                    }
                }
            }
            else if (other.Children != null)
            {
                return false;
            }

            return true;
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as DirectoryConfiguration);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, Children?.Sum(c => c.GetHashCode()) ?? 0, Mode);
        }

        internal override DirectoryConfiguration Clone()
        {
            return new DirectoryConfiguration()
            {
                Children = Children?.Select(child => child.Clone()).ToList(),
                Name = Name,
                Mode = Mode,
            };
        }

        /// <summary>
        /// Default mode on current node. Valid for any children without explicit settings.
        /// </summary>
        public FilterMode Mode { get; set; }

        /// <summary>
        /// Sets given descendant path as excluded in filter.
        /// </summary>
        /// <param name="path">Descendant path with elements separated by forward slashes.</param>
        public void Exclude(string path)
        {
            SetMode(path, FilterMode.Exclude);
        }

        public void ExcludeChildren(string path)
        {
            SetMode(path, FilterMode.ExcludeChildren);
        }

        public void Include(string path)
        {
            SetMode(path, FilterMode.Include);
        }

        private void SetMode(string path, FilterMode mode)
        {
            // TODO: The path manipulation should be "more reasonable" ~ I should just split it perhaps, and reject if no elements etc.
            if (path.StartsWith('/') == false)
            {
                path = '/' + path;
            }

            SetMode(path.TrimEnd('/').AsSpan(), mode);
        }
        
        private void SetMode(ReadOnlySpan<char> pathSpan, FilterMode mode)
        {
            int index = 0;

            while ((index < pathSpan.Length) && (pathSpan[index] == '/'))
            {
                index++;
            }

            if (index == pathSpan.Length)
            {
                // Define or replace the mode set on current node
                Mode = mode;

                return;
            }

            int nextIndex = index + 1;

            while ((nextIndex < pathSpan.Length) && (pathSpan[nextIndex] != '/'))
            {
                nextIndex++;
            }

            string name = pathSpan.Slice(index, nextIndex - index).ToString();

            Children ??= new();

            ObjectConfigurationBase? existing = Children.Where(child => child.Name == name).SingleOrDefault();

            if (existing != null)
            {
                if (existing is DirectoryConfiguration child0)
                {
                    child0.SetMode(pathSpan.Slice(nextIndex), mode);

                    return;
                }

                Children.Remove(existing);
            }

            DirectoryConfiguration child = new() { Name = name };

            Children.Add(child);
            child.SetMode(pathSpan.Slice(nextIndex), mode);
        }

        public bool AllowsAnyContentIncluded(FilterMode inheritedMode)
        {
            if ((Mode == FilterMode.Include) || (Mode == FilterMode.ExcludeChildren))
            {
                // Allows at least self
                return true;
            }

            if ((Mode == FilterMode.None) && (inheritedMode == FilterMode.Include))
            {
                // Allows at least self
                return true;
            }

            if (Children == null)
            {
                return false;
            }

            FilterMode subMode = (Mode != FilterMode.None) ? Mode : inheritedMode;

            if (subMode == FilterMode.ExcludeChildren)
            {
                subMode = FilterMode.Exclude;
            }

            return Children.OfType<DirectoryConfiguration>().Any(child => child.AllowsAnyContentIncluded(subMode));
        }
    }
}
