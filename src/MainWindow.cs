using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

namespace WarpSpeedChic
{
    // One line of the list, in the form the window shows it.
    class RowView : INotifyPropertyChanged
    {
        readonly Action<RowView> changed;
        bool ticked;

        public RowView(AppRow row, bool ticked, long largest, bool showVram, Action<RowView> changed)
        {
            Row = row;
            this.ticked = ticked;
            this.changed = changed;
            Ram = MainWindow.Size(row.Ram);
            Vram = showVram ? MainWindow.Size(row.Vram) : "";
            Share = largest > 0 ? (double)row.Ram / largest : 0;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public AppRow Row { get; private set; }
        public string Ram { get; private set; }
        public string Vram { get; private set; }
        public double Share { get; private set; }
        public string Name { get { return Row.Name; } }
        public string Tip { get { return Name + "\n" + Row.Processes.Select(p => p.Path).FirstOrDefault(); } }
        public Visibility SuggestedVisibility { get { return Row.Suggested ? Visibility.Visible : Visibility.Collapsed; } }
        public string Spoken { get { return Name + ", " + Ram + " RAM" + (Row.Suggested ? ", " + Strings.Get("Suggested") : ""); } }

        public bool Ticked
        {
            get { return ticked; }
            set
            {
                ticked = value;
                if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Ticked"));
                changed(this);
            }
        }
    }

    class MainWindow
    {
        const int WaitForAppsMs = 5000;

        public readonly Window Window;
        readonly Store store;
        readonly TextBlock ramFree, vramFree, message;
        readonly FrameworkElement vramPanel, vramHeader;
        readonly ItemsControl apps;
        readonly Button start, done, tickSuggested, refresh, update;
        readonly CheckBox checkUpdates, skipPrompt;
        List<RowView> rows = new List<RowView>();
        Release available;
        bool busy;

        public MainWindow(Store store)
        {
            this.store = store;
            Window = LoadXaml("MainWindow.xaml", Strings.Texts[Strings.Language]);
            ramFree = Find<TextBlock>("RamFree");
            vramFree = Find<TextBlock>("VramFree");
            message = Find<TextBlock>("Message");
            vramPanel = Find<FrameworkElement>("VramPanel");
            vramHeader = Find<FrameworkElement>("VramHeader");
            apps = Find<ItemsControl>("Apps");
            start = Find<Button>("Start");
            done = Find<Button>("Done");
            tickSuggested = Find<Button>("TickSuggested");
            refresh = Find<Button>("Refresh");
            update = Find<Button>("Update");
            checkUpdates = Find<CheckBox>("CheckUpdates");
            skipPrompt = Find<CheckBox>("SkipPrompt");

            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                Window.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            checkUpdates.IsChecked = store.CheckUpdates;
            Window.Closing += (s, e) => e.Cancel = busy; // finish first, so what was closed is remembered
            Window.SourceInitialized += (s, e) => ColourTitleBar(Window);

            start.Click += async (s, e) => await Run("Closing", CloseTicked);
            done.Click += async (s, e) => await Run("Reopening", ReopenClosed);
            refresh.Click += async (s, e) => await Run("Looking", async () => { await Scan(); return ""; });
            update.Click += async (s, e) => await Run("Updating", InstallUpdate);
            tickSuggested.Click += (s, e) => { foreach (var row in rows.Where(r => r.Row.Suggested)) row.Ticked = true; };
            checkUpdates.Click += async (s, e) =>
            {
                store.CheckUpdates = checkUpdates.IsChecked == true;
                store.Save();
                if (store.CheckUpdates) await LookForUpdate();
            };
            skipPrompt.Click += async (s, e) => await Run("Changing", ChangePermission);
            UpdateButtons();
        }

        public async Task Open()
        {
            ShowPermission();
            Window.Show();
            await Run("Looking", async () => { await Scan(); return ""; });
            if (store.CheckUpdates) await LookForUpdate();
        }

        // Runs one job at a time with the buttons off, then shows the text it returns.
        async Task Run(string startText, Func<Task<string>> job)
        {
            if (busy) return;
            busy = true;
            UpdateButtons();
            Say(Strings.Get(startText));
            var text = "";
            try { text = await job(); }
            finally
            {
                busy = false;
                UpdateButtons();
                Say(text.Length == 0 && rows.Count == 0 ? Strings.Get("Nothing") : text);
            }
        }

