using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Wrappers.Common;

namespace WW.VV.Tests.Common
{
    public interface ITestContextFactory
    {
        ITestContext BuildTestContext();
    }

    public interface ITestContext: IDisposable
    {
        IFileSystemWrapper GetFileSystem();
        object? GetObject(string? tag) => null;
    }

    public abstract class TestContextBase : ITestContext
    {
        public abstract IFileSystemWrapper GetFileSystem();

        ~TestContextBase()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(true);
        }

        protected virtual void Dispose(bool disposing)
        {
        }
    }

    class WrapperBuilderTestContextFactory : ITestContextFactory
    {
        private readonly Func<IFileSystemWrapper> m_WrapperBuilder;

        public WrapperBuilderTestContextFactory(Func<IFileSystemWrapper> wrapperBuilder)
        {
            m_WrapperBuilder = wrapperBuilder;
        }

        public ITestContext BuildTestContext()
        {
            return new WrapperBuilderTestContext(m_WrapperBuilder.Invoke());
        }
    }

    class WrapperBuilderTestContext : ITestContext
    {
        private readonly IFileSystemWrapper m_FileSystemWrapper;

        public WrapperBuilderTestContext(IFileSystemWrapper fileSystemWrapper)
        {
            m_FileSystemWrapper = fileSystemWrapper;
        }

        public IFileSystemWrapper GetFileSystem()
        {
            return m_FileSystemWrapper;
        }

        ~WrapperBuilderTestContext()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(true);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_FileSystemWrapper.Dispose();
            }
        }
    }
}
