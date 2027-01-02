using System.Windows;
using ROROROblox.App.Localization;
using ROROROblox.App.Update;

namespace ROROROblox.App.Modals;

/// <summary>
/// Update Roblox with games open: close them, keep them, or cancel. Anything but a deliberate pick,
/// including closing the window, is <see cref="UpdateRobloxChoice.Cancel"/>.
/// </summary>
internal partial class UpdateRobloxChoiceWindow : Window
{
    public UpdateRobloxChoice Choice { get; private set; } = UpdateRobloxChoice.Cancel;

    public UpdateRobloxChoiceWindow(UpdateRobloxAsk ask)
    {
        InitializeComponent();

        BodyText.Text = Loc.Format(
            ask.NotClosed ? "Shell_RobloxUpdate_Choice_NotClosed" : "Shell_RobloxUpdate_Choice_Body",
            RobloxUpdateFlow.Describe(ask));

        var first = ask.NotClosed ? Visibility.Collapsed : Visibility.Visible;
        CloseButton.Visibility = first;
        KeepButton.Visibility = first;
        KeepWarning.Visibility = first;
        TryAgainButton.Visibility = ask.NotClosed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCloseThemClick(object sender, RoutedEventArgs e) => Finish(UpdateRobloxChoice.CloseThem);

    private void OnKeepThemClick(object sender, RoutedEventArgs e) => Finish(UpdateRobloxChoice.KeepThem);

    private void OnTryAgainClick(object sender, RoutedEventArgs e) => Finish(UpdateRobloxChoice.TryAgain);

    private void OnCancelClick(object sender, RoutedEventArgs e) => Finish(UpdateRobloxChoice.Cancel);

    private void Finish(UpdateRobloxChoice choice)
    {
        Choice = choice;
        Close();
    }

    /// <summary>Show the window and return the answer. Placed like the launch warning: alone when the main
    /// window is hidden in the tray.</summary>
    internal static UpdateRobloxChoice Ask(UpdateRobloxAsk ask)
    {
        var dialog = new UpdateRobloxChoiceWindow(ask);
        OneWindowLaunchWindow.Place(dialog, Application.Current?.MainWindow);
        dialog.ShowDialog();
        return dialog.Choice;
    }
}
