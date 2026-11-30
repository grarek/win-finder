using System.Diagnostics;

namespace WinFinder.App.Services;

/// <summary>
/// Opt-in log of inline renames (set WINFINDER_TRACE=1): when a rename starts and ends, where focus
/// went, and what rebuilt the list meanwhile. Appends to rename-trace.log in the data folder as it
/// goes, so it survives a crash or a forced quit. Costs nothing when disabled.
/// </summary>
public static class RenameTrace
{
    public static readonly bool Enabled = Environment.GetEnvironmentVariable("WINFINDER_TRACE") == "1";
    private static readonly object Gate = new();

    public static void Log(string what)
    {
        if (!Enabled) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Core.Settings.SettingsStore.DefaultDirectory);
                File.AppendAllText(Path.Combine(Core.Settings.SettingsStore.DefaultDirectory, "rename-trace.log"),
                    $"{DateTime.Now:HH:mm:ss.fff}  {what}{Environment.NewLine}");
            }
        }
        catch { }
    }

    /// <summary>The app's own methods on the current call stack (innermost first), to show who called.</summary>
    public static string Callers(int skip = 1)
    {
        var frames = new StackTrace(skip + 1).GetFrames()
            .Select(f => f.GetMethod())
            .Where(m => m?.DeclaringType?.Namespace?.StartsWith("WinFinder", StringComparison.Ordinal) == true)
            .Select(m => $"{m!.DeclaringType!.Name}.{m.Name}")
            .Take(6);
        return string.Join(" < ", frames);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    /// <summary>"this window", or the process that owns the foreground window (another app took focus).</summary>
    public static string ForegroundApp(IntPtr ourHwnd)
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == ourHwnd) return "this window";
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == Environment.ProcessId) return "another WinFinder window";
            using var process = Process.GetProcessById((int)pid);
            return $"{process.ProcessName}.exe";
        }
        catch { return "unknown"; }
    }

    /// <summary>A short description of a focus target: its type, name and the row it belongs to.</summary>
    public static string Describe(object? element)
    {
        if (element is null) return "(nothing)";
        string text = element.GetType().Name;
        if (element is Microsoft.UI.Xaml.FrameworkElement fe)
        {
            if (!string.IsNullOrEmpty(fe.Name)) text += $" '{fe.Name}'";
            if (fe.DataContext is ViewModels.FileItemViewModel item) text += $" [row {item.Name}]";
            else if (fe.DataContext is ViewModels.ColumnViewModel column) text += $" [column {column.Folder}]";
        }
        return text;
    }
}
