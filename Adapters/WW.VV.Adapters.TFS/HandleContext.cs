using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Adapters.TFS
{
    /// <summary>
    /// Represents a context for handle lifetime - delimited by Create and Close requests.
    /// </summary>
    class HandleContext
    {
        /// <summary>
        /// ID of the context.
        /// </summary>
        public uint ID { get; private set; }

        /// <summary>
        /// Version of the content.
        /// </summary>
        /// <remarks>
        /// The context iD is reusable, hence it's desired to ensure we can mis-match keys coming from obsolete requests.
        /// </remarks>
        public uint Version { get; private set; }

        public ulong Key
        {
            get
            {
                return Version | (((ulong) ID) << 32);
            }
        }
        
        /// <summary>
        /// Actual handle wrapper.
        /// </summary>
        public HandleWrapperBase HandleWrapper { get; internal set; }

        public static uint GetID(ulong key)
        {
            return (uint) (key >> 32);
        }
        public static uint GetVersion(ulong key)
        {
            return (uint) (key);
        }
        public HandleContext(uint id)
        {
            ID = id;
            Version = 1;
        }

        internal void OnReleased()
        {
            Version++;

            HandleWrapper = null;
        }


#warning TODO: Lock logic...




    }
}
