using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// A box to search in: a magnifier, the words, and at its end the key that reaches it, or Clear once something is typed. It is
/// a <see cref="TextBox"/>, so typing, selection, the caret and assistive technology are the framework's.
/// </summary>
public sealed partial class SearchField : TextBox
{
    public static readonly DependencyProperty HintProperty =
        DependencyProperty.Register(nameof(Hint), typeof(string), typeof(SearchField), new PropertyMetadata(string.Empty));

    private Button? _clear;

    public SearchField()
    {
        TextChanged += (_, _) => UpdateTextState();
    }

    /// <summary>The key that puts the keyboard here, shown while the box is empty.</summary>
    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (_clear is not null)
        {
            _clear.Click -= OnClearClick;
        }

        _clear = GetTemplateChild("ClearButton") as Button;
        if (_clear is not null)
        {
            _clear.Click += OnClearClick;
        }

        UpdateTextState();
    }

    /// <summary>Empties the box and keeps the keyboard in it, so the next search can be typed at once.</summary>
    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        Text = string.Empty;
        _ = Focus(FocusState.Programmatic);
    }

    private void UpdateTextState() => _ = VisualStateManager.GoToState(this, Text.Length > 0 ? "Typed" : "Empty", useTransitions: false);
}
