using System.Diagnostics;
using System.Globalization;

namespace PilaBlue.Agent;

/// <summary>
/// Minimal diagnostics. Always goes to the debugger; also appended to a file when the
/// <c>PILABLUE_LOG</c> environment variable names one. Never contains personal data
/// beyond device names, and never leaves the machine.
/// </summary>
internal static class Log
{
    private static readonly string? FilePath = Environment.GetEnvironmentVariable("PILABLUE_LOG");
    private static readonly Lock Gate = new();

    public static void Info(string area, string message) => Write("INFO", area, message);

    public static void Error(string area, Exception ex) => Write("ERROR", area, ex.ToString());

    private static void Write(string level, string area, string message)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff} {level} [{area}] {message}");
        Debug.WriteLine(line);
        if (string.IsNullOrEmpty(FilePath)) return;
        lock (Gate)
        {
            try { File.AppendAllText(FilePath, line + Environment.NewLine); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
