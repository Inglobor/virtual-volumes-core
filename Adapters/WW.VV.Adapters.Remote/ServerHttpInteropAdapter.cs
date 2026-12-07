using System.Net.Http.Json;
using System.Text.Json;

using WW.VV.Common.Serialization.Json;
using Microsoft.Extensions.Logging;
using WW.VV.Hosting.Common;


namespace WW.VV.Adapters.Remote
{
    public static class ServerHttpInteropAdapter
    {
        public static bool UnmountVolume(string m_VolumeToken, Uri m_ServerUri, IEnumerable<DerivedTypeSet>? m_DerivedTypes, TimeSpan? httpTimeout, ILogger m_Logger)
        {
            if (m_VolumeToken == null)
            {
                return false;
            }

            using HttpClient client = new();

            if (httpTimeout.HasValue && (httpTimeout.Value != TimeSpan.Zero))
            {
                client.Timeout = httpTimeout.Value;
            }

            UnmountRequest request = new() { Token = m_VolumeToken };
            ApiReturnValue? res = null;

            try
            {
                JsonSerializerOptions ops = new JsonSerializerOptions() { TypeInfoResolver = new PolymorphicTypeResolver(m_DerivedTypes) };
                HttpResponseMessage response = client.PostAsJsonAsync($"{m_ServerUri}api/v1/volume_delete", request, ops).Result;

                res = response.Content.ReadFromJsonAsync<ApiReturnValue>().Result;

                if (res == null)
                {
                    m_Logger.LogError("Failed to delete remote volume: response is invalid.");

                    throw new InvalidOperationException();
                }

                // m_VolumeToken = res.Token;
            }
            catch (Exception ex)
            {
                m_Logger.LogError("Failed to delete remote volume: '{Exception}'.", ex);

                throw new InvalidOperationException();
            }

            return true;
        }

        public static string CreateVolume(IEnumerable<DerivedTypeSet>? derivedTypes, Core.Common.Configuration.MountConfiguration m_Configuration, Uri m_ServerUri, string? clientTag, TimeSpan? httpTimeout, ILogger m_Logger)
        {
            using HttpClient client = new();

            if (httpTimeout.HasValue && (httpTimeout.Value != TimeSpan.Zero))
            {
                client.Timeout = httpTimeout.Value;
            }

            MountRequest request = new() { ClientTag = clientTag, Configuration = m_Configuration };
            MountResponse? res = null;

            try
            {
                JsonSerializerOptions ops = new JsonSerializerOptions() { TypeInfoResolver = new PolymorphicTypeResolver(derivedTypes) };
                HttpResponseMessage response = client.PostAsJsonAsync($"{m_ServerUri}api/v1/volume", request, ops).Result;

#warning TODO: Use two-step decoding to capture actual response as well, and mind status code!!!

                res = response.Content.ReadFromJsonAsync<MountResponse>().Result;

                if (res == null)
                {
                    m_Logger.LogError("Failed to create remote volume: response is invalid.");

                    throw new InvalidOperationException();
                }

                return res.Token;
            }
            catch (Exception ex)
            {
                m_Logger.LogError("Failed to create remote volume: '{Exception}'.", ex);

                throw new InvalidOperationException();
            }
        }

        [Obsolete]
        public static string? GetVolumeForTag_Old(IEnumerable<DerivedTypeSet>? derivedTypes, Uri serverUri, string clientTag, TimeSpan? httpTimeout, ILogger logger)
        {
            return GetVolumeForTag(derivedTypes, serverUri, clientTag, httpTimeout, logger)?.Token;
        }

        public static VirtualVolume? GetVolumeForTag(IEnumerable<DerivedTypeSet>? derivedTypes, Uri serverUri, string clientTag, TimeSpan? httpTimeout, ILogger logger)
        {
            using HttpClient client = new();

            if (httpTimeout.HasValue && (httpTimeout.Value != TimeSpan.Zero))
            {
                client.Timeout = httpTimeout.Value;
            }

            try
            {
                JsonSerializerOptions ops = new JsonSerializerOptions() { TypeInfoResolver = new PolymorphicTypeResolver(derivedTypes) };
                HttpResponseMessage? response = client.GetAsync($"{serverUri}api/v1/volume?clientTag={clientTag}").Result;

                if (response.IsSuccessStatusCode == false)
                {
                    // TODO: Check if "not found"
                    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        return null;
                    }

                    logger.LogError("Could not query volume from server: {Response}", response.StatusCode);

                    throw new InvalidOperationException();
                }

                string resString = response.Content.ReadAsStringAsync().Result;

                ops.PropertyNameCaseInsensitive = true;

                MountResponse? res = JsonSerializer.Deserialize<MountResponse>(resString, ops);
                // MountResponse? res = response.Content.ReadFromJsonAsync<MountResponse>(ops).Result;
                // MountResponse? res = JsonSerializer.Deserialize<MountResponse>(response.Content.ReadAsStream(), ops);

                if (res == null)
                {
                    return null;
                }

                return new VirtualVolume(logger, serverUri, res.Token, res.Configuration, clientTag);
            }
            catch (Exception ex)
            {
                logger.LogError("Failed to query remote volume: '{Exception}'.", ex);

                throw new InvalidOperationException();
            }
        }

        public static bool SyncWorkspace(string volumeToken, Uri serverUri, uint revision, TimeSpan? httpTimeout, ILogger logger)
        {
            if (volumeToken == null)
            {
                return false;
            }

            using HttpClient client = new();

            if (httpTimeout.HasValue && (httpTimeout.Value != TimeSpan.Zero))
            {
                client.Timeout = httpTimeout.Value;
            }

            UnmountRequest request = new() { Token = volumeToken };
            ApiReturnValue? res = null;

            try
            {
                JsonSerializerOptions ops = new JsonSerializerOptions() { /*TypeInfoResolver = new PolymorphicTypeResolver(m_DerivedTypes)*/ };
                HttpResponseMessage response = client.PostAsJsonAsync($"{serverUri}api/v1/WorkspaceSync/Synchronize?volumeToken={volumeToken}&revision={revision}", request, ops).Result;

    #warning TODO
                // res = response.Content.ReadFromJsonAsync<SynchronizeWorkspaceResponse>().Result;

                //if (res == null)
                //{
                //    m_Logger.LogError("Failed to delete remote volume: response is invalid.");

                //    throw new InvalidOperationException();
                //}

                // m_VolumeToken = res.Token;
            }
            catch (Exception ex)
            {
                logger.LogError("Failed to delete remote volume: '{Exception}'.", ex);

                throw new InvalidOperationException();
            }

            return true;
        }
    }
}
