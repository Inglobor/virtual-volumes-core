using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32.SafeHandles;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Threading;

using WW.Common.IO;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

using static WW.VV.Content.Perforce.Api.Managed.PInvoke;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class ServerApi : IContentApi
    {
        internal readonly PInvoke.HandleTraceCallback _onTraceInst;
        public readonly IntPtr _onTraceFnPtr;

        private IntPtr m_NativeHandle;

        private readonly ILogger m_Logger;

        public ServerApi(ILogger? logger = null)
        {
            m_Logger = logger ?? NullLogger.Instance;

            _onTraceInst = new PInvoke.HandleTraceCallback(HandleTrace);
            _onTraceFnPtr = Marshal.GetFunctionPointerForDelegate(_onTraceInst);

            int debugLevel = -1;
            // debugLevel = OperatingSystem.IsMacOS() ? 4 : -1;

            Api.Managed.PInvoke.Initialize(out m_NativeHandle, _onTraceInst, debugLevel);

            TimeOutConfiguration configuration = new()
            {
                m_IdleSoftTimeOut = (ulong)TimeSpan.FromMinutes(1).TotalSeconds,
                m_IdleHardTimeOut = (ulong)TimeSpan.FromMinutes(2).TotalSeconds,
                m_InUseSoftTimeOut = (ulong)TimeSpan.FromMinutes(10).TotalSeconds,
                m_InUseHardTimeOut = (ulong)TimeSpan.FromMinutes(20).TotalSeconds,
                //m_IdleSoftTimeOut = (ulong)TimeSpan.FromMinutes(0).TotalSeconds,
                //m_IdleHardTimeOut = (ulong)TimeSpan.FromMinutes(0).TotalSeconds,
                //m_InUseSoftTimeOut = (ulong)TimeSpan.FromMinutes(0).TotalSeconds,
                //m_InUseHardTimeOut = (ulong)TimeSpan.FromMinutes(0).TotalSeconds,
            };

            Api.Managed.PInvoke.ConfigureTimeoutBehavior(m_NativeHandle, ref configuration);
        }

        private void HandleTrace(string message, ApiLogLevel level)
        {
            m_Logger?.Log((LogLevel) level, message);
        }

        private bool m_DisposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                }

                Api.Managed.PInvoke.Finalize(m_NativeHandle);
                m_NativeHandle = IntPtr.Zero;
                m_DisposedValue = true;
            }
        }

        ~ServerApi()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Enumerates content of single _directory_ in source content (depot, stream, possibly?? workspace).
        /// Objects returned are interpreted as _having a NAME denoting the entry in the directory_ and _having independent DEPOT PATH denoting actual content in P4_. The NAME may be derived from path for some things right now -- which may not be quite correct.
