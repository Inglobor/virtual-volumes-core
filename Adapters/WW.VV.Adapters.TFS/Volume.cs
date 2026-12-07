using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;


namespace WW.VV.Adapters.TFS
{
    /*
 * Design basics:
 *  - There's a volume session overarching the whole show
 *  - There's volume object representing the volume structure along with all content layers
 *    - Volume supports internal "system" directory nodes which form path to content layer roots
 *    - RW layer can override "system" nodes as well as long as they are covered by it
 *  - Doing IO on the volume creates accessor contexts which are handle-bound external objects delimited by create-close span
 *  
 *  
 *  - Driver-level interop is not object-oriented, but driver level generally maintains similar structure (kernel CCBs correspond to accessor contexts)
 *    - Request starts with CCB and ends up with accessor context (and proceeds to volume internals as per HC content)
 *    - Driver interop UM layer is very thin, handles just the request retrieval and passes them to volume-supplied interop interface where actual
 *      translation into volume contexts is done based on key-driven pairing
 *      
 * 
 */
    partial class Volume
    {
        public Session Owner { get; private set; }

        public Volume(Session session)
        {
            Owner = session;
        }

        /// <summary>
        /// Guards current definition of the volume content.
        /// </summary>
        private object m_ConfigurationLock = new object();

        /// <summary>
        /// Guards layer list and SDO tree.
        /// </summary>
        private object m_LayoutLock = new object();

        /// <summary>
        /// Guards volume update status.
        /// </summary>
        private object m_StatusLock = new object();

        private List<Layers.LayerBase> m_Layers = new List<Layers.LayerBase>();
        private Layers.SystemDirectoryObject m_Root = new Layers.SystemDirectoryObject();

        private long m_NextFSOID = 0;

        internal long GetFSOID()
        {
            return Interlocked.Increment(ref m_NextFSOID);
        }
    }
}
