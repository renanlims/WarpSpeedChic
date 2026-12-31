using System.Windows.Forms;

// Stand-in for a real app. Mode: normal, stubborn (refuses to close) or hidden (no window).
static class Helper
{
    static void Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "normal";
        if (mode == "hidden") { Application.Run(); return; }
        var form = new Form { Text = "Test helper " + mode, ShowInTaskbar = false, Width = 300, Height = 120 };
        form.FormClosing += (s, e) => e.Cancel = mode == "stubborn";
        Application.Run(form);
    }
}