        static List<AppRow> ReadRows()
        {
            return AppScanner.Group(AppScanner.Snapshot(), Catalog.All, Memory.PerProcess(), Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        }

        async Task Scan()
        {
            var found = await Task.Run(() => ReadRows());
            var ram = Memory.FreeRam();
            var vram = await Task.Run(() => Memory.FreeVram());
            ShowRows(found, ram, vram);
        }

        public void ShowRows(List<AppRow> found, long ram, long? vram)
        {
            ramFree.Text = Size(ram);
            vramFree.Text = Size(vram ?? 0);
            vramPanel.Visibility = vram == null ? Visibility.Collapsed : Visibility.Visible;
            vramHeader.Visibility = vramPanel.Visibility;
            var largest = found.Count == 0 ? 0 : found.Max(r => r.Ram);
            rows = found.Select(r => new RowView(r, store.Ticked.Contains(r.Key), largest, vram != null, TickChanged)).ToList();
            apps.ItemsSource = rows;
            UpdateButtons();
        }

        void TickChanged(RowView row)
        {
            if (row.Ticked) store.Ticked.Add(row.Row.Key);
            else store.Ticked.Remove(row.Row.Key);
            UpdateButtons();
        }

        async Task<string> CloseTicked()
        {
            var shown = new HashSet<string>(rows.Where(r => r.Ticked).Select(r => r.Row.Key));
            store.Save();
            long ramBefore = 0;
            long? vramBefore = null;
            var result = await Task.Run(() =>
            {
                ramBefore = Memory.FreeRam();
                vramBefore = Memory.FreeVram();
                // Look again: apps start and stop helpers all the time. Only what was ticked on screen is closed.
                return Closer.Close(ReadRows().Where(r => shown.Contains(r.Key)).ToList(), WaitForAppsMs, AskForce, ChangeServices);
            });
            store.AddClosed(result.Closed);
            store.Save(); // before anything else, so a stopped service is never forgotten
            await Task.Delay(3000); // time for Windows to hand the memory back, and for apps that restart themselves to do so
            var ramAfter = Memory.FreeRam();
            var vramAfter = await Task.Run(() => Memory.FreeVram());
            ShowPermission();
            await Scan();
            result.NoteStillRunning(rows.Select(r => r.Row.Key));
            return Summary(result, ramAfter - ramBefore, vramAfter - vramBefore);
        }

        bool AskForce(List<string> names)
        {
            return Window.Dispatcher.Invoke(() => MessageBox.Show(Window, string.Format(Strings.Get("Force"), string.Join("\n", names)),
                Strings.Get("ForceTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);
        }

        // Runs in the background. The first time, explains the admin prompt before Windows shows it.
        bool ChangeServices(string verb, string[] names)
        {
            if (!Permission.Installed && !store.PermissionOffered)
            {
                var always = Window.Dispatcher.Invoke(() => ExplainPermission("JustNow"));
                if (always == null) return false;
                store.PermissionOffered = true;
                if (always.Value && !Permission.Grant()) return false;
            }
            return (Permission.Installed && Permission.ChangeServices(verb, names)) || Services.RunElevated(verb, names);
        }

        // True for "always allow", false for the other button, null when the window was closed.
        bool? ExplainPermission(string otherButton)
        {
            var dialog = LoadXaml("PermissionDialog.xaml", Strings.Texts[Strings.Language]);
            foreach (System.Collections.DictionaryEntry resource in Window.Resources) dialog.Resources[resource.Key] = resource.Value;
            if (Window.IsVisible) dialog.Owner = Window;
            dialog.SourceInitialized += (s, e) => ColourTitleBar(dialog);
            ((TextBlock)dialog.FindName("Why")).Text = string.Format(Strings.Get("PermissionWhy"), string.Join(", ", ServiceApps()));
            bool? answer = null;
            var other = (Button)dialog.FindName("Other");
            other.Content = Strings.Get(otherButton);
            other.Click += (s, e) => { answer = false; dialog.Close(); };
            ((Button)dialog.FindName("Always")).Click += (s, e) => { answer = true; dialog.Close(); };
            dialog.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) dialog.Close(); };
            dialog.ShowDialog();
            return answer;
        }

        async Task<string> ChangePermission()
        {
            var wanted = skipPrompt.IsChecked == true;
            var agreed = !wanted || ExplainPermission("Cancel") == true;
            var changed = agreed && await Task.Run(() => wanted ? Permission.Grant() : Permission.Remove());
            ShowPermission();
            return Strings.Get(!changed ? "PermissionFailed" : wanted ? "PermissionOn" : "PermissionOff");
        }

        // The choice only matters on PCs with an app that needs it.
        void ShowPermission()
        {
            skipPrompt.IsChecked = Permission.Installed;
            skipPrompt.Visibility = skipPrompt.IsChecked == true || Catalog.All.Any(a => a.Services.Any(Services.IsPresent)) ? Visibility.Visible : Visibility.Collapsed;
        }

        static IEnumerable<string> ServiceApps()
        {
            return Catalog.All.Where(a => a.Services.Length > 0).Select(a => a.Name);
        }

        public static string Summary(CloseResult result, long ramGain, long? vramGain)
        {
            var lines = new List<string>();
            if (result.Closed.Any(c => !result.Failed.Contains(c.Name)))
            {
                lines.Add(Strings.Get("AllSet"));
                lines.Add(vramGain == null
                    ? string.Format(Strings.Get("FreedRam"), Size(ramGain))
                    : string.Format(Strings.Get("FreedBoth"), Size(ramGain), Size(vramGain.Value)));
            }
            if (result.Failed.Count > 0) lines.Add(string.Format(Strings.Get("StillOpen"), string.Join(", ", result.Failed)));
            if (result.ServicesDeclined) lines.Add(Strings.Get("Declined"));
            return string.Join("\n", lines);
        }

        async Task<string> ReopenClosed()
        {
            var closed = store.Closed.ToList();
            var failed = await Task.Run(() =>
            {
                var running = new HashSet<string>(ReadRows().Select(r => r.Key));
                var names = Closer.Reopen(closed, running, ChangeServices);
                Thread.Sleep(1500); // so the list below shows them
                return names;
            });
            // Keep only apps whose service did not start, so the button can try them again.
            store.Closed = closed.Where(c => failed.Contains(c.Name) && c.Services != null && c.Services.Length > 0).ToList();
            store.Save();
            ShowPermission();
            await Scan();
            return failed.Count == 0 ? Strings.Get("WelcomeBack") : string.Format(Strings.Get("NotReopened"), string.Join(", ", failed));
        }

        async Task LookForUpdate()
        {
            var release = await Task.Run(() => Updater.Check());
            if (!Updater.IsNewer(release, Assembly.GetExecutingAssembly().GetName().Version)) return;
            available = release;
            update.Content = string.Format(Strings.Get("Update"), release.Version);
            update.Visibility = Visibility.Visible;
        }

        async Task<string> InstallUpdate()
        {
            var exe = Assembly.GetExecutingAssembly().Location;
            var installed = await Task.Run(() =>
            {
                try
                {
                    Updater.Install(available, exe, Updater.Download);
                    return true;
                }
                catch (IOException) { return false; } // includes a download that fails its check
                catch (UnauthorizedAccessException) { return false; }
                catch (WebException) { return false; }
            });
            if (!installed)
            {
                Process.Start(Updater.ReleasesPage);
                return Strings.Get("UpdateFailed");
            }
            store.Save();
            Process.Start(exe);
            busy = false;
            Window.Close();
            return "";
        }

        void UpdateButtons()
        {
            start.IsEnabled = !busy && rows.Any(r => r.Ticked);
            done.IsEnabled = !busy && store.Closed.Count > 0;
            tickSuggested.IsEnabled = !busy && rows.Any(r => r.Row.Suggested);
            refresh.IsEnabled = !busy;
            update.IsEnabled = !busy;
            apps.IsEnabled = !busy;
            skipPrompt.IsEnabled = !busy;
        }

        public void Say(string text)
        {
            message.Text = text;
            var peer = UIElementAutomationPeer.FromElement(message) ?? UIElementAutomationPeer.CreatePeerForElement(message);
            if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        public static string Size(long bytes)
        {
            var megabytes = Math.Max(0, bytes) / 1048576.0;
            return megabytes >= 1000 ? (megabytes / 1024).ToString("0.0") + " GB" : megabytes.ToString("0") + " MB";
        }

        public static Window LoadXaml(string file, Dictionary<string, string> texts)
        {
            return (Window)XamlReader.Parse(Regex.Replace(Catalog.ReadResource(file).Replace("assembly=THIS", "assembly=" + Assembly.GetExecutingAssembly().GetName().Name), @"(?<="")\{\{(\w+)\}\}", m => SecurityElement.Escape(texts[m.Groups[1].Value])));
        }

        T Find<T>(string name) where T : class
        {
            return (T)Window.FindName(name);
        }

        // Windows 11 takes the exact colour; Windows 10 just goes dark.
        static void ColourTitleBar(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            int dark = 1, night = 0x050606; // BGR
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
            DwmSetWindowAttribute(handle, 35, ref night, 4);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
