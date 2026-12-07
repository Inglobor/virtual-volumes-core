using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using WW.Common.IO;

namespace WW.VV.Common
{
    /// <summary>
    /// TODO: This is generic cache impl. Key is "something comparable and serializable" whereas payload is something serializable. All cases: the instance can be provided with a physical location to store stuff in.
    /// Take inspiration in TS/web - generic key, generic content, just JSONed.
    public sealed class UnbufferedDiskContentCache: IDisposable
    {
        // This is runtime core object. Its init should be "try to deserialize serialization model into runtime model or construct new runtime model. Its termination should be "ensure runtime model is flushed into serialization model".

        private readonly RuntimeContentCacheManifest m_Model;
        private readonly string m_StoreRootPath;

        private UnbufferedDiskContentCache(string storeRootPath, RuntimeContentCacheManifest? runtime)
        {
            m_Model = runtime ?? new RuntimeContentCacheManifest();
            m_StoreRootPath = storeRootPath;
        }

        private UnbufferedDiskContentCache(string storeRootPath):
            this(storeRootPath, null)
        {
        }

        public /*async*/ static UnbufferedDiskContentCache CreateNew(string storeRootPath/*, ILogger? logger*/)
        {
            return new UnbufferedDiskContentCache(storeRootPath);
        }

