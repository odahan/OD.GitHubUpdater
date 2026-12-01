using System.Windows;
using OD.GitHubUpdater;

namespace OD.GitHubUpdater.WpfDemo;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>The check runs after the window is shown and never blocks the startup.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        StatusBlock.Text = "Checking for a new version…";

        var updater = new GitHubUpdater(App.Options);
        var check = await updater.CheckAsync();

        StatusBlock.Text = check.Status switch
        {
            CheckStatus.NotDue => "No check is due yet (next automatic check respects CheckInterval).",
            CheckStatus.UpToDate => "Up to date: no newer stable release with the expected asset.",
            CheckStatus.UpdateAvailable => $"Version {check.Update!.RemoteVersion} is available.",
            CheckStatus.Failed => "The check failed; the application keeps running.",
            _ => check.Status.ToString(),
        };

        DetailBlock.Text = check.Update is { } update
            ? $"You are using {update.CurrentVersion}. Release: {update.ReleaseUrl}"
            : check.Diagnostic?.ToString() ?? string.Empty;
    }
}
