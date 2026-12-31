using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("WarpSpeedChic")]
[assembly: AssemblyProduct("WarpSpeedChic")]
[assembly: AssemblyVersion("1.0.0")]
[assembly: AssemblyFileVersion("1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace WarpSpeedChic
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == Services.Argument) return Services.Execute(args[1], args[2].Split(','));

            using (var single = new Mutex(false, "WarpSpeedChic"))
            {
                try
                {
                    // Waits a little because, after an update, the old version may still be closing.
                    if (!single.WaitOne(3000))
                    {
                        MessageBox.Show(Strings.Get("AlreadyOpen"), "WarpSpeedChic");
                        return 0;
                    }
                }
                catch (AbandonedMutexException) { } // the previous run crashed; the mutex is ours now

                Updater.CleanUp(Assembly.GetExecutingAssembly().Location);
                var app = new Application();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    MessageBox.Show(string.Format(Strings.Get("Error"), e.Exception.Message), "WarpSpeedChic", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                var store = new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WarpSpeedChic"));
                store.Load(DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()));
                app.Startup += async (s, e) =>
                {
                    var window = new MainWindow(store);
                    window.Window.Closing += (sender, closing) => { if (!closing.Cancel) store.Save(); };
                    await window.Open();
                };
                app.Run();
                single.ReleaseMutex();
                return 0;
            }
        }

        [DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();
    }
}
