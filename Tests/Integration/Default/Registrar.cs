using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Tests.Integration.Default
{
    /// <summary>
    /// Adds assemblies providing test cases and setups used in this assembly (including itself).
    /// </summary>
    public static class Registrar
    {
        /// <summary>
        /// Registers assemblies contributing test cases and setups to this assembly.
        /// </summary>
        /// <param name="assemblies"></param>
        public static void RegisterTestSources(HashSet<Assembly> assemblies)
        {
            // Register self
            assemblies.Add(Assembly.GetExecutingAssembly());

            // Register dependents
            WW.VV.Wrappers.NTFS.Registrar.RegisterTestSources(assemblies);
            WW.VV.Wrappers.NTFS.Tests.Registrar.RegisterTestSources(assemblies);
            WW.VV.Wrappers.VV.Tests.Registrar.RegisterTestSources(assemblies);
            WW.VV.Layers.LocalMirror.Tests.Registrar.RegisterTestSources(assemblies);
            WW.VV.Layers.PerforceMirror.Tests.Registrar.RegisterTestSources(assemblies);
        }
    }
}
