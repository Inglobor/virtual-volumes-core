using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using System;
using System.Data;
using System.Runtime.InteropServices;

using WW.Common.IO;
using WW.VV.Common.Native.Linux;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Core.APIs;

using static System.Runtime.InteropServices.JavaScript.JSType;

namespace WW.VV.Core.Stores;

public partial class OnDemandStore
{
    private class StorageObject : IStorageObject
    {
        /// <summary>
        /// Store owning this object.
        /// </summary>
        public StorageNode Manager { get; init; }

        /// <summary>
        /// Handle of the first file block.
        /// </summary>
        // private readonly SafeFileHandle m_BaseFileHandle;

        private readonly Dictionary<ulong, StorageObjectFragment> m_Fragments = new();

        // private string FilePath => Manager.GetStorageFragmentPath(ID, 0);

        public ulong ID { get; init; }

#if VV_CORE_FILE_STORAGE_HISTORY
        private List<string> m_DbgIoHistory = new();
#endif
        public StorageObject(StorageNode manager, ulong id)
        {
            Manager = manager;

            ID = id;

            // m_FileHandle = Manager.Create
#warning Move the path handling and prep to manager and have it _ensure_ those exist (including cache)

            // TODO: Sparse file, possibly
            // m_BaseFileHandle = File.OpenHandle(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
        }

