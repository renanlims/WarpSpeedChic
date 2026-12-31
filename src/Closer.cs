using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WarpSpeedChic
{
    class CloseResult
    {
        public List<ClosedApp> Closed = new List<ClosedApp>();
        public List<string> Failed = new List<string>();
        public bool ServicesDeclined;
    }

    static class Closer
    {
        // askForce gets the names of apps that still show a window; runServices gets "stop" and service names.
        public static CloseResult Close(List<AppRow> rows, int waitMs, Func<List<string>, bool> askForce, Func<string, string[], bool> runServices)
        {
            var result = new CloseResult();
            var records = rows.ToDictionary(r => r, Remember); // before closing: some details need the app running

            var services = records.Values.SelectMany(c => c.Services).Distinct().ToArray();
            if (services.Length > 0 && !runServices("stop", services))
            {
                result.ServicesDeclined = true;
                // One of several may still have stopped; that one has to come back later.
                foreach (var record in records.Values) record.Services = record.Services.Where(s => !WarpSpeedChic.Services.IsRunning(s)).ToArray();
            }

            var windowed = rows.Where(ShowsWindow).ToList();
            foreach (var row in windowed)
                foreach (var process in row.Processes.Where(IsAlive))
                    foreach (var window in WindowsOf(process.Id)) PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero);

            var timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < waitMs && windowed.Any(r => r.Processes.Any(IsAlive))) Thread.Sleep(100);

            // A row is all or nothing: ending the helpers of an app that is asking to save would break it.
            var refusing = rows.Where(ShowsWindow).ToList();
            var spared = refusing.Count > 0 && !askForce(refusing.Select(r => r.Name).ToList()) ? refusing : new List<AppRow>();
            foreach (var row in rows)
            {
                if (!spared.Contains(row)) foreach (var process in row.Processes) Kill(process);
                var closed = !row.Processes.Any(IsAlive);
                if (!closed) result.Failed.Add(row.Name);
                // An app that stayed open is still recorded if its service was stopped, so the service comes back.
                if (closed || records[row].Services.Length > 0) result.Closed.Add(records[row]);
            }
            return result;
        }

        // Returns the names of apps that could not be brought back.
        public static List<string> Reopen(List<ClosedApp> apps, HashSet<string> runningKeys, Func<string, string[], bool> runServices)
        {
            var failed = new List<string>();
            var withServices = apps.Where(a => a.Services != null && a.Services.Length > 0).ToList();
            if (withServices.Count > 0 && !runServices("start", withServices.SelectMany(a => a.Services).Distinct().ToArray()))
                failed.AddRange(withServices.Select(a => a.Name));
            foreach (var app in apps.Where(a => !runningKeys.Contains(a.Key)))
                if (!Start(app) && !failed.Contains(app.Name)) failed.Add(app.Name);
            return failed;
        }

        static bool Start(ClosedApp app)
        {
            try
            {
                if (!string.IsNullOrEmpty(app.AppId)) Process.Start("explorer.exe", "\"shell:AppsFolder\\" + app.AppId + "\"");
                else if (!File.Exists(app.Path)) return false;
                else Process.Start(new ProcessStartInfo(app.Path) { WorkingDirectory = Path.GetDirectoryName(app.Path) });
                return true;
            }
            catch (Win32Exception) { return false; }
        }

        static ClosedApp Remember(AppRow row)
        {
            var record = new ClosedApp { Key = row.Key, Name = row.Name, Services = row.Services.Where(WarpSpeedChic.Services.IsRunning).ToArray() };
            var app = Catalog.All.FirstOrDefault(a => a.Processes[0].Equals(row.Key, StringComparison.OrdinalIgnoreCase));
            var order = app == null ? new List<string>() : app.Processes.Select(p => p.ToLowerInvariant()).ToList();
            var main = row.Processes.OrderBy(p => order.IndexOf(p.Name.ToLowerInvariant())).ThenBy(p => p.Started).FirstOrDefault();
            if (main != null)
            {
                record.Path = main.Path;
                record.AppId = AppIdOf(main.Id);
            }
            return record;
        }

        static bool ShowsWindow(AppRow row)
        {
            return row.Processes.Any(p => IsAlive(p) && HasWindow(p.Id));
        }

        public static bool HasWindow(int processId)
        {
            return WindowsOf(processId).Count > 0;
        }

        // Windows a person could be working in, including minimised ones and ones on other virtual desktops.
        static List<IntPtr> WindowsOf(int processId)
        {
            var windows = new List<IntPtr>();
            EnumWindows((window, _) =>
            {
                int owner, cloaked;
                Rect rect;
                GetWindowThreadProcessId(window, out owner);
                if (owner != processId || !IsWindowVisible(window)) return true;
                if ((GetWindowLong(window, ExtendedStyle) & ToolWindow) != 0) return true;
                if (!GetWindowRect(window, out rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top) return true;
                if (DwmGetWindowAttribute(window, Cloaked, out cloaked, 4) == 0 && cloaked == CloakedByApp) return true;
                var className = new StringBuilder(64);
                GetClassName(window, className, className.Capacity);
                if (className.ToString() == "Windows.UI.Core.CoreWindow") return true; // stays "visible" in suspended Store apps
                windows.Add(window);
                return true;
            }, IntPtr.Zero);
            return windows;
        }

        // The start time tells the program we listed from a newer one that was given the same id.
        static Process Find(ProcInfo info)
        {
            Process process = null;
            try
            {
                process = Process.GetProcessById(info.Id);
                if (process.StartTime == info.Started && !process.HasExited) return process;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            if (process != null) process.Dispose();
            return null;
        }

        static bool IsAlive(ProcInfo info)
        {
            using (var process = Find(info)) return process != null;
        }

        static void Kill(ProcInfo info)
        {
            using (var process = Find(info))
            {
                if (process == null) return;
                try
                {
                    process.Kill();
                    process.WaitForExit(2000);
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { } // reported as failed, because it is still alive
            }
        }

        static string AppIdOf(int processId)
        {
            try
            {
                using (var process = Process.GetProcessById(processId))
                {
                    var id = new StringBuilder(256);
                    var length = id.Capacity;
                    return GetApplicationUserModelId(process.Handle, ref length, id) == 0 ? id.ToString() : null;
                }
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (Win32Exception) { return null; }
        }

        const int WmClose = 0x0010, ExtendedStyle = -20, ToolWindow = 0x80, Cloaked = 14, CloakedByApp = 1;

        delegate bool WindowCallback(IntPtr window, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern bool EnumWindows(WindowCallback callback, IntPtr data);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")]
        static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetApplicationUserModelId(IntPtr process, ref int length, StringBuilder id);
    }
}
