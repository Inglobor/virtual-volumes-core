using System.Diagnostics;

using WW.VV.Wrappers.Common;

using WW.VV.Core;
using WW.VV.Layers.Factory;
using WW.VV.Content.Perforce.ContentServer;
using Microsoft.Extensions.Logging;
using WW.VV.Common.Paths;
using System.Diagnostics.CodeAnalysis;
using WW.VV.Core.APIs;
using WW.VV.Common;

namespace WW.VV.Wrappers.VV;

public class VvFileSystemWrapper : IFileSystemWrapper
{
    private Volume m_Volume;

    private IObjectNameProvider m_ObjectNameProvider;

    private Cache? m_Cache;
    private bool m_DisposeCache;

    private IContentServer? m_ContentServer;
    private bool m_DisposeContentServer;

    public string Root => string.Empty;
    public string ID => "VV";
    public object? Tag { get; private set; }
    public object? Inner => null;

    public string StorePath => (m_Volume.BlockStore as WW.VV.Core.Stores.OnDemandStore).RootPath;

    public VvFileSystemWrapper(Volume volume, IObjectNameProvider objectNameProvider, Cache? cache = null, IContentServer? contentServer = null, object? tag = null, bool disposeContentServer = false, bool disposeCache = false)
    {
        m_Volume = volume;
        m_ObjectNameProvider = objectNameProvider;

        m_Cache = cache;
        m_ContentServer = contentServer;
        m_DisposeContentServer = disposeContentServer;
        m_DisposeCache = disposeCache;

        Tag = tag;

        m_Volume.VolumeFailure += OnVolumeFailure;
    }

    private void OnVolumeFailure(string message)
    {
        WrapperFailure?.Invoke($"Inner volume failed: '{message}'");
    }

    public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, (VoAccessFlags) access, (VoShareModeX) share, (VoCreationDispositionX) disposition, (VoAccessorOptions) options, ref result);

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return null;
        }

        return new VvHandle(m_Volume, accessor);
    }

    public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.CreateNew, VoAccessorOptions.OpenDirectory, ref result);

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return null;
        }

        return new VvHandle(m_Volume, accessor);
    }

    public IHandle? OpenDirectory(string path, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory, ref result);

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return null;
        }

        return new VvHandle(m_Volume, accessor);
    }
    public bool SetAttributes(string path, FileAttributes attributes, out ErrorCode errorCode)
    {
        VOAQueryResult result1 = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.GenericWrite, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result1);

        errorCode = (ErrorCode)result1.SystemErrorCode;

        if (accessor == null)
        {
            return false;
        }

        using var handle = new VvHandle(m_Volume, accessor);

        return handle.SetAttributes(attributes, out errorCode);
    }
    public bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode errorCode)
    {
        VOAQueryResult result1 = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Delete, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result1);

        errorCode = (ErrorCode)result1.SystemErrorCode;

        if (accessor == null)
        {
            attributes = FileAttributes.Normal;
            
            return false;
        }

        using var handle = new VvHandle(m_Volume, accessor);

        return handle.GetAttributes(out attributes, out errorCode);
    }

    public bool DeleteFile(string path, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Delete, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result);

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return false;
        }

        using var handle = new VvHandle(m_Volume, accessor);

        return handle.Delete(out errorCode);
    }
    public bool DeleteDirectory(string path, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Delete, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory, ref result);

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return false;
        }

        using var handle = new VvHandle(m_Volume, accessor);

        return handle.Delete(out errorCode);
    }
    public bool MoveFile(string path, string newPath, bool replaceIfExists, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.GenericWrite | VoAccessFlags.Delete, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result, context: m_Volume.CreateIRequestContext());

        errorCode = (ErrorCode)result.SystemErrorCode;

        if (accessor == null)
        {
            return false;
        }

        using var handle = new VvHandle(m_Volume, accessor);

        return handle.Move(CanonicObjectPath.CreatePath(m_ObjectNameProvider, newPath)!, replaceIfExists, out errorCode);
    }

    protected bool m_DisposedValue;

    protected virtual void Dispose(bool disposing)
    {
        if (!m_DisposedValue)
        {
            if (disposing)
            {
                m_Volume.Dispose();
                m_Cache?.Dispose();

                if (m_DisposeContentServer)
                {
                    m_ContentServer?.Dispose();
                    m_ContentServer = null;
                }

                if (m_DisposeCache)
                {
                    m_Cache?.Dispose();
                    m_Cache = null;
                }
            }

            m_DisposedValue = true;
        }
    }

    public void Dispose()
    {
        // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    public (Volume Volume, IObjectNameProvider ObjectNameProvider, Cache? Cache) Decompose()
    {
        var result = (m_Volume, m_ObjectNameProvider, m_Cache);

        //TODO: change the decompose logic to use some intermediate object instead, or such - to avoid the "set null to signify ownership transfer"
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
        m_Volume.VolumeFailure -= OnVolumeFailure;
        m_Volume = null;
        m_ObjectNameProvider = null;
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.
        m_Cache = null;

        return result;
    }

    public DbgVolumeDescriptor GetDbgVolumeDescriptor()
    {
        return m_Volume.DbgGetVolumeDescriptor();
    }

    public void Restart()
    {
        Cache? newCache = ((m_Cache != null) ? new(m_Cache.Configuration, m_Volume.Logger) : null);
        string storePath = StorePath;

        var volumeConfig = m_Volume.GetVolumeConfiguration();
        ILogger? logger = m_Volume.Logger;

        m_Volume.VolumeFailure -= OnVolumeFailure;
        m_Volume?.Dispose();
        m_Volume = null;
        m_ObjectNameProvider = null;
        m_Cache?.Dispose();
        m_Cache = null;

        m_ObjectNameProvider = new DefaultObjectNameProvider();
        m_Cache = newCache;

        WW.VV.Core.Stores.OnDemandStore newStore = new(storePath, fromScratch: false);

        using var factory = new LayerFactory(m_ContentServer);

        factory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.Factory());

        m_Volume = new(volumeConfig, m_ObjectNameProvider, newCache, newStore, logger);
        m_Volume.VolumeFailure += OnVolumeFailure;
        m_Volume.Initialize(volumeConfig, factory);
    }

    public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

    public bool ExtendedAttributesSupported => true;

    public bool GetExtendedAttributeNames(string path, out List<string> attributes, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool GetExtendedAttributeValue(string path, string attributeName, out string value, out ErrorCode result)
    {
        throw new NotImplementedException();
    }
}

