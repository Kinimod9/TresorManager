using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace TresorManager
{
    public static class ShellLinkHelper
    {
        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLinkRCW { }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        public static void CreateShortcut(string lnkPath, string targetExe, string arguments, string workingDir, string iconPath, int iconIndex, string description)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLinkRCW();
                link.SetPath(targetExe ?? "");
                link.SetArguments(arguments ?? "");
                link.SetWorkingDirectory(workingDir ?? "");
                link.SetDescription(description ?? "");
                if (!string.IsNullOrEmpty(iconPath))
                {
                    link.SetIconLocation(iconPath, iconIndex);
                }

                IPersistFile file = (IPersistFile)link;
                file.Save(lnkPath, false);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link))
                {
                    Marshal.ReleaseComObject(link);
                }
            }
        }

        public static string ReadShortcutTarget(string lnkPath)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLinkRCW();
                IPersistFile file = (IPersistFile)link;
                file.Load(lnkPath, 0); // STGM_READ

                var sb = new StringBuilder(1024);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                return sb.ToString();
            }
            catch
            {
                return "";
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link))
                {
                    Marshal.ReleaseComObject(link);
                }
            }
        }
    }
}
