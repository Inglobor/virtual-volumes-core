using WW.VV.Common.Paths;

namespace WW.VV.Core
{
    /// <summary>
    /// Trivial implementation of object name creation & canonicalization.
    /// </summary>
    public class DefaultObjectNameProvider : IObjectNameProvider, IObjectNameBuilder, IObjectNameCanonicalizer, ICanonicObjectNameBuilder
    {
        private readonly Dictionary<string, ulong> m_StringLookup = new();
        
        private static string Canonicalize(string name)
        {
            return name.ToLowerInvariant();
        }

        public CanonicObjectName GetCanonicName(ObjectName name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            string canonicForm = Canonicalize(name.Name);
            ulong id;

            lock (m_StringLookup)
            {
                if (m_StringLookup.TryGetValue(canonicForm, out id) == false)
                {
                    id = (ulong)m_StringLookup.Count + 1;
                    m_StringLookup[canonicForm] = id;
                }
            }

            ObjectName canonicName = new(canonicForm, id);

            return new CanonicObjectName(name, canonicName);
        }

        public ObjectName GetName(ReadOnlySpan<char> name)
        {
            return GetName(name.ToString());
        }
        public ObjectName GetName(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            ulong id;

            lock (m_StringLookup)
            {
                if (m_StringLookup.TryGetValue(name, out id) == false)
                {
                    id = (ulong) m_StringLookup.Count + 1;
                    m_StringLookup[name] = id;
                }
            }

            return new ObjectName(name, id);
        }

        public CanonicObjectName GetCanonicName(string name, ICanonicObjectNameCache? cache = null)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            string canonicForm = name.ToLowerInvariant();
            ulong id, canonicId;

            lock (m_StringLookup)
            {
                if (m_StringLookup.TryGetValue(name, out id) == false)
                {
                    id = (ulong)m_StringLookup.Count + 1;
                    m_StringLookup[name] = id;
                }

                if (m_StringLookup.TryGetValue(canonicForm, out canonicId) == false)
                {
                    canonicId = (ulong)m_StringLookup.Count + 1;
                    m_StringLookup[canonicForm] = canonicId;
                }
            }

            ObjectName originalName = new(name, id);
            ObjectName canonicName = new(canonicForm, canonicId);

            return new CanonicObjectName(originalName, canonicName);
        }
        public CanonicObjectName GetCanonicName(ReadOnlySpan<char> name, ICanonicObjectNameCache? cache = null, string? originalName = null)
        {
            return GetCanonicName(name.ToString());
        }
    }
}