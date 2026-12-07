using Microsoft.Extensions.Logging;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Text;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;


namespace WW.VV.Content.Perforce.ContentServer
{
    public abstract class ServerBase: ILowLevelContentServer, IDisposable
    {
        private readonly Settings m_Settings;

        protected IContentApi m_ServerApi;

        internal IContentApi Api => m_ServerApi;

        /// <summary>
        /// Used for streaming in the shelved files.
        /// </summary>
        /// <remarks>
        /// How do I tie this in a CAS?
        /// </remarks>
        internal WW.VV.Content.Perforce.ContentServer.Standard.Streaming.Service m_StreamingService;
        internal WW.VV.Content.Perforce.ContentServer.Standard.Streaming.Service StreamingService => m_StreamingService;

        protected readonly ILogger m_Logger;
        protected readonly IObjectNameProvider m_ObjectNameProvider;

        /// <summary>
        /// Temp representation of sync store root. Eventually the server should use higher-level root since it should store more data types.
        /// </summary>
        protected readonly string m_SyncStoreRoot;

        /// <summary>
        /// Path to the root of the _sync_ store, terminated by separator.
        /// </summary>
        protected readonly string m_SyncStorePathRoot;

        internal readonly Dictionary<PendingFileContextKey, IFileContentProvider<StandardContentServerRequestContext>> m_PendingFileContexts = new();
        protected readonly object m_FileAccessContextsLock = new();

        protected ServerBase(string syncStoreRoot, ILogger logger, IObjectNameProvider nameProvider, Settings? settings, IContentApi serverApi)
        {
            m_Logger = logger;
            m_ObjectNameProvider = nameProvider;

            m_ServerApi = serverApi;
            m_StreamingService = new(m_ServerApi, logger);

            m_SyncStoreRoot = syncStoreRoot;
            m_SyncStorePathRoot = Path.Combine(m_SyncStoreRoot, "sync") + Path.DirectorySeparatorChar;
            // m_SyncStorePathRoot = syncStoreRoot;

            m_Settings = settings ?? Settings.Default;

            m_NextContentMaintenanceTaskStartTime = DateTime.UtcNow.Date.AddMinutes(m_Settings.DailyStoreMaintenanceOffsetInUtcMinutes);

            if (m_NextContentMaintenanceTaskStartTime < DateTime.UtcNow)
            {
                m_NextContentMaintenanceTaskStartTime = m_NextContentMaintenanceTaskStartTime.AddDays(1);
            }
        }

        protected string GetLocalPath(string server, string depotPath, ulong fileRevision, ContentKey? contentKey)
        {
            // TODO: This can be cached and re-set...?
            StringBuilder builder = new(m_SyncStorePathRoot);

            builder.Append(server.Replace(':', '#'));
            builder.Append(Path.DirectorySeparatorChar);

            if (contentKey != null)
            {
                builder.Append(contentKey.Path);
                builder.Append('#');
                builder.Append(contentKey.Rev);
            }
            else
            {
                builder.Append(depotPath);
                builder.Append('#');
                builder.Append(fileRevision);
            }

            string localPath = builder.ToString();
            return localPath;
        }

        internal void NotifyNetworkIoError(FileAccessContextBase context)
        {
            this.m_Logger.LogError("Network IO error reported by file access context");

            // TODO: Notify owner/emit event here
        }

        internal void NotifyLocalIoError(FileAccessContextBase context)
        {
            this.m_Logger.LogError("Local IO error reported by file access context");

            // TODO: Notify owner/emit event here
        }

