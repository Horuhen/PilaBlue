using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace PilaBlue.Settings;

public static class Program
{
    private const string MutexName = @"Local\PilaBlue.Settings";

    [STAThread]
    private static int Main(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            SingleInstance.ActivateExisting();
            return 0;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(args);
        });
        return 0;
    }
}
