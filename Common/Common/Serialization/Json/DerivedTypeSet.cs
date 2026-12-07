using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

namespace WW.VV.Common.Serialization.Json
{
    public class DerivedTypeSet
    {
        public Type BaseType { get; init; }
        public Dictionary<string, JsonDerivedType> DerivedTypes { get; init; } = new();

        public DerivedTypeSet(Type baseType)
        {
            BaseType = baseType;
        }

        public void AddType(Type type)
        {
            if (string.IsNullOrWhiteSpace(type.FullName))
            {
                throw new InvalidOperationException($"Type '{type}' cannot be registered as derived type for serialization");
            }

            if (DerivedTypes.ContainsKey(type.FullName) == false)
            {
                DerivedTypes[type.FullName] = new JsonDerivedType(type, type.FullName);
            }
        }
    }
}
