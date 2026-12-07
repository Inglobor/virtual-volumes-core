using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Serialization;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
{
    public class DirectoryNodeDescriptorJsonConverter : JsonConverter<DirectoryNodeDescriptor>, IDirectionalJsonConverter
    {
        public bool CanRead => true;
        public bool CanWrite => false;

        private Stack<List<DirectoryNodeDescriptor>> m_DirReadBufferCache = new();
        private Stack<List<FileNodeDescriptor>> m_FileReadBufferCache = new();

        private List<DirectoryNodeDescriptor> AcquireDirReadBuffer()
        {
            if (m_DirReadBufferCache.Any())
            {
                return m_DirReadBufferCache.Pop();
            }

            return new List<DirectoryNodeDescriptor>();
        }

        private void ReleaseDirReadBuffer(List<DirectoryNodeDescriptor> buffer)
        {
            buffer.Clear();
            m_DirReadBufferCache.Push(buffer);
        }
        private List<FileNodeDescriptor> AcquireFileReadBuffer()
        {
            if (m_FileReadBufferCache.Any())
            {
                return m_FileReadBufferCache.Pop();
            }

            return new List<FileNodeDescriptor>();
        }

        private void ReleaseFileReadBuffer(List<FileNodeDescriptor> buffer)
        {
            buffer.Clear();
            m_FileReadBufferCache.Push(buffer);
        }

        public override DirectoryNodeDescriptor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            DirectoryNodeDescriptor d = new();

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

                if (reader.ValueTextEquals("n"))
                {
                    reader.Read();

                    string? name = reader.GetString();

                    if (name == null)
                    {
                        throw new JsonException("name property value is invalid");
                    }

                    d.Name = name;
                }
                else if (reader.ValueTextEquals("f"))
                {
                    reader.Read();

                    if (reader.TokenType != JsonTokenType.StartArray)
                    {
                        throw new JsonException();
                    }

                    reader.Read();

                    var files = AcquireFileReadBuffer();

                    while (reader.TokenType != JsonTokenType.EndArray)
                    {
                        files.Add(FileNodeDescriptorJsonConverter.Default.Read(ref reader, typeToConvert, options));
                        reader.Read();
                    }

                    d.Files = files.ToArray();
                    ReleaseFileReadBuffer(files);
                }
                else if (reader.ValueTextEquals("d"))
                {
                    reader.Read();

                    if (reader.TokenType != JsonTokenType.StartArray)
                    {
                        throw new JsonException();
                    }

                    reader.Read();

                    var dirs = AcquireDirReadBuffer();

                    while (reader.TokenType != JsonTokenType.EndArray)
                    {
                        dirs.Add(Read(ref reader, typeToConvert, options));
                        reader.Read();
                    }

                    d.Dirs = dirs.ToArray();
                    ReleaseDirReadBuffer(dirs);
                }
                else if (reader.ValueTextEquals(nameof(DirectoryNodeDescriptor.VDirs)))
                {
                    reader.Read();

                    if (reader.TokenType != JsonTokenType.StartArray)
                    {
                        throw new JsonException();
                    }

                    reader.Read();

                    var dirs = new List<FragmentNodeDescriptor>();

                    var converter = (JsonConverter<FragmentNodeDescriptor>)options.GetConverter(typeof(FragmentNodeDescriptor));

                    while (reader.TokenType != JsonTokenType.EndArray)
                    {
                        dirs.Add(converter.Read(ref reader, typeof(FragmentNodeDescriptor), options));
                        reader.Read();
                    }

                    d.VDirs = dirs.ToArray();
                }
                else
                {
                    throw new JsonException($"Unexpected property found: {reader.GetString()}");
                }
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, DirectoryNodeDescriptor value, JsonSerializerOptions options)
        {
            throw new NotImplementedException();

            //writer.WriteStartObject();

            //if (value.Length.HasValue)
            //{
            //    writer.WriteNumber("l", value.Length.Value);
            //}

            //writer.WriteNumber("r", value.FileRevision);
            //writer.WriteNumber("c", value.Changelist);
            //writer.WriteString("n", value.Name);
            //writer.WriteNumber("t", value.CreationTimeTicks);
            //writer.WriteEndObject();
        }
    }
}
