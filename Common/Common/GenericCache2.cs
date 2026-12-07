using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using WW.Common.IO;

namespace WW.VV.Common.Cache2
{
    public interface IUnbufferedDiskContentCache2
    {
        static abstract CacheKey CreateCacheKey<T>(T keySource);
        static abstract UnbufferedDiskContentCache2 CreateNew(string storeRootPath, ILogger? logger);
        static abstract UnbufferedDiskContentCache2? Deserialize(string storeRootPath, ILogger? logger);
        void AbortLease(CacheContentLease lease);
        void CommitLease(CacheContentLease lease);
        void InvalidateLease(CacheContentLease lease);
        CacheContentLease CreateLease(CacheKey key);
        void Dispose();
        void DoMaintenance();
        CacheContentLease? TryGetLease(CacheKey key);
    }

    /// <summary>
    /// This is less generic cache implementation - provides storage slots and leases.
    /// </summary>
    public sealed class UnbufferedDiskContentCache2 : IDisposable, IUnbufferedDiskContentCache2
    {
        // This is runtime core object. Its init should be "try to deserialize serialization model into runtime model or construct new runtime model. Its termination should be "ensure runtime model is flushed into serialization model".

        private readonly RuntimeContentCacheManifest2 m_Model;
        private readonly string m_StoreRootPath;

        private ILogger m_Logger;

        private UnbufferedDiskContentCache2(string storeRootPath, RuntimeContentCacheManifest2? runtime, ILogger logger)
        {
            m_Logger = logger;

            m_Model = runtime ?? new RuntimeContentCacheManifest2();
            m_StoreRootPath = storeRootPath;
        }

        private UnbufferedDiskContentCache2(string storeRootPath, ILogger logger) :
            this(storeRootPath, null, logger)
        {
        }

        public /*async*/ static UnbufferedDiskContentCache2 CreateNew(string storeRootPath, ILogger? logger = null)
        {
            return new UnbufferedDiskContentCache2(storeRootPath, Logging.LoggerExtensions.Sanitize(logger));
        }

        public /*async*/ static UnbufferedDiskContentCache2? Deserialize(string storeRootPath, ILogger? logger = null)
        {
            ILogger effectiveLogger = Logging.LoggerExtensions.Sanitize(logger);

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
                        return new UnbufferedDiskContentCache2(storeRootPath, effectiveLogger);
                    }

                    RuntimeContentCacheManifest2 runtime = RuntimeContentCacheManifest2.FromStoreModel(manifest);