        public ReferenceHolder<IFileContentProvider<StandardContentServerRequestContext>> GetAccessContext(StandardContentServerRequestContext context0, DepotObjectHandle handle, ulong fileSizeEstimate)
        {
            // This is the key used to identify the file in lookup
            ulong fileRevision = handle.Revision;
            PendingFileContextKey key = (handle.ContentKey == null) ? new(handle.DepotPath, fileRevision) : new(handle.ContentKey.Path, 0, handle.ContentKey.Rev);

            while (true)
            {
                IFileContentProvider<StandardContentServerRequestContext>? context;

                lock (m_FileAccessContextsLock)
                {
                    // Acquire context - take existing or create new!
                    if (m_PendingFileContexts.TryGetValue(key, out context) == false)
                    {
                        string localPath = GetLocalPath(handle.ConnectionConfiguration.ServerAddress, handle.DepotPath, fileRevision, handle.ContentKey);

                        if (handle.IsSubjectToLineEndTreatment || m_Settings.DisableFragmentStreaming)
                        {
                            m_PendingFileContexts[key] = context = GetFullContext(this, localPath, handle, m_Logger);
                        }
                        else
                        {
                            m_PendingFileContexts[key] = context = GetFragmentedContext(this, localPath, handle, m_Logger, fileSizeEstimate);
                        }
                    }

                    if (context is not FileAccessContextMaintenanceStub)
                    {
                        ReferenceHolder <IFileContentProvider<StandardContentServerRequestContext>> rh = context0.ReferenceHolder;

                        rh.Bind(context);

                        return rh;
                    }
                }

                if (context is FileAccessContextMaintenanceStub stub)
                {
                    stub.Wait();
                }
                else
                {
                    System.Diagnostics.Debug.Assert(false, $"Unexpected context type ({context?.GetType()?.FullName})");
                }

            }
        }

        public bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate)
        {
            var requestContext = context as StandardContentServerRequestContext;

            if (requestContext == null)
            {
                throw new InvalidOperationException("Unexpected context type supplied");
            }

            // TODO!
            bytesRead = 0;

            var typedHandle = (handle as DepotObjectHandle)!;

            if (typedHandle.ContentKey == null)
            {
                m_Logger.LogTrace("GetFileContent: Incoming handle has no content key set.");
            }

            ReferenceHolder<IFileContentProvider<StandardContentServerRequestContext>> accessor = GetAccessContext(requestContext, typedHandle, fileSizeEstimate);

            try
            {
                accessor.Content.EnsureFileHandleWithRef(requestContext);

                bool result = accessor.Content.EnsureContent(requestContext, offset, length);

                if (result == false)
                {
                    return false;
                }

                var res2 = accessor.Content.Read(requestContext, buffer, offset, length, minimalExpectedLength);

                bytesRead = res2.BytesRead;

                return res2.Result;
            }
            finally
            {
                accessor.Unbind();
            }
        }

