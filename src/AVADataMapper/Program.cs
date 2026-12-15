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
    [STAThread]
    public static int Main(string[] args)
    {
        if (DesktopEntry.IsCommand(args)) return DesktopEntry.Run(args[0].ToLowerInvariant(), Console.Out, Console.Error);
        if (Mcp.McpCommandLine.Wanted(args)) return Agents.AgentMain.Run(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}
