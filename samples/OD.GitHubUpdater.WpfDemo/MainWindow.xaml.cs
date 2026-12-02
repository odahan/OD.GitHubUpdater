using System;
using System.Threading;
using System.Windows;
using OD.GitHubUpdater;

namespace OD.GitHubUpdater.WpfDemo;

public partial class MainWindow : Window
{
    private readonly UpdateOptions _options;
    private readonly GitHubUpdater _updater;
    private readonly CancellationTokenSource _lifetime = new();
    private UpdateInfo? _update;

    public MainWindow(UpdateOptions options)
    {
        InitializeComponent();
        _options = options;
        _updater = new GitHubUpdater(options);
        Title += $" {typeof(MainWindow).Assembly.GetName().Version}";
        Loaded += OnLoaded;
        Closed += (_, _) => _lifetime.Cancel();
    }

    /// <summary>The check runs after the window is shown and never blocks the startup.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (_options.Owner is null || _options.Repository is null || _options.AssetName is null)
        {
            StatusBlock.Text = "The application is ready.";
            return;
        }

        StatusBlock.Text = "Checking for a new version…";
        CheckResult check;
        try
        {
            check = await _updater.CheckAsync(cancellationToken: _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }

        StatusBlock.Text = check.Status switch
        {
            CheckStatus.NotDue => "No check is due yet (next automatic check respects CheckInterval).",
            CheckStatus.UpToDate => "You are up to date.",
            CheckStatus.UpdateAvailable => string.Empty, // proposal shown below
            CheckStatus.Failed => "The check failed; the application keeps running.",
            _ => check.Status.ToString(),
        };

        DetailBlock.Text = check.Update is { } detail
            ? $"Release: {detail.ReleaseUrl}"
            : check.Diagnostic?.ToString() ?? string.Empty;

        // Proposal: two answers, Update or Later. Automatic-check failure stays discreet; a manual
        // check distinguishes failed / no-update / update-available. Nothing is downloaded before consent.
        if (check.Status == CheckStatus.UpdateAvailable && check.Update is { } update)
        {
            _update = update;
            StatusBlock.Text =
                $"Version {update.RemoteVersion} is available. The application will restart after updating.";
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
        DetailBlock.Text = string.Empty;
        StatusBlock.Text = "Update postponed. You can continue using the app.";
    }

    /// <summary>
    /// "Update": download, verify, call <c>canClose</c> after download and before the auxiliary process,
    /// then shut down the host on <see cref="InstallStatus.ReadyToExit"/>. The host stays in control;
    /// the library never calls <c>Environment.Exit</c>. On <see cref="InstallStatus.Failed"/> nothing was
    /// replaced before the point of failure and the diagnostic is shown.
    /// </summary>
    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_update is not { } update)
            return;

        UpdateButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        StatusBlock.Text = "Downloading and preparing update…";

        var result = await _updater.InstallAsync(update,
            canClose: () => Dispatcher.Invoke(CanClose),
            cancellationToken: _lifetime.Token);
        if (_lifetime.IsCancellationRequested)
            return;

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
