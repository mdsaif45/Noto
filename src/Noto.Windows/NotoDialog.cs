using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto;

/// <summary>
/// The one way Noto asks before something that cannot be taken back. The look is the design system's (Noto.UI/Styles/Dialogs.xaml).
/// </summary>
internal static class NotoDialog
{
    /// <summary>
    /// Asks, and says whether the person chose <paramref name="action"/>. Cancel is the default button, so Enter and Escape both
    /// change nothing. <paramref name="deletes"/> paints the action as one that deletes.
    /// </summary>
    /// <param name="over">
    /// What the question is about: the dialog opens in its window and takes its theme. A dialog alone takes the window content's,
    /// which is pinned Dark in the drawer (F2).
    /// </param>
    internal static async Task<bool> Ask(FrameworkElement over, string title, string content, string action, bool deletes = false)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = over.XamlRoot,
            RequestedTheme = over.ActualTheme,
            Title = title,
            Content = content,
            PrimaryButtonText = action,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };

        if (deletes)
        {
            dialog.PrimaryButtonStyle = (Style)Application.Current.Resources["DestructiveButtonStyle"];
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
