using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace WarpSpeedChic
{
    class ProcInfo
    {
        public int Id;
        public string Name;
        public string Path;
        public string Description;
        public DateTime Started;
    }

    class AppRow
    {
        public string Key;
        public string Name;
        public bool Suggested;
        public string[] Services;
        public List<ProcInfo> Processes;
        public long Ram;
        public long Vram;
    }

    static class AppScanner
    {
        static readonly Dictionary<string, string> descriptions = new Dictionary<string, string>();
        static readonly Lazy<List<string>> antivirusFolders = new Lazy<List<string>>(FindAntivirusFolders);

        // The current user's programs. Anything Windows will not let us look at is left out.
        public static List<ProcInfo> Snapshot()
        {
            var result = new List<ProcInfo>();
            using (var me = Process.GetCurrentProcess())
            using (var identity = WindowsIdentity.GetCurrent())
            {
                foreach (var process in Process.GetProcesses())
                using (process)
                {
                    if (process.SessionId != me.SessionId || process.Id == me.Id) continue;
                    var path = PathIfOwnedBy(process.Id, identity.User);
                    if (path == null || antivirusFolders.Value.Any(f => IsInside(path, f))) continue;
                    try
                    {
                        result.Add(new ProcInfo { Id = process.Id, Name = process.ProcessName, Path = path, Description = Describe(path), Started = process.StartTime });
                    }
                    catch (InvalidOperationException) { } // it has just exited
                    catch (Win32Exception) { }
                }
            }
            return result;
        }

        public static List<AppRow> Group(List<ProcInfo> processes, List<CatalogApp> catalog, Dictionary<int, MemoryUse> memory, string windowsDir)
        {
            var known = new Dictionary<string, CatalogApp>(StringComparer.OrdinalIgnoreCase);
            foreach (var app in catalog)
                foreach (var name in app.Processes) known[name] = app;

            var rows = new Dictionary<string, AppRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in processes)
            {
                CatalogApp app;
                known.TryGetValue(process.Name, out app);
                if (Catalog.IsProtected(process.Name) || process.Path.IndexOf(@"\Windows Defender", StringComparison.OrdinalIgnoreCase) >= 0 || (app == null && IsInside(process.Path, windowsDir))) continue;

                var key = app == null ? KeyFor(process.Path) : app.Processes[0].ToLowerInvariant();
                AppRow row;
                if (!rows.TryGetValue(key, out row))
                {
                    row = new AppRow
                    {
                        Key = key,
                        Name = app != null ? app.Name : string.IsNullOrWhiteSpace(process.Description) ? process.Name : process.Description.Trim(),
                        Suggested = app != null && !app.NeverSuggest && app.Services.Length == 0, // a service means a VPN or remote access: the user's call
                        Services = app == null ? new string[0] : app.Services,
                        Processes = new List<ProcInfo>()
                    };
                    rows[key] = row;
                }
                MemoryUse use;
                memory.TryGetValue(process.Id, out use);
                row.Processes.Add(process);
                row.Ram += use.Ram;
                row.Vram += use.Vram;
            }
            return rows.Values.OrderByDescending(r => r.Ram).ToList();
        }

        // Many programs share a file name (javaw.exe), so the folder counts too. Numbers do not, because
        // folders are often named after the version and a tick has to survive an update.
        static string KeyFor(string path)
        {
            return Regex.Replace(path.ToLowerInvariant(), @"\d+(\.\d+)*", "#");
        }

        static bool IsInside(string path, string folder)
        {
            return path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string Describe(string path)
        {
            string text;
            if (descriptions.TryGetValue(path, out text)) return text;
            try { text = FileVersionInfo.GetVersionInfo(path).FileDescription; }
            catch (IOException) { }
            return descriptions[path] = text ?? "";
        }

        static List<string> FindAntivirusFolders()
        {
            var folders = new List<string>();
            foreach (var product in Memory.Query(@"root\SecurityCenter2", "SELECT pathToSignedProductExe FROM AntiVirusProduct"))
            {
                var exe = Environment.ExpandEnvironmentVariables((product["pathToSignedProductExe"] as string ?? "").Trim('"'));
                if (exe.Length < 4 || exe[1] != ':') continue; // Defender reports a link, not a file
                try
                {
                    var folder = Path.GetDirectoryName(exe);
                    if (folder != null && folder.Length > 3) folders.Add(folder);
                }
                catch (ArgumentException) { }
            }
            return folders;
        }

        // Without admin rights a SYSTEM process cannot be looked at, which comes back as null.
        public static SecurityIdentifier OwnerOf(int id)
        {
            var process = OpenProcess(QueryLimitedInformation, false, id);
            if (process == IntPtr.Zero) return null;
            var token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(process, TokenQuery, out token)) return null;
                using (var owner = new WindowsIdentity(token)) return owner.User;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
                CloseHandle(process);
            }
        }

        static string PathIfOwnedBy(int id, SecurityIdentifier user)
        {
            if (OwnerOf(id) != user) return null;
            var process = OpenProcess(QueryLimitedInformation, false, id);
            if (process == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(1024);
                var size = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
            }
            finally { CloseHandle(process); }
        }

        const int QueryLimitedInformation = 0x1000;
        const int TokenQuery = 0x0008;

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll")]
        static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
    }
}