        public bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate)
        {
            fileLength = 0;

            var typedHandle = (handle as DepotObjectHandle)!;

            // The only way I can query the server API is by printing the file
            {
                var requestContext = context as StandardContentServerRequestContext;

                if (requestContext == null)
                {
                    throw new InvalidOperationException("Unexpected context type supplied");
                }

                if (typedHandle.ContentKey == null)
                {
                    m_Logger.LogTrace("GetFileLength: Incoming handle has no content key set.");
                }

                ReferenceHolder<IFileContentProvider<StandardContentServerRequestContext>> accessor = GetAccessContext(requestContext, typedHandle, fileSizeEstimate);

                try
                {
                    accessor.Content.EnsureFileHandleWithRef(requestContext);

                    bool result = accessor.Content.EnsureContent(requestContext, ulong.MaxValue, 0);

                    if (result == false)
                    {
                        fileLength = 0;

                        return false;
                    }

                    fileLength = accessor.Content.GetFileLength();
                }
                finally
                {
                    accessor.Unbind();
                }
            }

            return true;
        }

        public void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision)
        {
            throw new NotImplementedException();
        }

        protected internal abstract FileAccessContextBase GetFullContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger);

        protected internal abstract FileAccessContextBase GetFragmentedContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger, ulong fileSizeEstimate);

        private Task? m_FrameMaintenanceTask;
        private readonly object m_MaintenanceTaskLock = new();
        private Task? m_ContentMaintenanceTask = null;
        private DateTime m_NextContentMaintenanceTaskStartTime;

        protected virtual bool ShouldPerformContentMaintenance => true;

        private bool m_DisposedValue = false;

        private /*readonly*/ CancellationTokenSource m_CancellationTokenSource = new();

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_CancellationTokenSource.Cancel();
                    m_CancellationTokenSource.Dispose();

                    WaitForMaintenanceTask();
                    PerformMaintenance(true);

                    m_StreamingService.Dispose();

                    lock (m_FileAccessContextsLock)
                    {
                        foreach (var context in m_PendingFileContexts)
                        {
                            context.Value.Dispose();
                        }
                    }
                }

                m_DisposedValue = true;
            }
        }

        protected void TryInitiateContextMaintenance(bool forced = true)
        {
            lock (m_MaintenanceTaskLock)
            {
                // TODO: Only do this if not terminating
                if (/*m_DisposingValue || */m_DisposedValue)
                {
                    return;
                }

                if (m_FrameMaintenanceTask == null)
                {
                    m_FrameMaintenanceTask = Task.Run(() => PerformMaintenance(forced));
                }
                else
                {
                    var status = m_FrameMaintenanceTask.Status;

                    if (status == TaskStatus.Running)
                    {
                        m_FrameMaintenanceTask = m_FrameMaintenanceTask.ContinueWith((t) => PerformMaintenance(forced));
                    }
                    else
                    {
                        System.Diagnostics.Debug.Assert(status < TaskStatus.Running);
                    }
                }
            }
        }

        private void WaitForMaintenanceTask()
        {
            Task taskToWaitfor;

            lock (m_MaintenanceTaskLock)
            {
                if (m_FrameMaintenanceTask == null)
                {
                    return;
                }

                taskToWaitfor = m_FrameMaintenanceTask;
            }

            taskToWaitfor.Wait();
        }

        public void OnBackgroundTasksTick()
        {
            m_Logger.LogTrace("Content server: OnBackgroundTasksTick");

            TryInitiateContextMaintenance(false);

            if (ShouldPerformContentMaintenance)
            {
                TryInitiateContentMaintenance();
            }
        }

        protected void TryInitiateContentMaintenance()
        {
            DateTime now = DateTime.UtcNow;

            lock (m_MaintenanceTaskLock)
            {
                if (m_DisposedValue)
                {
                    return;
                }

                if (m_NextContentMaintenanceTaskStartTime > now)
                {
                    return;
                }

                m_NextContentMaintenanceTaskStartTime = m_NextContentMaintenanceTaskStartTime.AddDays(1);

                if (m_ContentMaintenanceTask == null)
                {
                    m_ContentMaintenanceTask = Task.Run(() => PerformContentMaintenance());
                }
                else
                {
                    var status = m_ContentMaintenanceTask.Status;

                    if (status == TaskStatus.Running)
                    {
                        m_ContentMaintenanceTask = m_ContentMaintenanceTask.ContinueWith((t) => PerformContentMaintenance(), TaskScheduler.Default);
                    }
                    else
                    {
                        System.Diagnostics.Debug.Assert(status < TaskStatus.Running);
                    }
                }
            }
        }

        private string m_CurrentContentMaintenancePath = string.Empty;

        private TimeSpan m_AccessTimeThreshold = TimeSpan.FromDays(28);
        // private bool m_ReportOnly = true;
        private bool m_ReportOnly = false;

        private void PerformContentMaintenance()
        {
            m_Logger.LogInformation("Starting content maintenance...");

            try
            {
                PerformContentMaintenanceOnDirectory(String.Empty, m_CurrentContentMaintenancePath, out bool _, out string? terminalPath, m_CancellationTokenSource.Token);

                m_CurrentContentMaintenancePath = terminalPath?.Trim('\\') ?? string.Empty;

                m_Logger.LogInformation("Content maintenance completed.");
            }
            catch (Exception ex)
            {
                m_Logger.LogCritical("Content maintenance failed: {Error}", ex);
            }

            lock (m_MaintenanceTaskLock)
            {
                if (m_ContentMaintenanceTask?.Status == TaskStatus.Running)
                {
                    // This is the current task
                    m_ContentMaintenanceTask = null;
                }
            }
        }

        private int m_DbgCounter = 0;
        private int m_DbgCounterMax = 100;

        private void OnFileProcessed(string path, long size, bool deletionAttempted, bool deletionSuccessfull)
        {
            // m_Logger.LogWarning("File '{Path}' classified as '{Type}' has access time beyond the threshold, deleting", file.FullName, classifier.MasterType);

            m_DbgCounter++;

            // TODO: I need to figure out _when_ to do the cancellation
            if (m_DbgCounter > m_DbgCounterMax)
            {
                // m_DbgCounter = 0;

                //m_CancellationTokenSource.Cancel();
                //m_CancellationTokenSource.Dispose();
                //m_CancellationTokenSource = new();
            }
        }

        private void OnDirectoryProcessed(string path, bool deletionAttempted, bool deletionSuccessfull)
        {
        }

        private void PerformContentMaintenanceOnDirectory(string currentPath, string? startupPath, out bool allObjectsDeleted, out string? terminalPath, CancellationToken token)
        {
            terminalPath = null;
            allObjectsDeleted = true;

            if (token.IsCancellationRequested)
            {
                allObjectsDeleted = false;
                terminalPath = currentPath;

                return;
            }

            // Enumerate current path
            string path = m_SyncStorePathRoot + currentPath;
            DirectoryInfo currentFSO = new(path);

            // !!! If this is terminal startup path object, the scan runs in the entire node !!!
            string? currentStartupObject = String.IsNullOrWhiteSpace(startupPath) ? null : (startupPath.Contains(Path.DirectorySeparatorChar) ? startupPath.Substring(0, startupPath.IndexOf(Path.DirectorySeparatorChar)) : startupPath);

            Dictionary<PendingFileContextKey, MaintenanceStatus> fileHandlingLookup = new();

            // Navigate to the current startup path if any and if defined. If not just begin here
            foreach (var fsObject in currentFSO.GetFileSystemInfos())
            {
                if (token.IsCancellationRequested)
                {
                    allObjectsDeleted = false;
                    terminalPath = currentPath + Path.DirectorySeparatorChar + fsObject.Name;

                    return;
                }

                bool tryDeleteAsDirectory = false, processedCurrent = false;

                // When "working", skip paths before startupPath and then process path elements
                if (currentStartupObject != null)
                {
                    if (fsObject.Name.CompareTo(currentStartupObject) < 0)
                    {
                        allObjectsDeleted = false;

                        continue;
                    }

                    if (fsObject.Name == currentStartupObject && fsObject is DirectoryInfo)
                    {
                        // Descend and then evaluate this for deletion
                        PerformContentMaintenanceOnDirectory(currentPath + Path.DirectorySeparatorChar + fsObject.Name, startupPath.Substring(currentStartupObject.Length).TrimStart(Path.DirectorySeparatorChar), out bool subDeletedEverything, out terminalPath, token);

                        if (token.IsCancellationRequested)
                        {
                            terminalPath ??= currentPath + Path.DirectorySeparatorChar + fsObject.Name;

                            return;
                        }

                        tryDeleteAsDirectory = subDeletedEverything;
                        processedCurrent = true;

                        if (subDeletedEverything == false)
                        {
                            allObjectsDeleted = false;
                            OnDirectoryProcessed(fsObject.FullName, false, false);
                        }
                    }
                }

                if (processedCurrent == false)
                {
                    if (fsObject is DirectoryInfo dir)
                    {
                        // If it's a folder, descent and then try deleting
                        PerformContentMaintenanceOnDirectory(currentPath + Path.DirectorySeparatorChar + fsObject.Name, null, out bool subDeletedEverything, out terminalPath, token);

                        if (token.IsCancellationRequested)
                        {
                            terminalPath ??= currentPath + Path.DirectorySeparatorChar + fsObject.Name;

                            return;
                        }

                        tryDeleteAsDirectory = subDeletedEverything;

                        if (subDeletedEverything == false)
                        {
                            allObjectsDeleted = false;
                            OnDirectoryProcessed(fsObject.FullName, false, false);
                        }
                    }
                    else if (fsObject is FileInfo file)
                    {
                        // If it's a file, estimate the source, try creating context stub, and try nuking it
                        StoreFileClassifier classifier = StoreFileClassifier.Classify(fsObject.Name);

                        if ((classifier.MasterType == StoreFileMasterType.TempFile) || (classifier.MasterType == StoreFileMasterType.UnclassifiedFile))
                        {
                            // Report and nuke without synchronization if old enough
                            if (file.LastAccessTime.Add(m_AccessTimeThreshold) < DateTime.UtcNow)
                            {
                                m_Logger.LogWarning("File '{Path}' classified as '{Type}' has access time beyond the threshold, deleting", file.FullName, classifier.MasterType);

                                try
                                {
                                    if (m_ReportOnly == false)
                                    {
                                        long length = file.Length;

                                        file.Delete();
                                        OnFileProcessed(fsObject.FullName, length, true, true);
                                    }
                                    else
                                    {
                                        allObjectsDeleted = false;
                                        OnFileProcessed(fsObject.FullName, file.Length, true, false);
                                    }
                                }
                                catch (Exception error)
                                {
                                    allObjectsDeleted = false;
                                    OnFileProcessed(fsObject.FullName, file.Length, true, false);

                                    m_Logger.LogError("File '{Path}' classified as '{Type}' could not be deleted: {Error}", file.FullName, classifier.MasterType, error);
                                }
                            }

                            continue;
                        }

                        PendingFileContextKey key = classifier.GetKey();

                        // Check for the key in a lookup
                        if (fileHandlingLookup.TryGetValue(key, out MaintenanceStatus status) == true)
                        {
                            // If it's "checked already and not old" just skip
                            if (status.Keep == true)
                            {
                                allObjectsDeleted = false;
                                OnFileProcessed(fsObject.FullName, file.Length, false, false);

                                continue;
                            }
                        }

                        if (file.LastAccessTime.Add(m_AccessTimeThreshold) > DateTime.UtcNow)
                        {
                            // Accessed after the cutoff time, keep it
                            fileHandlingLookup[key] = new MaintenanceStatus(true);
                            allObjectsDeleted = false;
                            OnFileProcessed(fsObject.FullName, file.Length, false, false);

                            continue;
                        }

                        // Else I don't want to keep it - it's old enough. Lock the context, delete the file, and unlock the context
                        FileAccessContextMaintenanceStub stub;

                        lock (m_FileAccessContextsLock)
                        {
                            if (m_PendingFileContexts.ContainsKey(key))
                            {
                                allObjectsDeleted = false;
                                OnFileProcessed(fsObject.FullName, file.Length, false, false);

                                // Context is currently defined and locked -> skip the object
                                continue;
                            }

                            // TODO: Cached!!!
                            stub = new();
                            m_PendingFileContexts[key] = stub;
                        }

                        m_Logger.LogWarning("File '{Path}' classified as '{Type}' has access time beyond the threshold, deleting", file.FullName, classifier.MasterType);

                        try
                        {
                            if (m_ReportOnly == false)
                            {
                                long length = file.Length;

                                file.Delete();
                                OnFileProcessed(fsObject.FullName, length, true, true);
                            }
                            else
                            {
                                allObjectsDeleted = false;
                                OnFileProcessed(fsObject.FullName, file.Length, true, false);
                            }
                        }
                        catch (Exception error)
                        {
                            allObjectsDeleted = false;
                            OnFileProcessed(fsObject.FullName, file.Length, true, false);

                            m_Logger.LogError("File '{Path}' classified as '{Type}' could not be deleted: {Error}", file.FullName, classifier.MasterType, error);
                        }

                        lock (m_FileAccessContextsLock)
                        {
                            m_PendingFileContexts.Remove(key);
                        }

                        stub.Set();
                    }
                }
                else
                {
                    m_Logger.LogError("Unexpected file system object '{Name}'", fsObject.FullName);
                }

                if (tryDeleteAsDirectory)
                {
                    // Try deleting it
                    if (fsObject is DirectoryInfo dir)
                    {
                        try
                        {
                            // TODO: I should be using native here and not this exc bullshit
                            dir.Delete();

                            OnDirectoryProcessed(fsObject.FullName, true, true);
                        }
                        catch (Exception error)
                        {
                            allObjectsDeleted = false;

                            m_Logger.LogError("Dir '{Path}' could not be deleted: {Error}", dir.FullName, error);

                            OnDirectoryProcessed(fsObject.FullName, true, false);
                        }
                    }
                }
            }
        }

        struct MaintenanceStatus
        {
            public MaintenanceStatus(bool keep) : this()
            {
                Keep = keep;
            }

            public bool Keep { get; }
        }

        private void PerformMaintenance(bool terminal)
        {
            List<(PendingFileContextKey Key, IFileContentProvider<StandardContentServerRequestContext> Target, MaintenanceAction Action, UsageToken Token)> contextsToProcess = new();

            lock (m_FileAccessContextsLock)
            {
                foreach (var contextPair in m_PendingFileContexts)
                {
                    var maintenanceMode = contextPair.Value.CheckForMaintenance(terminal);

                    if (maintenanceMode != MaintenanceAction.None)
                    {
                        contextsToProcess.Add((contextPair.Key, contextPair.Value, maintenanceMode, contextPair.Value.GetToken()));
                    }
                }
            }

            // TODO: Cache/reuse
            StandardContentServerRequestContext requestContext = new();

            foreach (var context in contextsToProcess)
            {
                if ((context.Action & MaintenanceAction.Flush) == MaintenanceAction.Flush)
                {
                    context.Target.Flush(requestContext, terminal);
                }
            }

            List<IFileContentProvider<StandardContentServerRequestContext>> targetsToDispose = new();

            lock (m_FileAccessContextsLock)
            {
                foreach (var context in contextsToProcess)
                {
                    if (((context.Action & MaintenanceAction.Remove) == MaintenanceAction.Remove))
                    {
                        System.Diagnostics.Debug.Assert(context.Token.Refs == 0);

                        UsageToken currentToken = context.Target.GetToken();

                        if (context.Token.Equals(currentToken))
                        {
                            m_PendingFileContexts.Remove(context.Key);
                            targetsToDispose.Add(context.Target);
                        }
                        else
                        {
                            System.Diagnostics.Debug.Assert(terminal == false);
                        }
                    }
                }
            }

            foreach (var context in targetsToDispose)
            {
                context.Dispose();
            }

            if (terminal == false)
            {
                lock (m_MaintenanceTaskLock)
                {
                    System.Diagnostics.Debug.Assert(m_FrameMaintenanceTask != null);

                    if (m_FrameMaintenanceTask.Status == TaskStatus.Running)
                    {
                        m_FrameMaintenanceTask = null;
                    }
                }
            }
        }

        public virtual void Serialize()
        {
        }

        public virtual void TryDeserialize()
        {
        }
    }

    internal struct StoreFileClassifier
    {
        private StoreFileMasterType m_MasterType;
        private StoreFileSemantics m_Semantics;

        public StoreFileMasterType MasterType => m_MasterType;
        public StoreFileSemantics Semantics => m_Semantics;

        private string m_Name;

        private string? m_DepotPath;
        private ulong? m_Version;
        private string? m_KeyVersion;

        public StoreFileClassifier(string name, StoreFileMasterType masterType, StoreFileSemantics fileSemantics = StoreFileSemantics.None, string? depotPath = null, ulong? version = null, string? keyVersion = null)
        {
            m_Name = name;

            m_MasterType = masterType;
            m_Semantics = fileSemantics;

            m_DepotPath = depotPath;
            m_Version = version;
            m_KeyVersion = keyVersion;
        }

        internal PendingFileContextKey GetKey()
        {
            return new(m_DepotPath, m_Version.GetValueOrDefault(0), m_KeyVersion);
        }

        public static StoreFileClassifier Classify(string name)
        {
            int lastHash = name.LastIndexOf('#');

            if (lastHash == -1)
            {
                // No path - version separator - junk
                return new StoreFileClassifier(name, StoreFileMasterType.UnclassifiedFile);
            }

            ReadOnlySpan<char> suffix = name.AsSpan().Slice(lastHash + 1);
            int lastDot = suffix.LastIndexOf('.');

            if (lastDot == -1)
            {
                // No extended type separator -> monolith file
                if (ulong.TryParse(suffix, out ulong revision) == false)
                {
                    return new StoreFileClassifier(name, StoreFileMasterType.UnclassifiedFile);
                }

                return new StoreFileClassifier(name, StoreFileMasterType.Plain, StoreFileSemantics.Monolith, name.Substring(0, lastHash), revision);
            }

            ReadOnlySpan<char> typeSuffix = suffix.Slice(lastDot + 1);
            ReadOnlySpan<char> versionSuffix = suffix.Slice(0, lastDot);

            if (typeSuffix.Equals("idx", StringComparison.Ordinal))
            {
                return ClassifyFromRevision(name, name.Substring(0, lastHash), versionSuffix, StoreFileSemantics.Index);
            }
            else if (typeSuffix.Equals("frag", StringComparison.Ordinal))
            {
                return ClassifyFromRevision(name, name.Substring(0, lastHash), versionSuffix, StoreFileSemantics.Content);
            }
            else if (typeSuffix.Equals("tmp", StringComparison.Ordinal))
            {
                return ClassifyFromRevision(name, name.Substring(0, lastHash), versionSuffix, StoreFileSemantics.Temp);
            }

            return ClassifyFromRevision(name, name.Substring(0, lastHash), suffix, StoreFileSemantics.Monolith);
        }

        private static StoreFileClassifier ClassifyFromRevision(string name, ReadOnlySpan<char> depotPath, ReadOnlySpan<char> versionSuffix, StoreFileSemantics semantics)
        {
            int dot = versionSuffix.LastIndexOf('.');

            if (dot == -1)
            {
                // Assuming the whole string is revision number
                if (ulong.TryParse(versionSuffix, out ulong plainRevision) == false)
                {
                    return new(name, StoreFileMasterType.UnclassifiedFile, StoreFileSemantics.None);
                }

                return new(name, semantics == StoreFileSemantics.Temp ? StoreFileMasterType.TempFile : StoreFileMasterType.Plain, semantics, depotPath.ToString(), plainRevision);
            }

            ReadOnlySpan<char> leadVersion = versionSuffix.Slice(0, dot);
            ReadOnlySpan<char> trailVersion = versionSuffix.Slice(dot + 1);

            if ((ulong.TryParse(leadVersion, out ulong _) == false) || ulong.TryParse(trailVersion, out ulong _) == false)
            {
                return new(name, StoreFileMasterType.UnclassifiedFile, StoreFileSemantics.None);
            }

            return new(name, semantics == StoreFileSemantics.Temp ? StoreFileMasterType.TempFile : StoreFileMasterType.Keyed, semantics, depotPath.ToString(), null, versionSuffix.ToString());
        }
    }

    internal enum StoreFileMasterType
    {
        Plain,
        Keyed,
        TempFile,
        UnclassifiedFile
    }
    internal enum StoreFileSemantics
    {
        None,
        Content,
        Index,
        Monolith,
        Temp
    }

    internal struct PendingFileContextKey : IEquatable<PendingFileContextKey>
    {
        private string m_DepotPath;
        private ulong m_FileRevision;

        // TODO: Clean this up - I probably should maintain single longer string rather than this nag.
        /// <summary>
        /// 
        /// </summary>
        private string? m_LbrVersion;

        public PendingFileContextKey(string depotPath, ulong fileRevision, string? lbrVersion = null)
        {
            m_DepotPath = depotPath;
            m_FileRevision = fileRevision;
            m_LbrVersion = lbrVersion;
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            if (obj is not PendingFileContextKey key)
            {
                return false;
            }

            return Equals(key);
        }
        public override int GetHashCode()
        {
            return HashCode.Combine(m_DepotPath, m_FileRevision, m_LbrVersion);
        }
        public bool Equals(PendingFileContextKey other)
        {
            if (m_FileRevision != other.m_FileRevision)
            {
                return false;
            }

            if (m_DepotPath != other.m_DepotPath)
            {
                return false;
            }

            if (m_LbrVersion != other.m_LbrVersion)
            {
                return false;
            }

            return true;
        }
    }
}