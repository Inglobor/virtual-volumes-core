using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content
{
    public abstract class RuntimeNodeBase
    {
        //protected string m_Name;

        //public string Name => m_Name;

        public abstract string Name { get; }
        public virtual ReadOnlyMemory<char> Name2 => Name.AsMemory();

        public virtual CanonicObjectName Name3 => null;

    }
}
