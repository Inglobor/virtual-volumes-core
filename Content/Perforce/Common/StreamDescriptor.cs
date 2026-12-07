using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Content.Perforce.Common
{
    /// <summary>
    /// Describes P4 stream.
    /// </summary>
    public class StreamDescriptor
    {
        /// <summary>
        /// Name of the stream, e.g. 'virtual_stream'.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Full path of the parent stream, if any. E.g. `//test/stream`
        /// </summary>
        public string? ParentStreamName { get; set; }

        public StreamType? Type { get; set; }

        /// <summary>
        /// Full path of the stream, e.g. '//test/virtual_stream'.
        /// </summary>
        public string? StreamPath { get; set; }
        public StreamParentView ParentView { get; set; }

#warning TODO: These are obsolete
        public List<StreamIgnoredEntry>? Ignored { get; set; }
        public List<StreamRemappedEntry>? Remapped { get; set; }
        public List<StreamPathEntry>? Paths { get; set; }

        public StreamDescriptor Clone()
        {
            return new()
            {
                Name = Name,
                ParentStreamName = ParentStreamName,
                Type = Type,
                StreamPath = StreamPath,
                ParentView = ParentView,
                Ignored = Ignored?.Select(e => e.Clone()).ToList(),
                Remapped = Remapped?.Select(e => e.Clone()).ToList(),
                Paths = Paths?.Select(e => e.Clone()).ToList(),
            };
        }

        public void AddToIgnored(ReadOnlySpan<char> tail)
        {
            Ignored ??= new();
            Ignored.Add(StreamIgnoredEntry.Parse(tail.ToString()));
        }

        public void AddToPaths(ReadOnlySpan<char> tail)
        {
            Paths ??= new();
            Paths.Add(StreamPathEntry.Parse(tail.ToString()));
        }

        public void AddToRemapped(ReadOnlySpan<char> tail)
        {
            Remapped ??= new();
            Remapped.Add(StreamRemappedEntry.Parse(tail.ToString()));
        }

        public bool IsValid(ILogger logger)
        {
            if (ParentView == StreamParentView.Unknown)
            {
                logger.LogError("ParentView mode is not supported");

                return false;
            }

            if (Ignored?.Any(e => e.IsSupported() == false) == true)
            {
                logger.LogError("At least one 'Ignored' entry is not supported ({Entry} )", Ignored.First(e => e.IsSupported() == false));

                return false;
            }

            if (Remapped?.Any(e => e.IsSupported() == false) == true)
            {
                logger.LogWarning("At least one 'Remapped' entry is not supported ({Entry} )", Remapped.First(e => e.IsSupported() == false));
            }

            if (Paths?.Any(e => e.IsSupported() == false) == true)
            {
                logger.LogError("At least one 'Paths' entry is not supported ({Entry} )", Paths.First(e => e.IsSupported() == false));

                return false;
            }

            return true;
        }
    }
}
