// SPIKE - throwaway. See ExclusiveFullscreen.csproj and README.md.
//
// Takes real exclusive full-screen: a flip-model DXGI swap chain on a window the size of the primary display,
// then IDXGISwapChain::SetFullscreenState(TRUE). Clears the back buffer to a slowly changing colour and presents
// until Escape, a close, or --seconds N. While it runs it logs, to the console and to
// %TEMP%\noto-exclusive-fullscreen.log, every change of: DXGI's fullscreen state, the shell's
// SHQueryUserNotificationState, and which process owns the foreground. That log is the evidence.
//
// All D3D11/DXGI calls are raw vtable calls (no COM wrappers, no packages). Indices are from d3d11.h / dxgi.h.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Noto.Spike.ExclusiveFullscreen;

internal static unsafe class Program
{
    private static bool _quit;
    private static StreamWriter? _file;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private static int Main(string[] args)
    {
        int seconds = 0;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--seconds" && i + 1 < args.Length
                && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out seconds) && seconds > 0)
            {
                i++;
                continue;
            }

            Console.WriteLine("usage: Noto.Spike.ExclusiveFullscreen.exe [--seconds N]   (Escape also leaves)");
            return args[i] is "-h" or "--help" or "/?" ? 0 : 64;
        }

        string logPath = Path.Combine(Path.GetTempPath(), "noto-exclusive-fullscreen.log");
        _file = new StreamWriter(logPath, append: false) { AutoFlush = true };
        Log($"log: {logPath}");

        NativeMethods.SetProcessDPIAware(); // physical pixels, so the buffer matches the display mode
        int width = NativeMethods.GetSystemMetrics(0);
        int height = NativeMethods.GetSystemMetrics(1);

        IntPtr hwnd = CreateWindow();
        if (hwnd == IntPtr.Zero)
        {
            Log("CreateWindow failed");
            return 1;
        }

        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, height, 0x0040); // SWP_SHOWWINDOW, primary display

        var desc = new SwapChainDesc
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = 87,          // DXGI_FORMAT_B8G8R8A8_UNORM
            SampleCount = 1,
            BufferUsage = 0x20,   // DXGI_USAGE_RENDER_TARGET_OUTPUT
            BufferCount = 2,
            OutputWindow = hwnd,
            Windowed = 1,
            SwapEffect = 4,       // DXGI_SWAP_EFFECT_FLIP_DISCARD: flip model
            Flags = 2,            // DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH
        };

        int hr = NativeMethods.D3D11CreateDeviceAndSwapChain(
            null, 1 /* D3D_DRIVER_TYPE_HARDWARE */, IntPtr.Zero, 0, null, 0, 7 /* D3D11_SDK_VERSION */,
            &desc, out void* swapChain, out void* device, out _, out void* context);
        if (hr < 0)
        {
            Log($"D3D11CreateDeviceAndSwapChain failed 0x{hr:X8}");
            return 1;
        }

        NativeMethods.SetForegroundWindow(hwnd);

        // IDXGISwapChain::SetFullscreenState = vtable 10. Null target: the output the window is on.
        hr = ((delegate* unmanaged[Stdcall]<void*, int, void*, int>)Vtbl(swapChain)[10])(swapChain, 1, null);
        Log($"SetFullscreenState(TRUE) -> 0x{hr:X8} {(hr >= 0 ? "ok" : "FAILED")}  display {width}x{height}");
        if (hr < 0)
        {
            Release(context);
            Release(device);
            Release(swapChain);
            return 2;
        }

        Log($"Escape or --seconds ends this; seconds={(seconds > 0 ? seconds : "none")}");
        Loop(swapChain, device, context, seconds);

        // DXGI requires a swap chain to be windowed before it is released.
        ((delegate* unmanaged[Stdcall]<void*, int, void*, int>)Vtbl(swapChain)[10])(swapChain, 0, null);
        Release(context);
        Release(device);
        Release(swapChain);
        NativeMethods.DestroyWindow(hwnd);
        Log("exit");
        return 0;
    }

    private static void Loop(void* swapChain, void* device, void* context, int seconds)
    {
        string last = "";
        long nextPoll = 0;
        int lastPresent = 0;
        int resizes = 0;
        float* colour = stackalloc float[4];
        Guid texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); // IID_ID3D11Texture2D

        while (!_quit)
        {
            while (NativeMethods.PeekMessage(out Msg msg, IntPtr.Zero, 0, 0, 1))
            {
                NativeMethods.TranslateMessage(&msg);
                NativeMethods.DispatchMessage(&msg);
            }

            if (_quit || (seconds > 0 && Clock.Elapsed.TotalSeconds >= seconds))
            {
                if (!_quit)
                {
                    Log("--seconds elapsed");
                }

                return;
            }

            // Poll, never trust one read: log only when something changed.
            if (Clock.ElapsedMilliseconds >= nextPoll)
            {
                nextPoll = Clock.ElapsedMilliseconds + 250;
                int fs;
                ((delegate* unmanaged[Stdcall]<void*, int*, void*, int>)Vtbl(swapChain)[11])(swapChain, &fs, null);
                NativeMethods.SHQueryUserNotificationState(out int shell);
                string now = $"dxgiFullscreen={(fs != 0 ? "TRUE" : "false")} shell={ShellName(shell)} foreground={ForegroundProcess()}";
                if (now != last)
                {
                    Log(now);
                    last = now;
                }
            }

            // Back buffer 0 changes every frame under flip-discard, so fetch it and make a view each time.
            double t = Clock.Elapsed.TotalSeconds / 20.0; // one full colour cycle per 20 s
            colour[0] = (float)(0.5 + (0.5 * Math.Sin(2 * Math.PI * t)));
            colour[1] = (float)(0.5 + (0.5 * Math.Sin(2 * Math.PI * (t + (1.0 / 3)))));
            colour[2] = (float)(0.5 + (0.5 * Math.Sin(2 * Math.PI * (t + (2.0 / 3)))));
            colour[3] = 1f;

            void* buffer;
            // IDXGISwapChain::GetBuffer = vtable 9
            if (((delegate* unmanaged[Stdcall]<void*, uint, Guid*, void**, int>)Vtbl(swapChain)[9])(swapChain, 0, &texture2D, &buffer) >= 0)
            {
                void* rtv;
                // ID3D11Device::CreateRenderTargetView = vtable 9
                if (((delegate* unmanaged[Stdcall]<void*, void*, void*, void**, int>)Vtbl(device)[9])(device, buffer, null, &rtv) >= 0)
                {
                    // ID3D11DeviceContext::ClearRenderTargetView = vtable 50
                    ((delegate* unmanaged[Stdcall]<void*, void*, float*, void>)Vtbl(context)[50])(context, rtv, colour);
                    Release(rtv);
                }

                Release(buffer);
            }

            // IDXGISwapChain::Present = vtable 8. Vsync, so the loop is paced by the display.
            int present = ((delegate* unmanaged[Stdcall]<void*, uint, uint, int>)Vtbl(swapChain)[8])(swapChain, 1, 0);
            if (present != lastPresent)
            {
                Log($"Present -> 0x{present:X8}{(present == 0x087A0001 ? " (occluded)" : "")}");
                lastPresent = present;
            }

            if (present == unchecked((int)0x887A0001) && resizes < 3)
            {
                // DXGI_ERROR_INVALID_CALL after the mode change: the buffers must be resized to the new mode before the
                // next Present (all references are released each frame). IDXGISwapChain::ResizeBuffers = vtable 13.
                resizes++;
                int resized = ((delegate* unmanaged[Stdcall]<void*, uint, uint, uint, uint, uint, int>)Vtbl(swapChain)[13])(swapChain, 0, 0, 0, 0, 2);
                Log($"ResizeBuffers -> 0x{resized:X8}");
                lastPresent = 0;
                continue;
            }

            if (present < 0)
            {
                return; // device removed / reset: nothing more to show
            }

            if (present != 0)
            {
                Thread.Sleep(10); // occluded: Present returns at once, do not spin
            }
        }
    }

    private static void** Vtbl(void* obj) => *(void***)obj;

    private static void Release(void* obj) => ((delegate* unmanaged[Stdcall]<void*, uint>)Vtbl(obj)[2])(obj);

    private static string ShellName(int state) => state switch
    {
        1 => "NOT_PRESENT",
        2 => "BUSY",
        3 => "RUNNING_D3D_FULL_SCREEN",
        4 => "PRESENTATION_MODE",
        5 => "ACCEPTS_NOTIFICATIONS",
        6 => "QUIET_TIME",
        7 => "APP",
        _ => state.ToString(CultureInfo.InvariantCulture),
    };

    private static string ForegroundProcess()
    {
        try
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return "none";
            }

            NativeMethods.GetWindowThreadProcessId(fg, out uint pid);
            return Process.GetProcessById((int)pid).ProcessName;
        }
        catch (Exception)
        {
            return "?";
        }
    }

    private static void Log(string line)
    {
        string text = $"{DateTime.Now:HH:mm:ss.fff} +{Clock.Elapsed.TotalSeconds,6:F2}s  {line}";
        Console.WriteLine(text);
        _file?.WriteLine(text);
    }

    private static IntPtr CreateWindow()
    {
        IntPtr instance = NativeMethods.GetModuleHandle(null);
        fixed (char* className = "NotoExclusiveFullscreenSpike")
        {
            var wc = new WndClassEx
            {
                Size = (uint)sizeof(WndClassEx),
                WndProc = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, IntPtr>)&WndProc,
                Instance = instance,
                ClassName = (IntPtr)className,
            };
            if (NativeMethods.RegisterClassEx(&wc) == 0)
            {
                return IntPtr.Zero;
            }

            // WS_POPUP, shown and sized by the caller; DXGI takes it from there.
            return NativeMethods.CreateWindowEx(0, (IntPtr)className, (IntPtr)className, 0x80000000,
                0, 0, 640, 360, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case 0x0100 when wParam == 0x1B: // WM_KEYDOWN, VK_ESCAPE
                Log("Escape");
                _quit = true;
                return IntPtr.Zero;
            case 0x0010: // WM_CLOSE
                Log("WM_CLOSE");
                _quit = true;
                return IntPtr.Zero;
            case 0x001C: // WM_ACTIVATEAPP
                Log(wParam != IntPtr.Zero ? "WM_ACTIVATEAPP: activated" : "WM_ACTIVATEAPP: LOST activation");
                break;
            case 0x007E: // WM_DISPLAYCHANGE
                Log("WM_DISPLAYCHANGE");
                break;
            case 0x0005: // WM_SIZE
                Log($"WM_SIZE {(wParam == 1 ? "minimized " : string.Empty)}{(int)(lParam & 0xFFFF)}x{(int)((lParam >> 16) & 0xFFFF)}");
                break;
        }

        return NativeMethods.DefWindowProc(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SwapChainDesc
    {
        // DXGI_SWAP_CHAIN_DESC: BufferDesc (DXGI_MODE_DESC), SampleDesc, then the rest.
        public uint Width, Height, RefreshNumerator, RefreshDenominator, Format, ScanlineOrdering, Scaling;
        public uint SampleCount, SampleQuality;
        public uint BufferUsage, BufferCount;
        public IntPtr OutputWindow;
        public int Windowed;
        public uint SwapEffect, Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassEx
    {
        public uint Size, Style;
        public IntPtr WndProc;
        public int ClsExtra, WndExtra;
        public IntPtr Instance, Icon, Cursor, Background, MenuName, ClassName, IconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam, LParam;
        public uint Time;
        public int X, Y;
    }

    private static class NativeMethods
    {
        [DllImport("d3d11.dll")]
        internal static extern int D3D11CreateDeviceAndSwapChain(void* adapter, uint driverType, IntPtr software, uint flags,
            uint* featureLevels, uint featureLevelCount, uint sdkVersion, SwapChainDesc* desc,
            out void* swapChain, out void* device, out uint featureLevel, out void* context);

        [DllImport("shell32.dll")]
        internal static extern int SHQueryUserNotificationState(out int state);

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll", EntryPoint = "RegisterClassExW")]
        internal static extern ushort RegisterClassEx(WndClassEx* wc);

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW")]
        internal static extern IntPtr CreateWindowEx(uint exStyle, IntPtr className, IntPtr title, uint style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
        internal static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
        internal static extern bool PeekMessage(out Msg msg, IntPtr hwnd, uint min, uint max, uint remove);

        [DllImport("user32.dll")]
        internal static extern bool TranslateMessage(Msg* msg);

        [DllImport("user32.dll", EntryPoint = "DispatchMessageW")]
        internal static extern IntPtr DispatchMessage(Msg* msg);

        [DllImport("user32.dll")]
        internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        internal static extern bool DestroyWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
        internal static extern IntPtr GetModuleHandle(string? name);
    }
}
