using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Noto.Gallery;

/// <summary>The gallery page at the four sizes of the plan, in Light and in Dark; or, to capture, one picture of each.</summary>
internal sealed partial class GalleryWindow : Window
{
    /// <summary>The narrowest drawer, the default one, the first wide one and a full Settings window.</summary>
    private static readonly double[] Widths = [240, 360, 600, 900];

    private static readonly ElementTheme[] Themes = [ElementTheme.Light, ElementTheme.Dark];

    internal GalleryWindow(string? capture)
    {
        Title = "Noto gallery";
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Padding = new Thickness(24) };
        GalleryPage[] pages = [.. Themes.SelectMany(theme => Widths.Select(width => new GalleryPage { Width = width, RequestedTheme = theme, VerticalAlignment = VerticalAlignment.Top }))];

        foreach (GalleryPage page in pages)
        {
            row.Children.Add(page);
        }

        Content = new ScrollViewer
        {
            Content = row,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        };

        if (capture is null)
        {
            Activate();
            return;
        }

        // Shown without being activated: the person at the computer keeps the keyboard.
        AppWindow.Show(activateWindow: false);
        row.Loaded += async (_, _) => await Capture(pages, capture);
    }

    private static async Task Capture(GalleryPage[] pages, string folder)
    {
        var report = new List<string>();

        try
        {
            Directory.CreateDirectory(folder);
            await Task.Delay(TimeSpan.FromSeconds(1));

            foreach (GalleryPage page in pages)
            {
                string name = string.Create(CultureInfo.InvariantCulture, $"{page.Width:0}-{page.RequestedTheme}");
                await Save(page, Path.Join(folder, name + ".png"));
                report.AddRange(page.Problems().Select(problem => $"{name}: {problem}"));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            report.Add($"the capture stopped: {ex}");
        }

        await File.WriteAllLinesAsync(Path.Join(folder, "report.txt"), report.Count == 0 ? ["PASS"] : report);
        Environment.Exit(report.Count == 0 ? 0 : 1);
    }

    private static async Task Save(FrameworkElement element, string path)
    {
        var target = new RenderTargetBitmap();
        await target.RenderAsync(element);
        byte[] pixels = (await target.GetPixelsAsync()).ToArray();
        using var stream = new InMemoryRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)target.PixelWidth, (uint)target.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync();
        using Stream source = stream.AsStreamForRead();
        await using FileStream file = File.Create(path);
        await source.CopyToAsync(file);
    }
}
