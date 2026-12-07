using WW.VV.Common.Components;
using WW.VV.Common.Configuration;

namespace WW.VV.Common
{
    public interface IVolume: IDisposable
    {
        public delegate void VolumeFailureDelegate(string message);
        public delegate void VolumeStatsDelegate();

        event VolumeFailureDelegate VolumeFailure;
        event VolumeStatsDelegate ReportStats0;
        void Fail(string message);


        void RegisterComponentType<ComponentType>(Func<IVolume, IVolumeComponent> activator) where ComponentType : class, IVolumeComponent;

        ComponentType? GetComponentByType<ComponentType>(Func<ComponentType, bool>? filterPredicate = null, bool activateIfNeeded = false) where ComponentType : class, IVolumeComponent;

        int RegisterFactory(ISubContextFactory factory);

        void BeforeUnmount();

        DbgVolumeDescriptor DbgGetVolumeDescriptor();
    }

    public interface ISubContextFactory
    {
        ISubContext Create();
    }

    public interface ISubContext
    {
    }

    
    public class DynamicContentDescriptor: IEquatable<DynamicContentDescriptor>
    {
        public uint Order { get; set; }
        public WriteLayerDirectoryDescriptor? Root { get; set; }

        public override bool Equals(object? obj)
        {
            return Equals(obj as DynamicContentDescriptor);
        }

        public bool Equals(DynamicContentDescriptor? other)
        {
            if (Order != other.Order)
            {
                return false;
            }

            if (Root != null)
            {
                if (Root.Equals(other.Root) == false)
                {
                    return false;
                }
            }
            else if (other.Root != null)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            return Order.GetHashCode() + (Root?.GetHashCode() ?? 0);
        }
    }

    public class WriteLayerObjectDescriptor
    {
        public string Name { get; set; }

    }

    public class WriteLayerFileDescriptor : WriteLayerObjectDescriptor, IEquatable<WriteLayerFileDescriptor>
    {
        public ulong Length { get; set; }
        public uint Attributes { get; set; }
        public bool HasExplicitAttributes { get; set; }

        public override bool Equals(object? obj)
        {
            return Equals(obj as WriteLayerFileDescriptor);
        }

        public bool Equals(WriteLayerFileDescriptor? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
            {
                return false;
            }

            if (Length != other.Length)
            {
                return false;
            }

            if (Attributes != other.Attributes)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            return (Name.GetHashCode() + Length.GetHashCode() + Attributes.GetHashCode());
        }
    }
    public class WriteLayerDirectoryDescriptor : WriteLayerObjectDescriptor, IEquatable<WriteLayerDirectoryDescriptor>
    {
        public List<WriteLayerObjectDescriptor>? Children { get; set; }

        public override bool Equals(object? obj)
        {
            return Equals(obj as WriteLayerDirectoryDescriptor);
        }

        public bool Equals(WriteLayerDirectoryDescriptor? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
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
        public override int GetHashCode()
        {
            return (Name?.GetHashCode() ?? 0) + (Children?.Sum(c => c.GetHashCode()) ?? 0);
        }
    }
    public class DbgVolumeDescriptor: IEquatable<DbgVolumeDescriptor>
    {
        public WW.VV.Common.Configuration.Volume VolumeConfiguration { get; set; }

        public List<DynamicContentDescriptor> DynamicContent { get; set; }

        public bool Equals(DbgVolumeDescriptor? other)
        {
            if (other == null)
            {
                return false;
            }

            if (VolumeConfiguration.Equals(other.VolumeConfiguration) == false)
            {
                return false;
            }

            if (DynamicContent.Count != other.DynamicContent.Count)
            {
                return false;
            }

            for (int contentIndex = 0; contentIndex < DynamicContent.Count; ++contentIndex)
            {
                if (DynamicContent[contentIndex].Equals(other.DynamicContent[contentIndex]) == false)
                {
                    return false;
                }
            }

            return true;
        }
        public override bool Equals(object? obj)
        {
            return Equals(obj as DbgVolumeDescriptor);
        }
        public override int GetHashCode()
        {
            return (VolumeConfiguration.GetHashCode() + DynamicContent.Sum(d => d.GetHashCode()));
        }
    }
}