using System.IO;
using System.Threading;
using System.Windows;
using OD.GitHubUpdater;

namespace OD.GitHubUpdater.WpfDemo;

/// <summary>
/// True STA entry point: the auxiliary mode is treated before the UI, before the single-instance
/// mutex and before any business code.
/// </summary>
public static class Program
{
    private const string MutexName = @"Local\OD.GitHubUpdater.WpfDemo";
    private const string ActivationEventName = @"Local\OD.GitHubUpdater.WpfDemo.Activate";

    [STAThread]
    public static int Main(string[] args)
    {
        var options = new UpdateOptions
        {
            Owner = ReadOption(args, "--owner") ?? "odahan",
            Repository = ReadOption(args, "--repo") ?? "OD.EditMediaInfo",
            AssetName = ReadOption(args, "--asset") ?? "OD.EditMediaInfo.exe",
        };

        // Local release source for manual G-003-005 validation (test instrumentation; no network).
        if (ReadOption(args, "--e2e-asset-path") is { } e2eAssetPath && File.Exists(e2eAssetPath))
        {
            var current = ReadOption(args, "--e2e-current") is { } cv && Version.TryParse(cv, out var c) ? c : new Version(1, 0, 0);
            var remote = ReadOption(args, "--e2e-remote") is { } rv && Version.TryParse(rv, out var r) ? r : new Version(1, 1, 0);
            options.CurrentVersion = current;
            options.AssetName = "OD.GitHubUpdater.WpfDemo.exe";
            options.HttpMessageHandler = new LocalReleaseHandler(e2eAssetPath, options.AssetName, remote);
        }

        App.Options = options;

        // Before UI, before the single-instance mutex: no window and no first-instance activation.
        if (GitHubUpdater.TryHandleUpdateMode(args, options))
        {
            // Run the real auxiliary update logic (wait, revalidate, replace, restart on N+1).
            // Spec 5.3 + 6.2 + 6.4; failure is signalled by a Windows message, never a silent false success.
            _ = GitHubUpdater.ApplyUpdateModeAsync().GetAwaiter().GetResult();
            return 0;
        }

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            try
            {
                using var activation = EventWaitHandle.OpenExisting(ActivationEventName);
                activation.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // The first instance is still starting: nothing to activate.
            }

            return 0;
        }

        // Created before the window so that a concurrent second instance always finds it; the
        // auto-reset mode keeps a signal emitted during startup for the first wait.
        using var activationSignal = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ActivationEventName);

        var app = new App();
        app.InitializeComponent();

        var window = new MainWindow();
        app.MainWindow = window;
        window.Show();

        var activationThread = new Thread(() =>
        {
            try
            {
                while (activationSignal.WaitOne(TimeSpan.FromMinutes(30)))
                {
                    app.Dispatcher.Invoke(() =>
                    {
                        if (app.MainWindow is { } running)
                            ForegroundWindow.BringToFront(running);
                    });
                }
            }
            catch (ObjectDisposedException)
            {
                // The first instance is shutting down and has released the signal.
            }
            catch (OperationCanceledException)
            {
                // The dispatcher closed while the activation was being requested.
            }
            catch (InvalidOperationException)
            {
                // The dispatcher is already closed.
            }
        })
        {
            IsBackground = true,
        };
        activationThread.Start();

        var exitCode = app.Run();
        GC.KeepAlive(mutex);
        return exitCode;
    }

    private static string? ReadOption(string[] args, string name)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                return arg[(name.Length + 1)..];
        }

        return null;
    }
}
