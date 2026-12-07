using Grpc.Core.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Adapters.TFS.Native;

namespace WW.VV.Adapters.TFS
{
    /// <summary>
    /// Serves as interop object for communication with driver wrapper module - provides callback implementations for the wrapper module
    /// and performs translation between driver request handles and volume accessor objects.
    /// </summary>
    class DriverWrapperInteropProxy
    {
        private Session m_Session;
        private ILogger m_Logger = new NullLogger();

        public DriverWrapperInteropProxy(Session session)
        {
            m_Session = session;

            InitializeHandleContexts();
        }

        public uint HandleIrpMjCreate(ref InteropContext context, IntPtr path, uint creationDisposition, uint accessMode, uint shareMode, uint flagsAndAttributes, out uint createResult)
        {
            string realPath = Marshal.PtrToStringUni(path);

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCreate: [{context.IOContextID}] '{realPath}', 0x{creationDisposition.ToString("x")}, 0x{accessMode.ToString("x")}, 0x{shareMode.ToString("x")}, 0x{flagsAndAttributes.ToString("x")}");

            HandleContext handleContext = AcquireHandleContext();

            bool success = m_Session.Volume.HandleCreateRequest(ObjectPathEntry.FromString(realPath), (FSOCreationDisposition) creationDisposition, (FSOAccess) accessMode, (FSOShareMode) shareMode, (FSOAttributes) flagsAndAttributes, out NTStatus status, out FSOOpenResult openResult, out HandleWrapperBase handle);

            createResult = (uint) openResult;

            if (success && (handle != null))
            {
                context.AccessorKey = handleContext.Key;
                handleContext.HandleWrapper = handle;

                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCreate: [{context.IOContextID}] '{realPath}': allocated handle context #{handleContext.Key.ToString("x")}");
            }
            else
            {
                context.AccessorKey = 0;
                ReleaseHandleContext(handleContext);

                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCreate: failed, status '{status}'");
            }

            return (uint) status;
        }

        internal uint HandleIrpMjQueryInformation(ref InteropContext context, uint fileInformationClass, uint requestedLength, out uint minimumResponseLength, out uint responseLength, IntPtr responseData)
        {
            responseLength = 0;
            minimumResponseLength = 0;

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjQueryInformation: [{context.IOContextID}]: '{context.AccessorKey.ToString("x")}'");

            var getContextResult = GetHandleContextByKey(context.AccessorKey, out HandleContext handleContext);

            if (getContextResult != HandleContextQueryResult.Match)
            {
                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjQueryInformation: [{context.IOContextID}]: failed to find handle context #{handleContext.Key.ToString("x")}: {getContextResult}");

                return NTStatuses.STATUS_NOT_FOUND;
            }

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjQueryInformation: [{context.IOContextID}]: seen handle context #{handleContext.Key.ToString("x")}");

            return (uint) handleContext.HandleWrapper.QueryInformation((FileInformationClass) fileInformationClass, requestedLength, out minimumResponseLength, out responseLength, responseData);
        }
     
        internal uint HandleIrpMjDirectoryControl(ref InteropContext context, byte function, uint flags, uint fileInformationClass, IntPtr fileName, uint requestedLength, out uint minimumResponseLength, out uint responseLength, IntPtr responseData)
        {
            responseLength = 0;
            minimumResponseLength = 0;

            string realFileName = Marshal.PtrToStringUni(fileName);

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjDirectoryControl: [{context.IOContextID}]: '{context.AccessorKey.ToString("x")}'");

            var getContextResult = GetHandleContextByKey(context.AccessorKey, out HandleContext handleContext);

            if (getContextResult != HandleContextQueryResult.Match)
            {
                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjDirectoryControl: [{context.IOContextID}]: failed to find handle context #{handleContext.Key.ToString("x")}: {getContextResult}");

                return NTStatuses.STATUS_NOT_FOUND;
            }

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjDirectoryControl: [{context.IOContextID}]: seen handle context #{handleContext.Key.ToString("x")}");

            return (uint) handleContext.HandleWrapper.DirectoryControl(function, (FileInformationClass) fileInformationClass, (DirectoryControlQueryOptions) flags, realFileName, requestedLength, out minimumResponseLength, out responseLength, responseData);
        }

        public uint HandleIrpMjCleanup(ref InteropContext context)
        {
            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCleanup: [{context.IOContextID}]: '{context.AccessorKey.ToString("x")}'");

            var getContextResult = GetHandleContextByKey(context.AccessorKey, out HandleContext handleContext);

            if (getContextResult != HandleContextQueryResult.Match)
            {
                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCleanup: [{context.IOContextID}]: failed to find handle context #{handleContext.Key.ToString("x")}: {getContextResult}");

                return NTStatuses.STATUS_NOT_FOUND;
            }

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjCleanup: [{context.IOContextID}]: seen handle context #{handleContext.Key.ToString("x")}");

            handleContext.HandleWrapper.Cleanup();

            //ReleaseHandleContext(handleContext);

            return 0;
        }

