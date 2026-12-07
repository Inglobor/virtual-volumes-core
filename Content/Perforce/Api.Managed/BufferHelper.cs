using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;

using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class BufferHelper
    {
        internal readonly PInvoke.HandleContentCallback2 _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private Stream m_WriteStream;
        private bool m_ExpandLfToCrLf;

        public BufferHelper(Stream writeStream, bool expandLfToCrLf = true)
        {
            _onBufferReadyInst = new PInvoke.HandleContentCallback2(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            m_WriteStream = writeStream;
            m_ExpandLfToCrLf = expandLfToCrLf;
        }

        private bool m_DoNotExpand;
        private bool m_LastCharIsCr;

        void OnBufferReady(IntPtr buffer, int length, int isTextual, int writeFromBeginning)
        {
            if (writeFromBeginning != 0)
            {
                if (m_WriteStream.Position != 0)
                {
                    m_WriteStream.Position = 0;
                }
            }

            if (isTextual == 0)
            {
                m_ExpandLfToCrLf = false;
            }

            // TODO: Performance!
            // I need to pin the buffer here. It may be expensive - it might be cheaper to memcpy this on C++ side actually?
            unsafe
            {
                var span = new ReadOnlySpan<byte>((void*)buffer, length);

                foreach (byte character in span)
                {
                    if (m_ExpandLfToCrLf)
                    {
                        //if (character == '\r')
                        //{
                        //    m_LastCharIsCr = true;
                        //}
                        //else
                        //{
                        //    if (character == '\n')
                        //    {
                        //        // CrLf?
                        //        m_WriteStream.WriteByte((byte) '\r');
                        //    }

                        //    m_LastCharIsCr = false;
                        //}

                        if (character == '\n')
                        {
                            // CrLf?
                            m_WriteStream.WriteByte((byte)'\r');
                        }
                    }

                    m_WriteStream.WriteByte(character);
                }
            }
        }
    }

    public class BufferHelper2
    {
        internal readonly PInvoke.HandleContentCallback2 _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private SafeFileHandle m_WriteStream;

        private Action<ulong> m_HandleProgress;

        public BufferHelper2(SafeFileHandle writeStream, Action<ulong> handleProgress)
        {
            _onBufferReadyInst = new PInvoke.HandleContentCallback2(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            m_WriteStream = writeStream;
            m_HandleProgress = handleProgress;
        }

        private ulong m_CurrentOffset;

        void OnBufferReady(IntPtr buffer, int length, int isTextual, int writeFromBeginning)
        {
            // NOTE: I expect sequential writes here
            if (writeFromBeginning != 0)
            {
                if (m_CurrentOffset != 0)
                {
                    m_CurrentOffset = 0;
                }
            }

            // TODO: Performance

            // I need to pin the buffer here. It may be expensive - it might be cheaper to memcpy this on C++ side actually?
            unsafe
            {
                var span = new ReadOnlySpan<byte>((void*)buffer, length);

                RandomAccess.Write(m_WriteStream, span, (long)m_CurrentOffset);
            }

            m_CurrentOffset += (ulong)length;
            m_HandleProgress.Invoke(m_CurrentOffset);
        }
    }

    public class SingleStreamParser
    {
        internal readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public SingleStreamParser()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        private List<string> m_DbgLines = new();
        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        private readonly StreamDescriptor m_StreamDescriptor = new();

        void OnBufferReady(string content)
        {
            m_DbgLines.Add(content);

            if (string.IsNullOrWhiteSpace(content))
            {
                return;
            }

            foreach (var line in content.Split(Environment.NewLine))
            {
                HandleContentLine(line);
            }
        }

        void HandleContentLine(string content)
        {
            // TODO: check/assume the field starts with '...' and don't split this part
            int firstSpace = content.IndexOf(' ');

            if (firstSpace == -1)
            {
                m_ParseErrors.Add($"Could not space-split input string '{content}'");

                return;
            }

            var head = content.AsSpan(0, firstSpace);
            var tail = content.AsSpan(firstSpace + 1);

//[1] "Update 2023/08/20 00:30:38"    string
//[2] "Access 2023/08/20 00:30:38"    string
//[3] "Owner Lobo"    string
//[7] "Description Created by Lobo.\n"    string
//[8] "Options allsubmit unlocked notoparent nofromparent mergedown"  string
//[10]    "Paths0 share ..."  string
//[11]    "extraTag0 firmerThanParent"    string
//[12]    "extraTagType0 word"    string
//[13]    "firmerThanParent n/a"  string
//[14]    "extraTag1 baseParent"  string
//[15]    "extraTagType1 word"    string
//[16]    "baseParent //test/stream"  string
//[17]    "extraTag2 streamSpecDigest"    string
//[18]    "extraTagType2 digest"  string
//[19]    "streamSpecDigest 125C608D6D878959063168E77D2069D2" string

            switch (head)
            {
                case "Stream":
                    m_StreamDescriptor.StreamPath = tail.ToString();
                    return;

                case "Name":
                    m_StreamDescriptor.Name = tail.ToString();
                    return;

                case "Parent":
                    m_StreamDescriptor.ParentStreamName = tail.ToString();
                    return;

                case "Type":
                    {
                        switch (tail)
                        {
                            case "virtual":
                                m_StreamDescriptor.Type = StreamType.Virtual;
                                return;
                            default:
                                m_StreamDescriptor.Type = StreamType.Physical;
                                return;
                        }
                    }

                case "ParentView":
                    {
                        switch (tail)
                        {
                            case "inherit":
                                m_StreamDescriptor.ParentView = StreamParentView.Inherit;
                                return;
                            default:
                                m_StreamDescriptor.ParentView = StreamParentView.Unknown;
                                return;
                        }
                    }

                default:
                    break;
            }

            const string PathsEntryPrefix = "Path";

            // Parse path mappings
            if (head.StartsWith(PathsEntryPrefix))
            {
                m_StreamDescriptor.AddToPaths(tail);

                return;
            }

            const string RemappedEntryPrefix = "Remapped";

            if (head.StartsWith(RemappedEntryPrefix))
            {
                m_StreamDescriptor.AddToRemapped(tail);

                return;
            }

            const string IgnoredEntryPrefix = "Ignored";

            if (head.StartsWith(IgnoredEntryPrefix))
            {
                m_StreamDescriptor.AddToIgnored(tail);

                return;
            }
        }

        internal StreamDescriptor? GetParsedObject(ILogger logger)
        {
            return m_StreamDescriptor.IsValid(logger) ? m_StreamDescriptor : null;
        }
    }

    public class ShelvedFileDescriptor
    {
        public string DepotPath { get; set; }
        public ChangeType Change { get; set; }
        public FileTypeFlags TypeFlags { get;set; }
        public uint FileRevision { get; set; }
        public ulong FileSize { get; set; }
        public string Digest { get; internal set; }

        internal FileNodeEntry2? ToFileNodeEntry2(ShelveDescriptor shelve)
        {
#warning TODO I probably _do want_ these values
            //return new FileNodeEntry2(DepotPath, Change, FileType, FileSize, FileRevision, shelve.ChangelistRevision, shelve.ChangelistTime, FileChangeTime);
            return new FileNodeEntry2(DepotPath, Change, TypeFlags, FileSize, FileRevision, shelve.ChangeListRevision, shelve.ChangeListTime, shelve.ChangeListTime, Digest);
        }
    }

    /// <summary>
    /// Describes P4 shelve.
    /// </summary>
    public class ShelveDescriptor
    {
        public ulong ChangeListTime { get; set; }
        public ulong ChangeListRevision { get; set; }

        public List<ShelvedFileDescriptor> Files { get; set; } = new();
    }
}
