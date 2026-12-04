using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace PilaBlue.Agent;

/// <summary>
/// Hidden, normal top-level window (not message-only) so it receives broadcasts
/// such as <c>WM_SETTINGCHANGE</c> and <c>WM_DISPLAYCHANGE</c>. A second agent
/// instance finds it by class name to ask for the panel.
/// </summary>
internal sealed unsafe class MessageWindow : IDisposable
{
    public const string ClassName = "PilaBlue.Agent.MessageWindow";
    public const string OpenPanelMessageName = "PilaBlue.OpenPanel";

    private static MessageWindow? instance;
    private static uint openPanelMessage;

    private const uint WmRunQueued = 0x8001; // WM_APP + 1

    private readonly Dictionary<nuint, Action> timers = [];
    private readonly System.Collections.Concurrent.ConcurrentQueue<Action> queued = new();

    public MessageWindow()
    {
        if (instance is not null) throw new InvalidOperationException("Only one MessageWindow per process.");
        instance = this;
        openPanelMessage = PInvoke.RegisterWindowMessage(OpenPanelMessageName);

        var hInst = (HINSTANCE)PInvoke.GetModuleHandle((string?)null).DangerousGetHandle();
        fixed (char* cls = ClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = hInst,
                lpszClassName = cls,
            };
            if (PInvoke.RegisterClassEx(wc) == 0) throw new InvalidOperationException("RegisterClassEx failed.");
        }

        Handle = PInvoke.CreateWindowEx(0, ClassName, "PilaBlue", WINDOW_STYLE.WS_OVERLAPPED, 0, 0, 0, 0, HWND.Null, null, null, null);
        if (Handle.IsNull) throw new InvalidOperationException("CreateWindowEx failed.");
    }

    public HWND Handle { get; }

    public event Action? ThemeChanged;
    public event Action? DisplayChanged;
    public event Action? OpenPanelRequested;

    /// <summary>WM_INPUT, only while someone registered for raw input on this window.</summary>
    public event Action<LPARAM>? RawInput;

    /// <summary>Queues <paramref name="action"/> to run on this window's (UI) thread. Safe from any thread.</summary>
    public void Post(Action action)
    {
        queued.Enqueue(action);
        PInvoke.PostMessage(Handle, WmRunQueued, default, default);
    }

    /// <summary>Runs <paramref name="callback"/> once after <paramref name="delayMs"/>, restarting the delay if already pending (debounce).</summary>
    public void Debounce(nuint id, uint delayMs, Action callback)
    {
        timers[id] = callback;
        PInvoke.SetTimer(Handle, id, delayMs, null);
    }

    /// <summary>Runs <paramref name="callback"/> every <paramref name="intervalMs"/> until <see cref="StopTimer"/>.</summary>
    public void Repeat(nuint id, uint intervalMs, Action callback)
    {
        timers[id] = callback;
        PInvoke.SetTimer(Handle, id | RepeatFlag, intervalMs, null);
    }

    public void StopTimer(nuint id)
    {
        PInvoke.KillTimer(Handle, id);
        PInvoke.KillTimer(Handle, id | RepeatFlag);
        timers.Remove(id);
    }

    private const nuint RepeatFlag = (nuint)1 << 30;

    /// <summary>Asks a running agent (if any) to open its panel. Returns <c>true</c> if one was found.</summary>
    public static bool SignalExistingInstance()
    {
        var other = PInvoke.FindWindowEx(HWND.Null, HWND.Null, ClassName, null);
        if (other.IsNull) return false;
        return PInvoke.PostMessage(other, PInvoke.RegisterWindowMessage(OpenPanelMessageName), default, default);
    }

    public void Dispose()
    {
        PInvoke.DestroyWindow(Handle);
        instance = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        var self = instance;
        if (self is not null)
        {
            try
            {
                if (self.OnMessage(msg, wParam, lParam)) return new LRESULT(0);
            }
            catch (Exception ex)
            {
                Log.Error("MessageWindow", ex);
            }
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private bool OnMessage(uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == openPanelMessage)
        {
            OpenPanelRequested?.Invoke();
            return true;
        }

        switch (msg)
        {
            case WmRunQueued:
                while (queued.TryDequeue(out var action)) action();
                return true;

            case PInvoke.WM_TIMER:
            {
                nuint id = wParam.Value & ~RepeatFlag;
                bool repeat = (wParam.Value & RepeatFlag) != 0;
                if (!repeat) PInvoke.KillTimer(Handle, wParam.Value);
                if (timers.TryGetValue(id, out var cb))
                {
                    if (!repeat) timers.Remove(id);
                    cb();
                }

                return true;
            }

            case PInvoke.WM_SETTINGCHANGE:
                if (lParam.Value != 0 && new string((char*)lParam.Value) == "ImmersiveColorSet") ThemeChanged?.Invoke();
                return false;

            case PInvoke.WM_DISPLAYCHANGE:
                DisplayChanged?.Invoke();
                return false;

            case PInvoke.WM_INPUT:
                RawInput?.Invoke(lParam);
                return false; // DefWindowProc frees the input buffer

            case PInvoke.WM_CLOSE:
                // A polite close (taskkill without /f, Restart Manager): end the message loop so the
                // process exits and releases its single-instance mutex, instead of living on windowless.
                PInvoke.PostQuitMessage(0);
                return true;

            default:
                return false;
        }
    }
}
