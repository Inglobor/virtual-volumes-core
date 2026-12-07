using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace WW.VV.Common.Serialization
{
    /// <summary>
    /// Serialization wrapper providing convenience methods.
    /// </summary>
    public class ObjectSerializer
    {
        public static void SerializeToJson<ObjectType>(ObjectType content, string filePath, SerializerOptions? options = null)
        {
            using FileStream fileOutput = new(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);

            if (options?.Compressed == true)
            {
                using GZipStream compressionStream = new(fileOutput, options.CompressionLevel, leaveOpen: true);

                SerializeToStream(content, compressionStream, options);
            }
            else
            {
                SerializeToStream(content, fileOutput, options);
            }
        }

        private static void SerializeToStream<ObjectType>(ObjectType content, Stream output, SerializerOptions? options)
        {
            JsonSerializerOptions jsonOptions = new()
            {
                DefaultIgnoreCondition = (options?.IgnoreDefaultValues == true) ? JsonIgnoreCondition.WhenWritingDefault : JsonIgnoreCondition.Never
            };

            if (options?.Converters != null)
            {
                foreach (JsonConverter converter in options.Converters)
                {
                    if (converter is not IDirectionalJsonConverter directionalConverter || directionalConverter.CanWrite)
                    {
                        jsonOptions.Converters.Add(converter);
                    }
                }
            }

            JsonSerializer.Serialize<ObjectType>(output, content, jsonOptions);
        }

        public static ObjectType? DeserializeFromJson<ObjectType>(string filePath, SerializerOptions? options = null)
        {
            using FileStream input = new(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            if (options?.Compressed == true)
            {
                using GZipStream compressedStream = new(input, CompressionMode.Decompress, leaveOpen: true);

                return DeserializeFromStream<ObjectType>(compressedStream, options);
            }
            else
            {
                return DeserializeFromStream<ObjectType>(input, options);
            }
        }

        private static ObjectType? DeserializeFromStream<ObjectType>(Stream input, SerializerOptions? options)
        {
            JsonSerializerOptions jsonOptions = new()
            {
                DefaultIgnoreCondition = (options?.IgnoreDefaultValues == true) ? JsonIgnoreCondition.WhenWritingDefault : JsonIgnoreCondition.Never
            };

            if (options?.Converters != null)
            {
                foreach (JsonConverter converter in options.Converters)
                {
                    if (converter is not IDirectionalJsonConverter directionalConverter || directionalConverter.CanRead)
                    {
                        jsonOptions.Converters.Add(converter);
                    }
                }
            }

            return JsonSerializer.Deserialize<ObjectType>(input, jsonOptions);
        }
    }

    public class SerializerOptions
    {
        public bool Compressed { get; set; } = false;
        public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Fastest;

        public bool IgnoreDefaultValues { get; set; } = false;
        public JsonConverter[]? Converters { get; set; } = null;
    }

    public enum SerializationDirection
    {
        Serializing,
        Deserializing
    }

    public interface IDirectionalJsonConverter
    {
        bool CanRead { get; }
        bool CanWrite { get; }
    }
}
