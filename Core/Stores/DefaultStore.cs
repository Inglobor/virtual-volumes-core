using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using WW.VV.Core.APIs;

namespace WW.VV.Core.Stores;

/// <summary>
/// Default implementation of the store, for dev/debug purposes.
/// </summary>
public class DefaultStore : ILocalStore, IDisposable
{
    private readonly object m_IoLock = new();
    private readonly string m_StoreRoot;

    public DefaultStore(string root)
    {
        m_StoreRoot = root;

        Directory.CreateDirectory(m_StoreRoot);
    }

    private string GetFilePath(ulong objectID, ulong offset)
    {
        return Path.Combine(m_StoreRoot, $"{objectID:x8}_{offset:x8}");
    }

    public bool Read(ulong objectID, Span<byte> buffer, ulong contentOffset, ulong requestedReadLength, out uint bytesRead)
    {
        lock (m_IoLock)
        {
            string file = GetFilePath(objectID, contentOffset);
            var info = new FileInfo(file);

            if ((info.Exists == false) || ((ulong)info.Length > requestedReadLength))
            {
                bytesRead = 0;

                return false;
            }

            using var stream = File.OpenRead(file);

            bytesRead = (uint)stream.Read(buffer[..(int)requestedReadLength]);
        }

        return true;
    }

    public bool Write(ulong objectID, Span<byte> payload, ulong contentOffset, ulong regionLength)
    {
        lock (m_IoLock)
        {
            string file = GetFilePath(objectID, contentOffset);
            using var stream = File.OpenWrite(file);

            stream.Write(payload);
        }

        return true;
    }

    public bool DestroyStorageObject(IoRequestContext context, ulong contentID)
    {
        return false;
    }
    public string GetStorageFragmentPath(UInt128 contentID)
    {
        throw new NotImplementedException();
    }

    public IStorageObject GetStorageObject(IoRequestContext context, ulong contentID)
    {
        return new StorageObject(this, contentID);
    }
    public void MoveFragmentByHandle(UInt128 contentID)
    {
    }


    public void Dispose()
    {
    }

    public FragmentMoveResult MoveFragmentByHandle(IoRequestContext context, SafeFileHandle handle, UInt128 contentID, string originPath)
    {
        throw new NotImplementedException();
    }

    class StorageObject : IStorageObject
    {
        public DefaultStore Manager { get; init; }

        public StorageObject(DefaultStore manager, ulong id)
        {
            Manager = manager;
            ID = id;
        }

        public ulong ID { get; init; }

        public void Dispose()
        {
            //throw new NotImplementedException();
        }

        public bool Read(Span<byte> buffer, ulong readOffset, uint readLength, out uint bytesRead, out SystemErrorCode errorCode, ILogger logger)
        {
            errorCode = SystemErrorCode.Success;

            return Manager.Read(ID, buffer, readOffset, readLength, out bytesRead);
        }

        public bool Write(Span<byte> buffer, ulong writeOffset, uint writeLength, out SystemErrorCode errorCode, ILogger logger)
        {
            errorCode = SystemErrorCode.Success;

            return Manager.Write(ID, buffer, writeOffset, writeLength);
        }

        public void ReserveLength(ulong maxOffset)
        {
            throw new NotImplementedException();
        }
    }

    public bool HasCapacityAvailable(IoRequestContext context)
    {
        return true;
    }

    public bool GetFreeDiskSpace(out ulong freeSpaceInBytes)
    {
        freeSpaceInBytes = ((ulong) 1024) * 1024 * 1024 * 1024;

        return true;
    }

    public void DoMaintenance()
    {
    }
}
