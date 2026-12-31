using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace WarpSpeedChic
{
    class CatalogApp
    {
        public string Name;
        public bool NeverSuggest;
        public string[] Processes;
        public string[] Services;
    }

    static class Catalog
    {
        public static readonly List<CatalogApp> All = Parse(ReadResource("catalog.txt"));

        // Anti-cheat and security programs: closing them can break games or leave the PC unprotected.
        static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vgtray", "vgc", "vgm", "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BattlEye", "FACEIT", "faceitclient",
            "FACEITService", "ESEAClient", "PnkBstrA", "PnkBstrB", "EAAntiCheat.GameService", "EAAntiCheat.GameServiceLauncher",
            "SecurityHealthSystray", "SecurityHealthHost", "MsMpEng", "avastui", "avgui", "mbam", "mbamtray", "bdagent",
            "egui", "avp", "avpui", "NortonUI", "mcuicnt", "explorer",
            "msedgewebview2" // draws the contents of many different apps; it closes with the app it belongs to
        };

        public static bool IsProtected(string processName)
        {
            return Protected.Contains(processName);
        }

        public static List<CatalogApp> Parse(string text)
        {
            var apps = new List<CatalogApp>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split('|');
                var app = parts.Length == 3
                    ? new CatalogApp { Name = parts[0].Trim().TrimStart('~'), NeverSuggest = parts[0].Trim().StartsWith("~"), Processes = SplitList(parts[1]), Services = SplitList(parts[2]) }
                    : null;
                if (app == null || app.Name.Length == 0 || app.Processes.Length == 0)
                    throw new FormatException("Bad catalog line: " + line);
                apps.Add(app);
            }
            return apps;
        }

        static string[] SplitList(string text)
        {
            return text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        }

        public static string ReadResource(string name)
        {
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
                return reader.ReadToEnd();
        }
    }
}
