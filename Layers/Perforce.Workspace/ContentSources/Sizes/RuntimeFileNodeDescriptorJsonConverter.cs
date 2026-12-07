using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes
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
                else if (reader.ValueTextEquals("n"))
                {
                    reader.Read();
                    d.Name = reader.GetString();
                }
            }

            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, RuntimeFileNodeDescriptor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();

            writer.WriteNumber("l", value.Length);
            writer.WriteNumber("r", value.FileRevision);
            writer.WriteString("n", value.Name);
            writer.WriteEndObject();
        }
    }

}