        protected virtual void Dispose(bool disposing)
        {
            //            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    // m_BaseFileHandle.Dispose();

                    if (m_Fragments != null)
                    {
                        foreach (var f in m_Fragments.Values)
                        {
                            f.Dispose();
                        }
                    }
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                //              disposedValue = true;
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

        private void DbgAddHistory(string info)
        {
#warning TODO: Even with this ifdef the whole thing is extremely expensive on short term allocations
#if VV_CORE_FILE_STORAGE_HISTORY
            lock (m_DbgIoHistory)
            {
                m_DbgIoHistory.Add(info);
            }
#endif
        }

        public bool Read(Span<byte> buffer, ulong readOffset, uint readLength, out uint bytesRead, out SystemErrorCode errorCode, ILogger? logger = null)
        {
            // Separate writes to fragment boundaries
            uint lengthRemaining = readLength;
            ulong currentOffset = readOffset;

            bytesRead = 0;
            errorCode = SystemErrorCode.Success;

            while (lengthRemaining > 0)
            {
                FileStorageFragment fragment = GetFragmentForOffset(ID, currentOffset);
                ulong currentReadEnd = fragment.EndOffset;

                currentReadEnd = Math.Min(currentReadEnd, readOffset + (ulong)buffer.Length);

                ulong currentReadLength = currentReadEnd - currentOffset;

                if (SubRead(buffer.Slice((int)(currentOffset - readOffset), (int)currentReadLength), currentOffset, (uint)currentReadLength, out uint subBytesRead, out errorCode, logger) == false)
                {
                    return false;
                }

                bytesRead += subBytesRead;
                lengthRemaining -= (uint)currentReadLength;
                currentOffset = currentReadEnd;
            }

            return true;
        }

        private bool SubRead(Span<byte> buffer, ulong readOffset, uint readLength, out uint bytesRead, out SystemErrorCode errorCode, ILogger? logger = null)
        {
            FileStorageFragment fragment = GetFragmentForOffset(ID, readOffset);

            // Go to fragment based on offset
            StorageObjectFragment? fContext;
            StorageObjectFragment.TryInitResult tryInitializeHandle;

            lock (GetFragmentLookupLock())
            {
                if (m_Fragments.TryGetValue(fragment.FragmentId, out fContext) == false)
                {
                    // Fragment not created yet
                    m_Fragments[fragment.FragmentId] = fContext = new StorageObjectFragment(fragment.FragmentId);
                }

                tryInitializeHandle = fContext.TryBeginInitializingHandle();
                fContext.AddRef();
            }

            try
            {
                bytesRead = 0;
                //errorCode = SystemErrorCode.WriteFault;

                if (tryInitializeHandle == StorageObjectFragment.TryInitResult.Initialize)
                {
                    bool initAttemptResult = fContext.TryInitializeHandle(GetFragmentFilePath(fragment.FragmentId), false, logger);

                    if (initAttemptResult == false)
                    {
                        logger?.LogError("Read (base): could not init handle for object {Object}", fragment.FragmentId.ToString("x"));

                        errorCode = SystemErrorCode.ReadFault;

                        return false;
                    }
                }
                else if (tryInitializeHandle == StorageObjectFragment.TryInitResult.WaitForInitialize)
                {
                    fContext.WaitForHandle();
                }

                if (fContext.IsValid(out string debugString) == false)
                {
                    logger?.LogWarning("Read (base): could not find fragment {Object} (handle is invalid); debug info: {Debug}; try init: {TryInit}", new UInt128(ID, fragment.FragmentId).ToString("x"), debugString, tryInitializeHandle);

                    errorCode = SystemErrorCode.ReadFault;

                    return false;
                }

                return fContext.ReadBlock(fragment, buffer, readOffset, readLength, out errorCode, out bytesRead);
            }
            finally
            {
                fContext.ReleaseRef();
            }
            //}
            //else
            //{
            //    try
            //    {
            //        DbgAddHistory($"{DateTime.UtcNow}:R:{readOffset}+{readLength}...");

            //        bytesRead = (uint)RandomAccess.Read(m_BaseFileHandle, buffer, (long)readOffset);

            //        int lastError = System.Runtime.InteropServices.Marshal.GetLastWin32Error();

            //        DbgAddHistory($"{DateTime.UtcNow}:R:{readOffset}+{readLength}:{bytesRead}<{lastError}");

            //        if (lastError == (int)SystemErrorCode.HandleEOF)
            //        {
            //            logger?.LogError("StorageObject.Read: hit EOF when reading: '{Error}', read offset: {ReadOffset}, bytes read: {BytesRead}. Source: {Path}\r\n{Info}", lastError, readOffset, bytesRead, this.FilePath, DbgGetHistoryAsString());
            //            errorCode = SystemErrorCode.HandleEOF;

            //            return false;
            //        }

            //        errorCode = SystemErrorCode.Success;

            //        return true;
            //    }
            //    catch (Exception error)
            //    {
            //        logger?.LogError("StorageObject.Read: exception when reading: {Error}", error);
            //        DbgAddHistory($"{DateTime.UtcNow}:R:{readOffset}+{readLength}:X:{error}");

            //        if (error is not IOException)
            //        {
            //            Debug.Assert(false, error.Message);
            //        }

            //        errorCode = SystemErrorCode.InvalidFunction;
            //        bytesRead = 0;

            //        return false;
            //    }
            //}
        }

        private string DbgGetHistoryAsString()
        {
#if VV_CORE_FILE_STORAGE_HISTORY
            lock (m_DbgIoHistory)
            {
                return string.Join(Environment.NewLine, m_DbgIoHistory);
            }
#else
            return string.Empty;
#endif
        }

        private string GetFragmentFilePath(ulong identifier)
        {
            return Path.Combine(Manager.FullPath, new UInt128(ID, identifier).ToString("x"));
        }

        public bool Write(Span<byte> buffer, ulong offset, uint length, out SystemErrorCode errorCode, ILogger logger)
        {
            // Separate writes to fragment boundaries
            uint lengthRemaining = length;
            ulong currentOffset = offset;

            errorCode = SystemErrorCode.Success;

            while (lengthRemaining > 0)
            {
                FileStorageFragment fragment = GetFragmentForOffset(ID, currentOffset);
                ulong currentReadEnd = fragment.EndOffset;

                currentReadEnd = Math.Min(currentReadEnd, offset + length);

                ulong currentReadLength = currentReadEnd - currentOffset;

                if (SubWrite(buffer.Slice((int)(currentOffset - offset), (int)currentReadLength), currentOffset, (uint)currentReadLength, out errorCode, logger) == false)
                {
                    return false;
                }

                lengthRemaining -= (uint)currentReadLength;
                currentOffset = currentReadEnd;
            }

            return true;
        }

        private bool SubWrite(Span<byte> buffer, ulong offset, uint length, out SystemErrorCode errorCode, ILogger logger)
        {
            FileStorageFragment fragment = GetFragmentForOffset(ID, offset);
            bool isZero = (StorageHelpers.Dbg_CheckIsNonZero(buffer) == false);

            // Go to fragment based on offset
            StorageObjectFragment? fContext;
            StorageObjectFragment.TryInitResult tryInitializeHandle;

            lock (GetFragmentLookupLock())
            {
                if (m_Fragments.TryGetValue(fragment.FragmentId, out fContext) == false)
                {
                    // Fragment not created yet
                    m_Fragments[fragment.FragmentId] = fContext = new StorageObjectFragment(fragment.FragmentId);
                }

                tryInitializeHandle = fContext.TryBeginInitializingHandle();
                fContext.AddRef();
            }

            try
            {
                if (tryInitializeHandle == StorageObjectFragment.TryInitResult.Initialize)
                {
                    bool initAttemptResult = fContext.TryInitializeHandle(GetFragmentFilePath(fragment.FragmentId), true, logger);

                    if (initAttemptResult == false)
                    {
                        // m_Owner.Logger.LogError("Could not init handle for object {Object}", identifier);
                        errorCode = SystemErrorCode.WriteFault;

                        return false;
                    }
                }
                else if (tryInitializeHandle == StorageObjectFragment.TryInitResult.WaitForInitialize)
                {
                    fContext.WaitForHandle();
                }

                if (fContext.IsValid(out string debugString) == false)
                {
                    // m_Owner.Logger.LogWarning("Could not find fragment {Object}. Moved?", identifier);
                    // logger
                    logger.LogTrace("Storage: NOT writing to fragment: {Fragment}, offset {Offset}, length {Length} (buffer: {BufLength}). Is zero: {Zero}: handle is not valid. Debug: {Debug}", new UInt128(ID, fragment.FragmentId).ToString("x"), offset, length, buffer.Length, isZero, debugString);

                    errorCode = SystemErrorCode.WriteFault;

                    return false;
                }

                logger.LogTrace("Storage: writing to fragment: {Fragment}, offset {Offset}, length {Length} (buffer: {BufLength}). Is zero: {Zero}", new UInt128(ID, fragment.FragmentId).ToString("x"), offset, length, buffer.Length, isZero);

                return fContext.WriteBlock(buffer, offset, length, out errorCode, fragment, logger);
            }
            finally
            {
                fContext.ReleaseRef();
            }
            //}
            //else
            //{
            //    //if (StorageHelpers.Dbg_CheckIsNonZero(buffer) == false)
            //    {
            //        //Manager.Logger.LogInformation("Storage: writing '{Bytes}' from offset '{Offset}' to file '{Path}': non-zero: {IsNonZero}", buffer.Length, writeOffset, m_FilePath, StorageHelpers.Dbg_CheckIsNonZero(buffer));
            //    }

            //    DbgAddHistory($"{DateTime.UtcNow}:W:{offset}+{length}...");

            //    try
            //    {
            //        logger.LogTrace("Storage: writing to handle: {ID}, offset {Offset}, length {Length} (buffer: {BufLength}). Is zero: {Zero}", new UInt128(ID, 0).ToString("x"), offset, length, buffer.Length, isZero);

            //        RandomAccess.Write(m_BaseFileHandle, buffer, (long) offset);
            //        errorCode = SystemErrorCode.Success;

            //        DbgAddHistory($"{DateTime.UtcNow}:W:{offset}+{length}!");

            //        return true;
            //    }
            //    catch (Exception error)
            //    {
            //        Debug.Assert(false, error.Message);

            //        errorCode = SystemErrorCode.InvalidFunction;

            //        DbgAddHistory($"{DateTime.UtcNow}:W:{offset}+{length}:X:{error}");

            //        return false;
            //    }
            //}
        }

        public void ReserveLength(ulong maxOffset)
        {
            return;

            //if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            //{
            //    try
            //    {
            //        DbgAddHistory($"{DateTime.UtcNow}:L:{maxOffset}...");

            //        // TODO: Error handling?
            //        long currentLength = RandomAccess.GetLength(m_BaseFileHandle);

            //        if ((ulong)currentLength + 4096 >= maxOffset)
            //        {
            //            // TODO: Proper align - using 4k here since file size may/may not be? jagged
            //            DbgAddHistory($"{DateTime.UtcNow}:L:{maxOffset}@");

            //            return;
            //        }

            //        RandomAccess.SetLength(m_BaseFileHandle, (long)maxOffset);

            //        DbgAddHistory($"{DateTime.UtcNow}:L:{maxOffset}?");
            //    }
            //    catch (Exception error)
            //    {
            //        DbgAddHistory($"{DateTime.UtcNow}:L:{maxOffset}:X:{error}!");
            //    }
            //}
            //else
            //{
            //    // TODO: Other platforms?
            //}
        }

        enum MoveMethod : uint
        {
            Begin = 0,
            current = 1,
            End = 2
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEndOfFile(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFilePointerEx(IntPtr handle, long distance, out long newOffset, uint method);

        internal static void Delete(StorageNode manager, ulong contentID, ILogger logger)
        {
            // TODO I should register? those removals somewhere..
            string fileID = contentID.ToString("x");

            logger.LogTrace("Deleting storage object {Object}", fileID);

            // HACK :D
            var candidates = Directory.EnumerateFiles(manager.FullPath, $"{fileID}00000000*");

            foreach (var candidate in candidates)
            {
                string justName = Path.GetFileNameWithoutExtension(candidate);

                if (justName.Length == 16 + fileID.Length)
                {
                    logger.LogTrace("\tWhen deleting storage object {Object}: deleting file {File}", fileID, candidate);

                    File.Delete(candidate);
                }
            }
        }

        private FileStorageFragment GetFragmentForOffset(ulong fileId, ulong offset)
        {
            FileStorageFragment? fragment = FileBlockLocator.GetFragmentForOffset(offset);

            return fragment ?? FileStorageFragment.Zero;

            // return new(fileId, fragment.Value.FragmentId);
        }

        private object GetFragmentLookupLock()
        {
            return this;
        }

        internal void PrepareForFragmentFile(ulong id, ILogger logger)
        {
            StorageObjectFragment? fContext;

            lock (GetFragmentLookupLock())
            {
                if ((m_Fragments == null) || (m_Fragments.TryGetValue(id, out fContext) == false))
                {
                    // Fragment not created yet
                    logger.LogTrace("PrepareForFragmentFile: {Fragment} not found", new UInt128(ID, id).ToString("x"));

                    return;
                }

                fContext.AddRef();
            }

            logger.LogTrace("PrepareForFragmentFile: {Fragment} found, invalidating", new UInt128(ID, id).ToString("x"));

            try
            {
                fContext.Invalidate();
            }
            finally
            {
                fContext.ReleaseRef();
            }
        }

        internal FragmentMoveResult MoveFragmentByHandle(SafeFileHandle handle, ulong fragmentID, string originPath, ILogger logger)
        {
            PrepareForFragmentFile(fragmentID, logger);

            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string path = GetFragmentFilePath(fragmentID);
                string fullPath = @"\\?\" + PathExt.CanonicalizePhysicalPath(path);

#warning TODO: Need to allocate the path buffer dynamically!!!
                NativeMethods2.FileInformation info = new();

                info.FILE_RENAME_INFO.ReplaceIfExists = true;
                info.FILE_RENAME_INFO.RootDirectory = IntPtr.Zero;
                info.FILE_RENAME_INFO.FileNameLength = (uint) (fullPath.Length * 2);
                info.FILE_RENAME_INFO.FileName = fullPath;

                bool xres = NativeMethods2.SetFileInformationByHandle(handle, NativeMethods2.FileInformationClass.FileRenameInfo, ref info, Marshal.SizeOf(info));
                int lastError = Marshal.GetLastWin32Error();

                if (xres == false)
                {
                    logger.LogError("Failed to move file by handle from '{Source}' to '{Target}': last error is {Error}", "???", fullPath, lastError);

                    bool fragmentExists = m_Fragments.TryGetValue(fragmentID, out StorageObjectFragment? fragment);

                    logger.LogError("Moved handle is '{Moved}', fragment {Id} exists: {Exists}, is valid: {Valid}", handle.DangerousGetHandle(), fragmentID, fragmentExists, fragment?.IsValid(out string _));

                    return FragmentMoveResult.Failed;
                }

                return FragmentMoveResult.Success;
            }
            else
            {
                string path = GetFragmentFilePath(fragmentID);
                string fullTargetPath = path;
                string fullSourcePath = Platform_CanonicalizePath(originPath);

                int retries = 0;

                while (retries++ < 2)
                {
                    if (PosixPInvoke.Rename(fullSourcePath, fullTargetPath, PosixPInvoke.RenameFlags.RENAME_NOREPLACE) == 0)
                    {
                        return FragmentMoveResult.Success;
                    }

                    int lastError = Marshal.GetLastSystemError();

                    if (lastError != (int) PosixPInvoke.IoResult.EEXIST)
                    { 
                        logger.LogError("Failed to move file from '{Source}' to '{Target}': last error is {Error}", fullSourcePath, fullTargetPath, lastError);

                        bool fragmentExists = m_Fragments.TryGetValue(fragmentID, out StorageObjectFragment? fragment);

                        logger.LogError("Moved handle is '{Moved}', fragment {Id} exists: {Exists}, is valid: {Valid}", handle.DangerousGetHandle(), fragmentID, fragmentExists, fragment?.IsValid(out string _));

                        return FragmentMoveResult.Failed;
                    }

                    if (retries <= 1)
                    {
                        logger.LogTrace("Failed to move file from '{Source}' to '{Target}': target exists -- this may be legit, deleting it", fullSourcePath, fullTargetPath);
                    }
                    else
                    {
                        logger.LogError("Failed to move file from '{Source}' to '{Target}': target exists upon retry, unexpected!", fullSourcePath, fullTargetPath);

                        return FragmentMoveResult.Failed;
                    }

                    if (PosixPInvoke.unlink(fullTargetPath) != 0)
                    {
                        logger.LogError("Failed to unlink file '{Target}' preventing a fragment move, last error is {Error}", fullTargetPath, Marshal.GetLastSystemError());

                        return FragmentMoveResult.Failed;
                    }
                }

                return FragmentMoveResult.Failed;
            }
        }

        // TODO: Clean this up
        public static string Platform_CanonicalizePath(string path)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string newPath = path.Replace('/', '\\');

                while (newPath.Contains(@"\\"))
                {
                    newPath = newPath.Replace(@"\\", "\\");
                }

                return newPath;
            }
            else
            {
                string newPath = path.Replace('\\', '/');

                while (newPath.Contains(@"//"))
                {
                    newPath = newPath.Replace(@"//", "/");
                }

                return newPath;
            }
        }

        internal void DoMaintenance()
        {
            lock (GetFragmentLookupLock())
            {
                List<StorageObjectFragment> fragmentsToRemove = [];

                foreach (var fragmentPair in m_Fragments)
                {
                    if ((fragmentPair.Value.GetRefs() == 0) && fragmentPair.Value.IsExpired())
                    {
                        fragmentsToRemove.Add(fragmentPair.Value);
                    }
                }

                foreach (var fragment in fragmentsToRemove)
                {
                    m_Fragments.Remove(fragment.ID);
                    fragment.Dispose();
                }
            }
        }
    }
}
