using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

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

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static TimeSpan GetSystemIdleTime()
        {
            var info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(info);
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            uint elapsedMs = unchecked((uint)Environment.TickCount - info.dwTime);
            return TimeSpan.FromMilliseconds(elapsedMs);
        }

        private const int SW_RESTORE = 9;
        private const int SW_SHOW = 5;

        private static readonly HashSet<string> ProtectedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "chrome", "msedge", "firefox", "brave", "opera", "vivaldi",
            "dwm", "csrss", "svchost", "searchindexer", "searchprotocolhost", "msmpeng",
            "powershell", "pwsh", "windowsterminal", "cmd", "tresormanager"
        };

        private static readonly HashSet<string> ForceKillViewers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "photos", "photosapp", "microsoft.photos", "photosservice",
            "microsoft.media.player", "vlc", "wmplayer", "mspaint",
            "i_view64", "i_view32", "sumatrapdf", "quicklook"
        };

        public static int[] GetLockingPids(string[] files)
        {
            if (files == null || files.Length == 0) return new int[0];
            var allPids = new HashSet<int>();

            const int batchSize = 200;
            for (int start = 0; start < files.Length; start += batchSize)
            {
                int len = Math.Min(batchSize, files.Length - start);
                string[] batch = new string[len];
                Array.Copy(files, start, batch, 0, len);
                CollectLockingPidsBatch(batch, allPids);
            }

            int[] arr = new int[allPids.Count];
            allPids.CopyTo(arr);
            return arr;
        }

        private static void CollectLockingPidsBatch(string[] files, HashSet<int> pids)
        {
            uint handle;
            if (RmStartSession(out handle, 0, Guid.NewGuid().ToString("N")) != 0) return;
            try
            {
                if (RmRegisterResources(handle, (uint)files.Length, files, 0, null, 0, null) != 0) return;
                uint needed = 0, count = 0, reasons = 0;
                int res = RmGetList(handle, out needed, ref count, null, ref reasons);
                if (res == 234 && needed > 0)
                {
                    var infos = new RM_PROCESS_INFO[needed];
                    count = needed;
                    if (RmGetList(handle, out needed, ref count, infos, ref reasons) == 0)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            pids.Add(infos[i].Process.dwProcessId);
                        }
                    }
                }
            }
            catch { }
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
            IntPtr dummy;
            return TryFindExplorerWindow(folderPath, out dummy);
        }

        public static void FocusOrOpenExplorerFolder(string folderPath)
        {
            IntPtr hwnd;
            if (TryFindExplorerWindow(folderPath, out hwnd) && hwnd != IntPtr.Zero)
            {
                if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                else ShowWindow(hwnd, SW_SHOW);
                SetForegroundWindow(hwnd);
                return;
            }

            Process.Start("explorer.exe", "\"" + folderPath + "\"");
        }

        public static void CloseExplorerFolderWindows(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return;
            string target = Path.GetFullPath(folderPath).TrimEnd('\\');
            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return;

            object shell = null;
            object windowsObj = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                dynamic dynShell = shell;
                windowsObj = dynShell.Windows();
                if (windowsObj == null) return;

                dynamic windows = windowsObj;
                int count = (int)windows.Count;
                for (int i = count - 1; i >= 0; i--)
                {
                    object winObj = null;
                    object docObj = null;
                    object folderObj = null;
                    object selfObj = null;
                    try
                    {
                        winObj = windows.Item(i);
                        if (winObj == null) continue;
                        dynamic win = winObj;
                        string fullName = (string)win.FullName;
                        if (string.IsNullOrEmpty(fullName) ||
                            !fullName.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        docObj = win.Document;
                        if (docObj == null) continue;
                        folderObj = ((dynamic)docObj).Folder;
                        if (folderObj == null) continue;
                        selfObj = ((dynamic)folderObj).Self;
                        if (selfObj == null) continue;

                        string loc = (string)((dynamic)selfObj).Path;
                        if (string.IsNullOrEmpty(loc)) continue;

                        string norm = Path.GetFullPath(loc).TrimEnd('\\');
                        if (norm.Equals(target, StringComparison.OrdinalIgnoreCase) ||
                            norm.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase))
                        {
                            try { win.Quit(); } catch { }
                        }
                    }
                    catch { }
                    finally
                    {
                        ReleaseCom(selfObj);
                        ReleaseCom(folderObj);
                        ReleaseCom(docObj);
                        ReleaseCom(winObj);
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(windowsObj);
                ReleaseCom(shell);
            }
        }

        private static bool TryFindExplorerWindow(string folderPath, out IntPtr foundHwnd)
        {
            foundHwnd = IntPtr.Zero;
            if (string.IsNullOrWhiteSpace(folderPath)) return false;

            string target = Path.GetFullPath(folderPath).TrimEnd('\\');
            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return false;

            object shell = null;
            object windowsObj = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                dynamic dynShell = shell;
                windowsObj = dynShell.Windows();
                if (windowsObj == null) return false;

                dynamic windows = windowsObj;
                int count = (int)windows.Count;

                for (int i = 0; i < count; i++)
                {
                    object winObj = null;
                    object docObj = null;
                    object folderObj = null;
                    object selfObj = null;
                    try
                    {
                        winObj = windows.Item(i);
                        if (winObj == null) continue;
                        dynamic win = winObj;

                        string fullName = (string)win.FullName;
                        if (string.IsNullOrEmpty(fullName) ||
                            !fullName.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        docObj = win.Document;
                        if (docObj == null) continue;
                        folderObj = ((dynamic)docObj).Folder;
                        if (folderObj == null) continue;
                        selfObj = ((dynamic)folderObj).Self;
                        if (selfObj == null) continue;

                        string loc = (string)((dynamic)selfObj).Path;
                        if (string.IsNullOrEmpty(loc)) continue;

                        string norm = Path.GetFullPath(loc).TrimEnd('\\');
                        if (norm.Equals(target, StringComparison.OrdinalIgnoreCase) ||
                            norm.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase))
                        {
                            try { foundHwnd = new IntPtr((long)win.HWND); } catch { }
                            return true;
                        }
                    }
                    catch { }
                    finally
                    {
                        ReleaseCom(selfObj);
                        ReleaseCom(folderObj);
                        ReleaseCom(docObj);
                        ReleaseCom(winObj);
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(windowsObj);
                ReleaseCom(shell);
            }
            return false;
        }

        public static bool BringExistingWindowToFront(string titlePrefix)
        {
            IntPtr matched = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                if (sb.ToString().StartsWith(titlePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    matched = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (matched != IntPtr.Zero)
            {
                if (IsIconic(matched)) ShowWindow(matched, SW_RESTORE);
                else ShowWindow(matched, SW_SHOW);
                SetForegroundWindow(matched);
                return true;
            }
            return false;
        }

        public static int CleanWindowsRecentTraces(string pathPrefixToMatch = null)
        {
            int removed = 0;
            try
            {
                string recentDir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                if (string.IsNullOrEmpty(recentDir) || !Directory.Exists(recentDir)) return 0;

                string matchPrefix = string.IsNullOrWhiteSpace(pathPrefixToMatch)
                    ? VaultConfig.CoreRoot
                    : pathPrefixToMatch;
                matchPrefix = Path.GetFullPath(matchPrefix).TrimEnd('\\');

                Type wshType = Type.GetTypeFromProgID("WScript.Shell");
                if (wshType == null) return 0;

                object wsh = null;
                try
                {
                    wsh = Activator.CreateInstance(wshType);
                    dynamic dynWsh = wsh;

                    foreach (string lnk in Directory.GetFiles(recentDir, "*.lnk"))
                    {
                        object scObj = null;
                        bool shouldDelete = false;
                        try
                        {
                            scObj = dynWsh.CreateShortcut(lnk);
                            string target = (string)((dynamic)scObj).TargetPath;
                            if (!string.IsNullOrEmpty(target))
                            {
                                string normTarget = target.TrimEnd('\\');
                                if (normTarget.Equals(matchPrefix, StringComparison.OrdinalIgnoreCase) ||
                                    normTarget.StartsWith(matchPrefix + "\\", StringComparison.OrdinalIgnoreCase))
                                {
                                    shouldDelete = true;
                                }
                            }
                        }
                        catch { }
                        finally
                        {
                            ReleaseCom(scObj);
                        }

                        if (shouldDelete)
                        {
                            try
                            {
                                File.Delete(lnk);
                                removed++;
                            }
                            catch { }
                        }
                    }
                }
                finally
                {
                    ReleaseCom(wsh);
                }

                removed += CleanOfficeMruTraces(matchPrefix);
            }
            catch { }
            return removed;
        }

        public static int CleanOfficeMruTraces(string pathPrefixToMatch = null)
        {
            int removed = 0;
            try
            {
                string matchPrefix = string.IsNullOrWhiteSpace(pathPrefixToMatch)
                    ? VaultConfig.CoreRoot
                    : pathPrefixToMatch;
                matchPrefix = Path.GetFullPath(matchPrefix).TrimEnd('\\');

                using (var officeKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office", false))
                {
                    if (officeKey == null) return 0;
                    string[] apps = new[] { "Word", "Excel", "PowerPoint" };
                    string[] mruFolders = new[] { "File MRU", "Place MRU" };

                    foreach (string ver in officeKey.GetSubKeyNames())
                    {
                        foreach (string app in apps)
                        {
                            string appBase = @"Software\Microsoft\Office\" + ver + @"\" + app;

                            foreach (string mru in mruFolders)
                            {
                                removed += DeleteMatchingMruValues(appBase + @"\" + mru, matchPrefix);
                            }

                            string userMruBase = appBase + @"\User MRU";
                            using (var userMruKey = Registry.CurrentUser.OpenSubKey(userMruBase, false))
                            {
                                if (userMruKey == null) continue;
                                foreach (string profile in userMruKey.GetSubKeyNames())
                                {
                                    foreach (string mru in mruFolders)
                                    {
                                        removed += DeleteMatchingMruValues(userMruBase + @"\" + profile + @"\" + mru, matchPrefix);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return removed;
        }

        private static int DeleteMatchingMruValues(string subKeyPath, string matchPrefix)
        {
            int count = 0;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(subKeyPath, true))
                {
                    if (key == null) return 0;
                    foreach (string valName in key.GetValueNames())
                    {
                        object val = key.GetValue(valName);
                        string s = val as string;
                        if (!string.IsNullOrEmpty(s) &&
                            s.IndexOf(matchPrefix, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            try
                            {
                                key.DeleteValue(valName, false);
                                count++;
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }
            return count;
        }

        private static void ReleaseCom(object obj)
        {
            try
            {
                if (obj != null && Marshal.IsComObject(obj))
                {
                    Marshal.ReleaseComObject(obj);
                }
            }
            catch { }
        }
    }
}
