using System.Windows;
using OD.GitHubUpdater;

namespace OD.GitHubUpdater.WpfDemo;

public partial class App : Application
{
    /// <summary>Configuration shared with the main window after the auxiliary mode has been treated.</summary>
    public static UpdateOptions Options { get; set; } = new();
}