        public uint HandleIrpMjClose(ref InteropContext context)
        {
            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjClose: [{context.IOContextID}]: '{context.AccessorKey.ToString("x")}'");

            var getContextResult = GetHandleContextByKey(context.AccessorKey, out HandleContext handleContext);

            if (getContextResult != HandleContextQueryResult.Match)
            {
                Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjClose: [{context.IOContextID}]: failed to find handle context #{handleContext.Key.ToString("x")}: {getContextResult}");

                return NTStatuses.STATUS_NOT_FOUND;
            }

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjClose: [{context.IOContextID}]: releasing handle context #{handleContext.Key.ToString("x")}");

            handleContext.HandleWrapper.Close();
            handleContext.OnReleased();

            ReleaseHandleContext(handleContext);

            return 0;
        }

        public uint HandleIrpMjRead(ref InteropContext context, long offset, uint requestLength, out uint bytesRead, IntPtr buffer)
        {
            bytesRead = 0;

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjRead: [{context.IOContextID}]: '{context.AccessorKey.ToString("x")}'");

            var getContextResult = GetHandleContextByKey(context.AccessorKey, out HandleContext handleContext);

            if (getContextResult != HandleContextQueryResult.Match)
            {
                Trace.Warning("/Proxy", Importance.Diagnostic, $"HandleIrpMjRead: [{context.IOContextID}]: failed to find handle context #{context.AccessorKey.ToString("x")}: {getContextResult}");

                return NTStatuses.STATUS_NOT_FOUND;
            }

            Trace.Information("/Proxy", Importance.Diagnostic, $"HandleIrpMjRead: [{context.IOContextID}]: reading via handle context #{handleContext.Key.ToString("x")}");

            handleContext.HandleWrapper.Read(offset, requestLength, out bytesRead, buffer);

            return 0;
        }

        #region Handle context management
        private void InitializeHandleContexts()
        {
            lock (m_HandleContextIndexLock)
            {
                m_HandleContextIndex = new HandleContext[HandleContextIndexIncrementSize];
                m_NextHandleContextID = 1;
            }
        }

        private const int HandleContextIndexIncrementSize = 4 * 1024;
        private HandleContext[] m_HandleContextIndex;
        private uint m_NextHandleContextID;
        private object m_HandleContextIndexLock = new object();
        private Stack<uint> m_FreeHandleContextIndices = new Stack<uint>(16);

        /// <summary>
        /// Fetches unoccupied handle context from a handle context pool and marks it as occupied.
        /// </summary>
        private HandleContext AcquireHandleContext()
        {
            lock (m_HandleContextIndexLock)
            {
                if (m_FreeHandleContextIndices.Any())
                {
                    return m_HandleContextIndex[m_FreeHandleContextIndices.Pop()];
                }

                if (m_NextHandleContextID >= m_HandleContextIndex.Length)
                {
                    var tmpIndex = new HandleContext[m_HandleContextIndex.Length + HandleContextIndexIncrementSize];

                    Array.Copy(m_HandleContextIndex, tmpIndex, m_HandleContextIndex.Length);
                    m_HandleContextIndex = tmpIndex;
                }

                m_HandleContextIndex[m_NextHandleContextID] = new HandleContext(m_NextHandleContextID);

                return m_HandleContextIndex[m_NextHandleContextID++];
            }
        }

        /// <summary>
        /// Releases handle context to unoccupied contexts pool.
        /// </summary>
        private void ReleaseHandleContext(HandleContext context)
        {
            lock (m_HandleContextIndexLock)
            {
                context.OnReleased();

                m_FreeHandleContextIndices.Push(context.ID);
            }
        }

        enum HandleContextQueryResult
        {
            /// <summary>
            /// Handle context with given ID does not exist.
            /// </summary>
            IdNotFound,
            /// <summary>
            /// Handle context with given ID exists, but has different version.
            /// </summary>
            VersionMismatch,
            /// <summary>
            /// Handle context matched and returned.
            /// </summary>
            Match
        }

        private HandleContextQueryResult GetHandleContextByKey(ulong key, out HandleContext context)
        {
            uint id = HandleContext.GetID(key);
            uint version = HandleContext.GetVersion(key);

            lock (m_HandleContextIndexLock)
            {
                if (id >= m_NextHandleContextID)
                {
                    context = null;

                    return HandleContextQueryResult.IdNotFound;
                }

                HandleContext tmp = m_HandleContextIndex[id];

                if (tmp.Version == version)
                {
                    context = tmp;

                    return HandleContextQueryResult.Match;
                }

                context = null;

                return HandleContextQueryResult.VersionMismatch;
            }
        }
        #endregion
    }
}
