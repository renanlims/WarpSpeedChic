using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.ServiceProcess;

namespace WarpSpeedChic
{
    static class Services
    {
        public const string Argument = "--services";

        // This code runs as administrator, so it accepts only services from the built-in catalog.
        public static bool Allowed(string[] names)
        {
            var known = Catalog.All.SelectMany(a => a.Services).ToList();
            return names.Length > 0 && names.All(n => known.Contains(n, StringComparer.OrdinalIgnoreCase));
        }

        public static bool IsRunning(string name)
        {
            try
            {
                using (var service = new ServiceController(name)) return service.Status == ServiceControllerStatus.Running;
            }
            catch (InvalidOperationException) { return false; } // not installed
        }

        // Shows the Windows admin prompt. False when it is declined or a service would not change.
        public static bool RunElevated(string verb, string[] names)
        {
            if (!Allowed(names)) return false;
            try
            {
                var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, Argument + " " + verb + " \"" + string.Join(",", names) + "\"")
                {
                    Verb = "runas",
                    UseShellExecute = true
                };
                using (var process = Process.Start(start))
                {
                    process.WaitForExit();
                    return process.ExitCode == 0;
                }
            }
            catch (Win32Exception) { return false; }
        }

        // Exit code: 0 done, 1 a service would not change, 2 refused.
        public static int Execute(string verb, string[] names)
        {
            if (!Allowed(names) || (verb != "stop" && verb != "start")) return 2;
            var target = verb == "stop" ? ServiceControllerStatus.Stopped : ServiceControllerStatus.Running;
            var code = 0;
            foreach (var name in names)
            {
                try
                {
                    using (var service = new ServiceController(name))
                    {
                        if (service.Status == target) continue;
                        if (verb == "stop") service.Stop();
                        else service.Start();
                        service.WaitForStatus(target, TimeSpan.FromSeconds(15));
                    }
                }
                catch (InvalidOperationException) { code = 1; }
                catch (System.ServiceProcess.TimeoutException) { code = 1; }
            }
            return code;
        }
    }
}
