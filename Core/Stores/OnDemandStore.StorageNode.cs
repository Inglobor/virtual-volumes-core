using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using System;
using System.Data;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

using WW.Common.IO;
using WW.VV.Common.OpSync.Generic2;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Core.Stores;

public partial class OnDemandStore
{
    private class StorageNode: IDisposable
    {
        /// <summary>
        /// Store owning this object.
        /// </summary>
        public OnDemandStore Manager { get; init; }

        private Dictionary<ulong, StorageNode>? m_SubNodes;
        private readonly Dictionary<ulong, StorageObject>? m_Lookup = new();

        private string m_NodePath;
        private uint m_Depth;
        private const uint MaxDepth = 2;

        public uint Depth => m_Depth;

        public string FullPath => Path.Combine(Manager.RootPath, m_NodePath);

        public ulong ID { get; init; }

        public StorageNode(OnDemandStore manager, string path, StorageNode? parent)
        {
            Manager = manager;
            m_NodePath = path;
            m_Depth = (parent == null) ? 0 : parent.Depth + 1;

            // m_FileHandle = Manager.Create
#warning Move the path handling and prep to manager and have it _ensure_ those exist (including cache)

            // TODO: Sparse file, possibly
            // m_BaseFileHandle = File.OpenHandle(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);

            if (m_Depth < MaxDepth)
            {
                m_SubNodes = new();
            }
            else
            {
                m_Lookup = new();
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            //            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    // m_BaseFileHandle.Dispose();

                    if (m_SubNodes != null)
                    {
                        foreach (var f in m_SubNodes)
                        {
                            f.Value.Dispose();
                        }
                    }

                    if (m_Lookup != null)
                    {
                        foreach (var f in m_Lookup)
                        {
                            f.Value.Dispose();
                        }
                    }
                }
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~InFrameLayerContext()
        // {
        //     // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //     Dispose(disposing: false);
        // }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
        private string GetFragmentFilePath(ulong identifier)
        {
            return Path.Combine(Manager.RootPath, new UInt128(ID, identifier).ToString("x"));
        }

        internal static void Delete(OnDemandStore manager, ulong contentID, ILogger logger)
        {
            // TODO I should register? those removals somewhere..
            string fileID = contentID.ToString("x");

            logger.LogTrace("Deleting storage object {Object}", fileID);

            // HACK :D
            var candidates = Directory.EnumerateFiles(manager.RootPath, $"{fileID}00000000*");

            foreach (var candidate in candidates)
            {
                string justName = Path.GetFileNameWithoutExtension(candidate);

                if (justName.Length == 16 + fileID.Length)
                {
                    logger.LogTrace("\tWhen deleting storage object {Object}: deleting file {File}", fileID, candidate);

                    File.Delete(candidate);
                }
            }

            //string filePath = Path.Combine(manager.RootPath, contentID.ToString());

            //if (File.Exists(filePath))
            //{
            //    File.Delete(filePath);
            //}
        }

        private object GetFragmentLookupLock()
        {
            return this;
        }

        private const ulong BaseMask = 0xff;

        internal IStorageObject GetStorageObject(IoRequestContext context, ulong contentID)
        {
            EnsurePathIsInitialized(context);

            if (Depth >= MaxDepth)
            {
                // Just look for the file here using the full ID
                lock (GetLockObject())
                {
                    StorageObject storageObject;

                    if (m_Lookup.TryGetValue(contentID, out storageObject!) == false)
                    {
                        storageObject = m_Lookup[contentID] = new StorageObject(this, contentID);
                    }

                    return storageObject;
                }
            }
            else
            {
                // Go deeper
                // Determine local prefix of the node
                ulong localID = (contentID >> (int) (8 * Depth)) & BaseMask;
                StorageNode storageNode;

                lock (GetLockObject())
                {
                    if (m_SubNodes.TryGetValue(localID, out storageNode) == false)
                    {
                        storageNode = m_SubNodes[localID] = new StorageNode(Manager, Path.Combine(FullPath, localID.ToString("x")), this);
                    }
                }

                return storageNode.GetStorageObject(context, contentID);
            }
        }

        enum InitializationState
        {
            NotInitialized,
            Initializing,
            Initialized
        }

        private InitializationState m_InitializationState;
        private ControlContext<object>? m_InitializationWaitHandle;

        private object GetLockObject()
        {
            return this;
        }

        private void EnsurePathIsInitialized(IoRequestContext context)
        {
            ControlContext<object> handle = context.GenericControlContext;

            handle.OnAcquired();

            try
            {
                bool waiting;

                lock (GetLockObject())
                {
                    if (m_InitializationState == InitializationState.Initialized)
                    {
                        return;
                    }

                    if (m_InitializationState == InitializationState.Initializing)
                    {
                        waiting = true;
                        m_InitializationWaitHandle.RegisterForWait(handle);
                    }
                    else
                    {
                        m_InitializationState = InitializationState.Initializing;
                        waiting = false;
                        m_InitializationWaitHandle = handle;
                    }
                }

                if (waiting)
                {
                    handle.Wait();
                }
                else
                {
                    try
                    {
                        Directory.CreateDirectory(FullPath);

                        lock (GetLockObject())
                        {
                            m_InitializationState = InitializationState.Initialized;
                            m_InitializationWaitHandle = null;
                        }

                        handle.Complete();
                    }
                    catch (Exception)
                    {
                        lock (GetLockObject())
                        {
                            m_InitializationState = InitializationState.NotInitialized;
                            m_InitializationWaitHandle = null;
                        }

                        handle.Complete();

                        throw;
                    }
                }
            }
            finally
            {
                handle.OnReleased();
            }
        }

        internal FragmentMoveResult MoveFragmentByHandle(IoRequestContext context, SafeFileHandle handle, UInt128 fragmentID, string originPath, ILogger logger)
        {
            ulong contentID = (ulong)(fragmentID >> 64);

            EnsurePathIsInitialized(context);

            if (Depth >= MaxDepth)
            {
                // Just look for the file here using the full ID
                StorageObject storageObject;

                lock (GetLockObject())
                {
                    if (m_Lookup.TryGetValue(contentID, out storageObject!) == false)
                    {
                        storageObject = m_Lookup[contentID] = new StorageObject(this, contentID);
                    }
                }

                return storageObject.MoveFragmentByHandle(handle, (ulong) (fragmentID & ulong.MaxValue), originPath, logger);
            }
            else
            {
                // Go deeper
                // Determine local prefix of the node
                ulong localID = (contentID >> (int)(8 * Depth)) & BaseMask;
                StorageNode storageNode;

                lock (GetLockObject())
                {
                    if (m_SubNodes.TryGetValue(localID, out storageNode) == false)
                    {
                        storageNode = m_SubNodes[localID] = new StorageNode(Manager, Path.Combine(FullPath, localID.ToString("x")), this);
                    }
                }

                return storageNode.MoveFragmentByHandle(context, handle, fragmentID, originPath, logger);
            }
        }

        internal bool DestroyStorageObject(IoRequestContext context, ulong contentID, ILogger logger)
        {
            // TODO: Here I would not need to do create-if-not-there but just open-only-if
            EnsurePathIsInitialized(context);

            if (Depth >= MaxDepth)
            {
                // Just look for the file here using the full ID
                StorageObject storageObject;

                lock (GetLockObject())
                {
                    m_Lookup.Remove(contentID, out storageObject!);
                }

                if (storageObject != null)
                {
                    storageObject.Dispose();
                }

                try
                {
                    StorageObject.Delete(this, contentID, logger);
                }
                catch (FileNotFoundException)
                {
                    // TODO Log this?

                    return true;
                }
                catch (Exception)
                {
                    // TODO Log this

                    return false;
                }

                return true;
            }
            else
            {
                // Go deeper
                // Determine local prefix of the node
                ulong localID = (contentID >> (int)(8 * Depth)) & BaseMask;
                StorageNode storageNode;

                lock (GetLockObject())
                {
                    if (m_SubNodes.TryGetValue(localID, out storageNode) == false)
                    {
                        storageNode = m_SubNodes[localID] = new StorageNode(Manager, Path.Combine(FullPath, localID.ToString("x")), this);
                    }
                }

                return storageNode.DestroyStorageObject(context, contentID, logger);
            }
        }

        internal void DoMaintenance()
        {
            if (Depth >= MaxDepth)
            {
                // Just look for the file here using the full ID
                StorageObject[]? storageObjects;

                lock (GetLockObject())
                {
                    storageObjects = m_Lookup?.Values.ToArray();
                }

                if (storageObjects != null)
                {
                    foreach (var storageObject in storageObjects)
                    {
                        storageObject.DoMaintenance();
                    }
                }
            }
            else
            {
                StorageNode[]? storageNodes;

                lock (GetLockObject())
                {
                    storageNodes = m_SubNodes?.Values.ToArray();
                }

                if (storageNodes != null)
                {
                    foreach (var storageNode in storageNodes)
                    {
                        storageNode.DoMaintenance();
                    }
                }
            }
        }
    }
}
