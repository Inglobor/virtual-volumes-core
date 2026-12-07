using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common.Logging
{
    public class ForwardingLogger : Microsoft.Extensions.Logging.ILogger
    {
        private readonly ILogger m_Logger;
        private readonly LogLevel m_LogLevel;

        public ForwardingLogger(ILogger logger, LogLevel level)
        {
            m_Logger = logger;
            m_LogLevel = level;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return m_Logger.BeginScope(state);
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return (m_LogLevel >= logLevel);
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            m_Logger.Log(logLevel, eventId, state, exception, formatter);
        }
    }
}
