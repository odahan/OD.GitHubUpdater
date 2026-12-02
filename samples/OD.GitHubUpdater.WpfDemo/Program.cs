using System;
using System.Threading;
using System.Windows;
using OD.GitHubUpdater;
#if UPDATE_TEST_SOURCE
using System.IO;
using OD.GitHubUpdater.Samples;
#endif

namespace OD.GitHubUpdater.WpfDemo;

/// <summary>Handles the auxiliary mode before opening the WPF application or acquiring its mutex.</summary>
public static class Program
{
    private const string MutexName = @"Local\OD.GitHubUpdater.WpfDemo";
    private const string ActivationEventName = @"Local\OD.GitHubUpdater.WpfDemo.Activate";

    [STAThread]
    public static int Main(string[] args)
    {
        if (GitHubUpdater.TryHandleUpdateMode(args, null))
            return GitHubUpdater.ApplyUpdateModeAsync().GetAwaiter().GetResult() is null ? 0 : 1;

        var options = new UpdateOptions
        {
            Owner = ReadOption(args, "--owner"),
            Repository = ReadOption(args, "--repo"),
            AssetName = ReadOption(args, "--asset"),
        };

#if UPDATE_TEST_SOURCE
        using var source = ReadOption(args, "--local-asset") is { } asset && File.Exists(asset)
            ? new LocalReleaseHandler(asset, "Demo.exe", new Version(1, 1, 0))
            : null;
        if (source is not null)
        {
            options.Owner = "local";
            options.Repository = "demo";
            options.AssetName = "Demo.exe";
            options.HttpMessageHandler = source;
            options.StateDirectory = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.WpfDemo-local");
            options.CheckInterval = TimeSpan.Zero;
        }
#endif

        using var activation = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var first);
        if (!first)
        {
            activation.Set();
            return 0;
        }

        using var shutdown = new ManualResetEvent(false);
        var app = new App();
        app.InitializeComponent();
        var window = new MainWindow(options);
        app.MainWindow = window;

        var listener = new Thread(() =>
        {
            WaitHandle[] handles = [shutdown, activation];
            while (WaitHandle.WaitAny(handles) == 1)
                _ = app.Dispatcher.BeginInvoke(() => ForegroundWindow.BringToFront(window));
        }) { IsBackground = true };

        listener.Start();
        try
        {
            return app.Run(window);
        }
        finally
        {
            shutdown.Set();
            listener.Join();
            mutex.ReleaseMutex();
        }
    }

    private static string? ReadOption(string[] args, string name)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(name + "=", StringComparison.Ordinal))
                return arg[(name.Length + 1)..];
        }

        return null;
    }
}
