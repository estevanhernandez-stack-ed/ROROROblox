// A stand-in for a Roblox client, for the isolated machine only (run-list item 11).
//
// It is compiled inside the sandbox, as RobloxPlayerBeta.exe, by the Windows PowerShell that
// machine comes with; no file by that name is ever made on the owner's PC. It opens one window
// with the title it is given and does nothing else: no network, no files, no Roblox names
// beyond its own file name and that title.
//
// It refuses to start where Roblox is installed. RoRoRo treats any process by this name as a
// Roblox client, so beside a real one it would be counted, tracked and possibly ended as one.
using System;
using System.IO;
using System.Windows.Forms;

public static class StandIn
{
    [STAThread]
    public static int Main(string[] args)
    {
        string roblox = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions");
        if (Directory.Exists(roblox))
        {
            return 2;
        }

        Form form = new Form();
        form.Text = args.Length > 0 ? args[0] : "Roblox";
        form.Width = 480;
        form.Height = 320;
        Application.Run(form);
        return 0;
    }
}
