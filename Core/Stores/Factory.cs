using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Core.Stores;

public static class Factory
{
    public static ILocalStore GetStore(string storageRootPath, Microsoft.Extensions.Logging.ILogger? logger = null)
    {
        //return new DefaultStore(storageRootPath); 
        return new OnDemandStore(storageRootPath, logger: logger); 
    }
    public static ILocalStore GetOnDemandStore(string storageRootPath, Microsoft.Extensions.Logging.ILogger? logger = null, bool createAlways = true, ulong? volumeFreeSpaceThreshold = null)
    {
        return new OnDemandStore(storageRootPath, logger: logger, fromScratch: createAlways, volumeFreeSpaceThreshold: volumeFreeSpaceThreshold);
    }
}
