using System.Windows;
using ROROROblox.App.Update;

namespace ROROROblox.App.Modals;

/// <summary>
/// A batch with a Roblox update waiting. Anything but a deliberate pick, including closing the window, is
/// <see cref="UpdateBeforeBatchChoice.Cancel"/>.
/// </summary>
internal partial class UpdateBeforeBatchWindow : Window
{
    public UpdateBeforeBatchChoice Choice { get; private set; } = UpdateBeforeBatchChoice.Cancel;

    public UpdateBeforeBatchWindow() => InitializeComponent();

    private void OnUpdateFirstClick(object sender, RoutedEventArgs e) => Finish(UpdateBeforeBatchChoice.UpdateFirst);

    private void OnLaunchAnywayClick(object sender, RoutedEventArgs e) => Finish(UpdateBeforeBatchChoice.LaunchAnyway);

    private void OnCancelClick(object sender, RoutedEventArgs e) => Finish(UpdateBeforeBatchChoice.Cancel);

    private void Finish(UpdateBeforeBatchChoice choice)
    {
        Choice = choice;
        Close();
    }

    /// <summary>Show the window and return the answer. Placed like the launch warning: alone when the main
    /// window is hidden in the tray.</summary>
    internal static UpdateBeforeBatchChoice Ask()
    {
        var dialog = new UpdateBeforeBatchWindow();
        OneWindowLaunchWindow.Place(dialog, Application.Current?.MainWindow);
        dialog.ShowDialog();
        return dialog.Choice;
    }
}
