using Microsoft.Extensions.Logging;

using System.Runtime.InteropServices;

using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class ShelveParser
    {
        internal readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public ShelveParser()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        private List<string> m_DbgLines = new();
        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        private readonly ShelveDescriptor m_Descriptor = new();

        private ShelvedFileDescriptor? m_CurrentFileDesc;
        private int m_CurrentFile = -1;
        private string m_CurrentFileIdx = "-1";
        private string m_NextFileIdx = "0";
        private bool m_ShelveFlagFound = false;

        void OnBufferReady(string content)
        {
            m_DbgLines.Add(content);

            if (string.IsNullOrWhiteSpace(content))
            {
                return;
            }

            // TODO: Incoming data look like this without the '... '
            //... change 25
            //... user vv-test
            //... client vv-test_localhost_sample_content
            //... time 1695931684
            //... desc + Shelve test

            //... status pending
            //... changeType public
            //... shelved
            //... depotFile0 //depot/a/b/f
            //... action0 add
            //... type0 text
            //... rev0 1
            //... fileSize0 12
            //... digest0 A215BE92A490A67FC1A4542E30E6D3A6
            //... depotFile1 //depot/a/d

            if (content.StartsWith("shelved"))
            {
                m_ShelveFlagFound = true;
            }
            else if (content.StartsWith("change"))
            {
                if (ulong.TryParse(content.Substring(content.IndexOf(' ') + 1).ToString(), out ulong change))
                {
                    m_Descriptor.ChangeListRevision = change;
                }
                else
                {
                    m_ParseErrors.Add($"Unable to parse changelist revision value `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("time"))
            {
                if (ulong.TryParse(content.Substring(content.IndexOf(' ') + 1).ToString(), out ulong time))
                {
                    m_Descriptor!.ChangeListTime = time;
                }
                else
                {
                    m_ParseErrors.Add($"Unable to parse changelist time value `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("depotFile"))
            {
                TryShiftFileDesc("depotFile", content);
                m_CurrentFileDesc!.DepotPath = content.Substring(content.IndexOf(' ') + 1);
            }
            else if (content.StartsWith("action"))
            {
                TryShiftFileDesc("action", content);

                if (FileNodeParseEntry.ToChangeType(content.Substring(content.IndexOf(' ') + 1), out ChangeType type))
                {
                    m_CurrentFileDesc!.Change = type;
                }
                else
                {
                    m_ParseErrors.Add($"Unrecognized change type `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("type"))
            {
                TryShiftFileDesc("type", content);

                if (FileNodeParseEntry.ToSizeInfoType2(content.AsSpan(content.IndexOf(' ') + 1), out FileTypeFlags type))
                {
                    m_CurrentFileDesc!.TypeFlags = type;
                }
                else
                {
                    m_ParseErrors.Add($"Unrecognized file type `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("rev"))
            {
                TryShiftFileDesc("rev", content);

                if (uint.TryParse(content.Substring(content.IndexOf(' ') + 1).ToString(), out uint rev))
                {
                    m_CurrentFileDesc!.FileRevision = rev;
                }
                else
                {
                    m_ParseErrors.Add($"Unable to parse revision value `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("fileSize"))
            {
                TryShiftFileDesc("fileSize", content);

                if (ulong.TryParse(content.Substring(content.IndexOf(' ') + 1).ToString(), out ulong size))
                {
                    m_CurrentFileDesc!.FileSize = size;
                }
                else
                {
                    m_ParseErrors.Add($"Unable to parse file size value `{content.Substring(content.IndexOf(' ') + 1)}`");
                }
            }
            else if (content.StartsWith("digest"))
            {
                TryShiftFileDesc("digest", content);
                m_CurrentFileDesc!.Digest = content.Substring(content.IndexOf(' ') + 1);
            }
        }

        private void TryShiftFileDesc(string pattern, ReadOnlySpan<char> tail)
        {
            if (tail[pattern.Length..].StartsWith(m_NextFileIdx))
            {
                m_CurrentFileDesc = new();
                m_Descriptor.Files.Add(m_CurrentFileDesc);
                m_CurrentFile++;
                m_CurrentFileIdx = m_NextFileIdx;
                m_NextFileIdx = (m_CurrentFile + 1).ToString();
            }
        }

        internal ShelveDescriptor? GetParsedObject(ILogger logger)
        {
            if (m_ShelveFlagFound == false)
            {
                return null;
            }

            return m_Descriptor;
        }
    }
}
