using System.Diagnostics;

namespace WW.VV.Common.Paths
{
    /// <summary>
    /// Represents the object name with canonic form (where c16n means arbitrary identifier transformation).
    /// </summary>
    /// <remarks>
    /// The object name is immutable. This one is NOT, the object can be reused as well as updated when original form changes.
    /// </remarks>
    public partial class CanonicObjectName : IEquatable<CanonicObjectName>
    {
        public CanonicObjectName(ObjectName original, ObjectName canonic)
        {
            Original = original;
            Canonic = canonic;
        }
        public CanonicObjectName():
            this(ObjectName.Empty, ObjectName.Empty)
        {
        }

        public ObjectName Original { get; private set; }
        public ObjectName Canonic { get; private set; }

        public void Reset()
        {
            Original = ObjectName.Empty;
            Canonic = ObjectName.Empty;
        }

        public void Bind(ObjectName original, ObjectName canonic)
        {
            Original = original;
            Canonic = canonic;
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as CanonicObjectName);
        }

        public string ToPureString()
        {
            return Original.Name;
        }

        public bool Equals(CanonicObjectName? other)
        {
            if (other == null)
            {
                return false;
            }

            return (Canonic.ID == other.Canonic.ID);
        }

        public override int GetHashCode()
        {
            return Canonic.GetHashCode();
        }
        public override string ToString()
        {
            if (Dbg_Cacheable)
            {
                return $"{Canonic} [Cacheable]";
            }

            return $"{Canonic}";
        }

        public CanonicObjectName Clone()
        {
            return new CanonicObjectName(Original, Canonic);
        }

        public bool Dbg_Cacheable { get; private set; }
        public void Dbg_SetCacheable()
        {
            Dbg_Cacheable = true;
        }

        public void Dbg_CheckCacheable()
        {
            if (Dbg_Cacheable == false)
            {
                Debugger.Break();
            }
        }

        public void UpdateOriginal(ObjectName original)
        {
            Original = original;
        }

        public static readonly CanonicObjectName Empty = new(ObjectName.Empty, ObjectName.Empty);
    }
}