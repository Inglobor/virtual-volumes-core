using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common.Logging
{
    public static class LoggerExtensions
    {
        public static ILogger Sanitize(ILogger? logger)
        {
            return logger ?? NullLogger.Instance;
        }
    }
}
