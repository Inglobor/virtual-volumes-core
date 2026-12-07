using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys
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

                if (reader.ValueTextEquals("p"))
                {
                    reader.Read();
                    d.Path = reader.GetString();
                }
                else if (reader.ValueTextEquals("r"))
                {
                    reader.Read();
                    d.Revision = reader.GetUInt64();
                }
                else if (reader.ValueTextEquals("v"))
                {
                    reader.Read();
                    d.Version = reader.GetString();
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

            writer.WriteString("p", value.Path);
            writer.WriteNumber("r", value.Revision);
            writer.WriteString("v", value.Version);
            writer.WriteString("n", value.Name);

            writer.WriteEndObject();
        }
    }
}
