using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace StudentTest.Services
{
    /// <summary>
    /// Resolves managed (.dll) and native (e_sqlite3.dll, OpenCvSharpExtern.dll) libraries
    /// from the organized "lib" subfolder during standard builds, while remaining fully
    /// compatible with single-file self-extracting releases.
    /// </summary>
    internal static class LibraryLoader
    {
        private static bool _initialized;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        [ModuleInitializer]
        internal static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            string baseDir = AppContext.BaseDirectory;
            string libDir = Path.Combine(baseDir, "lib");
            if (!Directory.Exists(libDir))
            {
                return;
            }

            string nativeWinX64Dir = Path.Combine(libDir, "runtimes", "win-x64", "native");
            if (Directory.Exists(nativeWinX64Dir))
            {
                try { SetDllDirectory(nativeWinX64Dir); } catch { }
            }

            AssemblyLoadContext.Default.Resolving += (context, assemblyName) =>
            {
                if (string.IsNullOrWhiteSpace(assemblyName.Name))
                    return null;

                string candidate = Path.Combine(libDir, assemblyName.Name + ".dll");
                if (File.Exists(candidate))
                {
                    return context.LoadFromAssemblyPath(candidate);
                }

                // Fallback for satellite resource assemblies inside lib/<culture>/
                if (!string.IsNullOrWhiteSpace(assemblyName.CultureName))
                {
                    string sat = Path.Combine(libDir, assemblyName.CultureName, assemblyName.Name + ".dll");
                    if (File.Exists(sat))
                    {
                        return context.LoadFromAssemblyPath(sat);
                    }
                }

                return null;
            };

            AssemblyLoadContext.Default.ResolvingUnmanagedDll += (_, unmanagedDllName) =>
            {
                string fileName = unmanagedDllName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                    ? unmanagedDllName
                    : unmanagedDllName + ".dll";

                string[] searchPaths =
                {
                    Path.Combine(nativeWinX64Dir, fileName),
                    Path.Combine(libDir, fileName),
                };

                foreach (string path in searchPaths)
                {
                    if (File.Exists(path) && NativeLibrary.TryLoad(path, out IntPtr handle))
                    {
                        return handle;
                    }
                }

                return IntPtr.Zero;
            };
        }
    }
}