        public /*async*/ static UnbufferedDiskContentCache? Deserialize(string storeRootPath/*, ILogger? logger*/)
        {
            // Construct and load if possible
            string manifestPath = PathExt.CanonicalizePhysicalPath($@"{storeRootPath}\manifest.json");

            if (File.Exists(manifestPath) == true)
            {
                // Attempt to deserialize the manifest
                try
                {
                    using FileStream input = new(manifestPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

                    ContentCacheManifest? manifest = JsonSerializer.Deserialize<ContentCacheManifest>(input);

                    if (manifest == null)
                    {
                        return new UnbufferedDiskContentCache(storeRootPath);
                    }

                    RuntimeContentCacheManifest runtime = RuntimeContentCacheManifest.FromStoreModel(manifest);

                    return new UnbufferedDiskContentCache(storeRootPath, runtime);
                }
                catch (Exception)
                {
                    // TODO: Settings - should I keed invalid manifest and fail? Or just continue with empty model?
                    return new UnbufferedDiskContentCache(storeRootPath);
                }
            }

            return new UnbufferedDiskContentCache(storeRootPath);
        }

        public static CacheKey CreateCacheKey<T>(T keySource)
        {
            return new CacheKey(JsonSerializer.Serialize<T>(keySource));
        }

        public T? TryGetContent<T>(CacheKey key) where T : class
        {
            (bool found, string? identifier) = m_Model.TryGetPayloadIdentifier(key);

            if (found == false)
            {
                return null;
            }

            string contentDir = PathExt.CanonicalizePhysicalPath($@"{m_StoreRootPath}\content");
            string contentPath = PathExt.CanonicalizePhysicalPath($@"{contentDir}\{identifier}");

            Directory.CreateDirectory(contentDir);

            using FileStream input = new(contentPath, FileMode.Open, FileAccess.Read, FileShare.Read);

            return JsonSerializer.Deserialize<T>(input);
        }

        public void InsertContent<T>(CacheKey key, T content) where T : class
        {
            string identifier = Guid.NewGuid().ToString();

            {
                string contentDir = PathExt.CanonicalizePhysicalPath($@"{m_StoreRootPath}\content");
                string contentPath = PathExt.CanonicalizePhysicalPath($@"{contentDir}\{identifier}");

                Directory.CreateDirectory(contentDir);

                using FileStream output = new(contentPath, FileMode.Create, FileAccess.Write, FileShare.Read);

                JsonSerializer.Serialize<T>(output, content, new JsonSerializerOptions()
                {
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
                });
            }

            m_Model.InsertPayloadIdentifier(key, identifier);

            // TODO: Do async serialization
            ContentCacheManifest manifest = m_Model.ToSerializationModel();
            string manifestPath = PathExt.CanonicalizePhysicalPath($@"{m_StoreRootPath}\manifest.json");
            
            using FileStream manifestStream = new(manifestPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            
            JsonSerializer.Serialize<ContentCacheManifest>(manifestStream, manifest);
        }

        public void DoMaintenance()
        {
            throw new NotImplementedException();
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public class CacheKey: IEquatable<CacheKey>
    {
        private readonly string m_Key;

        public CacheKey(string key)
        {
            m_Key = key;
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as CacheKey);
        }

        public bool Equals(CacheKey? other)
        {
            if (other == null)
            {
                return false;
            }

            return string.Equals(m_Key, other.m_Key);
        }

        public override int GetHashCode()
        {
            return m_Key.GetHashCode();
        }

        public override string ToString()
        {
            return m_Key;
        }
    }

    // Store structure:
    // /manifest.json
    // /content
    //   /guid-content_1
    //   /...
    //   /guid-content_n

    /// <summary>
    /// Serialization model for the cache content manifest.
    /// </summary>
    public class ContentCacheManifestEntry
    {
        public string? Key { get; set; }
        public string? ContentId { get; set; }

        public DateTime InsertionTimeStamp { get; set; }
        public DateTime LastUsageTimeStamp { get; set; }
    }

    public class ContentCacheManifest
    {
        public List<ContentCacheManifestEntry>? Entries { get; set; }
    }

    /// <summary>
    /// Runtime manifest.
    /// </summary>
    class RuntimeContentCacheManifest
    {
        private Dictionary<CacheKey, RuntimeContentCacheEntry> m_Entries = new();

        internal static RuntimeContentCacheManifest FromStoreModel(ContentCacheManifest manifest)
        {
            return new()
            {
                m_Entries = manifest.Entries?.Select(entry =>
                {
                    if ((entry.Key == null) || (entry.ContentId == null))
                    {
                        // Validation failed
                        throw new InvalidDataException("Manifest entry is invalid (key or content ID undefined)");
                    }

                    return new RuntimeContentCacheEntry(
                        new CacheKey(entry.Key),
                        entry.ContentId,
                        entry.InsertionTimeStamp,
                        entry.LastUsageTimeStamp);
                }).ToDictionary(entry => entry.Key) ?? new()
            };
        }

        public ContentCacheManifest ToSerializationModel()
        {
            return new ContentCacheManifest()
            {
                Entries = this.m_Entries.Select(entry => entry.Value.ToSerializationModel()).ToList()
            };
        }

        public (bool found, string? identifier) TryGetPayloadIdentifier(CacheKey key)
        {
            if (this.m_Entries.TryGetValue(key, out var entry) == false)
            {
                return (false, null);
            }

            return (true, entry.ContentId);
        }

        public void InsertPayloadIdentifier(CacheKey key, string identifier)
        {
            this.m_Entries[key] = new RuntimeContentCacheEntry(
                key,
                identifier,
                DateTime.UtcNow,
                DateTime.UtcNow);

            // TODO: Mark as dirty...
        }
    }

    class RuntimeContentCacheEntry
    {
        public CacheKey Key { get; init; }
        public string ContentId { get; init; }

        public DateTime InsertionTimeStamp { get; init; }
        public DateTime LastUsageTimeStamp { get; init; }

        public RuntimeContentCacheEntry(CacheKey key, string contentId, DateTime insertionTimeStamp, DateTime lastUsageTimeStamp)
        {
            Key = key;
            ContentId = contentId;
            InsertionTimeStamp = insertionTimeStamp;
            LastUsageTimeStamp = lastUsageTimeStamp;
        }

        public ContentCacheManifestEntry ToSerializationModel()
        {
            return new ContentCacheManifestEntry()
            {
                Key = this.Key.ToString(),
                ContentId = this.ContentId,
                InsertionTimeStamp = this.InsertionTimeStamp,
                LastUsageTimeStamp = this.LastUsageTimeStamp,
            };
        }
    }
}
