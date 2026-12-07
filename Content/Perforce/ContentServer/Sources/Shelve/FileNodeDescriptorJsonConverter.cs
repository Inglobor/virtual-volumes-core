using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    public class FileNodeDescriptorJsonConverter : JsonConverter<FileNodeDescriptor>
    {
        public static readonly FileNodeDescriptorJsonConverter Default = new();

        public override FileNodeDescriptor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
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
                    throw new JsonException();
                }

                if (reader.ValueTextEquals("l"))
                {
                    reader.Read();

                    if (reader.TryGetUInt64(out ulong val) == false)
                    {
                        throw new JsonException();
                    }

                    d.Length = val;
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

                    d.ChangelistTimeTicks = val;
                }
                else if (reader.ValueTextEquals("x"))
                {
                    reader.Read();

                    if (reader.TryGetInt64(out long val) == false)
                    {
                        throw new JsonException();
                    }

                    if (d.TypeFlags == 0)
                    {
                        d.TypeFlags = (val != 0) ? FileTypeFlags.Text : FileTypeFlags.Binary;
                    }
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
                else if (reader.ValueTextEquals("p"))
                {
                    reader.Read();
                    d.DepotPathPrefix = reader.GetString();
                }
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, FileNodeDescriptor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();

            if (value.Length.HasValue)
            {
                writer.WriteNumber("l", value.Length.Value);
            }

            writer.WriteNumber("r", value.FileRevision);
            writer.WriteNumber("c", value.Changelist);
            writer.WriteString("n", value.Name);
            writer.WriteNumber("t", value.ChangelistTimeTicks);
            writer.WriteString("e", value.TypeFlags.ToString("x"));
            writer.WriteString("p", value.DepotPathPrefix);
            writer.WriteEndObject();
        }
    }
}
