using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Serialization.Json;

namespace WW.VV.Core.APIs
{
    public class DynamicTypeRegistry
    {
        private readonly Dictionary<Type, DerivedTypeSet> m_TypeSets = [];

        public void AddType(Type baseType, Type actualType)
        {
            if (m_TypeSets.TryGetValue(baseType, out DerivedTypeSet? derivedTypeSet) == false)
            {
                m_TypeSets[baseType] = derivedTypeSet = new(baseType);
            }

            derivedTypeSet.AddType(actualType);
        }

        public List<DerivedTypeSet> GetTypes()
        {
            return m_TypeSets.Values.ToList();
        }
    }
}
