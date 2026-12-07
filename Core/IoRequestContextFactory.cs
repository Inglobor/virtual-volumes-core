using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common;
using WW.VV.Common.Paths;

namespace WW.VV.Core
{
    internal class IoRequestContextFactory
    {
        private List<ISubContextFactory> m_ContextFactories;
        private object LockObject => this;

        private List<ISubContextFactory> ContextFactories
        {
            get
            {
                lock (LockObject)
                {
                    return m_ContextFactories;
                }
            }
        }

        internal IoRequestContextFactory()
        {
            m_ContextFactories = new();
        }

        public int RegisterFactory(ISubContextFactory factory)
        {
            lock (LockObject)
            {
                int index = m_ContextFactories.Count;

                // Reallocate to keep previous version valid.
                m_ContextFactories = new(m_ContextFactories) { factory };

                return index;
            }
        }

        internal IoRequestContext Create(Cache cache, ILogger? logger = null)
        {
            IoRequestContext context = new(cache, logger);

            foreach (var subContextFactory in ContextFactories)
            {
                context.AddSubContext(subContextFactory.Create());
            }

            return context;
        }
    }

    public class DefaultSubContext: ISubContext
    {
        public static readonly DefaultSubContext Default = new();
    }
}
