using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PilaBlue.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace PilaBlue.Agent.Widget;

/// <summary>
/// The always-on-top, non-activating, per-pixel-alpha window drawn over the taskbar.
/// </summary>
internal sealed unsafe class WidgetWindow : IDisposable
{
    private const string ClassName = "PilaBlue.Agent.Widget";
    private const uint TTM_ADDTOOLW = 0x0400 + 50;
    private const uint TTM_UPDATETIPTEXTW = 0x0400 + 57;
    private const uint TTM_SETMAXTIPWIDTH = 0x0400 + 24;

    private static WidgetWindow? instance;

    private readonly HWND tooltip;
    private string tooltipText = "";
    private bool hover;
    private bool tracking;

    public WidgetWindow()
    {
        if (instance is not null) throw new InvalidOperationException("Only one WidgetWindow per process.");
        instance = this;

        var hInst = (HINSTANCE)PInvoke.GetModuleHandle((string?)null).DangerousGetHandle();
        fixed (char* cls = ClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = hInst,
                lpszClassName = cls,
                hCursor = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW),
            };
            if (PInvoke.RegisterClassEx(wc) == 0) throw new InvalidOperationException("RegisterClassEx failed.");
        }

        Handle = PInvoke.CreateWindowEx(
            WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_LAYERED,
            ClassName, "PilaBlue", WINDOW_STYLE.WS_POPUP, 0, 0, 1, 1, HWND.Null, null, null, null);
        if (Handle.IsNull) throw new InvalidOperationException("CreateWindowEx failed.");

        tooltip = CreateTooltip(Handle);
    }

    public HWND Handle { get; }

    /// <summary>Where the widget is shown, or <c>null</c> while hidden.</summary>
    public RectI? Bounds { get; private set; }

    public bool IsHovered => hover;

    public event Action? Clicked;
    public event Action<int, int>? RightClicked;
    public event Action? HoverChanged;

    public void Update(WidgetFrame frame, WidgetPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(placement);
        if (placement.Kind == WidgetPlacementKind.Hidden || frame.Width == 0 || frame.Height == 0)
        {
            Hide();
            return;
        }

        var b = placement.Bounds;
        Present(frame, b.Left, b.Top);
        Bounds = new RectI(b.Left, b.Top, b.Left + frame.Width, b.Top + frame.Height);
        BringToTop();
    }

    public void Hide()
    {
        PInvoke.ShowWindow(Handle, SHOW_WINDOW_CMD.SW_HIDE);
        Bounds = null;
    }

    public void BringToTop()
    {
        if (Bounds is null) return;
        PInvoke.SetWindowPos(Handle, HWND.HWND_TOPMOST, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
            | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
    }

    public void SetTooltip(string text)
    {
        if (text == tooltipText) return;
        tooltipText = text;
        fixed (char* p = text)
        {
            var ti = ToolInfo(Handle, p);
            PInvoke.SendMessage(tooltip, TTM_UPDATETIPTEXTW, default, (nint)(&ti));
        }
    }

    private void Present(WidgetFrame frame, int x, int y)
    {
        var screen = PInvoke.GetDC(HWND.Null);
        var mem = PInvoke.CreateCompatibleDC(screen);
        try
        {
            var bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
            bmi.bmiHeader.biWidth = frame.Width;
            bmi.bmiHeader.biHeight = -frame.Height;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;

            void* bits = null;
            var bitmap = PInvoke.CreateDIBSection(mem, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
            if (bitmap.IsNull || bits is null)
            {
                // GDI resources exhausted: skip this frame (the next change redraws) instead of writing through null.
                if (!bitmap.IsNull) PInvoke.DeleteObject((HGDIOBJ)(nint)bitmap);
                Log.Info("Widget", "CreateDIBSection failed; frame skipped");
                return;
            }

            var old = PInvoke.SelectObject(mem, (HGDIOBJ)(nint)bitmap);
            try
            {
                frame.Bgra.CopyTo(new Span<byte>(bits, frame.Bgra.Length));
                var dst = new System.Drawing.Point(x, y);
                var size = new SIZE(frame.Width, frame.Height);
                var src = new System.Drawing.Point(0, 0);
                var blend = new BLENDFUNCTION { BlendOp = 0 /* AC_SRC_OVER */, SourceConstantAlpha = 255, AlphaFormat = 1 /* AC_SRC_ALPHA */ };
                PInvoke.UpdateLayeredWindow(Handle, screen, &dst, &size, mem, &src, new COLORREF(0), &blend, UPDATE_LAYERED_WINDOW_FLAGS.ULW_ALPHA);
            }
            finally
            {
                PInvoke.SelectObject(mem, old);
                PInvoke.DeleteObject((HGDIOBJ)(nint)bitmap);
            }
        }
        finally
        {
            PInvoke.DeleteDC(mem);
            PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }

    private static HWND CreateTooltip(HWND owner)
    {
        var tip = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_TOPMOST, "tooltips_class32", null,
            WINDOW_STYLE.WS_POPUP | (WINDOW_STYLE)0x01 /* TTS_ALWAYSTIP */ | (WINDOW_STYLE)0x02 /* TTS_NOPREFIX */,
            0, 0, 0, 0, owner, null, null, null);
        fixed (char* empty = "")
        {
            var ti = ToolInfo(owner, empty);
            PInvoke.SendMessage(tip, TTM_ADDTOOLW, default, (nint)(&ti));
        }

        PInvoke.SendMessage(tip, TTM_SETMAXTIPWIDTH, default, 600); // enables multi-line text
        return tip;
    }

    private static TTTOOLINFOW ToolInfo(HWND owner, char* text) => new()
    {
        cbSize = (uint)sizeof(TTTOOLINFOW),
        uFlags = TOOLTIP_FLAGS.TTF_IDISHWND | TOOLTIP_FLAGS.TTF_SUBCLASS,
        hwnd = owner,
        uId = (nuint)(nint)owner.Value,
        lpszText = text,
    };

    public void Dispose()
    {
        PInvoke.DestroyWindow(tooltip);
        PInvoke.DestroyWindow(Handle);
        instance = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        var self = instance;
        if (self is not null && hwnd == self.Handle)
        {
            try
            {
                if (self.OnMessage(msg, out var result)) return result;
            }
            catch (Exception ex)
            {
                Log.Error("Widget", ex);
            }
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private bool OnMessage(uint msg, out LRESULT result)
    {
        result = new LRESULT(0);
        switch (msg)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                result = new LRESULT(3); // MA_NOACTIVATE
                return true;

            case PInvoke.WM_MOUSEMOVE:
                if (!tracking)
                {
                    var tme = new TRACKMOUSEEVENT { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE, hwndTrack = Handle };
                    PInvoke.TrackMouseEvent(ref tme);
                    tracking = true;
                }

                if (!hover)
                {
                    hover = true;
                    HoverChanged?.Invoke();
                }

                return true;

            case PInvoke.WM_MOUSELEAVE:
                tracking = false;
                if (hover)
                {
                    hover = false;
                    HoverChanged?.Invoke();
                }

                return true;

            case PInvoke.WM_LBUTTONUP:
                Clicked?.Invoke();
                return true;

            case PInvoke.WM_RBUTTONUP:
                PInvoke.GetCursorPos(out var pt);
                RightClicked?.Invoke(pt.X, pt.Y);
                return true;

            case PInvoke.WM_CLOSE:
                // A polite close (taskkill without /f, Restart Manager) reaches only visible windows, i.e. this
                // one: end the agent's message loop instead of living on without a widget.
                PInvoke.PostQuitMessage(0);
                return true;

            default:
                return false;
        }
    }
}
