using System;
using System.Text;
using System.Xml.Linq;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    public enum CanonicalizationMode
    {
        /// <summary>
        /// Canonicalization is a no-op - original name is considered canonic already.
        /// </summary>
        NoOp,
        /// <summary>
        /// Canonicalization is case folding - canonic form is lowercased original name.
        /// </summary>
        IgnoreCase,
    }

    interface ICanonicalizer
    {
        string Canonicalize(string source);
        int Canonicalize(ReadOnlySpan<char> source, ref Span<char> destination);
    }

    class LowerCaseCanonicalizer : ICanonicalizer
    {
        public string Canonicalize(string source)
        {
            return source.ToLowerInvariant();
        }

        public int Canonicalize(ReadOnlySpan<char> source, ref Span<char> destination)
        {
            int res = source.ToLowerInvariant(destination);

            return res;
        }
    }
    class NoOPCanonicalizer : ICanonicalizer
    {
        public string Canonicalize(string source)
        {
            return source;
        }

        public int Canonicalize(ReadOnlySpan<char> source, ref Span<char> destination)
        {
            source.CopyTo(destination);

            return source.Length;
        }
    }

    /// <summary>
    /// Implementation of object name creation & canonicalization which maintains fixed lookup of object name instances.
    /// </summary>
    public class CachedObjectNameProvider : IObjectNameProvider, IObjectNameBuilder, IObjectNameCanonicalizer, ICanonicObjectNameBuilder
    {
        private readonly StringKeyedDictionary<ObjectName> m_ObjectNameLookup = new();
        private readonly ICanonicElementCache m_DefaultObjectNameCache = new NoCacheCanonicObjectNameCache();

        private readonly ICanonicalizer m_Canonicalizer;

        public CachedObjectNameProvider(CanonicalizationMode mode = CanonicalizationMode.IgnoreCase)
        {
            m_Canonicalizer = (mode == CanonicalizationMode.IgnoreCase) ? new LowerCaseCanonicalizer() : new NoOPCanonicalizer();
        }

        private string Canonicalize(string name)
        {
            return m_Canonicalizer.Canonicalize(name);
        }

        public CanonicObjectName GetCanonicName(ObjectName name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            string canonicForm = Canonicalize(name.Name);
            ObjectName? canonicName;

            lock (m_ObjectNameLookup)
            {
                if (m_ObjectNameLookup.TryGetValue(canonicForm, out canonicName) == false)
                {
                    canonicName = new(canonicForm, (ulong)m_ObjectNameLookup.Count + 1);
                    m_ObjectNameLookup[canonicForm] = canonicName;
                }
            }

            CanonicObjectName instance = m_DefaultObjectNameCache.Acquire();

            instance.Bind(name, canonicName);

            return instance;
        }

        public ObjectName GetName(ReadOnlySpan<char> name)
        {
            lock (m_ObjectNameLookup)
            {
                if (m_ObjectNameLookup.TryGetValue(name, out ObjectName? objectName) == false)
                {
                    string nameStr = name.ToString();

                    objectName = new(nameStr, (ulong)m_ObjectNameLookup.Count + 1);
                    m_ObjectNameLookup[nameStr] = objectName;
                }

                return objectName;
            }
        }

        public ObjectName GetName(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            ObjectName? objectName;

            lock (m_ObjectNameLookup)
            {
                if (m_ObjectNameLookup.TryGetValue(name, out objectName) == false)
                {
                    objectName = new(name, (ulong) m_ObjectNameLookup.Count + 1);
                    m_ObjectNameLookup[name] = objectName;
                }
            }

            return objectName;
        }

        public CanonicObjectName GetCanonicName(string name, ICanonicObjectNameCache? cache = null)
        {
            return GetCanonicName(name.AsSpan(), cache, name);
        }

        public CanonicObjectName GetCanonicName(ReadOnlySpan<char> name, ICanonicObjectNameCache? cache = null, string? originalNameString = null)
        {
            if (name.Length == 0)
            {
                return CanonicObjectName.Empty;
            }

            ICanonicObjectNameCache effectiveAllocator = cache ?? m_DefaultObjectNameCache;
            
            Span<char> canonicForm = stackalloc char[name.Length];
            int res = m_Canonicalizer.Canonicalize(name, ref canonicForm);

            // TODO: Check the res!

            ObjectName? originalName, canonicName;

            lock (m_ObjectNameLookup)
            {
                if (m_ObjectNameLookup.TryGetValue(name, out originalName) == false)
                {
                    string originalStr = originalNameString ?? name.ToString();
                    originalName = new(originalStr, (ulong) m_ObjectNameLookup.Count + 1);
                    m_ObjectNameLookup[originalName.Name] = originalName;
                }

                if (m_ObjectNameLookup.TryGetValue(canonicForm, out canonicName) == false)
                {
                    canonicName = new(canonicForm.ToString(), (ulong)m_ObjectNameLookup.Count + 1);
                    m_ObjectNameLookup[canonicName.Name] = canonicName;
                }
            }
            
            CanonicObjectName instance = effectiveAllocator.Acquire();

            instance.Bind(originalName, canonicName);

            return instance;
        }
    }
}