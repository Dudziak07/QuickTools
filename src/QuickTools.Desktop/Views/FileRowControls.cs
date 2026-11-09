using System.Windows.Controls;

namespace QuickTools.Desktop.Views;

/// <summary>
/// Holds references to the visual controls within a single file row in the GUI scrollable list.
/// </summary>
internal class FileRowControls
{
    public TextBlock StatusLabel { get; set; } = null!;
    public ProgressBar ProgressBar { get; set; } = null!;
}
