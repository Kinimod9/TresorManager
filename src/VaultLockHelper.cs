using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace TresorManager
{
    public static class VaultLockHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strAppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string strServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames, uint nApplications, [In] RM_UNIQUE_PROCESS[] rgApplications, uint nServices, string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo, [In, Out] RM_PROCESS_INFO[] rgAffectedApps, ref uint lpdwRebootReasons);

        private static readonly HashSet<string> ProtectedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "chrome", "msedge", "firefox", "brave", "opera",
            "dwm", "csrss", "svchost", "searchindexer", "searchprotocolhost",
            "powershell", "pwsh", "windowsterminal", "cmd", "tresormanager"
        };

        private static readonly HashSet<string> ForceKillViewers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "photos", "photosapp", "microsoft.photos", "vlc", "wmplayer", "mspaint", "i_view64", "i_view32"
        };

        public static int[] GetLockingPids(string[] files)
        {
            if (files == null || files.Length == 0) return new int[0];
            uint handle;
            if (RmStartSession(out handle, 0, Guid.NewGuid().ToString("N")) != 0) return new int[0];
            try
            {
                if (RmRegisterResources(handle, (uint)files.Length, files, 0, null, 0, null) != 0) return new int[0];
                uint needed = 0, count = 0, reasons = 0;
                int res = RmGetList(handle, out needed, ref count, null, ref reasons);
                if (res == 234 && needed > 0)
                {
                    var infos = new RM_PROCESS_INFO[needed];
                    count = needed;
                    if (RmGetList(handle, out needed, ref count, infos, ref reasons) == 0)
                    {
                        var pids = new HashSet<int>();
                        for (int i = 0; i < count; i++) pids.Add(infos[i].Process.dwProcessId);
                        int[] arr = new int[pids.Count];
                        pids.CopyTo(arr);
                        return arr;
                    }
                }
                return new int[0];
            }
            finally
            {
                RmEndSession(handle);
            }
        }

        public static void CloseLockingViewerApps(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return;
            string[] files;
            try
            {
                files = Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }

            if (files.Length == 0) return;
            int[] pids = GetLockingPids(files);
            int currentPid = Process.GetCurrentProcess().Id;

            foreach (int pid in pids)
            {
                if (pid == currentPid) continue;
                try
                {
                    using (var proc = Process.GetProcessById(pid))
                    {
                        string name = proc.ProcessName ?? "";
                        if (ProtectedProcesses.Contains(name)) continue;

                        if (proc.MainWindowHandle != IntPtr.Zero)
                        {
                            proc.CloseMainWindow();
                            proc.WaitForExit(3000);
                        }
                        if (!proc.HasExited && ForceKillViewers.Contains(name))
                        {
                            proc.Kill();
                            proc.WaitForExit(1500);
                        }
                    }
                }
                catch { }
            }
        }

        public static bool IsExplorerFolderOpen(string folderPath)
        {
            string target = Path.GetFullPath(folderPath).TrimEnd('\\');
            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return false;

            object shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                dynamic dynShell = shell;
                dynamic windows = dynShell.Windows();
                int count = (int)windows.Count;

                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        dynamic win = windows.Item(i);
                        if (win == null) continue;
                        string fullName = (string)win.FullName;
                        if (string.IsNullOrEmpty(fullName) ||
                            !fullName.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string loc = (string)win.Document.Folder.Self.Path;
                        if (string.IsNullOrEmpty(loc)) continue;

                        string norm = Path.GetFullPath(loc).TrimEnd('\\');
                        if (norm.Equals(target, StringComparison.OrdinalIgnoreCase) ||
                            norm.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (shell != null && Marshal.IsComObject(shell))
                {
                    Marshal.ReleaseComObject(shell);
                }
            }
            return false;
        }
    }
}
