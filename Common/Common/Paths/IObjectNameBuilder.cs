using System.IO;
using System.Xml.Linq;

namespace WW.VV.Common.Paths
{
    /// <summary>
    /// Defines object name building functionality.
    /// </summary>
    public interface IObjectNameBuilder
    {
        public ObjectName GetName(string name);
        public ObjectName GetName(ReadOnlySpan<char> name);
    }
}