                    return new UnbufferedDiskContentCache2(storeRootPath, runtime, effectiveLogger);
                }
                catch (Exception)
                {
                    // TODO: Settings - should I keed invalid manifest and fail? Or just continue with empty model?
                    return new UnbufferedDiskContentCache2(storeRootPath, effectiveLogger);
                }
            }

            return new UnbufferedDiskContentCache2(storeRootPath, effectiveLogger);
        }

        public static CacheKey CreateCacheKey<T>(T keySource)
        {
            return new CacheKey(JsonSerializer.Serialize<T>(keySource));
        }

        private string RootPath => PathExt.CanonicalizePhysicalPath($@"{m_StoreRootPath}{Path.DirectorySeparatorChar}content");

        private string GetContentPath(string identifier)
        {
            string contentDir = RootPath;
            string contentPath = PathExt.CanonicalizePhysicalPath($@"{contentDir}{Path.DirectorySeparatorChar}{identifier}");

            return contentPath;
        }

        private readonly HashSet<CacheContentLease> m_PendingLeases = new();
        private readonly object m_StateLock = new();

        public CacheContentLease? TryGetLease(CacheKey key)
        {
            lock (m_StateLock)
            {
                if (m_Model.TryGetPayloadIdentifier(key, out string? identifier) == false)
                {
                    return null;
                }

                var lease = new CacheContentLease(this, key, GetContentPath(identifier), identifier);

                m_PendingLeases.Add(lease);

                return lease;
            }
        }

        public CacheContentLease CreateLease(CacheKey key)
        {
            string identifier = Guid.NewGuid().ToString();

            lock (m_StateLock)
            {
                string contentPath = GetContentPath(identifier);

                Directory.CreateDirectory(contentPath);

                var lease = new CacheContentLease(this, key, contentPath, identifier);

                m_PendingLeases.Add(lease);

                return lease;
            }
        }

        public void CommitLease(CacheContentLease lease)
        {
            if (lease.Identifier == null)
            {
                throw new ArgumentException("Lease identifier undefined");
            }

            lock (m_StateLock)
            {
                m_Model.InsertPayloadIdentifier(lease.Key, lease.Identifier);

                SaveModel();
            }
        }

        internal void HandleLeaseDisposed(CacheContentLease lease)
        {
            lock (m_StateLock)
            {
                m_PendingLeases.Remove(lease);
            }
        }

        private void SaveModel()
        {
            // TODO: Do async serialization
            ContentCacheManifest manifest = m_Model.ToSerializationModel();
            string manifestPath = PathExt.CanonicalizePhysicalPath($@"{m_StoreRootPath}\manifest.json");

            using FileStream manifestStream = new(manifestPath, FileMode.Create, FileAccess.Write, FileShare.Read);

            JsonSerializer.Serialize<ContentCacheManifest>(manifestStream, manifest);
        }

        public void DoMaintenance()
        {
            m_Logger.LogTrace("Performing cache maintenance");

            List<string> idsToRemove = new();
            StringBuilder statusReport = new();

            lock (m_StateLock)
            {
                List<string> pendingIds = m_PendingLeases.Select(lease => lease.Identifier).ToList();

                statusReport.AppendLine("Pending leases:");
                pendingIds.ForEach(id => statusReport.AppendLine(id));
                statusReport.AppendLine("Content:");
                m_Model.GetContentReport(statusReport);

                if (m_Model.RemoveExpiredPayloads(pendingIds))
                {
                    SaveModel();
                }

                if (Directory.Exists(RootPath))
                {
                    IEnumerable<string> allObjects = Directory.EnumerateFileSystemEntries(RootPath).Select(p => Path.GetFileName(p));
                    List<string> validIds = m_Model.GetPayloadIds();

                    idsToRemove.AddRange(allObjects.Except(validIds).Except(pendingIds));
                }
            }

            m_Logger.LogInformation("Status report:");
            m_Logger.LogInformation("{Message}", statusReport);

            foreach (string id in idsToRemove)
            {
                m_Logger.LogInformation("Removing content with key '{Key}'", id);

                string path = GetContentPath(id);

                if (Directory.Exists(path))
                {
                    m_Logger.LogInformation("Content with key '{Key}' is a directory", id);

                    try
                    {
                        Directory.Delete(path, true);
                    }
                    catch (Exception error)
                    {
                        m_Logger.LogError("Could not delete expired/untracked payload '{Id}' (directory): {Error}", id, error);
                    }
                }
                else if (File.Exists(path))
                {
                    m_Logger.LogInformation("Content with key '{Key}' is a file", id);

                    try
                    {
                        File.Delete(path);
                    }
                    catch (Exception error)
                    {
                        m_Logger.LogError("Could not delete expired/untracked payload '{Id}' (file): {Error}", id, error);
                    }
                }
                else
                {
                    m_Logger.LogWarning("Content with key '{Key}' not found anymore", id);
                }
            }
        }

        public void Dispose()
        {
            // throw new NotImplementedException();
        }

        public void AbortLease(CacheContentLease lease)
        {
            // TODO: Do something if meaningful
        }
        public void InvalidateLease(CacheContentLease lease)
        {
            if (lease.Identifier == null)
            {
                throw new ArgumentException("Lease identifier undefined");
            }

            lock (m_StateLock)
            {
                if (m_Model.RemovePayloadIdentifier(lease.Key) == false)
                {
                    return;
                }

                SaveModel();
            }
        }
    }

    public class CacheContentLease : IDisposable
    {
        private readonly UnbufferedDiskContentCache2 m_Manager;
        private bool disposedValue;

        public CacheKey Key { get; init; }
        public string Root { get; init; }
        public string Identifier { get; init; }

        public CacheContentLease(UnbufferedDiskContentCache2 manager, CacheKey key, string root, string identifier)
        {
            m_Manager = manager;

            Key = key;
            Root = root;
            Identifier = identifier;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    m_Manager.HandleLeaseDisposed(this);
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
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
        public TimeSpan ExpiryTimeSinceInsertion { get; set; }
        public TimeSpan ExpiryTimeSinceLastUsage { get; set; }
    }

    public class ContentCacheManifest
    {
        public List<ContentCacheManifestEntry>? Entries { get; set; }
    }

    /// <summary>
    /// Runtime manifest.
    /// </summary>
    class RuntimeContentCacheManifest2
    {
        private Dictionary<CacheKey, RuntimeContentCacheEntry> m_Entries = new();

        internal static RuntimeContentCacheManifest2 FromStoreModel(ContentCacheManifest manifest)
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
                        entry.LastUsageTimeStamp,
                        entry.ExpiryTimeSinceInsertion,
                        entry.ExpiryTimeSinceLastUsage);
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

        public bool TryGetPayloadIdentifier(CacheKey key, [NotNullWhen(true)] out string? identifier)
        {
            identifier = null;

            if (this.m_Entries.TryGetValue(key, out var entry) == false)
            {
                return false;
            }

            identifier = entry.ContentId;

            return true;
        }

        public void InsertPayloadIdentifier(CacheKey key, string identifier)
        {
            this.m_Entries[key] = new RuntimeContentCacheEntry(key,
                identifier,
                DateTime.UtcNow,
                DateTime.UtcNow,
                TimeSpan.FromDays(3),
                TimeSpan.FromDays(1)
            );
        }

        /// <summary>
        /// Removes all payloads considered expired, except for those whitelisted.
        /// </summary>
        /// <param name="whitelistedIds">IDs of payloads which shall not be removed regardless their expiry state.</param>
        /// <returns>True if any payload was removed.</returns>
        internal bool RemoveExpiredPayloads(IEnumerable<string> whitelistedIds)
        {
            HashSet<string> whitelistedIdLookup = new(whitelistedIds);
            List<CacheKey> expired = m_Entries.Where(e => e.Value.IsExpired && (whitelistedIdLookup.Contains(e.Value.ContentId) == false)).Select(e => e.Key).ToList();

            foreach (CacheKey cacheKey in expired)
            {
                m_Entries.Remove(cacheKey);
            }

            return expired.Any();
        }

        internal List<string> GetPayloadIds()
        {
            return m_Entries.Values.Select(e => e.ContentId).ToList();
        }

        internal bool RemovePayloadIdentifier(CacheKey key)
        {
            return m_Entries.Remove(key);
        }

        internal void GetContentReport(StringBuilder statusReport)
        {
            foreach (var entry in m_Entries.Values)
            {
                statusReport.AppendLine($"{entry.ContentId}: created {entry.InsertionTimeStamp}, last used {entry.LastUsageTimeStamp}; {(entry.IsExpired ? "EXPIRED" : "valid")}");
            }
        }
    }

    class RuntimeContentCacheEntry
    {
        public CacheKey Key { get; init; }
        public string ContentId { get; init; }

        public DateTime InsertionTimeStamp { get; init; }
        public DateTime LastUsageTimeStamp { get; init; }

        public TimeSpan ExpiryTimeSinceInsertion { get; init; } = TimeSpan.FromDays(3);
        public TimeSpan ExpiryTimeSinceLastUsage { get; init; } = TimeSpan.FromDays(1);

        public bool IsExpired => (Math.Max(InsertionTimeStamp.Add(ExpiryTimeSinceInsertion).Ticks, LastUsageTimeStamp.Add(ExpiryTimeSinceLastUsage).Ticks) < DateTime.UtcNow.Ticks);

        public RuntimeContentCacheEntry(CacheKey key, string contentId, DateTime insertionTimeStamp, DateTime lastUsageTimeStamp, TimeSpan expiryTimeSinceInsertion, TimeSpan expiryTimeSinceLastUsage)
        {
            Key = key;
            ContentId = contentId;
            InsertionTimeStamp = insertionTimeStamp;
            LastUsageTimeStamp = lastUsageTimeStamp;
            ExpiryTimeSinceInsertion = expiryTimeSinceInsertion;
            ExpiryTimeSinceLastUsage = expiryTimeSinceLastUsage;
        }

        public ContentCacheManifestEntry ToSerializationModel()
        {
            return new ContentCacheManifestEntry()
            {
                Key = this.Key.ToString(),
                ContentId = this.ContentId,
                InsertionTimeStamp = this.InsertionTimeStamp,
                LastUsageTimeStamp = this.LastUsageTimeStamp,
                ExpiryTimeSinceInsertion = this.ExpiryTimeSinceInsertion,
                ExpiryTimeSinceLastUsage = this.ExpiryTimeSinceLastUsage
            };
        }
    }
}
