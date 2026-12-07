using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Layers.Perforce.Workspace.Configuration;

namespace WW.VV.Layers.Perforce.Workspace
{
    public static class IVolumeBuilderExtensions
    {
        public static IVolumeBuilder WithPerforceWorkspaceLayer(this IVolumeBuilder builder, ConnectionConfiguration server, string workspaceName, string layerName, string? workspacePrefix = null, string? layerLogicalPath = null, bool readOnlyFiles = true, string? storeRoot = null, string? proxyUrl = null)
        {
            builder.WithLayer(new Configuration.Configuration(layerName, layerLogicalPath, server, readOnlyFiles) { WorkspaceName = workspaceName, WorkspacePrefix = workspacePrefix, StoreRoot = storeRoot, ProxyUrl = proxyUrl });

            LocalRegistrar.RegisterTypes(builder.TypeRegistry);

            return builder;
        }
    }
}
