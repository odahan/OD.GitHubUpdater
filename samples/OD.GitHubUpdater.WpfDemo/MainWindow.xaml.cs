using System.Windows;
using OD.GitHubUpdater;

namespace OD.GitHubUpdater.WpfDemo;

public partial class MainWindow : Window
{
    private GitHubUpdater? _updater;
    private UpdateInfo? _update;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>The check runs after the window is shown and never blocks the startup.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        StatusBlock.Text = "Checking for a new version…";

        _updater = new GitHubUpdater(App.Options);
        var check = await _updater.CheckAsync();

        StatusBlock.Text = check.Status switch
        {
            CheckStatus.NotDue => "No check is due yet (next automatic check respects CheckInterval).",
            CheckStatus.UpToDate => "Up to date: no newer stable release with the expected asset.",
            CheckStatus.UpdateAvailable => string.Empty, // proposal shown below
            CheckStatus.Failed => "The check failed; the application keeps running.",
            _ => check.Status.ToString(),
        };

        DetailBlock.Text = check.Update is { } detail
            ? $"You are using {detail.CurrentVersion}. Release: {detail.ReleaseUrl}"
            : check.Diagnostic?.ToString() ?? string.Empty;

        // Proposal: two answers, Update or Later. Automatic-check failure stays discreet; a manual
        // check distinguishes failed / no-update / update-available. Nothing is downloaded before consent.
        if (check.Status == CheckStatus.UpdateAvailable && check.Update is { } update)
        {
            _update = update;
            StatusBlock.Text =
                $"Version {update.RemoteVersion} is available. You are using {update.CurrentVersion}. The application will restart.";
            UpdateButton.Visibility = Visibility.Visible;
            LaterButton.Visibility = Visibility.Visible;
        }
    }

    /// <summary>"Later": no download, no modification; the next automatic check respects CheckInterval.</summary>
    private void OnLaterClick(object sender, RoutedEventArgs e)
    {
        UpdateButton.Visibility = Visibility.Collapsed;
        LaterButton.Visibility = Visibility.Collapsed;
        _update = null;
        StatusBlock.Text = "Update postponed.";
    }

    /// <summary>
    /// "Update": download, verify, call <c>canClose</c> after download and before the auxiliary process,
    /// then shut down the host on <see cref="InstallStatus.ReadyToExit"/>. The host stays in control;
    /// the library never calls <c>Environment.Exit</c>. On <see cref="InstallStatus.Failed"/> nothing was
    /// replaced before the point of failure and the diagnostic is shown.
    /// </summary>
    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_update is not { } update || _updater is null)
            return;

        UpdateButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        StatusBlock.Text = "Downloading and preparing update…";

        var result = await _updater.InstallAsync(update, canClose: CanClose);

        switch (result.Status)
        {
            case InstallStatus.ReadyToExit:
                // canClose has authorized shutdown and the auxiliary process is launched;
                // the host must actually quit, without a new confirmation that could cancel it.
                Application.Current.Shutdown();
                break;

            case InstallStatus.Cancelled:
                // The host refused to shut down: initial EXE intact, no auxiliary started.
                StatusBlock.Text = "Update cancelled; the application keeps running.";
                UpdateButton.IsEnabled = true;
                LaterButton.IsEnabled = true;
                break;

            case InstallStatus.Failed:
            default:
                StatusBlock.Text = "The update failed; the application keeps running.";
                DetailBlock.Text = result.Diagnostic?.ToString() ?? string.Empty;
                UpdateButton.IsEnabled = true;
                LaterButton.IsEnabled = true;
                break;
        }
    }

    /// <summary>
    /// Called after download and before the auxiliary process. The host saves any in-progress work here;
    /// returning <c>true</c> authorizes shutdown. Returning <c>false</c> yields <see cref="InstallStatus.Cancelled"/>
    /// with the initial EXE intact and no auxiliary started. Once <c>true</c> is returned and the auxiliary
    /// is launched, the host must actually shut down. The demo has no user data to save.
    /// </summary>
    private bool CanClose()
    {
        // Save in-progress work here in a real host before returning true.
        return true;
    }
}
