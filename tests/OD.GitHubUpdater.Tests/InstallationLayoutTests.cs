using System.Diagnostics;
using System.IO;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>REQ-002-008 — the auxiliary target is derived from its own folder and file name.</summary>
public class InstallationLayoutTests
{
    private static string NewTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string ValidFolderName() => "OD.GitHubUpdater-" + new string('a', 64);

    private static (string parent, string workingFolder, string executable, HandoffFacts facts) CreateLayout()
    {
        var parent = NewTempFolder();
        var workingFolder = Path.Combine(parent, ValidFolderName());
        Directory.CreateDirectory(workingFolder);
        var executable = Path.Combine(workingFolder, "odmedia-gui.exe");
        File.WriteAllBytes(executable, [1]);

        var facts = new HandoffFacts
        {
            TargetPath = Path.Combine(parent, "odmedia-gui.exe"),
            NewFilePath = Path.Combine(workingFolder, "odmedia-gui.exe.new"),
            ExpectedSize = 10,
            ExpectedDigest = new string('b', 64),
            BackupPath = Path.Combine(workingFolder, "odmedia-gui.od-backup"),
        };

        return (parent, workingFolder, executable, facts);
    }

    [Fact]
    public void Conforming_layout_is_accepted_and_target_is_derived()
    {
        var (parent, workingFolder, executable, facts) = CreateLayout();
        try
        {
            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out var target);

            Assert.Null(diagnostic);
            Assert.Equal(Path.Combine(parent, "odmedia-gui.exe"), target);
        }
        finally
        {
            TryDelete(parent);
        }
    }

    [Fact]
    public void Handoff_target_outside_the_derived_path_is_refused()
    {
        var (parent, workingFolder, executable, facts) = CreateLayout();
        try
        {
            facts = new HandoffFacts
            {
                TargetPath = Path.Combine(parent, "some-other.exe"),
                NewFilePath = facts.NewFilePath,
                BackupPath = facts.BackupPath,
            };

            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out var target);

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
            Assert.Empty(target);
        }
        finally
        {
            TryDelete(parent);
        }
    }

    [Fact]
    public void Folder_name_outside_the_reserved_layout_is_refused()
    {
        var parent = NewTempFolder();
        var workingFolder = Path.Combine(parent, "downloads");
        Directory.CreateDirectory(workingFolder);
        var executable = Path.Combine(workingFolder, "odmedia-gui.exe");
        File.WriteAllBytes(executable, [1]);

        try
        {
            var facts = new HandoffFacts
            {
                TargetPath = Path.Combine(parent, "odmedia-gui.exe"),
                NewFilePath = Path.Combine(workingFolder, "odmedia-gui.exe.new"),
                BackupPath = Path.Combine(workingFolder, "odmedia-gui.od-backup"),
            };

            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out _);

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
        }
        finally
        {
            TryDelete(parent);
        }
    }

    [Fact]
    public void Network_path_is_refused()
    {
        var workingFolder = @"\\server\share\" + ValidFolderName();
        var executable = Path.Combine(workingFolder, "odmedia-gui.exe");
        var facts = new HandoffFacts
        {
            TargetPath = @"\\server\share\odmedia-gui.exe",
            NewFilePath = Path.Combine(workingFolder, "odmedia-gui.exe.new"),
            BackupPath = Path.Combine(workingFolder, "odmedia-gui.od-backup"),
        };

        var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out _);

        Assert.NotNull(diagnostic);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
        Assert.Contains("network", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Downloaded_file_outside_the_working_folder_is_refused()
    {
        var (parent, workingFolder, executable, facts) = CreateLayout();
        try
        {
            facts = new HandoffFacts
            {
                TargetPath = facts.TargetPath,
                NewFilePath = Path.Combine(parent, "odmedia-gui.exe.new"),
                BackupPath = facts.BackupPath,
            };

            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out _);

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
        }
        finally
        {
            TryDelete(parent);
        }
    }

    [Fact]
    public void Backup_outside_the_working_folder_is_refused()
    {
        var (parent, workingFolder, executable, facts) = CreateLayout();
        try
        {
            facts = new HandoffFacts
            {
                TargetPath = facts.TargetPath,
                NewFilePath = facts.NewFilePath,
                BackupPath = Path.Combine(parent, "odmedia-gui.od-backup"),
            };

            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out _);

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
        }
        finally
        {
            TryDelete(parent);
        }
    }

    [Fact]
    public void Reparse_point_working_folder_is_refused()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("Junctions are Windows-only.");

        var parent = NewTempFolder();
        var target = Path.Combine(parent, "real");
        var workingFolder = Path.Combine(parent, ValidFolderName());
        Directory.CreateDirectory(target);

        var start = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{workingFolder}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(start);
        Assert.NotNull(process);
        process!.WaitForExit();
        if (process.ExitCode != 0)
            Assert.Skip("The junction could not be created in this environment.");

        var executable = Path.Combine(workingFolder, "odmedia-gui.exe");
        var facts = new HandoffFacts
        {
            TargetPath = Path.Combine(parent, "odmedia-gui.exe"),
            NewFilePath = Path.Combine(workingFolder, "odmedia-gui.exe.new"),
            BackupPath = Path.Combine(workingFolder, "odmedia-gui.od-backup"),
        };

        try
        {
            var diagnostic = UpdateApplier.ValidateAuxiliaryLayout(executable, workingFolder, facts, out _);

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
            Assert.Contains("reparse", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try
            {
                Directory.Delete(workingFolder); // removes the junction, not its target
            }
            catch
            {
                // Best effort only.
            }

            TryDelete(parent);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}
