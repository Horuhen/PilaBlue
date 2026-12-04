using Windows.Win32;
using Windows.Win32.Foundation;

namespace PilaBlue.Agent;

internal static class Program
{
    private const string MutexName = @"Local\PilaBlue.Agent";

    private static int Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Launched again (e.g. from Start): ask the running agent to show the panel.
            MessageWindow.SignalExistingInstance();
            return 0;
        }

        try
        {
            using var host = new AgentHost();
            while (PInvoke.GetMessage(out var msg, HWND.Null, 0, 0) > 0)
            {
                PInvoke.TranslateMessage(msg);
                PInvoke.DispatchMessage(msg);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Main", ex);
            return 1;
        }

        return 0;
    }
}
