using System.Diagnostics;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Exercises the reserved layout, volume checks, and conservative replacement boundary.</summary>
public class InstallationLayoutTests
{
    [Theory]
    [InlineData("matching", true)]
    [InlineData("unrelated target", false)]
    [InlineData("unrelated payload", false)]
    [InlineData("unrelated recovery", false)]
    [InlineData("unrelated folder", false)]
    [InlineData("missing parent identity", false)]
    public void The_auxiliary_uses_only_its_reserved_paths(string scenario, bool accepted)
    {
        using var installation = new TestInstallation();
        var target = installation.Executable;
        var root = UpdateLayout.ComputeWorkingFolder(target);
        var name = scenario == "unrelated folder" ? "unrelated" : UpdateLayout.AttemptName();
        var attempt = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        var auxiliary = Path.Combine(attempt, Path.GetFileName(target));
        var payload = UpdateLayout.DownloadPath(attempt);
        File.Copy(target, auxiliary);
        File.WriteAllText(payload, "update");

        var facts = new HandoffFacts
        {
            TargetPath = scenario == "unrelated target" ? Path.Combine(root, "unrelated.exe") : target,
            NewFilePath = scenario == "unrelated payload" ? auxiliary : payload,
            BackupPath = scenario == "unrelated recovery" ? auxiliary : UpdateLayout.RecoveryPath(attempt),
            TargetOriginalHash = UpdateLayout.Sha256HexFile(target),
            ParentProcessId = scenario == "missing parent identity" ? 0 : Environment.ProcessId,
            ParentStartTime = DateTimeOffset.UtcNow,
            OriginalWorkingDirectory = root,
        };

        var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(auxiliary, attempt, facts, out var derived);
        Assert.Equal(accepted, diagnostic is null);
        Assert.Equal(accepted ? target : string.Empty, derived);
    }

    [Fact]
    public void Network_executables_are_rejected_without_opening_the_share()
    {
        Assert.Throws<InvalidDataException>(() =>
            UpdateLayout.RequireLocalExecutable(@"\\server\share\example.exe"));
    }

    [Fact]
    public void Reparse_point_installation_is_refused()
    {
        using var installation = new TestInstallation();
        var parent = Path.GetDirectoryName(installation.Executable)!;
        var link = Path.Combine(parent, "junction");
        var destination = Directory.CreateDirectory(Path.Combine(parent, "real")).FullName;
        File.WriteAllText(Path.Combine(destination, "sample.exe"), "original");
        var start = new ProcessStartInfo("cmd.exe", $"/d /c mklink /J \"{link}\" \"{destination}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        Assert.True(process.WaitForExit(5_000));
        if (process.ExitCode != 0)
            Assert.Skip("This Windows environment does not permit creating junctions.");

        try
        {
            Assert.Throws<InvalidDataException>(() =>
                UpdateLayout.RequireLocalExecutable(Path.Combine(link, "sample.exe")));
        }
        finally
        {
            Directory.Delete(link);
        }
    }
}

internal sealed class TestInstallation : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("odu-").FullName;

    internal TestInstallation() => File.WriteAllText(Executable, "original");

    internal string Executable => Path.Combine(_directory, "App.exe");

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
