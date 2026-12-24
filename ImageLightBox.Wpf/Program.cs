using Velopack;

namespace ImageLightBox.Wpf;

internal static class Program
{
    // Public GitHub repo whose releases BuildRelease.ps1 uploads to
    internal const string RepoUrl = "https://github.com/kreaton/ImageLightBox";

    [STAThread]
    static void Main()
    {
        // Must be the first thing to run: handles Velopack's install/update/uninstall hooks
        // and may exit the process. Don't swallow exceptions here.
        // It installs an update that was downloaded earlier, but not while another copy is open: that would close it.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(!Updater.IsAnotherCopyRunning())
            .OnAfterInstallFastCallback(_ => RefreshShellIcons())
            .OnAfterUpdateFastCallback(_ => RefreshShellIcons())
            .Run();

        // Check GitHub for a newer version in the background; it installs after the app closes.
        Updater.Start(RepoUrl);

        var app = new App();
        app.InitializeComponent();
        app.Run();

        Updater.InstallOnExit();
    }

    private const int ShcneAssocChanged = 0x08000000;
    private const int ShcnfIdList = 0x0000;

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

    /// <summary>
    /// An update swaps the folder the shortcuts point into. If Explorer looks while the exe is
    /// gone, it caches a blank page icon and keeps it through later updates. This makes it
    /// read the icons again.
    /// </summary>
    private static void RefreshShellIcons() => SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero);
}
