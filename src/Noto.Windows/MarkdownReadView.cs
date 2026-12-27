using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Editing;
using Noto.Core.Images;
using Noto.Core.Links;
using Noto.Core.Markdown;
using Noto.Core.Notes;
using Noto.Core.Workspace;
using Noto.UI.Controls;
using Windows.UI.Text;

namespace Noto;

/// <summary>
/// A card's read view (ADR-016 §3): the note rendered from the same Core parse the editor styles with, markup left
/// out. The brushes are theme resources, so a theme switch renders it again. The same renderer prints a note (#248):
/// on paper it is ink on white, whole, every picture decoded first (<see cref="Paper"/>).
/// </summary>
internal sealed partial class MarkdownReadView : UserControl
{
    /// <summary>
    /// Above this length the read view shows the source as plain text, as cards did before P2: a RichTextBlock of a
    /// very long note costs hundreds of milliseconds to lay out (spike), and nothing is lost that the editor does not show.
    /// </summary>
    private const int RenderedLimit = 20_000;

    /// <summary>The tallest a card draws an image: a card is a glance at the note, the editor shows it larger.</summary>
    private const double ImageMaxHeight = 160;

    /// <summary>A card draws this many of a note's images; the rest stay their captions.</summary>
    private const int ImageLimit = 4;

    public static readonly DependencyProperty SourceProperty = Property(nameof(Source), typeof(string));
    public static readonly DependencyProperty MarkupBrushProperty = Property(nameof(MarkupBrush), typeof(Brush));
    public static readonly DependencyProperty LinkBrushProperty = Property(nameof(LinkBrush), typeof(Brush));
    public static readonly DependencyProperty QuoteBrushProperty = Property(nameof(QuoteBrush), typeof(Brush));
    public static readonly DependencyProperty TaskBrushProperty = Property(nameof(TaskBrush), typeof(Brush));
    public static readonly DependencyProperty MarkBrushProperty = Property(nameof(MarkBrush), typeof(Brush));
    public static readonly DependencyProperty MarkTextBrushProperty = Property(nameof(MarkTextBrush), typeof(Brush));

