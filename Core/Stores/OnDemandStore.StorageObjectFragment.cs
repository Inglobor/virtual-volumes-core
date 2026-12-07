using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using System.Diagnostics;
using System.Runtime.InteropServices;

using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;
using WW.VV.Core.APIs;

namespace WW.VV.Core.Stores;

public partial class OnDemandStore
{
    class StorageObjectFragment : IDisposable
    {
        public enum InternalState
        {
            New,
            HandleInitPending,
            HandleInitFailed,
            HandleResolved,
            HandleResolved_NoFile,
            Terminating // TODO?
        };

        private long m_RefCount;


        // TODO: Thread safety
        private SafeFileHandle m_FileHandle;
        private ManualResetEventSlim m_InitEvent = new(false);
        private ulong m_Identifier;

        private InternalState m_State = InternalState.New;
        private bool disposedValue;

        public ulong ID => m_Identifier;

        private static int s_NextID = 1;
        private volatile int m_UID = 0;
 
        public StorageObjectFragment(ulong identifier)
        {
            this.m_Identifier = identifier;

            m_UID = Interlocked.Increment(ref s_NextID);
            m_LastUsed = DateTime.UtcNow;
        }

        public enum TryInitResult
        {
            Initialize,
            WaitForInitialize,
            Skip
        }

        public TryInitResult TryBeginInitializingHandle()
        {
            lock (this)
            {
                if (m_State == InternalState.HandleInitPending)
                {
                    return TryInitResult.WaitForInitialize;
                }

                if ((m_State == InternalState.New) || (m_State == InternalState.HandleInitFailed))
                {
                    m_State = InternalState.HandleInitPending;

                    return TryInitResult.Initialize;
                }

                return TryInitResult.Skip;
            }
        }

        internal void AddRef()
        {
            Interlocked.Increment(ref m_RefCount);
        }

        internal void ReleaseRef()
        {
            lock (this)
            {
                m_LastUsed = DateTime.UtcNow;
            }
            
            Interlocked.Decrement(ref m_RefCount);
        }

        internal long GetRefs()
        {
            return Interlocked.Read(ref m_RefCount);
        }

        internal bool IsValid(out string debugString)
        {
            lock (this)
            {
                if (m_FileHandle.IsInvalid)
                {
                    debugString = $"ID {ID}, disposed: {disposedValue}, handle: {m_FileHandle.DangerousGetHandle()}, refs: {m_RefCount}, state {m_State}, TID {Environment.CurrentManagedThreadId}, UID {m_UID}";

                    return false;
                }

                debugString = string.Empty;

                return true;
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

        internal bool TryInitializeHandle(string path, bool creating, ILogger logger)
        {
            try
            {
                // TODO: I should be sparse-allocating for the full fragment size here
                IntPtr existingFileHandle;
                SafeFileHandle? sfh = null;

                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    existingFileHandle = NativeMethods.CreateFile(path, NativeMethods.EFileAccess.GenericRead | NativeMethods.EFileAccess.GenericWrite | NativeMethods.EFileAccess.Delete, NativeMethods.EFileShare.Read | NativeMethods.EFileShare.Write | NativeMethods.EFileShare.Delete, IntPtr.Zero, creating ? NativeMethods.ECreationDisposition.OpenAlways : NativeMethods.ECreationDisposition.OpenExisting, NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                }
                else
                {
                    // TODO: Clean this up
                    sfh = File.OpenHandle(Platform_CanonicalizePath(path), creating ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, FileOptions.None);
                    existingFileHandle = sfh.DangerousGetHandle();
                }

                bool invalid = (existingFileHandle.ToInt64() == 0) || (existingFileHandle.ToInt64() == -1);
                int lastError = Marshal.GetLastWin32Error();

                logger.LogTrace("Opening storage object fragment {Object}: invalid: {Invalid}: last error: {Error}: creating: {CreateFlag}. Handle is {Handle}, TID {TID}, UID {UID}", path, invalid, lastError, creating, existingFileHandle, Environment.CurrentManagedThreadId, m_UID);

                if (invalid)
                {
                    if (lastError == 2 || lastError == 3)
                    {
                        lock (this)
                        {
                            // TODO: Invalid?
                            m_FileHandle = new SafeFileHandle();
                            m_State = InternalState.HandleResolved_NoFile;
                        }

                        return true;
                    }
                    else
                    {
                        lock (this)
                        {
                            // TODO: Invalid?
                            m_FileHandle = new SafeFileHandle();
                            m_State = InternalState.HandleInitFailed;
                        }

                        return false;
                    }
                }

                lock (this)
                {
                    m_FileHandle = sfh ?? new SafeFileHandle(existingFileHandle, true);
                    m_State = InternalState.HandleResolved;
                }

                return true;
            }
            catch (FileNotFoundException)
            {
                lock (this)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();
                    m_State = InternalState.HandleResolved_NoFile;
                }

                return true;
            }
            catch (DirectoryNotFoundException)
            {
                lock (this)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();
                    m_State = InternalState.HandleResolved_NoFile;
                }

                return true;
            }
            catch (Exception)
            {
                lock (this)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();
                    m_State = InternalState.HandleInitFailed;
                }

                return false;
            }
            finally
            {
                m_InitEvent.Set();
            }
        }

        internal void WaitForHandle()
        {
            m_InitEvent.Wait();
        }

        internal bool WriteBlock(Span<byte> buffer, ulong offset, uint length, out SystemErrorCode errorCode, FileStorageFragment fragment, ILogger logger)
        {
            // TODO: Fragment should be part of the context definition...
            var span = buffer;

            Debug.Assert(offset >= fragment.StartOffset);
            Debug.Assert(offset + CacheBlock.FixedSize <= fragment.EndOffset);
            Debug.Assert(span.Length == length);

            ulong localOffset = offset - fragment.StartOffset;

            logger.LogTrace("Storage fragment: writing to fragment: {Fragment}, offset {Offset}, length {Length}", ID.ToString("x"), localOffset, span.Length);

            // TODO: Error handling
            RandomAccess.Write(m_FileHandle, span, (long)localOffset);

            errorCode = SystemErrorCode.Success;

            return true;
        }

        internal bool ReadBlock(FileStorageFragment fragment, Span<byte> buffer, ulong offset, uint length, out SystemErrorCode errorCode, out uint bytesRead)
        {
            // TODO: Fragment should be part of the context definition...
            var span = buffer;

            Debug.Assert(offset >= fragment.StartOffset);
            Debug.Assert(offset + CacheBlock.FixedSize <= fragment.EndOffset);

            ulong localOffset = offset - fragment.StartOffset;

            // TODO: Error handling
            bytesRead = (uint)RandomAccess.Read(m_FileHandle, span, (long)localOffset);
            errorCode = SystemErrorCode.Success;

            return true;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_FileHandle.Dispose();
                    m_InitEvent.Dispose();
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

        internal void Invalidate()
        {
            while (Interlocked.Read(ref m_RefCount) != 1)
            {
                Thread.Yield();
            }

            // TODO: This is rubbish of course
            lock (this)
            {
                m_State = InternalState.Terminating;

                m_FileHandle.Dispose();
                m_FileHandle = new();

                m_InitEvent.Reset();

                m_State = InternalState.New;
            }
        }

        private static TimeSpan s_ExpirySpan = TimeSpan.FromSeconds(30);
        private DateTime m_LastUsed;

        internal bool IsExpired()
        {
            lock (this)
            {
                return (m_LastUsed + s_ExpirySpan < DateTime.UtcNow);
            }
        }
    }
}
