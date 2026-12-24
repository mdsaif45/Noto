using System.Runtime.InteropServices;

namespace Noto.Platform.Windows;

/// <summary>
/// The strip of screen Noto holds while it is docked in Dock mode (#203): one window registered as an application
/// desktop toolbar (<c>SHAppBarMessage</c>), so maximised windows sit beside it.
/// </summary>
/// <remarks>
/// <para>
/// A thin class over the shell: the rectangles are <see cref="AppBarGeometry"/>'s. Held only while the workspace is
/// shown (the caller reserves on a show and removes on a hide), and on the window's own thread.
/// </para>
/// <para>
/// <b><see cref="Remove"/> is safe from any exit path</b>: idempotent, and it never throws. A process that ends without
/// it is not left reserving: the shell gives the space back by itself (docs/research/dock-appbar-spike.md, one
/// display).
/// </para>
/// </remarks>
internal sealed class AppBarReservation(nint hwnd)
{
    /// <summary>The message the shell sends the window about its toolbar (<c>ABN_*</c> in <c>wParam</c>).</summary>
    public static readonly uint CallbackMessage = NativeMethods.RegisterWindowMessage("Noto.AppBar");

    private bool _registered;
    private DockEdge _edge;

    /// <summary>The strip the shell granted, or <see langword="null"/> when none is held.</summary>
    public PixelRect? Current { get; private set; }

    /// <summary>Whether the window is registered with the shell.</summary>
    public bool IsRegistered => _registered;

    /// <summary>
    /// Takes the strip on <paramref name="edge"/> of a display, <paramref name="widthPx"/> wide, or moves the one held
    /// there to it. An edge change gives the old strip back first.
    /// </summary>
    /// <returns>The strip the shell granted, in physical pixels; <see langword="null"/> when it refused, in which case nothing is held.</returns>
    public PixelRect? Reserve(DockEdge edge, int widthPx, PixelRect displayBounds)
    {
        if (_registered && _edge != edge)
        {
            Remove();
        }

        if (!_registered)
        {
            NativeMethods.APPBARDATA add = Data();

            if (NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref add) == 0)
            {
                return null;
            }

            _registered = true;
            _edge = edge;
        }

        NativeMethods.APPBARDATA data = Data();
        data.uEdge = AppBarGeometry.ShellEdge(edge);
        data.rc = ToRect(AppBarGeometry.Request(edge, widthPx, displayBounds));
        _ = NativeMethods.SHAppBarMessage(NativeMethods.ABM_QUERYPOS, ref data);

        PixelRect granted = AppBarGeometry.Grant(edge, widthPx, data.rc.ToPixelRect());
        data.rc = ToRect(granted);
        _ = NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETPOS, ref data);

        Current = granted;
        return granted;
    }

    /// <summary>Gives the strip back. Does nothing when none is held.</summary>
    public void Remove()
    {
        Current = null;

        if (!_registered)
        {
            return;
        }

        _registered = false;
        NativeMethods.APPBARDATA data = Data();
        _ = NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref data);
    }

    private NativeMethods.APPBARDATA Data() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NativeMethods.APPBARDATA>(),
        hWnd = hwnd,
        uCallbackMessage = CallbackMessage,
    };

    private static NativeMethods.RECT ToRect(PixelRect r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
}
