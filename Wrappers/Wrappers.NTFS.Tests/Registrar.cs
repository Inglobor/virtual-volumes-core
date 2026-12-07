using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Wrappers.NTFS.Tests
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

        }
    }
}
