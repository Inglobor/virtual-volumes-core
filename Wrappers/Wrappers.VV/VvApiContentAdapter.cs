using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Layers.Factory;
using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.VV;

public class VvApiContentAdapter : IDisposable, IFileSystemWrapper
{
    private IAdapterVolume m_Volume;
    private WW.VV.Common.IVolume m_Volume2 => m_Volume as IVolume;

    private IObjectNameProvider m_ObjectNameProvider;

    private Cache? m_Cache;
    private bool m_DisposeCache;

    private IContentServer? m_ContentServer;
    private bool m_DisposeContentServer;

    public string Root => string.Empty;
    public string ID => "VV";
    public object? Tag { get; private set; }

    public object? Inner => null;

#warning TODO: I'm leaking contexts here -- never disposing/releasing in calls
    private readonly Stack<IIoRequestContext> m_RequestContextCache = new(16);

    // Restart support
    public string? StoragePath { get; init; }

    public VvApiContentAdapter(IAdapterVolume volume, IObjectNameProvider objectNameProvider, Cache? cache = null, IContentServer? contentServer = null, object? tag = null, bool disposeContentServer = false, bool disposeCache = false, string? storagePath = null)
    {
        m_Volume = volume;
        m_ObjectNameProvider = objectNameProvider;
        StoragePath = storagePath;

        m_Cache = cache;
        m_ContentServer = contentServer;
        m_DisposeContentServer = disposeContentServer;
        m_DisposeCache = disposeCache;

        Tag = tag;

        m_Volume2.VolumeFailure += OnVolumeFailure;
    }

    private IIoRequestContext AcquireIoRequestContext()
    {
        lock (m_RequestContextCache)
        {
            if (m_RequestContextCache.Count > 0)
            {
                return m_RequestContextCache.Pop();
            }
        }

        return m_Volume.CreateIRequestContext();
    }
    private void ReleaseIoRequestContext(IIoRequestContext context)
    {
        context.Reset();

        lock (m_RequestContextCache)
        {
            m_RequestContextCache.Push(context);
        }
    }

    private void OnVolumeFailure(string message)
    {
        WrapperFailure?.Invoke($"Inner volume failed: '{message}'");
    }

    public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, (VoAccessFlags) access, (VoShareModeX) share, (VoCreationDispositionX) disposition, (VoAccessorOptions) options, ref result);

        errorCode = (ErrorCode) result.SystemErrorCode;

        if (accessor == null)
        {
            return null;
        }

        if (((VoAccessorOptions) options).HasFlag(VoAccessorOptions.DeleteOnClose))
        {
            accessor.SetDeleteFileInformation(true);
        }

        return new VvHandle(m_Volume, accessor);
    }

    public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
    {
        VOAQueryResult result = new();
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.CreateNew, VoAccessorOptions.OpenDirectory, ref result);

        errorCode = (ErrorCode) result.SystemErrorCode;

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

        errorCode = (ErrorCode) result.SystemErrorCode;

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

        errorCode = (ErrorCode) result1.SystemErrorCode;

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

        errorCode = (ErrorCode) result1.SystemErrorCode;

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

        errorCode = (ErrorCode) result.SystemErrorCode;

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

        errorCode = (ErrorCode) result.SystemErrorCode;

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
        var accessor = m_Volume.GetVolumeObjectAccessor(CanonicObjectPath.CreatePath(m_ObjectNameProvider, path)!, VoAccessFlags.GenericWrite | VoAccessFlags.Delete, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result, context: AcquireIoRequestContext());

        errorCode = (ErrorCode) result.SystemErrorCode;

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
                m_Volume2.Dispose();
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

    public (IAdapterVolume Volume, IObjectNameProvider ObjectNameProvider, Cache? Cache, List<IDisposable> disposables) Decompose()
    {
        List<IDisposable> disposables = new();

        if (m_DisposeCache && (m_Cache != null))
        {
            disposables.Add(m_Cache);
        }

        if (m_DisposeContentServer && (m_ContentServer != null))
        {
            if ((m_ContentServer as VolumeContext)?.LocalServer != null)
            {
                disposables.Add((m_ContentServer as VolumeContext).LocalServer);
            }
        }

        disposables.Add(m_ContentServer);

        var result = (m_Volume, m_ObjectNameProvider, m_Cache, disposables);

        //TODO: change the decompose logic to use some intermediate object instead, or such - to avoid the "set null to signify ownership transfer"
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
        m_Volume2.VolumeFailure -= OnVolumeFailure;
        m_Volume = null;
        m_ObjectNameProvider = null;
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.
        m_Cache = null;
        m_ContentServer = null;

        return result;
    }

    public DbgVolumeDescriptor GetDbgVolumeDescriptor()
    {
        return m_Volume2.DbgGetVolumeDescriptor();
    }

    public void Restart()
    {
        // TODO: For something like this I should be passing around the builder instance or such, can't "just re-create" like this at this point, it's too complex


        // throw new NotSupportedException();

        // Just do nothing
        return;

        //Cache? newCache = ((m_Cache != null) ? new(m_Cache.Configuration, m_Volume.Logger) : null);
        //string storePath = (m_Volume.BlockStore as WW.VV.Core.Stores.OnDemandStore).RootPath;

        //var volumeConfig = m_Volume.GetVolumeConfiguration();
        //ILogger? logger = m_Volume.Logger;

        //m_Volume2.VolumeFailure -= OnVolumeFailure;
        //m_Volume2?.Dispose();
        //m_Volume = null;
        //m_ObjectNameProvider = null;
        //m_Cache?.Dispose();
        //m_Cache = null;

        //m_ObjectNameProvider = new DefaultObjectNameProvider();
        //m_Cache = newCache;

        //WW.VV.Core.Stores.OnDemandStore newStore = new(storePath, fromScratch: false);

        //using var factory = new LayerFactory(m_ContentServer);

        //factory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.Factory());

        //m_Volume = new(volumeConfig, m_ObjectNameProvider, newCache, newStore, logger);
        //m_Volume2.VolumeFailure += OnVolumeFailure;
        //m_Volume2.Initialize(volumeConfig, factory);
    }

    public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

    public bool ExtendedAttributesSupported => false;

    public bool GetExtendedAttributeNames(string path, out List<string> attributes, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool GetExtendedAttributeValue(string path, string attributeName, out string value, out ErrorCode result)
    {
        throw new NotImplementedException();
    }
}