    /// <summary>Whether this is a card's read view, the one capped at 5 lines (#339); the picture of a note, and paper, are whole.</summary>
    public static readonly DependencyProperty IsCardProperty = DependencyProperty.Register(
        nameof(IsCard), typeof(bool), typeof(MarkdownReadView), new PropertyMetadata(false, (d, _) => ((MarkdownReadView)d).ApplyCap()));

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(NoteMode), typeof(MarkdownReadView), new PropertyMetadata(NoteMode.Markdown, (d, _) => ((MarkdownReadView)d).Render()));

    private readonly RichTextBlock _view = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = false };

    // The runs of this render inside a ::highlight:: (F8, #151), marked once they are laid in the view.
    private readonly List<Run> _marked = [];

    /// <summary>The most task boxes one render draws; a longer list goes on with their characters.</summary>
    private const int BoxLimit = 300;

    /// <summary>The same for a card, which shows a few lines: the boxes below them are never seen.</summary>
    private const int CardBoxLimit = 10;

    private int _boxes;

    private static bool _showsColorChips = true;

    private bool _showsEmptyLabel = true;

    // Whether this view's last render drew colour chips (#245): a view loaded again after the setting changed renders again.
    private bool _chips = true;

    // On paper (#248): the pictures and the room a page gives them; null on a card.
    private readonly Paper? _paper;

    // This render's pictures, each done once it is drawn or its notice shown.
    private readonly List<Task> _pictures = [];

    public MarkdownReadView()
    {
        Content = _view;

        // The note text's family and size come from the card (F13, #154); headings scale with the size.
        _ = RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => Render());
        _ = RegisterPropertyChangedCallback(FontFamilyProperty, (_, _) => Render());

        // Its line height and paragraph spacing (#234), the editor's: rendered again when they change while it is
        // loaded, and on loading when they changed while it was not (a recycled card's view).
        Loaded += (_, _) =>
        {
            NoteSpacing.Changed -= OnSpacingChanged;
            NoteSpacing.Changed += OnSpacingChanged;
            OnSpacingChanged(null, EventArgs.Empty);

            // A theme file's colours (#269, ADR-023 §6): rendered again, so every run and highlighter takes them.
            ThemeColors.Changed -= OnThemeColorsChanged;
            ThemeColors.Changed += OnThemeColorsChanged;
        };
        Unloaded += (_, _) => NoteSpacing.Changed -= OnSpacingChanged;
        Unloaded += (_, _) => ThemeColors.Changed -= OnThemeColorsChanged;

        // The colour chip setting (#245) reaches every card in the tree, recycled ones included, and none that has left it.
        Loaded += (_, _) =>
        {
            ColorChipsChanged -= Render;
            ColorChipsChanged += Render;

            if (_chips != ShowsColorChips)
            {
                Render();
            }
        };
        Unloaded += (_, _) => ColorChipsChanged -= Render;
    }

    private void OnThemeColorsChanged(object? sender, EventArgs e) => Render();

    /// <summary>The line height and paragraph spacing this view was last rendered in (#234).</summary>
    private (TextSpacing LineHeight, TextSpacing Paragraphs) _spacing = (NoteSpacing.LineHeight, NoteSpacing.Paragraphs);

    private void OnSpacingChanged(object? sender, EventArgs e)
    {
        if (_spacing != (NoteSpacing.LineHeight, NoteSpacing.Paragraphs))
        {
            Render();
        }
    }

    /// <summary>
    /// Gives <paramref name="paragraph"/> the note text's line height and paragraph spacing (#234), as the editor gives
    /// its lines: lines a multiple of <paramref name="size"/>, a heading's own; the space after at the note's size. A
    /// paragraph holding a picture keeps each line at least that tall instead, so the picture is never cut. Normal sets
    /// nothing: the view is as it was before the settings.
    /// </summary>
    private void Space(Paragraph paragraph, double size, bool pictures = false)
    {
        double after = NoteSpacing.SpaceAfter(FontSize);
        if (after > 0)
        {
            paragraph.Margin = new Thickness(0, 0, 0, after);
        }

        if (NoteSpacing.LineMultiple > 0)
        {
            paragraph.LineHeight = NoteSpacing.LineMultiple * size;
            paragraph.LineStackingStrategy = pictures ? LineStackingStrategy.MaxHeight : LineStackingStrategy.BlockLineHeight;
        }
    }

    /// <summary>
    /// Whether a <c>#rrggbb</c> code shows a chip of its colour after it (#245; parity F14, J18): the "Show colour chips"
    /// setting, set by the composition root and again when Settings changes it. Off renders every card again without
    /// them, live; the text is the same either way.
    /// </summary>
    internal static bool ShowsColorChips
    {
        get => _showsColorChips;
        set
        {
            if (_showsColorChips != value)
            {
                _showsColorChips = value;
                ColorChipsChanged?.Invoke();
            }
        }
    }

    private static event Action? ColorChipsChanged;

    /// <summary>
    /// The note on paper (#248), for one print layout: dark text on white whatever the theme, the design system's body
    /// type, a grey for what a card draws in its markup colour and a dark blue for links, each above 6:1 on white. A
    /// card's colour is not printed: it marks the card in the drawer, and paper keeps the ink for the text.
    /// </summary>
    internal MarkdownReadView(string source, NoteMode mode, Paper paper)
        : this()
    {
        _paper = paper;
        _showsEmptyLabel = false;
        var resources = Application.Current.Resources;
        RequestedTheme = ElementTheme.Light;
        FontFamily = (FontFamily)resources["FontFamilyBody"];
        FontSize = (double)resources["FontSizeBody"];
        Foreground = new SolidColorBrush(Microsoft.UI.Colors.Black);
        MarkupBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x5F, 0x5F, 0x5F));
        LinkBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x00, 0x4E, 0x8C));
        Mode = mode;
        Source = source;
    }

    /// <summary>
    /// What a printed render needs (#248): the note's pictures, decoded before the print dialog opened, by their
    /// reference, and the page's text width and tallest picture.
    /// </summary>
    internal sealed record Paper(IReadOnlyDictionary<string, PrintedPicture> Pictures, double Width, double PictureHeight);

    /// <summary>
    /// A picture's pixels, decoded (microsoft-ui-xaml#11095: a BitmapImage still decoding prints blank), and their size.
    /// The printer disposes them when its job is over.
    /// </summary>
    internal sealed record PrintedPicture(Microsoft.UI.Xaml.Media.Imaging.SoftwareBitmapSource Source, int Width, int Height);

    /// <summary>The text itself, which a printed page flows on from with a RichTextBlockOverflow (#248).</summary>
    internal RichTextBlock Text => _view;

    /// <summary>
    /// A heading's size: the design system's heading step over its body size, at this view's size, so a larger note text
    /// keeps its headings a step above it (F13, #154).
    /// </summary>
    private double HeadingSize(int level)
    {
        var resources = Application.Current.Resources;
        double body = (double)resources["FontSizeBody"];
        double heading = (double)resources[level switch { 1 => "FontSizeHeading", 2 => "FontSizeHeading2", _ => "FontSizeHeading3" }];
        return Math.Round(FontSize * heading / body);
    }

    /// <summary>
    /// Opens a link a card's reader clicked (ADR-019 §2): set once by the window, which checks and opens it. A click on
    /// a card's link has nothing else to do, the card being a read view.
    /// </summary>
    internal static Action<string>? OpenLink { get; set; }

    /// <summary>The file of an image's reference when Noto keeps it and it is there (ADR-019 §4); set once by the window.</summary>
    internal static Func<string?, string?>? ResolveImage { get; set; }

    /// <summary>
    /// Copies the value a swatch was pressed for and says what was copied (#257): set once by the window, which owns the
    /// clipboard and the status line.
    /// </summary>
    internal static Action<string>? CopyColor { get; set; }

    /// <summary>A picture of a note (Settings > Appearance): a colour's square is only shown, not a button that copies it.</summary>
    internal bool IsPreview { get; set; }

    /// <summary>How a swatch copies its code (#257; parity J17): the Colour copy format setting, set by the composition root.</summary>
    internal static ColorCopyFormat ColorCopyFormat { get; set; }

    public string? Source
    {
        get => (string?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public Brush? MarkupBrush
    {
        get => (Brush?)GetValue(MarkupBrushProperty);
        set => SetValue(MarkupBrushProperty, value);
    }

    public Brush? LinkBrush
    {
        get => (Brush?)GetValue(LinkBrushProperty);
        set => SetValue(LinkBrushProperty, value);
    }

    /// <summary>A quote's text (#269, ADR-023 §7).</summary>
    public Brush? QuoteBrush
    {
        get => (Brush?)GetValue(QuoteBrushProperty);
        set => SetValue(QuoteBrushProperty, value);
    }

    /// <summary>A task's checkbox (#269, ADR-023 §7).</summary>
    public Brush? TaskBrush
    {
        get => (Brush?)GetValue(TaskBrushProperty);
        set => SetValue(TaskBrushProperty, value);
    }

    /// <summary>Behind a highlight (F8, #151).</summary>
    public Brush? MarkBrush
    {
        get => (Brush?)GetValue(MarkBrushProperty);
        set => SetValue(MarkBrushProperty, value);
    }

    /// <summary>A highlight's text (F8, #151).</summary>
    public Brush? MarkTextBrush
    {
        get => (Brush?)GetValue(MarkTextBrushProperty);
        set => SetValue(MarkTextBrushProperty, value);
    }

    /// <summary>
    /// How the note is read (#195): Markdown is rendered; Code and plain text show the text exactly as typed, Code in
    /// the design system's monospace.
    /// </summary>
    public NoteMode Mode
    {
        get => (NoteMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    /// <summary>
    /// A card's read view (#339): at most 5 lines of the note, the rest clipped. Off for a note saved as a picture (#254),
    /// which is laid out whole, and for paper.
    /// </summary>
    public bool IsCard
    {
        get => (bool)GetValue(IsCardProperty);
        set => SetValue(IsCardProperty, value);
    }

    /// <summary>
    /// Whether an empty note reads <see cref="NoteCard.EmptyLabel"/> (#256): true on a card, the default. Paper (#248)
    /// and a picture (#254) are the note itself, so they set it false and an empty note is blank there (#302).
    /// </summary>
    internal bool ShowsEmptyLabel
    {
        get => _showsEmptyLabel;
        set
        {
            if (_showsEmptyLabel != value)
            {
                _showsEmptyLabel = value;
                Render();
            }
        }
    }

    private static DependencyProperty Property(string name, Type type) =>
        DependencyProperty.Register(name, type, typeof(MarkdownReadView), new PropertyMetadata(null, (d, _) => ((MarkdownReadView)d).Render()));

    private readonly RectangleGeometry _clip = new();

    /// <summary>
    /// A card that is not being edited shows at most 5 lines of its note (#339, ADR-016 §2): <see cref="NoteText.ReadHeight"/>
    /// of the note text's own line (<see cref="NoteSpacing.EffectiveLine"/>, the editing card's measure), as this view's
    /// <see cref="FrameworkElement.MaxHeight"/>. One cap for every block, with room for a title's own height (<see cref="TitleRoom"/>): a picture
    /// that is taller than what is left of the 5 lines is cut like a long paragraph is. Only a card's view (<see cref="IsCard"/>) is
    /// capped: paper and the picture of a note are the whole note.
    /// Set on every render, which every change of the font, size, spacing, mode or text causes.
    /// </summary>
    private void ApplyCap() =>
        MaxHeight = _paper is null && IsCard
            ? NoteText.ReadHeight(NoteText.ReadLines, NoteSpacing.EffectiveLine(Mode == NoteMode.Code ? (FontFamily)Application.Current.Resources["FontFamilyCode"] : FontFamily, FontSize))
            : double.PositiveInfinity;

    /// <summary>
    /// What a heading on the note's first line takes over a line of its text: a card's 5 lines start with its title, however
    /// large, so the title does not cut the last of them through its letters (#375).
    /// </summary>
    private double TitleRoom(MarkdownDocument document)
    {
        if (document.Blocks.FirstOrDefault(b => b.Kind != MarkdownBlockKind.Blank) is not { Kind: MarkdownBlockKind.Heading } title)
        {
            return 0;
        }

        double size = HeadingSize(title.Level);
        double line = NoteSpacing.EffectiveLine(FontFamily, size) - NoteSpacing.SpaceAfter(size);
        return Math.Max(0, line - (NoteSpacing.EffectiveLine(FontFamily, FontSize) - NoteSpacing.SpaceAfter(FontSize)));
    }

    /// <summary>
    /// Under a cap the note is measured as tall as it is and cut afterwards. A RichTextBlock given a finite height drops
    /// what does not fit by whole lines, and a picture taller than what is left of the cap would vanish instead of being
    /// shown as far as it goes. <see cref="FrameworkElement.MaxHeight"/> limits what this view asks for.
    /// </summary>
    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
    {
        if (double.IsInfinity(MaxHeight))
        {
            return base.MeasureOverride(availableSize);
        }

        _view.Measure(new Windows.Foundation.Size(availableSize.Width, double.PositiveInfinity));
        return new Windows.Foundation.Size(_view.DesiredSize.Width, Math.Min(_view.DesiredSize.Height, MaxHeight));
    }

    /// <summary>Under a cap the text is arranged at its own height and clipped to the card's: nothing shows below the 5 lines.</summary>
    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size finalSize)
    {
        if (double.IsInfinity(MaxHeight))
        {
            Clip = null;
            return base.ArrangeOverride(finalSize);
        }

        _view.Arrange(new Windows.Foundation.Rect(0, 0, finalSize.Width, Math.Max(finalSize.Height, _view.DesiredSize.Height)));
        _clip.Rect = new Windows.Foundation.Rect(0, 0, finalSize.Width, finalSize.Height);
        Clip = _clip;
        return finalSize;
    }

    private void Render()
    {
        RichTextBlock view = _view;
        view.Blocks.Clear();
        view.TextHighlighters.Clear();
        _marked.Clear();
        _boxes = 0;
        _spacing = (NoteSpacing.LineHeight, NoteSpacing.Paragraphs);
        _chips = ShowsColorChips;
        _pictures.Clear();
        ApplyCap();
        string source = Source ?? string.Empty;

        // A note with nothing in it reads "Empty note" on a card (#256), quiet in the secondary colour, not a blank row; in
        // high contrast, the row's own colour, as the markup below. The label is the card's placeholder, never the note's
        // content: paper and a picture draw an empty note empty (#302).
        if (string.IsNullOrWhiteSpace(source))
        {
            if (!ShowsEmptyLabel)
            {
                return;
            }

            var empty = new Run { Text = NoteCard.EmptyLabel };
            Tint(empty, new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast ? null : MarkupBrush);
            var line = new Paragraph();
            line.Inlines.Add(empty);
            view.Blocks.Add(line);
            return;
        }

        // A Code or plain text note is its text as typed (#195), as a very long note is on a card; paper has room for it.
        // With paragraph spacing, each line is a paragraph, as each is in the editor (#234); a very long note stays one.
        if ((source.Length > RenderedLimit && _paper is null) || Mode != NoteMode.Markdown)
        {
            bool lines = source.Length <= RenderedLimit && NoteSpacing.SpaceAfter(FontSize) > 0;
            foreach (string line in lines ? source.Split('\n') : [source])
            {
                var plain = new Paragraph();
                var text = new Run { Text = line };
                if (Mode == NoteMode.Code)
                {
                    text.FontFamily = (FontFamily)Application.Current.Resources["FontFamilyCode"];
                }

                plain.Inlines.Add(text);
                Space(plain, FontSize);
                view.Blocks.Add(plain);
            }

            return;
        }

        MarkdownDocument document = MarkdownDocument.Parse(source);
        MaxHeight += TitleRoom(document);

        // In high contrast the row's own text colour must win: on a selected row that is HighlightText, and a
        // secondary or link colour there measured 1.37:1. So the read view sets no colour of its own; the brushes
        // change with the theme, which renders it again when high contrast turns on or off. Paper is never high contrast.
        bool highContrast = _paper is null && new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Brush? markup = highContrast ? null : MarkupBrush;
        Brush? link = highContrast ? null : LinkBrush;
        Brush? quote = highContrast ? null : QuoteBrush;
        Brush? task = highContrast ? null : TaskBrush;
        var code = (FontFamily)Application.Current.Resources["FontFamilyCode"];

        double room = ActualWidth > 0 ? ActualWidth : double.PositiveInfinity;
        int images = 0;

        foreach (MarkdownBlock block in document.Blocks)
        {
            var paragraph = new Paragraph();
            Inlines(document, block, paragraph, new(markup, link, quote, task), code);
            bool pictures = false;

            // Each image below its caption, the caption being what a reader of the screen hears.
            // On paper every picture is drawn, from the pixels decoded before the dialog opened.
            foreach (MarkdownSpan image in block.Spans.Where(s => s.Kind == MarkdownSpanKind.Image))
            {
                UIElement picture;
                Border? holder = null;
                if (_paper is not null)
                {
                    picture = Printed(_paper, ReferenceOf(document, block, image), markup);
                }
                else if (ResolveImage is null || ++images > ImageLimit)
                {
                    break;
                }
                else
                {
                    holder = new Border();
                    picture = holder;
                }

                paragraph.Inlines.Add(new LineBreak());
                paragraph.Inlines.Add(new InlineUIContainer { Child = picture });
                if (holder is not null)
                {
                    _pictures.Add(Picture(holder, ReferenceOf(document, block, image), room, markup));
                }

                pictures = true;
            }

            Space(paragraph, block.Kind == MarkdownBlockKind.Heading ? HeadingSize(block.Level) : FontSize, pictures);
            view.Blocks.Add(paragraph);
        }

        // A highlight is drawn behind its text by a highlighter, a Run having no background of its own. Its ranges are
        // the runs' positions in the view, known once they are in it.
        if (_marked.Count > 0)
        {
            var highlighter = new TextHighlighter { Background = MarkBrush, Foreground = MarkTextBrush };
            foreach (Run run in _marked)
            {
                highlighter.Ranges.Add(new TextRange { StartIndex = run.ContentStart.Offset, Length = run.ContentEnd.Offset - run.ContentStart.Offset });
            }

            view.TextHighlighters.Add(highlighter);
        }
    }

    /// <summary>
    /// Done once every picture of the last render is decoded and drawn, or its notice shown: a note saved as a picture
    /// (#254) waits for it, since a picture still loading would come out blank.
    /// </summary>
    internal Task Drawn => Task.WhenAll(_pictures);

    /// <summary>The image's source as written, if it has one; the printer decodes pictures by it (#248).</summary>
    internal static string? ReferenceOf(MarkdownDocument document, MarkdownBlock block, MarkdownSpan image) =>
        block.Spans.Where(s => s.Kind == MarkdownSpanKind.LinkTarget && s.Start > image.Start && s.End < image.End)
            .Select(s => document.Source.Substring(s.Start, s.Length))
            .LastOrDefault();

    /// <summary>
    /// Draws the image in <paramref name="holder"/> once its size is read: no wider than the card or taller than
    /// <see cref="ImageMaxHeight"/>, never enlarged; a one-line notice when its file is not there or cannot be read.
    /// Done once the picture is decoded, or the notice shown (<see cref="Drawn"/>).
    /// </summary>
    private static async Task Picture(Border holder, string? reference, double room, Brush? markup)
    {
        string? path = ResolveImage?.Invoke(reference);
        if (path is not null && await ImageFiles.SizeOf(path) is { } size)
        {
            (double width, double height) = ImageSize.Fit(size.Width, size.Height, room, ImageMaxHeight);
            var bitmap = ImageFiles.Bitmap(path, width);
            double gap = (double)Application.Current.Resources["SpaceXS"];
            // A card may be rendered before it is laid out, its width unknown: the picture then only shrinks to the
            // width it is given, its shape kept (measured: drawn at its height's fit, it overflowed the card's padding).
            Border picture = ImageFiles.Picture(bitmap, width, height);
            var image = new Viewbox { Child = picture, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, gap, 0, gap) };
            AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw);
            var decoded = new TaskCompletionSource();
            bitmap.ImageOpened += (_, _) => decoded.TrySetResult();
            bitmap.ImageFailed += (_, _) =>
            {
                holder.Child = Notice("This image can't be shown", markup);
                decoded.TrySetResult();
            };
            holder.Child = image;
            await decoded.Task;
            return;
        }

        holder.Child = Notice(path is null ? "Image not found" : "This image can't be shown", markup);
    }

    /// <summary>
    /// A picture on paper (#248): its decoded pixels as wide as the page's text and no taller than
    /// <see cref="Paper.PictureHeight"/>, never enlarged; a one-line notice when it was not found or could not be read.
    /// </summary>
    private static UIElement Printed(Paper paper, string? reference, Brush? markup)
    {
        if (reference is null || !paper.Pictures.TryGetValue(reference, out PrintedPicture? picture))
        {
            return Notice("Image not found", markup);
        }

        (double width, double height) = ImageSize.Fit(picture.Width, picture.Height, paper.Width, paper.PictureHeight);
        return new Image { Source = picture.Source, Width = width, Height = height, Stretch = Stretch.Uniform };
    }

    private static TextBlock Notice(string text, Brush? markup)
    {
        var notice = new TextBlock { Text = text, FontStyle = FontStyle.Italic, FontSize = (double)Application.Current.Resources["FontSizeCaption"] };
        if (markup is not null)
        {
            notice.Foreground = markup;
        }

        return notice;
    }

    /// <summary>The block's text, cut where its spans start and end, each run styled by the spans over it.</summary>
    private void Inlines(MarkdownDocument document, MarkdownBlock block, Paragraph paragraph, Paint paint, FontFamily code)
    {
        var cuts = new SortedSet<int> { block.Start, block.End };
        foreach (MarkdownSpan span in block.Spans)
        {
            cuts.Add(span.Start);
            cuts.Add(span.End);
        }

        int previous = -1;
        foreach (int cut in cuts)
        {
            if (previous >= 0 && cut > previous)
            {
                Piece(document, block, previous, cut, paragraph, paint, code);
            }

            previous = cut;
        }
    }

    private void Piece(MarkdownDocument document, MarkdownBlock block, int start, int end, Paragraph paragraph, Paint paint, FontFamily code)
    {
        (Brush? markup, Brush? link, Brush? quote, Brush? task) = paint;
        string source = document.Source;
        var over = block.Spans.Where(s => s.Start <= start && end <= s.End).ToList();

        if (over.Any(s => s.Kind is MarkdownSpanKind.Markup or MarkdownSpanKind.LinkTarget))
        {
            return;
        }

        string text = source[start..end];
        bool box = over.Any(s => s.Kind == MarkdownSpanKind.TaskBox);

        // A read view may draw what the source means: a bullet, a box. The editor shows the source itself.
        if (box)
        {
            // U+FE0E asks for the text glyph: without it ☑ is drawn as a colour emoji, which keeps its own palette in
            // high contrast and does not match ☐ (measured in the Light and Dark screenshots).
            text = new string([(char)(block.IsChecked ? 0x2611 : 0x2610), (char)0xFE0E]);
        }
        else if (over.Any(s => s.Kind == MarkdownSpanKind.ListMarker) && block.Kind is MarkdownBlockKind.BulletItem or MarkdownBlockKind.TaskItem)
        {
            text = block.Kind == MarkdownBlockKind.TaskItem ? string.Empty : "•  ";
        }

        if (text.Length == 0)
        {
            return;
        }

        void Format(Run run)
        {
            if (box)
            {
                run.FontFamily = (FontFamily)Application.Current.Resources["FontFamilySymbol"];
            }

            // The note's first line is its title (#375). Paper prints the note as it is written.
            if (_paper is null && ReferenceEquals(block, document.Title))
            {
                run.FontWeight = FontWeights.Bold;
            }

            foreach (MarkdownSpan span in over)
            {
                switch (span.Kind)
                {
                    case MarkdownSpanKind.Heading:
                        run.FontWeight = FontWeights.Bold;
                        run.FontSize = HeadingSize(span.Level);
                        break;
                    case MarkdownSpanKind.Strong:
                        run.FontWeight = FontWeights.Bold;
                        break;
                    case MarkdownSpanKind.Emphasis:
                        run.FontStyle = FontStyle.Italic;
                        break;
                    case MarkdownSpanKind.Strikethrough:
                        run.TextDecorations |= TextDecorations.Strikethrough;
                        break;
                    case MarkdownSpanKind.Underline:
                        run.TextDecorations |= TextDecorations.Underline;
                        break;
                    case MarkdownSpanKind.Highlight when _paper is null:
                        _marked.Add(run);
                        break;
                    case MarkdownSpanKind.Highlight:
                        // On paper a highlight is underlined: ink, where a highlighter's fill is not known to print (#248).
                        run.TextDecorations |= TextDecorations.Underline;
                        break;
                    case MarkdownSpanKind.Code or MarkdownSpanKind.CodeBlock:
                        run.FontFamily = code;
                        break;
                    case MarkdownSpanKind.Link:
                        Tint(run, link);
                        break;
                    case MarkdownSpanKind.Quote or MarkdownSpanKind.Image:
                        run.FontStyle = FontStyle.Italic;
                        Tint(run, span.Kind == MarkdownSpanKind.Quote ? quote : markup);
                        break;
                    case MarkdownSpanKind.TaskDone:
                        run.TextDecorations |= TextDecorations.Strikethrough;
                        Tint(run, markup);
                        break;
                    case MarkdownSpanKind.TaskBox:
                        Tint(run, task);
                        break;
                    case MarkdownSpanKind.ListMarker or MarkdownSpanKind.Separator:
                        Tint(run, markup);
                        break;
                }
            }
        }

        var run = new Run { Text = text };
        Format(run);

        // A task's box is drawn, dark with a tick in it when done, as the editor draws it. Its character stays in the text, too
        // small to see, so a screen reader still reads it. High contrast (no brush) and paper keep the character itself, which
        // takes the row's own colour; so do boxes past the limit, which a card never shows.
        if (box && _paper is null && task is not null && _boxes < (IsCard ? CardBoxLimit : BoxLimit))
        {
            _boxes++;
            paragraph.Inlines.Add(Box(block.IsChecked, task));
            run.FontSize = 1;
            run.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }

        // A link opens on a click: a Hyperlink, its own underline, never a tab stop (the stack's keys stay the stack's;
        // the keyboard opens a link from the editor, with Ctrl+Enter).
        if (over.Any(s => s.Kind == MarkdownSpanKind.Link) && LinkTarget.At(document, start) is { } destination)
        {
            var hyperlink = new Hyperlink { IsTabStop = false, UnderlineStyle = UnderlineStyle.Single };
            if (link is not null)
            {
                hyperlink.Foreground = link;
            }

            hyperlink.Inlines.Add(run);
            hyperlink.Click += (_, _) => OpenLink?.Invoke(destination);
            paragraph.Inlines.Add(hyperlink);
            return;
        }

        // With colour chips off (#245) the run is the text alone.
        if (!_chips)
        {
            paragraph.Inlines.Add(run);
            return;
        }

        // A #rrggbb code shows a swatch of its colour before it (F14, #155; #375): the text stays as written, each piece
        // formatted as the whole was.
        int at = 0;

        foreach (ColorCode colour in ColorCode.Find(text))
        {
            Add(text[at..colour.Index]);
            paragraph.Inlines.Add(Swatch(colour, text, markup));
            at = colour.Index + colour.Length;
            Add(text[colour.Index..at]);
        }

        if (at == 0)
        {
            paragraph.Inlines.Add(run);
        }
        else
        {
            Add(text[at..]);
        }

        void Add(string part)
        {
            if (part.Length > 0)
            {
                var piece = new Run { Text = part };
                Format(piece);
                paragraph.Inlines.Add(piece);
            }
        }
    }

    /// <summary>
    /// A task's box, a little larger than the note text and centred on its capitals: an inline element stands on the line, so
    /// part of it is let down below. It is decoration, and a click on it is a click on the card.
    /// </summary>
    private InlineUIContainer Box(bool done, Brush brush)
    {
        double size = Math.Round(FontSize) + 2;
        var icon = new FontIcon
        {
            Glyph = done ? Icons.CheckOn : Icons.CheckOff,
            FontFamily = (FontFamily)Application.Current.Resources["FontFamilyIcon"],
            FontSize = size,
            Foreground = brush,
            Margin = new Thickness(0, 0, (double)Application.Current.Resources["SpaceXS"], -Math.Round(size * 0.2)),
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
        return new InlineUIContainer { Child = icon };
    }

    /// <summary>
    /// A small square of a code's colour (F14, #155), sized to the note text and edged in the markup colour, or the
    /// row's own in high contrast, so a colour near the card's still shows. It is a button (#257): a click, Enter or
    /// Space copies the colour in the chosen format. The square itself is never read; the button is, by its name.
    /// </summary>
    /// <param name="text">The text the code was found in, which As written copies from.</param>
    private InlineUIContainer Swatch(ColorCode colour, string text, Brush? edge)
    {
        var resources = Application.Current.Resources;
        double size = Math.Round(FontSize * 0.75);
        var swatch = new Border
        {
            Width = size,
            Height = size,
            Margin = new Thickness(0, 0, (double)resources["SpaceXS"], 0),
            CornerRadius = (CornerRadius)resources["RadiusColorChip"],
            BorderThickness = (Thickness)resources["BorderThicknessSubtle"],
            BorderBrush = edge ?? Foreground,
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, colour.R, colour.G, colour.B)),
        };
        AutomationProperties.SetAccessibilityView(swatch, AccessibilityView.Raw);

        if (IsPreview)
        {
            return new InlineUIContainer { Child = swatch };
        }

        // The subtle button's states and focus ring, with no padding: the square stays the size it was in the line.
        var button = new Button
        {
            Content = swatch,
            Style = (Style)resources["SubtleButtonStyle"],
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = (CornerRadius)resources["RadiusSmall"],
        };
        string written = text.Substring(colour.Index, colour.Length);
        AutomationProperties.SetName(button, $"Copy colour {written}");
        ToolTipService.SetToolTip(button, "Copy colour");
        button.Click += (_, _) => CopyColor?.Invoke(colour.Format(ColorCopyFormat, text));

        // A click on the swatch copies; it must not also reach the card, where a tap starts editing (ADR-016 §6).
        button.Tapped += (_, e) => e.Handled = true;
        return new InlineUIContainer { Child = button };
    }

    /// <summary>Colours the run, or leaves it the row's colour when there is no brush (high contrast).</summary>
    private static void Tint(Run run, Brush? brush)
    {
        if (brush is not null)
        {
            run.Foreground = brush;
        }
    }

    /// <summary>The brushes a render colours runs with; all <see langword="null"/> in high contrast.</summary>
    private readonly record struct Paint(Brush? Markup, Brush? Link, Brush? Quote, Brush? Task);
}
