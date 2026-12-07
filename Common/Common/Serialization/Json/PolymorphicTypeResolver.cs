using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Serialization;

namespace WW.VV.Common.Serialization.Json
{
    public class PolymorphicTypeResolver : DefaultJsonTypeInfoResolver
    {
        private IDictionary<Type, DerivedTypeSet> m_DerivedTypes;

        public PolymorphicTypeResolver(IEnumerable<DerivedTypeSet>? derivedTypes)
        {
            m_DerivedTypes = derivedTypes?.ToDictionary(entry => entry.BaseType) ?? new();
        }

        public override JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
        {
            JsonTypeInfo jsonTypeInfo = base.GetTypeInfo(type, options);

            if (m_DerivedTypes?.TryGetValue(jsonTypeInfo.Type, out DerivedTypeSet? set) == true)
            {
                jsonTypeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                {
                    TypeDiscriminatorPropertyName = "$type",
                    IgnoreUnrecognizedTypeDiscriminators = true,
                    UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization
                };

                foreach (var dt in set.DerivedTypes)
                {
                    jsonTypeInfo.PolymorphismOptions.DerivedTypes.Add(dt.Value);
                }
            }

            return jsonTypeInfo;
        }
    }
}
