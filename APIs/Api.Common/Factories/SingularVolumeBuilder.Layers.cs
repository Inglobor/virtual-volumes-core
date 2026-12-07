using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;
using WW.VV.Layers.PerforceShelve;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Configurables for individual layers.
    /// </summary>
    public partial class SingularVolumeBuilder
    {
        public IVolumeBuilder WithP4BackendLayer()
        {
            return this;
        }

        /// <summary>
        /// Adds empty local layer to mount space root after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithEmptyLocalLayer(string name = "local", string path = "")
        {
            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.Local.Configuration(name, path));

            return this;
        }

        /// <summary>
        /// Adds P4 mirror layer to mount space root after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithPerforceMirrorLayer(string name, string depotPath, uint changelist)
        {
            return WithPerforceMirrorLayer(name, null, depotPath, changelist);
        }

        /// <summary>
        /// Adds P4 mirror layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithPerforceMirrorLayer(string name, string? localPath, string depotPath, uint changelist, bool readOnly = true)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceMirror.Configuration(name, localPath, depotPath, changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly));

            return this;
        }

        /// <summary>
        /// Adds P4 mirror layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithPerforceMirrorLayerFromStream(string name, string? localPath, string streamName, uint changelist, bool readOnly = true)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceMirror.Configuration(Layers.PerforceMirror.SourceType.Stream, name, localPath, streamName, changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly));

            return this;
        }

        /// <summary>
        /// Adds arbitrary layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithLayer(Common.Configuration.LayerBase configuration)
        {
            m_VolumeConfiguration.Layers.Add(configuration);

            return this;
        }

        /// <summary>
        /// Adds P4 mirror layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithPerforceMirrorLayerFromStream(string name, string? localPath, StreamDescriptor descriptor, uint changelist, bool readOnly = true)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceMirror.Configuration(name, localPath, descriptor, changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly));

            return this;
        }

        /// <summary>
        /// Adds P4 shelve layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithPerforceShelveLayer(string name, string? localPath, string depotPath, uint changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceShelve.Configuration(name, localPath, depotPath, changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly)
            {
                StoreRoot = tmpStoreRoot,
                TimeStampMode = timeStampMode
            }
                );

            return this;
        }

        public IVolumeBuilder WithPerforceShelveLayerFromStream(string name, string? localPath, StreamDescriptor descriptor, int changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceShelve.Configuration(name, localPath, descriptor, (uint)changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly)
            {
                StoreRoot = tmpStoreRoot,
                TimeStampMode = timeStampMode
            });

            return this;
        }

        public IVolumeBuilder WithPerforceShelveLayerFromStream(string name, string? localPath, string streamName, int changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve)
        {
            if (m_VolumeConfiguration.Perforce?.Defined != true)
            {
                throw new InvalidOperationException();
            }

            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.PerforceShelve.Configuration(Layers.PerforceMirror.SourceType.Stream, name, localPath, streamName, (uint)changelist,
                new Content.Perforce.Common.ConnectionConfiguration(m_VolumeConfiguration.Perforce.ServerUrl, m_VolumeConfiguration.Perforce.User, m_VolumeConfiguration.Perforce.TicketPath),
                readOnly)
            {
                StoreRoot = tmpStoreRoot,
                TimeStampMode = timeStampMode
            });

            return this;
        }

        /// <summary>
        /// Adds local mirror layer to mount space after any previously-defined layers.
        /// </summary>
        public IVolumeBuilder WithLocalMirrorLayer(string name, string? mountPath, string sourcePath)
        {
            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.LocalMirror.Configuration(name, mountPath ?? string.Empty, sourcePath));

            return this;
        }

        public IVolumeBuilder WithStaticLayer(WW.VV.Layers.Static.Configuration configuration)
        {
            m_VolumeConfiguration.Layers.Add(configuration);

            return this;
        }

        public IVolumeBuilder WithStaticLayer(string name, string? mountPath, WW.VV.Layers.Static.DirectoryCfgNode? root)
        {
            m_VolumeConfiguration.Layers.Add(new WW.VV.Layers.Static.Configuration(name, mountPath) { Content = root });

            return this;
        }
    }
}