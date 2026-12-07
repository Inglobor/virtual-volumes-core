using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content
{
    public class FileNodeDescriptorJsonConverter : JsonConverter<FileNodeDescriptor>
    {
        public static readonly FileNodeDescriptorJsonConverter Default = new();

        public override FileNodeDescriptor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException($"Token type is not {nameof(JsonTokenType.StartObject)} - {reader.TokenType}");
            }

            FileNodeDescriptor d = new();

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    return d;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException($"Token type is not {nameof(JsonTokenType.PropertyName)} - {reader.TokenType} (bytes consumed {reader.BytesConsumed}; {reader.TokenStartIndex})");
                }

                var span0 = reader.ValueSpan;

                if (reader.ValueTextEquals("l"))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Length = val;
                }
                else if (reader.ValueTextEquals("x"))
                {
                    reader.Read();

                    d.IsTextual = reader.GetBoolean();
                }
                else if (reader.ValueTextEquals("e"))
                {
                    reader.Read();

                    var span = reader.ValueSpan;

                    if (uint.TryParse(reader.GetString(), System.Globalization.NumberStyles.HexNumber, null, out uint rawFlags) == false)
                    {
                        throw new JsonException();
                    }

                    d.TypeFlags = (FileTypeFlags) rawFlags;
                }
                else if (reader.ValueTextEquals("r"))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.FileRevision = val;
                }
                else if (reader.ValueTextEquals("c"))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Changelist = val;
                }
                else if (reader.ValueTextEquals("n"))
                {
                    reader.Read();
                    d.Name = reader.GetString();
                }
                else if (reader.ValueTextEquals("t"))
                {
                    reader.Read();

                    if (reader.TryGetInt64(out long val) == false)
                    {
                        throw new JsonException();
                    }

                    d.ChangelistTimeInSeconds = val;
                }
                else if (reader.ValueTextEquals("w"))
                {
                    reader.Read();

                    if (reader.TryGetInt64(out long val) == false)
                    {
                        throw new JsonException();
                    }

                    d.LastWriteTimeInSeconds = val;
                }
                else if (reader.ValueTextEquals("f"))
                {
                    reader.Read();
                    d.ParentDepotPath = reader.GetString();
                }
                else
                {
                    throw new JsonException($"Unexpected property found: {reader.GetString()}");
                }
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, FileNodeDescriptor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();

            writer.WriteNumber("l", value.Length);
            writer.WriteNumber("r", value.FileRevision);
            writer.WriteNumber("c", value.Changelist);
            writer.WriteString("n", value.Name);
            writer.WriteNumber("t", value.ChangelistTimeInSeconds);
            writer.WriteNumber("w", value.LastWriteTimeInSeconds);
            writer.WriteString("e", ((uint) value.TypeFlags).ToString("x"));

            if (string.IsNullOrWhiteSpace(value.ParentDepotPath) == false)
            {
                writer.WriteString("f", value.ParentDepotPath);
            }

            writer.WriteEndObject();
        }
    }

    public static class JsonOptionsBuilder
    {
        public static JsonSerializerOptions Options()
        {
            JsonSerializerOptions options = new JsonSerializerOptions()
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
            };

            options.Converters.Add(new WW.VV.Content.Perforce.Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter());

            return options;
        }
    }
}
