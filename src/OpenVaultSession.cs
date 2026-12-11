using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TresorManager
{
    public class OpenVaultSession : IDisposable
    {
        public VaultEntry Entry { get; set; }
        public ProtectedSessionSecret Secret { get; set; }
        public DateTime OpenedAt { get; set; }
        public bool ExplorerSeen { get; set; }
        public bool IsLocking { get; set; }
        public Mutex VaultMutex { get; set; }

        public void Dispose()
        {
            if (Secret != null)
            {
                Secret.Dispose();
                Secret = null;
            }
            if (VaultMutex != null)
            {
                try { VaultMutex.ReleaseMutex(); } catch { }
                try { VaultMutex.Dispose(); } catch { }
                VaultMutex = null;
            }
        }
    }
}
