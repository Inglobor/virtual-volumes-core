using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common
{
    public class ExceptionLogger : IDisposable
    {
        private readonly ILogger m_Logger;

        public ExceptionLogger(ILogger logger)
        {
            m_Logger = logger;
            System.AppDomain.CurrentDomain.FirstChanceException += FirstChanceExceptionHandler;
            System.AppDomain.CurrentDomain.UnhandledException += UnhandledExceptionHandler;
            TaskScheduler.UnobservedTaskException += UnobservedTaskExceptionHandler;
        }

        private void UnobservedTaskExceptionHandler(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            m_Logger.LogError("Unobserved task exception: {Exception}", e.Exception);
        }

        private void FirstChanceExceptionHandler(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            //if (s_IgnoredExceptions.Contains(e.Exception.Message))
            //{
            //    return;
            //}

            m_Logger.LogWarning("First-chance exception: {Exception}", e.Exception);
        }

        private void UnhandledExceptionHandler(object? sender, System.UnhandledExceptionEventArgs e)
        {
            Console.Error.WriteLine($"Unhandled exception: {e.ExceptionObject}");
            m_Logger.LogCritical("Unhandled exception: {Exception}", e.ExceptionObject.ToString());
        }

        private bool m_DisposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    System.AppDomain.CurrentDomain.FirstChanceException -= FirstChanceExceptionHandler;
                    System.AppDomain.CurrentDomain.UnhandledException -= UnhandledExceptionHandler;
                    TaskScheduler.UnobservedTaskException -= UnobservedTaskExceptionHandler;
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
