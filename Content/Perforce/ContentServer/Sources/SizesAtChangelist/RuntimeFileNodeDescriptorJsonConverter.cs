using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist
{
    public class RuntimeFileNodeDescriptorJsonConverter : JsonConverter<RuntimeFileNodeDescriptor>
    {
        public static readonly RuntimeFileNodeDescriptorJsonConverter Default = new();

        public override RuntimeFileNodeDescriptor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            RuntimeFileNodeDescriptor d = new();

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
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, RuntimeFileNodeDescriptor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();

            // TODO: This here _has to be non-null_
            writer.WriteNumber("l", (ulong) value.Length);
            // writer.WriteBoolean("x", value.IsTextual);
            writer.WriteNumber("r", value.FileRevision);
            writer.WriteNumber("c", value.Changelist);
            writer.WriteString("n", value.Name);
            writer.WriteNumber("t", value.ChangelistTimeTicks);
            // writer.WriteNumber("w", value.LastWriteTimeTicks);
            // writer.WriteNumber("x", value.IsSubjectToLineEndTreatment ? 1 : 0);
            writer.WriteString("e", ((uint) value.TypeFlags).ToString("x"));
            writer.WriteEndObject();
        }
    }

}
