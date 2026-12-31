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

        [STAThread]
        static int Main()
        {
            CatalogTests();
            ScannerTests();
            MemoryTests();
            StoreTests();
            CloserTests();
            UpdaterTests();
            WindowTests();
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
            Test("built-in catalog never suggests Steam, AnyDesk or a game", () =>
            {
                Equal(true, Catalog.All.Count > 10);
                Equal(false, Catalog.All.Where(a => !a.NeverSuggest).SelectMany(a => a.Processes).Any(p => new[] { "steam", "anydesk", "robloxplayerbeta" }.Contains(p.ToLower())));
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
                Equal(false, row.Suggested);
                Equal("foo", Group(Proc(1, @"C:\a\foo.exe", " "))[0].Name);
            });
            Test("different programs with the same file name stay separate", () =>
                Equal(2, Group(Proc(1, @"C:\Editor\jre\javaw.exe", "Java"), Proc(2, @"C:\Minecraft\javaw.exe", "Java")).Count));
            Test("an app keeps its tick after it updates to a new folder", () =>
            {
                Func<string, string> key = path => Group(Proc(1, path, ""))[0].Key;
                Equal(key(@"C:\Foo\app-1.0.9\Foo.exe"), key(@"c:\foo\app-1.0.12\foo.exe"));
            });
            Test("the web view shared by many apps is hidden", () =>
                Equal(0, Group(Proc(1, @"C:\Program Files (x86)\Microsoft\EdgeWebView\msedgewebview2.exe", "WebView2")).Count));
            Test("apps with a service, such as VPNs, are listed but not suggested", () =>
            {
                var row = AppScanner.Group(new List<ProcInfo> { Proc(1, @"C:\t\tailscale-ipn.exe", "") }, Catalog.All, new Dictionary<int, MemoryUse>(), @"C:\Windows")[0];
                Equal("Tailscale", row.Name);
                Equal(false, row.Suggested);
            });
            Test("Steam and its helpers are one row that is never suggested", () =>
            {
                var rows = AppScanner.Group(new List<ProcInfo> { Proc(1, @"C:\Steam\bin\cef\steamwebhelper.exe", "Steam Client WebHelper"), Proc(2, @"C:\Steam\steam.exe", "Steam") },
                    Catalog.All, new Dictionary<int, MemoryUse> { { 1, new MemoryUse { Ram = 33 } }, { 2, new MemoryUse { Ram = 8 } } }, @"C:\Windows");
                Equal(1, rows.Count);
                Equal("Steam", rows[0].Name);
                Equal(41L, rows[0].Ram);
                Equal(false, rows[0].Suggested);
            });
            Test("Windows programs are hidden", () => Equal(0, Group(Proc(1, @"C:\WINDOWS\x.exe", "X")).Count));
            Test("catalog programs show even inside Windows", () =>
                Equal("Phone Link", Group(Proc(1, @"C:\Windows\SystemApps\p\CrossDeviceResume.exe", ""))[0].Name));
            Test("folder merely starting with Windows is not hidden", () =>
                Equal(1, Group(Proc(1, @"C:\WindowsOld\y.exe", "Y")).Count));
            Test("protected programs are hidden", () => Equal(0, Group(Proc(1, @"D:\g\EasyAntiCheat.exe", "EAC")).Count));
            Test("Microsoft Defender is hidden wherever it is installed", () =>
            {
                Equal(0, Group(Proc(1, @"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18\Helper.exe", "D")).Count);
                Equal(0, Group(Proc(1, @"C:\Program Files\Windows Defender Advanced Threat Protection\x.exe", "D")).Count);
            });
            Test("process without a memory reading still shows", () =>
                Equal(0L, AppScanner.Group(new List<ProcInfo> { Proc(1, @"C:\a\foo.exe", "") }, new List<CatalogApp>(),
                    new Dictionary<int, MemoryUse>(), @"C:\Windows")[0].Ram));
            Test("snapshot skips this program", () =>
                Equal(false, AppScanner.Snapshot().Any(p => p.Id == Process.GetCurrentProcess().Id)));
        }

        static void MemoryTests()
        {
            Test("web components count towards the app that owns them", () =>
            {
                var use = new Dictionary<int, MemoryUse>
                {
                    { 1, new MemoryUse { Ram = 10 } }, { 2, new MemoryUse { Ram = 20, Vram = 5 } }, { 3, new MemoryUse { Ram = 30 } }, { 4, new MemoryUse { Ram = 40 } }
                };
                Memory.CreditOwners(use, new Dictionary<int, int> { { 2, 1 }, { 3, 2 } }); // app 1 > component 2 > component 3
                Equal(60L, use[1].Ram);
                Equal(5L, use[1].Vram);
                Equal(40L, use[4].Ram);
            });
            Test("web components whose owners form a loop do not hang", () =>
                Memory.CreditOwners(new Dictionary<int, MemoryUse>(), new Dictionary<int, int> { { 2, 3 }, { 3, 2 } }));
            const long gb = 1L << 30;
            Test("no VRAM reading gives no figure", () => Equal(null, Memory.PickAdapter(
                new Dictionary<string, long> { { "a", 8 * gb } }, new Dictionary<string, long>())));
            Test("free VRAM comes from the largest adapter with a reading", () => Equal(6 * gb, Memory.PickAdapter(
                new Dictionary<string, long> { { "small", 1 * gb }, { "gpu", 8 * gb }, { "virtual copy", 9 * gb } },
                new Dictionary<string, long> { { "small", 0 }, { "gpu", 2 * gb } })));
            Test("integrated graphics give no figure", () => Equal(null, Memory.PickAdapter(
                new Dictionary<string, long> { { "igpu", gb / 8 }, { "basic", 0 } }, new Dictionary<string, long> { { "igpu", 0 }, { "basic", 0 } })));
            Test("unavailable Windows readings come back empty", () =>
            {
                Equal(0, Memory.Query(@"\\0.0.0.0\root\cimv2", "SELECT Name FROM Win32_Process").Count);
                Equal(0, Memory.Query(@"root\cimv2", "SELECT Name FROM Win32_NoSuchClass").Count);
            });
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
                foreach (var content in new[] { null, "{garbage", "", "null", "[1]", "{\"Closed\":[null],\"Ticked\":5}",
                    "{\"BootTime\":\"x\"}", "{\"CheckUpdates\":\"x\"}", "{\"BootTime\":99999999999999999999}", "{\"Ticked\":[1,{}]}" })
                {
                    if (content != null) File.WriteAllText(Path.Combine(folder, "settings.json"), content);
                    var store = new Store(folder);
                    store.Load(boot);
                    Equal(0, store.Ticked.Count + store.Closed.Count);
                }
            }));
        }

        static readonly string helperPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestHelper.exe");
        static readonly List<Process> helpers = new List<Process>();

        static ProcInfo StartHelper(string mode)
        {
            var process = Process.Start(helperPath, mode);
            helpers.Add(process);
            if (mode == "hidden") System.Threading.Thread.Sleep(500);
            else for (var i = 0; i < 50 && !Closer.HasWindow(process.Id); i++) System.Threading.Thread.Sleep(100);
            return new ProcInfo { Id = process.Id, Name = "TestHelper", Path = helperPath, Started = process.StartTime };
        }

        static AppRow Row(string key, params ProcInfo[] processes)
        {
            return new AppRow { Key = key, Name = key, Services = new string[0], Processes = processes.ToList() };
        }

        static bool Running(ProcInfo info)
        {
            return !helpers.Single(h => h.Id == info.Id).HasExited;
        }

        static readonly Func<List<string>, bool> neverAsk = names => { throw new Exception("asked about " + string.Join(",", names)); };
        static readonly Func<string, string[], bool> noServices = (verb, names) => { throw new Exception("touched services"); };

        static void HelperTest(string name, Action body)
        {
            Test(name, () =>
            {
                try { body(); }
                finally
                {
                    foreach (var helper in helpers) if (!helper.HasExited) { helper.Kill(); helper.WaitForExit(); }
                    helpers.Clear();
                }
            });
        }

        static void CloserTests()
        {
            foreach (var mode in new[] { "normal", "hidden" })
                HelperTest(mode + " app closes without a question", () =>
                {
                    var app = StartHelper(mode);
                    var result = Closer.Close(new List<AppRow> { Row("a", app) }, 3000, neverAsk, noServices);
                    Equal(false, Running(app));
                    Equal(helperPath, result.Closed.Single().Path);
                    Equal(0, result.Failed.Count);
                });
            HelperTest("app that refuses stays open, helpers included, when the answer is no", () =>
            {
                var app = StartHelper("stubborn");
                var background = StartHelper("hidden");
                List<string> asked = null;
                var result = Closer.Close(new List<AppRow> { Row("editor", app, background) }, 500, names => { asked = names; return false; }, noServices);
                Equal("editor", asked.Single());
                Equal(true, Running(app) && Running(background));
                Equal("editor", result.Failed.Single());
                Equal(0, result.Closed.Count);
            });
            HelperTest("app that refuses is closed when the answer is yes", () =>
            {
                var app = StartHelper("stubborn");
                var result = Closer.Close(new List<AppRow> { Row("editor", app) }, 500, names => true, noServices);
                Equal(false, Running(app));
                Equal(1, result.Closed.Count);
            });
            HelperTest("app that already exited is not an error", () =>
            {
                var app = StartHelper("hidden");
                helpers[0].Kill();
                helpers[0].WaitForExit();
                Equal(0, Closer.Close(new List<AppRow> { Row("a", app) }, 500, neverAsk, noServices).Failed.Count);
            });
            HelperTest("a different program that reused the id is left alone", () =>
            {
                var app = StartHelper("normal");
                app.Started = app.Started.AddHours(-1);
                Closer.Close(new List<AppRow> { Row("a", app) }, 500, neverAsk, noServices);
                Equal(true, Running(app));
            });
            HelperTest("declined admin prompt still closes the other apps", () =>
            {
                var app = StartHelper("hidden");
                var withService = Row("s");
                withService.Services = new[] { "EventLog" }; // running on every PC; only passed to the fake below
                string call = null;
                var result = Closer.Close(new List<AppRow> { withService, Row("a", app) }, 500, neverAsk,
                    (verb, names) => { call = verb + " " + string.Join(",", names); return false; });
                Equal("stop EventLog", call);
                Equal(true, result.ServicesDeclined);
                Equal(false, Running(app));
            });
            HelperTest("stopped services are remembered for reopening", () =>
            {
                var row = Row("s", StartHelper("hidden"));
                row.Services = new[] { "EventLog", "NoSuchService" };
                var result = Closer.Close(new List<AppRow> { row }, 500, neverAsk, (verb, names) => true);
                Equal("EventLog", string.Join(",", result.Closed.Single().Services));
            });
            Test("the admin side refuses anything that is not exactly right", () =>
            {
                foreach (var line in new[] { "--services", "--services stop", "--services stop WinDefend", "--services stop Parsec extra",
                    "--services stop $(Arg1)", "--services format Parsec", "--permission", "--permission install", "--permission install nonsense", "--permission other S-1-5-18" })
                    Equal(2, Program.RunAsAdmin(line.Split(' ')));
                Equal(null, Program.RunAsAdmin(new string[0])); // opens the window as usual
                Equal(null, Program.RunAsAdmin(new[] { "something" }));
            });
            Test("programs run by Windows itself are found, and ours are not mistaken for them", () =>
            {
                Equal(true, Services.HasSystemProcess(new[] { "nothing", "winlogon" })); // on every PC, always SYSTEM
                Equal(false, Services.HasSystemProcess(new[] { Process.GetCurrentProcess().ProcessName }));
                Equal(false, Services.HasSystemProcess(new[] { "nothing" }));
            });
            Test("an app that comes straight back is reported as still open", () =>
            {
                var result = new CloseResult();
                result.Failed.Add("Editor");
                result.Closed.Add(new ClosedApp { Key = "parsecd", Name = "Parsec" });
                result.Closed.Add(new ClosedApp { Key = "editor", Name = "Editor" }); // stayed open, but its service stopped
                result.Closed.Add(new ClosedApp { Key = "fdm", Name = "FDM" });
                result.NoteStillRunning(new[] { "parsecd", "editor", "other" });
                Equal("Editor,Parsec", string.Join(",", result.Failed));
                Equal(3, result.Closed.Count); // still remembered, so its service can be started again
            });
            Test("only catalog services may be changed", () =>
            {
                Equal(true, Services.Allowed(new[] { "Parsec" }));
                Equal(false, Services.Allowed(new[] { "Parsec", "WinDefend" }));
                Equal(false, Services.Allowed(new string[0]));
                Equal(2, Services.Execute("stop", new[] { "WinDefend" }));
                Equal(2, Services.Execute("delete", new[] { "Parsec" }));
            });
            HelperTest("reopen starts what it can and names what is gone", () =>
            {
                var before = Process.GetProcessesByName("TestHelper").Length;
                var failedNames = Closer.Reopen(new List<ClosedApp> {
                    new ClosedApp { Key = "gone", Name = "Gone", Path = @"C:\no\such.exe" },
                    new ClosedApp { Key = "a", Name = "A", Path = helperPath },
                    new ClosedApp { Key = "b", Name = "B", Path = helperPath } }, new HashSet<string> { "b" }, noServices);
                helpers.AddRange(Process.GetProcessesByName("TestHelper"));
                Equal("Gone", string.Join(",", failedNames));
                Equal(before + 1, helpers.Count);
            });
            Test("reopen starts services even for an app that is running", () =>
            {
                string call = null;
                var app = new ClosedApp { Key = "s", Name = "S", Path = helperPath, Services = new[] { "Parsec" } };
                var failedNames = Closer.Reopen(new List<ClosedApp> { app }, new HashSet<string> { "s" }, (verb, names) => { call = verb + " " + names[0]; return false; });
                Equal("start Parsec", call);
                Equal("S", failedNames.Single());
            });
        }

        const string DownloadUrl = "https://github.com/renanlims/WarpSpeedChic/releases/download/v1.2.0/WarpSpeedChic.exe";
        static readonly string someHash = new string('a', 64);

        static string ReleaseJson(string tag, string asset, string digest, string url)
        {
            return "{\"tag_name\":\"" + tag + "\",\"assets\":[{\"name\":\"other.zip\"},{\"name\":\"" + asset + "\",\"digest\":" + digest + ",\"browser_download_url\":\"" + url + "\"}]}";
        }

        static void UpdaterTests()
        {
            var digest = "\"sha256:" + someHash + "\"";
            Test("release details are read", () =>
            {
                var release = Updater.ParseRelease(ReleaseJson("v1.2.0", "WarpSpeedChic.exe", digest, DownloadUrl));
                Equal(new Version(1, 2, 0), release.Version);
                Equal(DownloadUrl, release.Url);
                Equal(someHash, release.Sha256);
            });
            Test("unusable releases are ignored", () =>
            {
                foreach (var json in new[] {
                    ReleaseJson("v1.2.0", "Else.exe", digest, DownloadUrl),
                    ReleaseJson("v1.2.0", "WarpSpeedChic.exe", "null", DownloadUrl),
                    ReleaseJson("v1.2.0", "WarpSpeedChic.exe", "\"sha256:123\"", DownloadUrl),
                    ReleaseJson("v1.2.0", "WarpSpeedChic.exe", digest, "https://github.com/someone/WarpSpeedChic/releases/download/v1/WarpSpeedChic.exe"),
                    ReleaseJson("latest", "WarpSpeedChic.exe", digest, DownloadUrl),
                    "{garbage", "", "[]", "{}" })
                    Equal(null, Updater.ParseRelease(json));
            });
            Test("only a higher version counts as newer", () =>
            {
                Func<string, string, bool> newer = (offered, current) => Updater.IsNewer(new Release { Version = new Version(offered) }, new Version(current));
                Equal(true, newer("1.2.0", "1.1.9.0"));
                Equal(true, newer("1.10.0", "1.9.0.0"));
                Equal(false, newer("1.2.0", "1.2.0.0"));
                Equal(false, newer("1.1.0", "1.2.0.0"));
                Equal(false, Updater.IsNewer(null, new Version(1, 0)));
            });
            Test("matching download replaces the program and keeps the old one aside", () => InTempFolder(folder =>
            {
                var exe = Path.Combine(folder, "app.exe");
                File.WriteAllText(exe, "old");
                // SHA-256 of "new"
                var release = new Release { Url = DownloadUrl, Sha256 = "11507a0e2f5e69d5dfa40a62a1bd7b6ee57e6bcd85c67c9b8431b36fff21c437" };
                Updater.Install(release, exe, (url, file) => File.WriteAllText(file, "new"));
                Equal("new", File.ReadAllText(exe));
                Equal("old", File.ReadAllText(exe + ".old"));
                Updater.CleanUp(exe);
                Equal(1, Directory.GetFiles(folder).Length);
            }));
            Test("wrong or failed download changes nothing", () => InTempFolder(folder =>
            {
                var exe = Path.Combine(folder, "app.exe");
                File.WriteAllText(exe, "old");
                var release = new Release { Url = DownloadUrl, Sha256 = someHash };
                Throws<InvalidDataException>(() => Updater.Install(release, exe, (url, file) => File.WriteAllText(file, "tampered")));
                Throws<System.Net.WebException>(() => Updater.Install(release, exe, (url, file) => { File.WriteAllText(file, "half"); throw new System.Net.WebException("lost"); }));
                Equal("old", File.ReadAllText(exe));
                Equal(1, Directory.GetFiles(folder).Length);
            }));
            Test("update check is on by default and can be turned off", () => InTempFolder(folder =>
            {
                var store = new Store(folder);
                store.Load(DateTime.UtcNow);
                Equal(true, store.CheckUpdates);
                Equal(false, store.PermissionOffered);
                store.CheckUpdates = false;
                store.PermissionOffered = true;
                store.Save();
                store = new Store(folder);
                store.Load(DateTime.UtcNow);
                Equal(false, store.CheckUpdates);
                Equal(true, store.PermissionOffered);
            }));
        }

        static void WindowTests()
        {
            Test("both languages say everything, with the same blanks to fill", () =>
            {
                var english = Strings.Texts["en"];
                var portuguese = Strings.Texts["pt"];
                Equal(string.Join(",", english.Keys.OrderBy(k => k)), string.Join(",", portuguese.Keys.OrderBy(k => k)));
                foreach (var key in english.Keys)
                {
                    Equal(false, string.IsNullOrWhiteSpace(english[key]) || string.IsNullOrWhiteSpace(portuguese[key]));
                    for (var i = 0; i < 3; i++) Equal(english[key].Contains("{" + i + "}"), portuguese[key].Contains("{" + i + "}"));
                }
            });
            Test("the windows load in both languages", () =>
            {
                foreach (var language in new[] { "en", "pt" })
                    Equal(Strings.Texts[language]["PermissionTitle"], MainWindow.LoadXaml("PermissionDialog.xaml", Strings.Texts[language]).Title);
                foreach (var language in new[] { "en", "pt" })
                    Equal("WarpSpeedChic", MainWindow.LoadXaml("MainWindow.xaml", Strings.Texts[language]).Title);
            });
            Test("a text missing from the window file is an error", () =>
                Throws<KeyNotFoundException>(() => MainWindow.LoadXaml("MainWindow.xaml", new Dictionary<string, string>())));
            Test("memory sizes are readable", () =>
            {
                Equal((1.5).ToString("0.0") + " GB", MainWindow.Size(1610612736));
                Equal("375 MB", MainWindow.Size(375L << 20));
                Equal("0 MB", MainWindow.Size(0));
            });
            Test("summary celebrates only when something closed", () =>
            {
                var result = new CloseResult();
                result.Failed.Add("Editor");
                var text = MainWindow.Summary(result, 0, null);
                Equal(false, text.Contains(Strings.Get("AllSet")));
                Equal(true, text.Contains("Editor"));
                result.Closed.Add(new ClosedApp { Key = "e", Name = "Editor" });
                Equal(false, MainWindow.Summary(result, 0, null).Contains(Strings.Get("AllSet")));
                result.Closed.Add(new ClosedApp { Key = "a", Name = "A" });
                Equal(true, MainWindow.Summary(result, 1L << 30, null).Contains(Strings.Get("AllSet")));
            });
            Test("closing twice remembers both rounds without duplicates", () => InTempFolder(folder =>
            {
                var store = new Store(folder);
                store.AddClosed(new[] { new ClosedApp { Key = "a", Name = "A", Path = "old", Services = new[] { "S" } }, new ClosedApp { Key = "b", Name = "B" } });
                store.AddClosed(new[] { new ClosedApp { Key = "A", Name = "A", Path = "new", Services = new string[0] } });
                Equal(2, store.Closed.Count);
                var app = store.Closed.Single(c => c.Name == "A");
                Equal("new", app.Path);
                Equal("S", app.Services.Single());
            }));
        }
    }
}
