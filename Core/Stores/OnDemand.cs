using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Runtime.InteropServices;
using WW.Common.IO;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;

namespace WW.VV.Core.Stores;

public partial class OnDemandStore : ILocalStore, IDisposable
{
    private bool disposedValue;

    private readonly object m_Lock = new();
    private readonly StorageNode m_StorageRoot;

    public ILogger Logger { get; init; }

    public IStorageObject GetStorageObject(IoRequestContext context, ulong contentID)
    {
        return m_StorageRoot.GetStorageObject(context, contentID);
        //lock (m_Lock)
        //{
        //    StorageObject storageObject;

        //    if (m_Lookup.TryGetValue(contentID, out storageObject!) == false)
        //    {
        //        storageObject = m_Lookup[contentID] = new StorageObject(this, contentID);
        //    }

        //    return storageObject;
        //}
    }
    public string GetStorageFragmentPath(ulong contentID, ulong fragmentID)
    {
        return GetStorageFragmentPath(new UInt128(contentID, fragmentID));
    }
    public string GetStorageFragmentPath(UInt128 contentID)
    {
        return Path.Combine(RootPath, contentID.ToString("x"));
        // return m_StorageRoot.GetStorageFragmentPath(contentID);
    }
    public FragmentMoveResult MoveFragmentByHandle(IoRequestContext context, Microsoft.Win32.SafeHandles.SafeFileHandle handle, UInt128 contentID, string originPath)
    {
        return m_StorageRoot.MoveFragmentByHandle(context, handle, contentID, originPath, Logger);
    }

    public bool DestroyStorageObject(IoRequestContext context, ulong contentID)
    {
        return m_StorageRoot.DestroyStorageObject(context, contentID, Logger);
    }

    // TODO: I may need to perform some sort of maintenance periodically once there is handle caching and such things

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                // TODO: dispose managed state (managed objects)
                m_StorageRoot.Dispose();
            }

            // TODO: free unmanaged resources (unmanaged objects) and override finalizer
            // TODO: set large fields to null
            disposedValue = true;
        }
    }

    public void Dispose()
    {
        // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    private readonly string m_RootPath;

    public string RootPath => m_RootPath;

    private ulong m_VolumeFreeSpaceThreshold;

    public OnDemandStore(string rootPath, bool fromScratch = true, ILogger? logger = null, ulong? volumeFreeSpaceThreshold = null)
    {
        Logger = logger ?? NullLogger.Instance;
        m_RootPath = rootPath;
        m_VolumeFreeSpaceThreshold = volumeFreeSpaceThreshold.GetValueOrDefault(0);

        if (fromScratch && Directory.Exists(m_RootPath))
        {
            Directory.Delete(m_RootPath, true);

            if (Directory.Exists(m_RootPath))
            {
                throw new IOException($"Could not delete store root '{m_RootPath}'");
            }
        }

        m_StorageRoot = new StorageNode(this, Path.Combine(m_RootPath, "base"), null);

        //int firstSeparator = m_RootPath.IndexOf(Path.VolumeSeparatorChar);
        //string pathRoot = firstSeparator == -1 ? m_RootPath : m_RootPath.Substring(0, firstSeparator + 1);

        string? pathRoot = Path.GetPathRoot(m_RootPath);

        if (pathRoot == null)
        {
            throw new InvalidOperationException($"Path '{m_RootPath}' is not rooted");
        }

        m_HostDriveInfo = new(pathRoot);
    }

    public bool HasCapacityAvailable(IoRequestContext context)
    {
        ulong capacity = GetAvailableCapacity(false);

        return (capacity > 0);
    }

    private ulong GetAvailableCapacity(bool force)
    {
        if (GetFreeDiskSpaceInternal(false, out ulong freeSpaceInBytes) == false)
        {
            return 0;
        }

        return (freeSpaceInBytes > m_VolumeFreeSpaceThreshold ? freeSpaceInBytes - m_VolumeFreeSpaceThreshold : 0);
    }

    public bool GetFreeDiskSpace(out ulong freeSpaceInBytes)
    {
        freeSpaceInBytes = GetAvailableCapacity(true);

        return true;
    }

    public bool GetFreeDiskSpaceInternal(bool forceUpdate, out ulong freeSpaceInBytes)
    {
        // Get cached information if still useable OR query from host synchronously
        DateTime? now = forceUpdate ? null : DateTime.UtcNow;

        lock (m_FreeDiskSpaceInfoLock)
        {
            if ((forceUpdate == false) && (now < m_NextDiskSpaceRefresh))
            {
                freeSpaceInBytes = m_LastKnownFreeDiskSpace;

                return true;
            }
        }

        DateTime updateTime = now ?? DateTime.UtcNow;
        long availableSpace;

        try
        {
            availableSpace = m_HostDriveInfo.AvailableFreeSpace;
        }
        catch (Exception exception)
        {
            freeSpaceInBytes = 0;

            Logger.LogError("Failed to query available free disk space: {Error}", exception);

            return false;
        }

        lock (m_FreeDiskSpaceInfoLock)
        {
            m_LastKnownFreeDiskSpace = (ulong) Math.Max(0, availableSpace);
            m_NextDiskSpaceRefresh = updateTime + m_StandardDiskSpaceRefreshSpan;

            freeSpaceInBytes = m_LastKnownFreeDiskSpace;
        }

        return true;
    }

    public void DoMaintenance()
    {
        DateTime now = DateTime.UtcNow;
        bool checkDiskSpace = false;

        lock (m_FreeDiskSpaceInfoLock)
        {
            checkDiskSpace = (m_NextDiskSpaceRefresh <= now);
        }

        if (checkDiskSpace)
        {
            GetFreeDiskSpaceInternal(true, out _);
        }

        m_StorageRoot.DoMaintenance();
    }

    private DateTime m_NextDiskSpaceRefresh = DateTime.MinValue;
    private TimeSpan m_StandardDiskSpaceRefreshSpan = TimeSpan.FromSeconds(30);
    private ulong m_LastKnownFreeDiskSpace = 0;
    private object m_FreeDiskSpaceInfoLock = new();

    private readonly DriveInfo m_HostDriveInfo;
}
