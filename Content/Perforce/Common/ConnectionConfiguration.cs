using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Content.Perforce.Common
{
    /// <summary>
    /// Defines connection configuration for a P4 server - server address, port, (protocol, )...
    /// </summary>
    public class ConnectionConfiguration
    {
        /// <summary>
        /// Server address (DNS name or IP), including port and possible prefix (`SSL:`).
        /// </summary>
        public string? ServerAddress { get; init; }
        public string? User { get; init; }
        /// <summary>
        /// Path of the tickets file to use.
        /// </summary>
        public string? Tickets { get; init; }
        public string? TrustFile { get; init; }

        public ConnectionConfiguration()
        {
        }

        public ConnectionConfiguration(string? serverAddress, string? user, string? tickets)
        {
            ServerAddress = serverAddress;
            User = user;
            Tickets = tickets;
        }

        public ConnectionConfiguration Clone()
        {
            // The type is immutable
            return this;
        }
    }
}
