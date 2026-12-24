using System.Runtime.InteropServices;
using Avalonia;

namespace AVADataMapper;

internal static class Program
{
    /// <summary>
    /// Starts the window, opening a mapping (.dmap) if one is given. With <c>--mcp</c> it opens no window: it serves the
    /// Model Context Protocol for AI agents instead (see <see cref="Mcp.McpCommandLine"/> and Agents/AgentMain). With
    /// <c>install-desktop</c> or <c>uninstall-desktop</c> it puts itself in (or takes itself out of) the Linux app
    /// launcher (<see cref="DesktopEntry"/>), and opens no window either.
    /// </summary>
    /// <summary>"1.1.0", from Directory.Build.props's Version.</summary>
    public static string Version =>
        typeof(Program).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    [STAThread]
    public static int Main(string[] args)
    {
        // --version (or -v): the name and version, and no window. A WinExe has no console of its own on
        // Windows, so it borrows the one it was started from to print.
        if (args is ["--version" or "-v"])
        {
            if (OperatingSystem.IsWindows())
                AttachConsole(-1);
            Console.WriteLine($"AVADataMapper {Version}");
            return 0;
        }
        if (DesktopEntry.IsCommand(args)) return DesktopEntry.Run(args[0].ToLowerInvariant(), Console.Out, Console.Error);
        if (Mcp.McpCommandLine.Wanted(args)) return Agents.AgentMain.Run(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
