using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace WarpSpeedChic
{
    // The optional "ask only once" permission: a scheduled task that Windows runs as SYSTEM and this user may start.
    // Two rules keep it from becoming a way for other programs to gain admin rights:
    //  - it runs a copy of this program from Program Files, which only administrators can change;
    //  - that copy accepts only services from its own built-in catalog (see Services.Execute).
    static class Permission
    {
        public const string Argument = "--permission";
        const string TaskName = "WarpSpeedChic";
        const int CreateOrUpdate = 6, ServiceAccount = 5, RunProgram = 0, Queue = 1;

        static readonly string helperFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WarpSpeedChic");
        static readonly string helper = Path.Combine(helperFolder, "WarpSpeedChic.exe");

        static string ThisProgram
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        // shortcut: one permission per PC, so a second Windows user granting it takes it over; name the task per user if that matters
        public static bool Installed
        {
            get
            {
                try { return File.Exists(helper) && RootFolder().GetTask(TaskName) != null; }
                catch (IOException) { return false; } // no such task
                catch (UnauthorizedAccessException) { return false; } // granted to another user
                catch (COMException) { return false; }
            }
        }

        public static bool Grant()
        {
            using (var user = WindowsIdentity.GetCurrent()) return RunElevated(Argument + " install " + user.User.Value);
        }

        public static bool Remove()
        {
            using (var user = WindowsIdentity.GetCurrent()) return RunElevated(Argument + " remove " + user.User.Value);
        }

        // Changes services without a prompt. False when the caller should fall back to asking.
        public static bool ChangeServices(string verb, string[] names)
        {
            try
            {
                // After an update the helper is an older version. Replacing it needs the prompt once more.
                if (!File.ReadAllBytes(helper).SequenceEqual(File.ReadAllBytes(ThisProgram)) && !Grant()) return false;
                RootFolder().GetTask(TaskName).Run(new[] { verb, string.Join(",", names) });
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (COMException) { return false; }

            // The task cannot answer, so watch for the result itself.
            for (var timer = Stopwatch.StartNew(); timer.ElapsedMilliseconds < 25000; Thread.Sleep(200))
                if (names.All(n => verb == "stop" ? !Services.NeedsStopping(n) : Services.IsRunning(n))) return true;
            return false;
        }

        // Runs as administrator. Exit code: 0 done, 1 failed, 2 refused.
        public static int Execute(string verb, string userSid)
        {
            SecurityIdentifier user;
            try { user = new SecurityIdentifier(userSid); }
            catch (ArgumentException) { return 2; }
            if (verb != "install" && verb != "remove") return 2;
            try
            {
                if (verb == "install") Install(user);
                else Uninstall();
                return 0;
            }
            catch (IOException) { return 1; }
            catch (UnauthorizedAccessException) { return 1; }
            catch (COMException) { return 1; }
        }

        static void Install(SecurityIdentifier user)
        {
            Directory.CreateDirectory(helperFolder);
            File.Copy(ThisProgram, helper, true);

            dynamic service = Connect();
            dynamic task = service.NewTask(0);
            task.RegistrationInfo.Description = "Lets WarpSpeedChic close and start apps such as Parsec and Tailscale without an admin prompt. Untick \"Skip the admin prompt\" in the app to remove it.";
            task.Settings.DisallowStartIfOnBatteries = false;
            task.Settings.StopIfGoingOnBatteries = false;
            task.Settings.ExecutionTimeLimit = "PT2M";
            task.Settings.MultipleInstances = Queue; // "start" may follow a "stop" that is still finishing
            dynamic action = task.Actions.Create(RunProgram);
            action.Path = "\"" + helper + "\"";
            action.Arguments = Services.Argument + " $(Arg0) \"$(Arg1)\"";
            // SYSTEM and administrators have full control; this user may only see it and start it.
            var access = "D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;" + user.Value + ")";
            service.GetFolder("\\").RegisterTaskDefinition(TaskName, task, CreateOrUpdate, "SYSTEM", null, ServiceAccount, access);
        }

        static void Uninstall()
        {
            try { RootFolder().DeleteTask(TaskName, 0); }
            catch (FileNotFoundException) { }
            if (File.Exists(helper)) File.Delete(helper);
            if (Directory.Exists(helperFolder)) Directory.Delete(helperFolder);
        }

        static dynamic Connect()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service;
        }

        static dynamic RootFolder()
        {
            return Connect().GetFolder("\\");
        }

        // Shows the Windows admin prompt. False when it is declined or the work failed.
        public static bool RunElevated(string arguments)
        {
            try
            {
                using (var process = Process.Start(new ProcessStartInfo(ThisProgram, arguments) { Verb = "runas", UseShellExecute = true }))
                {
                    process.WaitForExit();
                    return process.ExitCode == 0;
                }
            }
            catch (Win32Exception) { return false; }
        }
    }
}
