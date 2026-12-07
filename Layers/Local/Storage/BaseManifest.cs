using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Core;
using WW.VV.Core.Stores;

namespace WW.VV.Layers.Local.Storage
{
    public class StableContentManifest
    {
        public DirectoryManifest? Root { get; set; }
    }

    /// <summary>
    ///  Describes directory along with all its content.
    /// </summary>
    public class DirectoryManifest
    {
        public DirectoryDescriptor Self { get; set; }

        public DirectoryManifest[]? Dirs { get; set; }
        public FileDescriptor[]? Files { get; set; }
    }

    public class FrameDirectoryDescriptor
    {
        public DirectoryDescriptor Dir { get; set; }
        public ulong ParentID { get; set; }
    }
    public class FrameFileDescriptor
    {
        public FileDescriptor File { get; set; }
        public ulong ParentID { get; set; }
    }
    public class FrameRemovedFsoDescriptor
    {
        public ulong FsoID { get; set; }
        public ulong ParentID { get; set; }
    }

    class FrameContentBlockDescriptorJsonConverter : JsonConverter<FrameContentBlockDescriptor>
    {
        public override FrameContentBlockDescriptor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            FrameContentBlockDescriptor d = new();

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    return d;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException();
                }

                if (reader.ValueTextEquals(nameof(FrameContentBlockDescriptor.FileID)))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.FileID = val;
                }
                else if (reader.ValueTextEquals(nameof(FrameContentBlockDescriptor.FrameSegmentIndex)))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.FrameSegmentIndex = val;
                }
                else if (reader.ValueTextEquals(nameof(FrameContentBlockDescriptor.Offset)))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Offset = val;
                }
                else if (reader.ValueTextEquals(nameof(FrameContentBlockDescriptor.Length)))
                {
                    reader.Read();

                    if (reader.TryGetUInt32(out uint val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Length = val;
                }
                else if (reader.ValueTextEquals(nameof(FrameContentBlockDescriptor.Fragmented)))
                {
                    reader.Read();

                    if (reader.TryGetUInt16(out UInt16 val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Fragmented = (val != 0);
                }
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, FrameContentBlockDescriptor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber(nameof(FrameContentBlockDescriptor.FileID), value.FileID);
            writer.WriteNumber(nameof(FrameContentBlockDescriptor.FrameSegmentIndex), value.FrameSegmentIndex);
            writer.WriteNumber(nameof(FrameContentBlockDescriptor.Offset), value.Offset);
            writer.WriteNumber(nameof(FrameContentBlockDescriptor.Length), value.Length);
            writer.WriteNumber(nameof(FrameContentBlockDescriptor.Fragmented), value.Fragmented ? 1 : 0);
            writer.WriteEndObject();
        }
    }

    public struct FrameContentBlockDescriptor: IEquatable<FrameContentBlockDescriptor>
    {
        public ulong FileID { get; set; }
        public ulong Offset { get; set; }
        public uint Length { get; set; }
        public ulong FrameSegmentIndex { get; set; }
        public bool Fragmented { get; set; }

        public bool Equals(FrameContentBlockDescriptor other)
        {
            if ((FileID == other.FileID) == false)
            {
                return false;
            }

            if ((Offset == other.Offset) == false)
            {
                return false;
            }
            
            if ((Length == other.Length) == false)
            {
                return false;
            }

            if ((FrameSegmentIndex == other.FrameSegmentIndex) == false)
            {
                return false;
            }

            if ((Fragmented == other.Fragmented) == false)
            {
                return false;
            }

            return true;
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            if (obj is FrameContentBlockDescriptor other)
            {
                return Equals(other);
            }

            return false;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(FileID, Offset, Length, FrameSegmentIndex, Fragmented);
        }
    }

    public class FrameManifest
    {
        public List<FrameDirectoryDescriptor>? Dirs { get; set; } = new();
        public List<FrameFileDescriptor>? Files { get; set; } = new();
        public List<FrameRemovedFsoDescriptor>? RemovedObjects { get; set; }

        public List<FrameContentBlockDescriptor>? ContentBocks { get; set; } = new();
    }

    public class ObjectDescriptor
    {
        public ulong FileID { get; set; }
        public bool Deleted { get; set; }
        public uint Attributes { get; set; }

        public DateTime CreationTime { get; set; }
        public DateTime LastWriteTime { get; set; }
        public DateTime LastAccessTime { get; set; }

        public string Name { get; set; }

        public ExtendedAttributeDescriptor[]? EAs { get; set; }

        public override string ToString()
        {
            return $"{FileID}: {Deleted}, {Attributes}, {Name}";
        }
    }

    public enum EAStorageMode
    {
        /// <summary>
        /// No EA value is stored.
        /// </summary>
        None,
        /// <summary>
        /// EA value is stored as part of serialized metadata.
        /// </summary>
        MetadataOnly,
        /// <summary>
        /// EA value is stored in shared storage object maintained by the owner object.
        /// </summary>
        SharedObject,
        /// <summary>
        /// EA value is stored in storage object maintained by the EA itself.
        /// </summary>
        PrivateObject
    }

    public class ExtendedAttributeDescriptor
    {
        public string Name { get; set; }
        public EAStorageMode StorageMode { get; set; }

        public ulong? FileID { get; set; }
        public string? Content { get; set; }
        public ulong Length { get; set; }

        public override string ToString()
        {
            return $"{Name}: {StorageMode}, {FileID}, {Content}";
        }
    }

    public class DirectoryDescriptor : ObjectDescriptor
    {
        public RuntimeDirectoryInstantiationSourceDescriptor? SourceObject { get; set; }
        public SecurityDesciptor? Security { get; internal set; }
    }

    public class FileDescriptor : ObjectDescriptor
    {
        public ulong ValidDataLength { get; set; }
        public bool ExplicitValidDataLength { get; set; }
        public RangeSetDesciptor? LocalContent { get; set; }
        public RuntimeFileInstantiationSourceDescriptor? SourceObject { get; set; }
        public bool HasExplicitAttributes { get; set; }
        public SecurityDesciptor? Security { get; set; }
    }
}