class VvHandle : IHandle
{
    private IVolumeObjectAccessor m_Accessor;
    private Adapters.Common.IAdapterVolume m_Volume;

    public VvHandle(Adapters.Common.IAdapterVolume volume, IVolumeObjectAccessor accessor)
    {
        m_Accessor = accessor;
        m_Volume = volume;
    }

    private bool m_DoCleanup = true;

    public void ConfigureNoCleanup()
    {
        m_DoCleanup = false;
    }

    public void Dispose()
    {
        using var context = m_Volume.CreateIRequestContext();

        if (m_DoCleanup)
        {
            m_Accessor.HandleCleanup(context);
        }

        m_Accessor?.Release(context);

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
        m_Accessor = null;
        m_Volume = null;
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.
    }

    private ulong m_FileOffset;

    public bool Write(byte[] buffer, uint length, out uint bytesWritten, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            bytesWritten = 0;

            return false;
        }

        BufferAdapter adapter = new(buffer);
        SystemErrorCode retVal = m_Accessor.Write(false, false, m_FileOffset, ref adapter, length, out bytesWritten, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        if (retVal == SystemErrorCode.Success)
        {
            m_FileOffset += bytesWritten;

            return true;
        }

        return false;
    }
    public bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            bytesRead = 0;

            return false;
        }

        BufferAdapter adapter = new(buffer);
        SystemErrorCode retVal = m_Accessor.Read(m_FileOffset, ref adapter, length, out bytesRead, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        switch (retVal)
        {
            case SystemErrorCode.HandleEOF:
                result = ErrorCode.Success;

                return true;

            case SystemErrorCode.Success:
                m_FileOffset += bytesRead;

                return true;
        }

        return false;
    }
    public bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            bytesRead = 0;

            return false;
        }

        BufferAdapter adapter = new(buffer);
        SystemErrorCode retVal = m_Accessor.Read(m_FileOffset, ref adapter, length, out bytesRead, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        switch (retVal)
        {
            case SystemErrorCode.HandleEOF:
                return true;

            case SystemErrorCode.Success:
                m_FileOffset += bytesRead;

                return true;
        }

        return false;
    }
    public bool Seek(int offset, MoveMethod method, out ErrorCode result)
    {
      switch (method)
        {
            case MoveMethod.FILE_BEGIN:
                m_FileOffset = (ulong)offset;
                result = ErrorCode.Success;

                break;

            case MoveMethod.FILE_CURRENT:
                m_FileOffset = (ulong) ((long) m_FileOffset + offset);
                result = ErrorCode.Success;

                break;

            case MoveMethod.FILE_END:
                VolumeObjectAllInformation attributes = new ();
                SystemErrorCode retVal = m_Accessor.GetAttributes(ref attributes, context: m_Volume.CreateIRequestContext());

                result = (ErrorCode)retVal;

                if (retVal != SystemErrorCode.Success)
                {
                    return false;
                }

                m_FileOffset = (ulong) ((long) attributes.FileSize + offset);

                return true;

            default:
                result = ErrorCode.InvalidParameter;
                return false;
        }

        return true;
    }
    public bool SetAttributes(FileAttributes attributes, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;

            return false;
        }

        SystemErrorCode retVal = m_Accessor.SetAttributes(context: m_Volume.CreateIRequestContext(), attributes: attributes, null);

        result = (ErrorCode) retVal;

        return (result == ErrorCode.Success);
    }
    public bool GetAttributes(out FileAttributes attributes, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            attributes = FileAttributes.Normal;

            return false;
        }

        // TODO: Optimize me for "just attributes"
        VolumeObjectAllInformation richAttributes = new();
        var retVal = m_Accessor.GetAttributes(ref richAttributes, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode) retVal;
        attributes = (FileAttributes) richAttributes.Attributes;

        return (result == ErrorCode.Success);
    }
    public bool GetFileLength(out ulong length, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            length = 0;

            return false;
        }

        // TODO: Optimize me for "just length"
        VolumeObjectAllInformation richAttributes = new();
        var retVal = m_Accessor.GetAttributes(ref richAttributes, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;
        length = richAttributes.FileSize;

        return (result == ErrorCode.Success);
    }
    public bool SetFileLength(ulong length, out ErrorCode result)
    {
        SystemErrorCode retVal = m_Accessor.SetEndOfFile(length, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        return (result == ErrorCode.Success);
    }

    public bool GetID(out ulong id, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            id = default;

            return false;
        }

        // TODO: Optimize me for "just id"?
        VolumeObjectAllInformation richAttributes = new();
        var retVal = m_Accessor.GetAttributes(ref richAttributes, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;
        id = richAttributes.Id;

        return (result == ErrorCode.Success);
    }

    internal bool Delete(out ErrorCode errorCode)
    {
        errorCode = (ErrorCode) m_Accessor.SetDeleteFileInformation(true, context: m_Volume.CreateIRequestContext());

        return (errorCode == ErrorCode.Success);
    }

    public bool SetDeleteFlag(bool set, out ErrorCode result)
    {
        result = (ErrorCode)m_Accessor.SetDeleteFileInformation(set, context: m_Volume.CreateIRequestContext());

        return (result == ErrorCode.Success);
    }

    internal bool Move(CanonicObjectPath canonicObjectPath, bool replaceIfExists, out ErrorCode errorCode)
    {
        errorCode = (ErrorCode) m_Accessor.Move(canonicObjectPath, replaceIfExists, context: m_Volume.CreateIRequestContext());

        return (errorCode == ErrorCode.Success);
    }

    public bool GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;
            creationTime = DateTime.MinValue;
            lastAccessTime = DateTime.MinValue;
            lastWriteTime = DateTime.MinValue;

            return false;
        }

        SystemErrorCode retVal = m_Accessor.GetTimes(out creationTime, out lastAccessTime, out lastWriteTime, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        return (result == ErrorCode.Success);
    }

    public bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;

            return false;
        }

        SystemErrorCode retVal = m_Accessor.SetTimes(creationTime, lastAccessTime, lastWriteTime, context: m_Volume.CreateIRequestContext());

        result = (ErrorCode)retVal;

        return (result == ErrorCode.Success);
    }

    public IEnumerable<IObjectEnumInfo>? EnumerateObjects(out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;

            return null;
        }

        List<VolumeObjectEnumInfo> infos = new();
        SystemErrorCode retVal = m_Accessor.GetDirectoryEntries(infos);

        result = (ErrorCode)retVal;

        if (retVal != SystemErrorCode.Success)
        {
            return null;
        }

        return infos.Select(i => new VvObjectEnumInfo(i)).ToList();
    }
    public IObjectEnumInfo? EnumerateObject(string name, out ErrorCode result)
    {
        if (m_Accessor == null)
        {
            result = ErrorCode.InvalidHandle;

            return null;
        }

        SystemErrorCode retVal = m_Accessor.GetDirectoryEntry(m_Volume.GetCanonicObjectName(name), out var enumInfo);

        result = (ErrorCode)retVal;

        if (retVal != SystemErrorCode.Success)
        {
            return null;
        }

        return new VvObjectEnumInfo(enumInfo);
    }

    public bool GetExtendedAttributeNames([NotNullWhen(true)] out IEnumerable<string>? names, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool GetExtendedAttributeValue(string name, [NotNullWhen(true)] out byte[]? value, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool SetExtendedAttributeValue(string name, byte[] value, bool requireNew, bool requireExisting, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool RemoveExtendedAttributeValue(string name, out ErrorCode result)
    {
        throw new NotImplementedException();
    }
}

class VvObjectEnumInfo : IObjectEnumInfo
{
    private VolumeObjectEnumInfo m_EnumInfo;
    public VvObjectEnumInfo(VolumeObjectEnumInfo enumInfo)
    {
        m_EnumInfo = enumInfo;
    }

    public uint Attributes => m_EnumInfo.Attributes;
    public DateTime CreationTime => m_EnumInfo.CreationTime;
    public DateTime LastAccessTime => m_EnumInfo.LastAccessTime;
    public DateTime LastWriteTime => m_EnumInfo.LastWriteTime;
    public ulong Size => m_EnumInfo.Size;
    public string Name => m_EnumInfo.Name;
}
