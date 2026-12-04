using Windows.ApplicationModel;

namespace PilaBlue.Agent.Startup;

/// <summary>Turns "start with Windows" on or off through the package's StartupTask (MSIX only).</summary>
internal static class StartupTaskManager
{
    public const string TaskId = "PilaBlueStartup";

    public static async Task ApplyAsync(bool enabled)
    {
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            switch (task.State)
            {
                case StartupTaskState.Disabled when enabled:
                    await task.RequestEnableAsync();
                    break;
                case StartupTaskState.Enabled when !enabled:
                    task.Disable();
                    break;
                case StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy:
                    // The user (or an administrator) turned it off in Windows Settings: respect that.
                    Log.Info("Startup", $"not changed: {task.State}");
                    break;
            }
        }
        catch (Exception ex)
        {
            // Unpackaged development runs have no startup task.
            Log.Info("Startup", $"unavailable ({ex.GetType().Name})");
        }
    }
}
