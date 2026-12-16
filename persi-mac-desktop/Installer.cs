using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

// Persi Mac Desktop Setup (Windows 11 x64 only).
// Compiled by GitHub Actions on windows-latest (/platform:x64).
// Payload.zip embedded as manifest resource contains the PREBUILT
// PersiMacDesktop.exe + PersiMacButtons.exe (compiled in CI), README,
// UNINSTALL.bat and RESTORE_TASKBAR.bat. Nothing is compiled on the
// user's PC and no .bat file is run during install.
static class InstallerProgram
{
    [STAThread]
    static void Main()
    {
        if (!Environment.Is64BitOperatingSystem || !Environment.Is64BitProcess)
        { MessageBox.Show("Requires Windows 11 64-bit (x64).", "Persi Mac Desktop Setup"); return; }
        int build = 0;
        try {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                if (k != null) int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber")), out build);
        } catch { }
        if (build < 22000)
        { MessageBox.Show("Requires Windows 11 (build 22000+). Detected build: " + build, "Persi Mac Desktop Setup"); return; }

        string dest = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Programs\PersiMacDesktop");
        try
        {
            // Stop any running copy so files can be replaced.
            foreach (string name in new string[] { "PersiMacDesktop", "PersiMacButtons" })
                foreach (Process p in Process.GetProcessesByName(name))
                    try { p.Kill(); p.WaitForExit(3000); } catch { }

            Directory.CreateDirectory(dest);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.zip"))
            {
                if (s == null) { MessageBox.Show("Payload missing in Setup.exe", "Persi Mac Desktop Setup"); return; }
                using (ZipArchive zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string target = Path.Combine(dest, entry.Name);
                        using (Stream es = entry.Open())
                        using (FileStream f = File.Create(target)) es.CopyTo(f);
                    }
                }
            }

            string exe = Path.Combine(dest, "PersiMacDesktop.exe");
            if (!File.Exists(exe)) { MessageBox.Show("Install failed: PersiMacDesktop.exe not extracted.", "Persi Mac Desktop Setup"); return; }

            // Start Menu shortcut (WScript.Shell late binding, no extra deps).
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell,
                    new object[] { Path.Combine(programs, "Persi Mac Desktop.lnk") });
                Type linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { exe });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { dest });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            } catch { /* shortcut is best-effort; startup entry below still works */ }

            // Automatic startup after Windows login (HKCU Run, no admin).
            using (RegistryKey run = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                if (run != null) run.SetValue("PersiMacDesktop", "\"" + exe + "\"");

            MessageBox.Show(
                "Persi Mac Desktop installed.\n\n" +
                "Menu bar (top) + Dock (bottom) will appear and the Windows taskbar will hide.\n" +
                "Alt+Space = Spotlight, Ctrl+Alt+L = Launchpad.\n" +
                "Quit anytime from the tray icon - the Windows taskbar comes back.\n" +
                "It will also start automatically after Windows login.",
                "Persi Mac Desktop Setup");
            Process.Start(exe);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Install failed: " + ex.Message, "Persi Mac Desktop Setup");
        }
    }
}
