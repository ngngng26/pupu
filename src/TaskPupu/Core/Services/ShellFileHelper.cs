using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace TaskPupu.Core.Services
{
    /// <summary>
    /// Shell-based file and folder access helpers.
    ///
    /// Explorer is deliberately not launched by name. Directly starting
    /// explorer.exe can fail with 0xc0000142, and an elevated process can get
    /// access-denied when it tries to hand a path to the shell. These helpers
    /// first use the shell item APIs, then ShellExecuteEx, and only then a
    /// normal Process.Start fallback.
    /// </summary>
    internal static class ShellFileHelper
    {
        private const uint SeeMaskNoAsync = 0x00000100;
        private const int SwShow = 5;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHParseDisplayName(
            string pszName,
            IntPtr pbc,
            out IntPtr ppidl,
            uint sfgaoIn,
            out uint psfgaoOut);

        [DllImport("shell32.dll", PreserveSig = true)]
        private static extern int SHOpenFolderAndSelectItems(
            IntPtr pidlFolder,
            uint cidl,
            [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] IntPtr[] apidl,
            uint dwFlags);

        [DllImport("shell32.dll")]
        private static extern void ILFree(IntPtr pidl);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellExecuteInfo
        {
            public int cbSize;
            public uint fMask;
            public IntPtr hwnd;
            public string lpVerb;
            public string lpFile;
            public string lpParameters;
            public string lpDirectory;
            public int nShow;
            public IntPtr hInstApp;
            public IntPtr lpIDList;
            public string lpClass;
            public IntPtr hkeyClass;
            public uint dwHotKey;
            public IntPtr hIcon;
            public IntPtr hProcess;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

        public static bool OpenFolder(string folder)
        {
            var path = NormalizeExistingDirectory(folder);
            if (path == null)
            {
                return false;
            }

            if (OpenFolderByPidl(path))
            {
                return true;
            }

            if (ShellExecute(path, "open"))
            {
                return true;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool OpenFolderByShell(string folder)
        {
            var path = NormalizeExistingDirectory(folder);
            if (path == null)
            {
                return false;
            }

            var info = new ShellExecuteInfo
            {
                cbSize = Marshal.SizeOf(typeof(ShellExecuteInfo)),
                fMask = 0,
                hwnd = IntPtr.Zero,
                lpVerb = "open",
                lpFile = path,
                lpParameters = null,
                lpDirectory = null,
                nShow = SwShow,
                hInstApp = IntPtr.Zero,
                lpIDList = IntPtr.Zero,
                lpClass = null,
                hkeyClass = IntPtr.Zero,
                dwHotKey = 0,
                hIcon = IntPtr.Zero,
                hProcess = IntPtr.Zero
            };

            try
            {
                return ShellExecuteEx(ref info);
            }
            catch
            {
                return false;
            }
        }

        public static bool RevealInFolder(string file)
        {
            var path = NormalizeExistingFile(file);
            if (path == null)
            {
                return false;
            }

            if (OpenFolderAndSelectByPidl(path))
            {
                return true;
            }

            // Some shell configurations reject selecting an item but still
            // allow the containing folder to be opened.
            var parent = Path.GetDirectoryName(path);
            if (OpenFolderByPidl(parent) || ShellExecute(parent, "open"))
            {
                return true;
            }

            return false;
        }

        public static bool OpenFile(string file)
        {
            var path = NormalizeExistingFile(file);
            if (path == null)
            {
                return false;
            }

            if (ShellExecute(path, "open"))
            {
                return true;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string NormalizeExistingFile(string path)
        {
            var normalized = Normalize(path);
            return normalized != null && File.Exists(normalized) ? normalized : null;
        }

        public static string NormalizeExistingDirectory(string path)
        {
            var normalized = Normalize(path);
            return normalized != null && Directory.Exists(normalized) ? normalized : null;
        }

        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                var value = path.Trim().Trim('"');
                if (value.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                {
                    value = @"\\" + value.Substring(8);
                }
                else if (value.StartsWith(@"\\?\", StringComparison.Ordinal))
                {
                    value = value.Substring(4);
                }

                return Path.GetFullPath(value);
            }
            catch
            {
                return null;
            }
        }

        private static bool OpenFolderByPidl(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return false;
            }

            var pidl = IntPtr.Zero;
            try
            {
                if (SHParseDisplayName(folder, IntPtr.Zero, out pidl, 0, out _) != 0 ||
                    pidl == IntPtr.Zero)
                {
                    return false;
                }

                return SHOpenFolderAndSelectItems(pidl, 0, null, 0) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (pidl != IntPtr.Zero)
                {
                    ILFree(pidl);
                }
            }
        }

        private static bool OpenFolderAndSelectByPidl(string file)
        {
            var pidl = IntPtr.Zero;
            try
            {
                if (SHParseDisplayName(file, IntPtr.Zero, out pidl, 0, out _) != 0 ||
                    pidl == IntPtr.Zero)
                {
                    return false;
                }

                return SHOpenFolderAndSelectItems(pidl, 0, null, 0) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (pidl != IntPtr.Zero)
                {
                    ILFree(pidl);
                }
            }
        }

        private static bool ShellExecute(string path, string verb)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var info = new ShellExecuteInfo
            {
                cbSize = Marshal.SizeOf(typeof(ShellExecuteInfo)),
                fMask = SeeMaskNoAsync,
                hwnd = IntPtr.Zero,
                lpVerb = verb,
                lpFile = path,
                lpParameters = null,
                lpDirectory = null,
                nShow = SwShow,
                hInstApp = IntPtr.Zero,
                lpIDList = IntPtr.Zero,
                lpClass = null,
                hkeyClass = IntPtr.Zero,
                dwHotKey = 0,
                hIcon = IntPtr.Zero,
                hProcess = IntPtr.Zero
            };

            try
            {
                return ShellExecuteEx(ref info);
            }
            catch
            {
                return false;
            }
        }
    }
}