#warning The NAME may be derived from path for some things right now -- which may not be quite correct.
        /// </summary>
        /// <param name="server"></param>
        /// <param name="user"></param>
        /// <param name="tickets"></param>
        /// <param name="depotPath"></param>
        /// <param name="targetChangelist"></param>
        /// <param name="lastKnownChangelist">Last changelist caller has information for. This can be used to short-circuit the query if it's determined that there were no changes between `lastKnownChagelist` and `targetChangelist`.</param>
        /// <param name="isStream">If set the path queried is a stream.</param>
        /// <param name="actualChangelist"></param>
        /// <param name="files"></param>
        /// <param name="dirs"></param>
        /// <returns></returns>
        public bool GetDepotNodeContent(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, int lastKnownChangelist, bool isStream, out int actualChangelist, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs)
        {
            if (isStream)
            {
                // TODO: I can't figure actualCl for virtual streams
                actualChangelist = targetChangelist;

                return GetStreamNodeContent(server, user, tickets, trustFile, depotPath, targetChangelist, lastKnownChangelist, out files, out dirs, CancellationToken.None);
            }

            Api.Managed.StdOutHelper helper = new();
            Api.Managed.AnyStdOutHelper helper2 = new();

            bool result = (Api.Managed.PInvoke.GetNodeContent(m_NativeHandle, server, user, tickets, trustFile, depotPath, Api.Managed.AnyStdOutHelper.FieldsWithDir, targetChangelist, lastKnownChangelist, out actualChangelist, helper._onBufferReadyInst, helper2._onBufferReadyInst) == PInvoke.ApiResult.Success);

            if (result == false)
            {
                files = null;
                dirs = null;

                return false;
            }

            result = helper2.GetContent(out files, out dirs);

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            return result;
        }

        /// <summary>
        /// Obtains the listing of directory entries as mapped in given stream and stream-local prefix.
        /// </summary>
        /// <param name="streamPath">Stream path of the directory to list - e.g. `//$(Depot)/$(StreamName)/a/b`</param>
        /// <param name="targetChangelist">Content revision to obtain the listing for.</param>
        /// <param name="lastKnownChangelist">???</param>
        /// <param name="files">Resulting listing of files. Each file is provided with `name` and `depot path` (depot path may differ from stream-mapped path). Name _may_ be memory-backed by the depot path. Location of the file in stream space is determined by the name and stream path being queried.</param>
        /// <param name="dirs">Resulting listing of directories. Each directory is provided with `name` and `depot path` (depot path may differ from stream-mapped path). Name _may_ be memory-backed by the depot path. Location of the directory in stream space is determined by the name and stream path being queried.</param>
        private bool GetStreamNodeContent(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, int lastKnownChangelist, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, CancellationToken cancellationToken)
        {
            // TODO: This does not work for virtual streams -> junk
            // bool result1 = (Api.Managed.PInvoke.GetStreamNodeLastChangelist(m_NativeHandle, server, user, tickets, trustFile, depotPath, targetChangelist, out actualChangelist) == PInvoke.ApiResult.Success);

            Api.Managed.StreamFileRecordHandler helper = new(cancellationToken);

#warning TODO: Do I need stream-specific dir handler as well???
            Api.Managed.DepotDirRecordHandler directoryRecordHelper = new(cancellationToken);

            bool result0 = (Api.Managed.PInvoke.GetStreamNodeFiles(m_NativeHandle, server, user, tickets, trustFile, streamPath, targetChangelist, helper._onBufferReadyInst, helper.IsCancelledCallback) == PInvoke.ApiResult.Success);
// #error TODO: Continue here w stream files?
            bool result = (Api.Managed.PInvoke.GetStreamNodeDirs(m_NativeHandle, server, user, tickets, trustFile, streamPath, targetChangelist, directoryRecordHelper._onBufferReadyInst, directoryRecordHelper.IsCancelledCallback) == PInvoke.ApiResult.Success);

            if ((result == false) || (result0 == false))
            {
                files = null;
                dirs = null;

                return false;
            }

            helper.GetContent(out files);
            directoryRecordHelper.GetContent(out dirs);

            return result;
        }

        public bool GetWorkspaceStreamPath(string server, string user, string? tickets, string? trustFile, string workspaceName, out string? streamPath)
        {
            GenericStdOutHelper genericStdOutHelper = new GenericStdOutHelper();

            if (Api.Managed.PInvoke.PrintWorkspace(m_NativeHandle, server, user, tickets, trustFile, workspaceName, "-F %Stream%", true, genericStdOutHelper._onBufferReadyInst) != PInvoke.ApiResult.Success)
            {
                streamPath = null;

                return false;
            }

            genericStdOutHelper.m_Props.TryGetValue("Stream", out streamPath);

            return true;
        }

        public bool GetWorkspaceNodeContent(string server, string user, string? tickets, string? trustFile, string workspaceName, string? streamPath, string workspacePath, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs)
        {
            if (streamPath == null)
            {
                // TODO: I should support non-stream workspaces as well
                m_Logger?.LogError("GetWorkspaceNodeContent: cannot get workspace node content for workspace {Name}, stream path not provided (non-stream workspace? - not supported at the moment)", workspaceName);

                files = null;
                dirs = null;

                return false;
            }

            GenericStdOutHelper genericStdOutHelper = new GenericStdOutHelper();

            Api.Managed.AnyStdOutHelper helper2 = new();

            bool result = (Api.Managed.PInvoke.GetWorkspaceNodeFiles(m_NativeHandle, server, user, tickets, trustFile, streamPath, workspaceName, workspacePath, Api.Managed.AnyStdOutHelper.Fields, helper2._onBufferReadyInst) == PInvoke.ApiResult.Success);

            if (result == false)
            {
                files = null;
                dirs = null;

                return false;
            }

            Api.Managed.WorkspaceDirHelper helper3 = new();

            // Here the stream path is necessary to query dirs properly. If ever the P4 API gets fixed then this usage could be dropped
            result = (Api.Managed.PInvoke.GetWorkspaceNodeDirs(m_NativeHandle, server, user, tickets, trustFile, streamPath, workspaceName, workspacePath, helper3._onBufferReadyInst) == PInvoke.ApiResult.Success);

            if (result == false)
            {
                files = null;
                dirs = null;

                return false;
            }

#warning TODO: Dirs here need to return workspace-correct name, not depot-correct one
            result = helper2.GetContent(out files, out _);

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            result = helper3.GetContent(out _, out dirs);

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            return result;
        }

        /// <summary>
        /// Prints depot file to local path.
        /// </summary>
        /// <param name="server"></param>
        /// <param name="user"></param>
        /// <param name="tickets"></param>
        /// <param name="depotPath">Depot path of the file to print.</param>
        /// <param name="fileRevision">Change revision of the file to fetch (file-level revision, not a changelist).</param>
        /// <param name="printPath">Local path to print the file to.</param>
        /// <param name="fileLengthHint">Approximate expected file size, if known.</param>
        /// <returns>True iff print succeeded.</returns>
        /// <remarks>Monolithic print only, no streaming support.
        /// 
        /// I don't need more at the moment and it's difficult to project "final functionality" without spending a lot more time on that.
        /// </remarks>
        public bool PrintDepotFileToLocalPath(ConnectionConfiguration connectionConfig, string depotPath, ulong fileRevision, string printPath, ulong? fileLengthHint = null)
        {
            // TODO: Perf/use native IO to create Dir when needed only!
            // Directory.CreateDirectory(Path.GetDirectoryName(printPath)!);

            // using FileStream stream = new(printPath, FileMode.Create, FileAccess.Write, FileShare.None);
            // Api.Managed.BufferHelper helper = new(stream);
            bool result = Api.Managed.PInvoke.PrintFileToPath(m_NativeHandle, connectionConfig.ServerAddress, connectionConfig.User, connectionConfig.Tickets, connectionConfig.TrustFile, depotPath, (int) fileRevision, printPath) == PInvoke.ApiResult.Success;

            if (result == false)
            {
                m_Logger?.LogWarning("PrintFileToPath failed: {Path}", depotPath);
            }

            return result;
        }

        public bool PrintDepotFileToCallback(ConnectionConfiguration connectionConfig, string depotPath, ulong fileRevision, IWriteCallback writeCallback, ulong? offset = null, ulong? length = null, bool isShelve = false, bool verbose = false)
        {
            PrintLineEndingFormat lineEndFormat = Environment.OSVersion.Platform == PlatformID.Win32NT ? PrintLineEndingFormat.Windows : PrintLineEndingFormat.Unix;

            //Stopwatch sw = new();

            //sw.Start();

            Api.Managed.BufferHelper3 helper = new(writeCallback, lineEndFormat == PrintLineEndingFormat.Windows, length);
            bool result = Api.Managed.PInvoke.PrintFileByRevision(m_NativeHandle, connectionConfig.ServerAddress, connectionConfig.User, connectionConfig.Tickets, connectionConfig.TrustFile, depotPath, fileRevision, isShelve, helper._onBufferReadyInst, (offset.HasValue == false), offset.GetValueOrDefault(), length.GetValueOrDefault(), lineEndFormat, verbose) == ApiResult.Success;

            // sw.Stop();

            // m_Logger.LogInformation("Print: {Path}: {Offset}+{Length}: {Duration} ({Now})", depotPath, offset, length, sw.Elapsed, DateTime.UtcNow.ToString("mm:ss.ffff"));

            return result;
        }

        /// <summary>
        /// Gets contents of the depot tree for given path. Files are reported with full depot path (not logical/query root relative). The hierarchy is based on full paths as well.
        /// </summary>
        public bool GetTreeContent(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken)
        {
            string sanitizedPath = depotPath.TrimEnd('/') + '/';

            Api.Managed.DepotFileRecordHandler helper = new(cancellationToken);

            bool result = Api.Managed.PInvoke.GetTreeContent(m_NativeHandle, server, user, tickets, trustFile, sanitizedPath, false, targetChangelist, Api.Managed.DepotTreeContentParser.Fields, helper._onBufferReadyInst, helper.IsCancelledCallback) == PInvoke.ApiResult.Success;

            if (result == false)
            {
                node = null;

                return false;
            }

            result = helper.GetContent(out DepotDirectoryNode? xnode);

            //#error TODO: Think about me: this does not return the "folder which was a folder before getting deleted and replaced by a file of the same name". Which means I won't get the info stating what is the lead revision of the entry here - unless I compute it before already. How do I return all the info here? Return duplicate entries?

            node = xnode;

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            return result;
        }

        private bool GetPhysicalStream(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, out StreamDescriptor? stream, out string currentStream)
        {
            stream = null;

            // string currentStream = streamPath;
            currentStream = streamPath;

            do
            {
                // TODO: Use the revision here as well!
                stream = GetStream(server, user, tickets, trustFile, currentStream);

                if (stream == null)
                {
                    return false;
                }

                if (stream.Type == StreamType.Physical)
                {
                    break;
                }

                currentStream = stream.ParentStreamName;
            }
            while (true);

            return true;
        }

        public bool GetStreamContent(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken)
        {
            node = null;

            Api.Managed.StreamFileRecordHandler helper = new(cancellationToken);
            string sanitizedPath = streamPath.TrimEnd('/') + '/';

            bool result = Api.Managed.PInvoke.GetStreamTreeContent(m_NativeHandle, server, user, tickets, trustFile, sanitizedPath, targetChangelist, Api.Managed.DepotTreeContentParser.Fields, helper._onBufferReadyInst, helper.IsCancelledCallback) == PInvoke.ApiResult.Success;

            result = helper.GetContent(out DepotDirectoryNode? xnode);

            //#error TODO: Think about me: this does not return the "folder which was a folder before getting deleted and replaced by a file of the same name". Which means I won't get the info stating what is the lead revision of the entry here - unless I compute it before already. How do I return all the info here? Return duplicate entries?

            node = xnode;

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            return result;
        }

        public bool GetShelveContent(string server, string user, string? tickets, string? trustFile, int shelveNumber, string rootPath, out IDirNodeEntry3? node)
        {
            Api.Managed.DepotTreeContentParser helper2 = new("//");

            bool result = Api.Managed.PInvoke.GetShelveContent(m_NativeHandle, server, user, tickets, trustFile, shelveNumber, Api.Managed.DepotTreeContentParser.Fields, helper2._onBufferReadyInst) == PInvoke.ApiResult.Success;

            if (result == false)
            {
                node = null;

                return false;
            }

            result = helper2.GetShelveContent(out DirNodeEntry2? xnode);

            //#error TODO: Think about me: this does not return the "folder which was a folder before getting deleted and replaced by a file of the same name". Which means I won't get the info stating what is the lead revision of the entry here - unless I compute it before already. How do I return all the info here? Return duplicate entries?

            node = xnode;

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");
            }

            return result;
        }

        public StreamDescriptor? GetStream(string server, string user, string? tickets, string? trustFile, string streamPath)
        {
            Api.Managed.SingleStreamParser helper = new();

            // TODO: Sanitize params
            bool result = Api.Managed.PInvoke.GetStream(m_NativeHandle, server, user, tickets, trustFile, streamPath, -1, helper._onBufferReadyInst) == PInvoke.ApiResult.Success;

            if (result == false)
            {
                throw new NotImplementedException("TODO: Handle me!");

                return null;
            }

            StreamDescriptor? stream = helper.GetParsedObject(m_Logger);

            return stream;
        }

        public void PerformMaintenance()
        {
            // TODO: Log return value?
            Api.Managed.PInvoke.Tick(m_NativeHandle, (ulong) DateTime.UtcNow.Ticks);
        }

        /// <summary>
        /// Retrieves file sizes for content of a stream. The sizes are reported in tree structure organized by depot path rather than stream structure as it is intended to be used for direct lookups.
        /// </summary>
        /// <param name="server"></param>
        /// <param name="user"></param>
        /// <param name="tickets"></param>
        /// <param name="streamPath"></param>
        /// <param name="targetChangelist"></param>
        /// <param name="node"></param>
        /// <param name="actualStream"></param>
        /// <returns></returns>
        public bool GetStreamSizes(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken)
        {
            // This might not be needed really, unless caller _needs_ the stream name.
            node = null;

            string workspaceName = $"{user}_tmp_{Guid.NewGuid()}";
            ApiResult result = PInvoke.CreateStreamWorkspace(m_NativeHandle, server, user, tickets, trustFile, streamPath, workspaceName);

            if (result != ApiResult.Success)
            {
                return false;
            }

            ApiResult queryResult;
            Api.Managed.DepotFileSizeRecordHandler helper3 = new(cancellationToken);

            try
            {
                queryResult = PInvoke.GetWorkspaceSizes(m_NativeHandle, server, user, tickets, trustFile, workspaceName, targetChangelist, helper3._onRecordReadyInst, helper3.IsCancelledCallback);
            }
            finally
            {
                result = PInvoke.DestroyWorkspace(m_NativeHandle, server, user, tickets, trustFile, workspaceName);

                if (result != ApiResult.Success)
                {
                    m_Logger.LogError("Failed to delete temporary P4 workspace '{Workspace}'", workspaceName);
                }
            }

            if (queryResult != ApiResult.Success)
            {
                m_Logger.LogError("Failed to query sizes");

                return false;
            }

            if (helper3.GetContent(out DepotDirectoryNode? xnode) == false)
            {
                return false;
            }

            node = xnode;

            return true;
        }

        public bool GetWorkspaceSizes(string server, string user, string? tickets, string? trustFile, string workspaceName, string? prefix, out IDepotDirectoryNode4? node, CancellationToken cancellationToken)
        {
            node = null;

            Api.Managed.DepotFileSizeRecordHandler helper2 = new(cancellationToken);

            ApiResult queryResult = PInvoke.GetWorkspaceSizes(m_NativeHandle, server, user, tickets, trustFile, workspaceName, -1, helper2._onRecordReadyInst, helper2.IsCancelledCallback);

            if (queryResult != ApiResult.Success)
            {
                m_Logger.LogError("Failed to query sizes");

                return false;
            }

            if (helper2.GetContent(out DepotDirectoryNode? xnode) == false)
            {
                return false;
            }

            node = xnode;

            return true;
        }

        private (bool, StreamDescriptor?) GetStreamDescriptor(string server, string user, string? tickets, string? trustFile, string streamPath)
        {
            string currentStream = streamPath;
            StreamDescriptor? stream;

            do
            {
                // TODO: Use the revision here as well!
                stream = GetStream(server, user, tickets, trustFile, currentStream);

                if (stream == null)
                {
                    return (false, null);
                }

                if (stream.Type == StreamType.Physical)
                {
                    break;
                }

                currentStream = stream.ParentStreamName;
            }
            while (true);

            return (true, stream);
        }

        public bool GetTreeSizes(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, CancellationToken cancellationToken, out IDepotDirectoryNode4? node)
        {
#warning TODO: Add cancellation
            // This might not be needed really, unless caller _needs_ the stream name.
            node = null;

            Api.Managed.DepotFileSizeRecordHandler helper2 = new(CancellationToken.None);

            string workspaceName = $"{user}_tmp_{Guid.NewGuid()}";
            ApiResult result = PInvoke.CreateWorkspace(m_NativeHandle, server, user, tickets, trustFile, depotPath, workspaceName);

            if (result != ApiResult.Success)
            {
                return false;
            }

            ApiResult queryResult;

            try
            {
                queryResult = PInvoke.GetWorkspaceSizes(m_NativeHandle, server, user, tickets, trustFile, workspaceName, targetChangelist, helper2._onRecordReadyInst, helper2.IsCancelledCallback);
            }
            finally
            {
                result = PInvoke.DestroyWorkspace(m_NativeHandle, server, user, tickets, trustFile, workspaceName);

                if (result != ApiResult.Success)
                {
                    m_Logger.LogError("Failed to delete temporary P4 workspace '{Workspace}'", workspaceName);
                }
            }

            if (queryResult != ApiResult.Success)
            {
                m_Logger.LogError("Failed to query sizes");

                return false;
            }

            if (helper2.GetContent(out DepotDirectoryNode? xnode) == false)
            {
                return false;
            }

            node = xnode;

            return true;
        }

        public bool GetFileKey(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out FileKey key)
        {
            key = default;

            if (QueryContentKeys(server, user, tickets, trustFile, depotPath, targetChangelist, RequestScope.File, out IReadOnlyList<IDepotFileWithKey>? files) == false)
            {
                return false;
            }

            if (files.Any() == false)
            {
                m_Logger.LogWarning("No file records matching the query ({User}@{Server}: {Path}@{CL})", user, server, depotPath, targetChangelist);

                return false;
            }

            if (files.Count > 1)
            {
                m_Logger.LogWarning("Multiple file records matching the query ({User}@{Server}: {Path}@{CL}), returning the first one", user, server, depotPath, targetChangelist);
            }

            var file = files.First();

            key = new(file.LbrPath, file.LbrRev);

            return true;
        }

        private bool QueryContentKeys(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, RequestScope scope, [NotNullWhenAttribute(true)] out IReadOnlyList<IDepotFileWithKey>? files)
        {
            files = default;

            Api.Managed.PathKeyResponseParser helper2 = new(m_Logger);

            ApiResult queryResult;

            queryResult = PInvoke.GetPathKeys(m_NativeHandle, server, user, tickets, trustFile, scope, depotPath, targetChangelist, helper2._onBufferReadyInst);

            if (queryResult != ApiResult.Success)
            {
                m_Logger.LogError("Failed to query sizes");

                return false;
            }

            files = helper2.Files;

            return (files != null);
        }

        private bool QueryContentKeys(string server, string user, string? tickets, string? trustFile, string workspaceName, RequestScope scope, [NotNullWhenAttribute(true)] out IReadOnlyList<IWorkspaceFileWithKey>? files)
        {
            files = default;

            Api.Managed.WorkspacePathKeyResponseParser helper2 = new(m_Logger);

            ApiResult queryResult;

            queryResult = PInvoke.GetWorkspaceKeys(m_NativeHandle, server, user, tickets, trustFile, workspaceName, helper2._onBufferReadyInst);

            if (queryResult != ApiResult.Success)
            {
                m_Logger.LogError("Failed to query workspace keys");

                return false;
            }

            files = helper2.Files;

            return (files != null);
        }

        public bool GetNodeKeys(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IReadOnlyList<IDepotFileWithKey>? files)
        {
            files = default;

            if (QueryContentKeys(server, user, tickets, trustFile, depotPath, targetChangelist, RequestScope.Directory, out files) == false)
            {
                return false;
            }

            return true;
        }

        public bool GetSubTreeKeys(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IReadOnlyList<IDepotFileWithKey>? files)
        {
            files = default;

            if (QueryContentKeys(server, user, tickets, trustFile, depotPath, targetChangelist, RequestScope.SubTree, out files) == false)
            {
                return false;
            }

            return true;
        }

        public bool GetStreamKeys(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, out IReadOnlyList<IDepotFileWithKey>? files)
        {
            return QueryContentKeys(server, user, tickets, trustFile, streamPath, targetChangelist, RequestScope.Stream, out files);
        }

        public bool GetWorkspaceKeys(string server, string user, string? tickets, string? trustFile, string workspaceName, out IReadOnlyList<IWorkspaceFileWithKey>? files)
        {
            if (QueryContentKeys(server, user, tickets, trustFile, workspaceName, RequestScope.SubTree, out files) == false)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets content mapped into a workspace.
        /// </summary>
        public bool GetWorkspaceContent(string server, string user, string? tickets, string? trustFile, string workspaceName, string? prefix, out IDepotDirectoryNode4? node, CancellationToken cancellationToken)
        {
            node = null;

            Api.Managed.WorkspaceFileRecordHandler helper = new(cancellationToken);

            if (Api.Managed.PInvoke.GetWorkspaceContent(m_NativeHandle, server, user, tickets, trustFile, workspaceName, prefix, Api.Managed.WorkspaceFileRecordHandler.Fields, helper._onBufferReadyInst, helper.IsCancelledCallback) != PInvoke.ApiResult.Success)
            {
                // TODO: This should go to request-specific logger?
                m_Logger.LogError("GetWorkspaceContent failed");

                return false;
            }

            if (helper.GetContent(out DepotDirectoryNode? xnode) == false)
            {
                // TODO: This should go to request-specific logger?
                m_Logger.LogError("GetWorkspaceContent failed");

                return false;
            }

            node = xnode;

            return true;
        }
        /// <summary>
        /// Gets content mapped into a workspace.
        /// </summary>
        public bool UpdateWorkspaceOnServer(ConnectionConfiguration accessConfiguration, string workspaceName, uint revision)
        {
            if (accessConfiguration.ServerAddress == null)
            {
                // TODO: Request-specific logger?
                m_Logger.LogError("UpdateWorkspaceOnServer: invalid configuration - server not provided");

                return false;
            }

            if (accessConfiguration.User == null)
            {
                // TODO: Request-specific logger?
                m_Logger.LogError("UpdateWorkspaceOnServer: invalid configuration - user not provided");

                return false;
            }

            GenericStdOutHelper genericStdOutHelper = new GenericStdOutHelper();

            if (Api.Managed.PInvoke.SyncWorkspaceOnServer(m_NativeHandle, accessConfiguration.ServerAddress, accessConfiguration.User, accessConfiguration.Tickets, accessConfiguration.TrustFile, workspaceName, revision, genericStdOutHelper._onBufferReadyInst) != ApiResult.Success)
            {
                // TODO: This should go to request-specific logger?
                m_Logger.LogError("SyncWorkspaceOnServer failed");

                return false;
            }

            return true;
        }
    }
}

