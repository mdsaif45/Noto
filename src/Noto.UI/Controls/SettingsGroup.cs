using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>Settings that belong together: a caption over one card, with a hairline between its rows. Its content is a panel of <see cref="SettingRow"/>.</summary>
public sealed partial class SettingsGroup : ContentControl
{
    public static readonly DependencyProperty CaptionProperty =
        DependencyProperty.Register(nameof(Caption), typeof(string), typeof(SettingsGroup), new PropertyMetadata(string.Empty));

    public SettingsGroup()
    {
        IsTabStop = false;
        Loaded += (_, _) => MarkFirst();
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    private void MarkFirst()
    {
        bool first = true;

        foreach (SettingRow row in (Content as Panel)?.Children.OfType<SettingRow>() ?? [])
        {
            row.IsFirst = first && row.Visibility == Visibility.Visible;
            first &= row.Visibility != Visibility.Visible;
        }
    }
}
