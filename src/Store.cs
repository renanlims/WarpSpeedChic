using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace WarpSpeedChic
{
    class ClosedApp
    {
        public string Key;
        public string Name;
        public string Path;
        public string AppId; // set for Microsoft Store apps, which cannot be started by path
        public string[] Services;
    }

    // What the app remembers between runs, in settings.json.
    class Store
    {
        class Data
        {
            public List<string> Ticked;
            public List<ClosedApp> Closed;
            public DateTime BootTime;
            public bool CheckUpdates = true;
            public bool PermissionOffered;
        }

        readonly string file;
        DateTime bootTime;

        public HashSet<string> Ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<ClosedApp> Closed = new List<ClosedApp>();

        public bool CheckUpdates = true;
        public bool PermissionOffered; // the one-time explanation has been shown

        public Store(string folder)
        {
            file = Path.Combine(folder, "settings.json");
        }

        public void Load(DateTime currentBootTime)
        {
            bootTime = currentBootTime;
            Data data = null;
            try
            {
                if (File.Exists(file)) data = new JavaScriptSerializer().Deserialize<Data>(File.ReadAllText(file));
            }
            catch (Exception) { } // damaged settings fail in many ways, and none is worth refusing to start over
            if (data == null) return;

            CheckUpdates = data.CheckUpdates;
            PermissionOffered = data.PermissionOffered;
            Ticked.UnionWith((data.Ticked ?? new List<string>()).Where(k => k != null));
            // Boot time is worked out from the clock, so allow it to drift a little.
            if (currentBootTime - data.BootTime.ToUniversalTime() < TimeSpan.FromMinutes(1))
                Closed.AddRange((data.Closed ?? new List<ClosedApp>()).Where(c => c != null && c.Key != null && c.Name != null));
        }

        // Adds to what an earlier round closed. The newest details win, but a stopped service is never forgotten.
        public void AddClosed(IEnumerable<ClosedApp> apps)
        {
            foreach (var app in apps)
            {
                var earlier = Closed.FirstOrDefault(c => c.Key.Equals(app.Key, StringComparison.OrdinalIgnoreCase));
                if (earlier != null)
                {
                    app.Services = (earlier.Services ?? new string[0]).Union(app.Services ?? new string[0]).ToArray();
                    Closed.Remove(earlier);
                }
                Closed.Add(app);
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var data = new Data { Ticked = Ticked.ToList(), Closed = Closed, BootTime = bootTime, CheckUpdates = CheckUpdates, PermissionOffered = PermissionOffered };
            var temp = file + ".tmp";
            File.WriteAllText(temp, new JavaScriptSerializer().Serialize(data));
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }
    }
}
