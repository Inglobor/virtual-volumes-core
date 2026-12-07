using Microsoft.Extensions.Logging;

using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Api
{
    /// <summary>
    /// Builds P4 stream descriptors.
    /// </summary>
    public class P4StreamDescriptorBuilder
    {
        private string? m_StreamPath;

        public P4StreamDescriptorBuilder WithStreamPath(string streamPath)
        {
            m_StreamPath = streamPath;

            return this;
        }

        private string? m_StreamName;

        public P4StreamDescriptorBuilder WithStreamName(string streamName)
        {
            m_StreamName = streamName;

            return this;
        }

        private string? m_ParentStreamName;

        public P4StreamDescriptorBuilder WithParentStream(string name)
        {
            m_ParentStreamName = name;

            return this;
        }

        private StreamParentView? m_ParentViewType;

        public P4StreamDescriptorBuilder WithParentView(StreamParentView viewType)
        {
            m_ParentViewType = viewType;

            return this;
        }

        private List<StreamIgnoredEntry> m_Ignored = new();
        private List<StreamRemappedEntry> m_Remapped = new();
        private List<StreamPathEntry> m_Paths = new();

        public P4StreamDescriptorBuilder WithPath(StreamPathEntryType type, string localPattern, string? remotePattern)
        {
            m_Paths.Add(new(type, localPattern, remotePattern));

            return this;
        }

        public P4StreamDescriptorBuilder WithRemapping(StreamRemappedEntryType type, string originalPath, string? remappedPath)
        {
            m_Remapped.Add(new(type, originalPath, remappedPath));

            return this;
        }

        public P4StreamDescriptorBuilder WithIgnore(StreamIgnoredEntryType type, string localPattern)
        {
            m_Ignored.Add(new(type, localPattern));

            return this;
        }

        private StreamType m_StreamType = StreamType.Physical;

        public P4StreamDescriptorBuilder WithStreamType(StreamType type)
        {
            m_StreamType = type;

            return this;
        }

        public StreamDescriptor Build()
        {
            StreamDescriptor descriptor = new();

            // Force physical
            descriptor.Type = m_StreamType;

            if (m_StreamPath == null)
            {
                throw new InvalidOperationException("Stream path needs to be defined.");
            }

            if (m_StreamName == null)
            {
                throw new InvalidOperationException("Stream name needs to be defined.");
            }

            descriptor.StreamPath = m_StreamPath;
            descriptor.Name = m_StreamName;

            descriptor.ParentStreamName = m_ParentStreamName;

            if (m_ParentViewType.HasValue)
            {
                descriptor.ParentView = m_ParentViewType.Value;
            }

            descriptor.Ignored = m_Ignored;
            descriptor.Paths = m_Paths;
            descriptor.Remapped = m_Remapped;

            return descriptor;
        }
    }
}
