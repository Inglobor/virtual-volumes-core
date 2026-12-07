using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common
{
    public class FirstChanceExceptionLogger : IDisposable
    {
        private readonly ILogger m_Logger;

        public FirstChanceExceptionLogger(ILogger logger)
        {
            m_Logger = logger;
            System.AppDomain.CurrentDomain.FirstChanceException += FirstChanceExceptionHandler;
        }

        private void FirstChanceExceptionHandler(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            //if (s_IgnoredExceptions.Contains(e.Exception.Message))
            //{
            //    return;
            //}

            m_Logger.LogWarning("First-chance exception observed: {Exception}", e.Exception);
        }

        private bool m_DisposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    System.AppDomain.CurrentDomain.FirstChanceException -= FirstChanceExceptionHandler;
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
