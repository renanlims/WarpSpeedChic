using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace WarpSpeedChic
{
    static class Tests
    {
        static int failed, passed;

        static void Test(string name, Action body)
        {
            try { body(); passed++; }
            catch (Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); }
        }

        static void Equal(object expected, object actual)
        {
            if (!Equals(expected, actual)) throw new Exception("expected '" + expected + "', got '" + actual + "'");
        }

        static T Throws<T>(Action body) where T : Exception
        {
            try { body(); }
            catch (T e) { return e; }
            throw new Exception("expected " + typeof(T).Name);
        }

        static int Main()
        {
            CatalogTests();
            ScannerTests();
            MemoryTests();
            StoreTests();
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        static void CatalogTests()
        {
            Test("catalog parses names, processes and services", () =>
            {
                var apps = Catalog.Parse("# note\nParsec | parsecd | Parsec\nDiscord | Discord, Update |\n");
                Equal(2, apps.Count);
                Equal("Parsec", string.Join(",", apps[0].Services));
                Equal("Discord,Update", string.Join(",", apps[1].Processes));
                Equal(0, apps[1].Services.Length);
            });
            Test("catalog names the broken line", () =>
                Equal(true, Throws<FormatException>(() => Catalog.Parse("broken line")).Message.Contains("broken line")));
            Test("built-in catalog never suggests Steam or AnyDesk", () =>
            {
                Equal(true, Catalog.All.Count > 10);
                Equal(false, Catalog.All.SelectMany(a => a.Processes).Any(p => p.ToLower() == "steam" || p.ToLower() == "anydesk"));
            });
            Test("anti-cheat and security programs are protected", () =>
            {
                foreach (var name in new[] { "vgtray", "easyanticheat", "SecurityHealthSystray" })
                    Equal(true, Catalog.IsProtected(name));
                Equal(false, Catalog.IsProtected("Discord"));
            });
        }

        static ProcInfo Proc(int id, string path, string description)
        {
            return new ProcInfo { Id = id, Name = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, Description = description };
        }

        static List<AppRow> Group(params ProcInfo[] procs)
        {
            var memory = procs.ToDictionary(p => p.Id, p => new MemoryUse { Ram = 100, Vram = 10 });
            var catalog = Catalog.Parse("Opera GX | opera, opera_crashreporter |\nPhone Link | PhoneExperienceHost, CrossDeviceResume |");
            return AppScanner.Group(procs.ToList(), catalog, memory, @"C:\Windows");
        }

        static void ScannerTests()
        {
            Test("catalog app merges its processes into one row", () =>
            {
                var rows = Group(Proc(1, @"C:\o\opera.exe", "Opera"), Proc(2, @"C:\o\1\opera_crashreporter.exe", ""));
                Equal(1, rows.Count);
                Equal("Opera GX", rows[0].Name);
                Equal(true, rows[0].Suggested);
                Equal(200L, rows[0].Ram);
                Equal(20L, rows[0].Vram);
            });
            Test("unknown app uses its description, then its file name", () =>
            {
                var row = Group(Proc(1, @"C:\a\foo.exe", "Foo App"))[0];
                Equal("Foo App", row.Name);
                Equal("foo", row.Key);
                Equal(false, row.Suggested);
                Equal("foo", Group(Proc(1, @"C:\a\foo.exe", " "))[0].Name);
            });
            Test("Windows programs are hidden", () => Equal(0, Group(Proc(1, @"C:\WINDOWS\x.exe", "X")).Count));
            Test("catalog programs show even inside Windows", () =>
                Equal("Phone Link", Group(Proc(1, @"C:\Windows\SystemApps\p\CrossDeviceResume.exe", ""))[0].Name));
            Test("folder merely starting with Windows is not hidden", () =>
                Equal(1, Group(Proc(1, @"C:\WindowsOld\y.exe", "Y")).Count));
            Test("protected programs are hidden", () => Equal(0, Group(Proc(1, @"D:\g\EasyAntiCheat.exe", "EAC")).Count));
            Test("process without a memory reading still shows", () =>
                Equal(0L, AppScanner.Group(new List<ProcInfo> { Proc(1, @"C:\a\foo.exe", "") }, new List<CatalogApp>(),
                    new Dictionary<int, MemoryUse>(), @"C:\Windows")[0].Ram));
            Test("snapshot skips this program", () =>
                Equal(false, AppScanner.Snapshot().Any(p => p.Id == Process.GetCurrentProcess().Id)));
        }

        static void MemoryTests()
        {
            Test("no VRAM reading gives no figure", () => Equal(null, Memory.PickAdapter(
                new Dictionary<string, long> { { "a", 8000 } }, new Dictionary<string, long>())));
            Test("free VRAM comes from the largest adapter with a reading", () => Equal(6000L, Memory.PickAdapter(
                new Dictionary<string, long> { { "small", 500 }, { "gpu", 8000 }, { "virtual copy", 9000 } },
                new Dictionary<string, long> { { "small", 100 }, { "gpu", 2000 } })));
            Test("adapter without dedicated memory gives no figure", () => Equal(null, Memory.PickAdapter(
                new Dictionary<string, long> { { "basic", 0 } }, new Dictionary<string, long> { { "basic", 0 } })));
            Test("live readings work on this PC", () =>
            {
                Equal(true, Memory.FreeRam() > 0);
                Equal(true, Memory.PerProcess()[Process.GetCurrentProcess().Id].Ram > 0);
                var vram = Memory.FreeVram();
                Equal(true, vram == null || vram >= 0);
            });
        }

        static void InTempFolder(Action<string> body)
        {
            var folder = Path.Combine(Path.GetTempPath(), "WarpSpeedChicTests-" + Guid.NewGuid());
            Directory.CreateDirectory(folder);
            try { body(folder); }
            finally { Directory.Delete(folder, true); }
        }

        static void StoreTests()
        {
            var boot = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
            Action<string> save = folder =>
            {
                var store = new Store(folder);
                store.Load(boot);
                store.Ticked.Add("discord");
                store.Closed.Add(new ClosedApp { Key = "parsecd", Name = "Parsec", Path = @"C:\p\parsecd.exe", AppId = "id", Services = new[] { "Parsec" } });
                store.Save();
            };
            Test("choices and closed apps survive a restart of the app", () => InTempFolder(folder =>
            {
                save(folder);
                var store = new Store(folder);
                store.Load(boot.AddSeconds(30));
                Equal(true, store.Ticked.Contains("DISCORD"));
                var app = store.Closed.Single();
                Equal(@"parsecd Parsec C:\p\parsecd.exe id Parsec", string.Join(" ", app.Key, app.Name, app.Path, app.AppId, app.Services[0]));
            }));
            Test("closed apps are forgotten after a PC restart", () => InTempFolder(folder =>
            {
                save(folder);
                var store = new Store(folder);
                store.Load(boot.AddMinutes(2));
                Equal(0, store.Closed.Count);
                Equal(1, store.Ticked.Count);
            }));
            Test("missing or damaged settings start empty", () => InTempFolder(folder =>
            {
                foreach (var content in new[] { null, "{garbage", "", "null", "[1]", "{\"Closed\":[null],\"Ticked\":5}" })
                {
                    if (content != null) File.WriteAllText(Path.Combine(folder, "settings.json"), content);
                    var store = new Store(folder);
                    store.Load(boot);
                    Equal(0, store.Ticked.Count + store.Closed.Count);
                }
            }));
        }
    }
}
