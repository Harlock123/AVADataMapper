using Avalonia.Controls;

namespace AVADataMapper.Tests;

/// <summary>The program's icon: on every window, in the program, and the Linux desktop entry (install-desktop).</summary>
public sealed class AppIconTests
{
    [Fact]
    public void Every_window_wears_the_icon() => HeadlessApp.Run(() =>
    {
        // The main window, and a plain Window as every dialog (Connect, the migration's, the AI Chat's) is: App's style
        // gives each the icon.
        var main = new MainWindow();
        var dialog = new Window();
        try
        {
            main.Show();
            dialog.Show();
            Assert.NotNull(main.Icon);
            Assert.NotNull(dialog.Icon);
        }
        finally
        {
            dialog.Close();
            main.Close();
        }
    });

    [Fact]
    public void The_program_carries_the_picture_for_the_desktop_entry()
    {
        using var png = typeof(DesktopEntry).Assembly.GetManifestResourceStream("AppIcon.png");
        Assert.NotNull(png);
        var header = new byte[8];
        png.ReadExactly(header);
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }, header);
    }

    [Fact]
    public void The_entry_runs_the_program_with_its_icon_and_matches_its_window()
    {
        var lines = DesktopEntry.Text("/opt/AVADataMapper/AVADataMapper", "/home/me/.local/share/icons/hicolor/512x512/apps/avadatamapper.png").Split('\n');
        Assert.Equal("[Desktop Entry]", lines[0]);
        Assert.Contains("Name=AVADataMapper", lines);
        Assert.Contains("Exec=\"/opt/AVADataMapper/AVADataMapper\" %F", lines);
        Assert.Contains("TryExec=/opt/AVADataMapper/AVADataMapper", lines);
        Assert.Contains("Icon=/home/me/.local/share/icons/hicolor/512x512/apps/avadatamapper.png", lines);
        Assert.Contains("Categories=Development;Database;", lines);
        Assert.Contains("StartupWMClass=AVADataMapper", lines);
    }

    [Theory]
    [InlineData("/opt/My Tools/AVADataMapper", "\"/opt/My Tools/AVADataMapper\"")]
    [InlineData("/opt/a\"b/AVADataMapper", "\"/opt/a\\\\\"b/AVADataMapper\"")]
    [InlineData("/opt/$HOME/AVADataMapper", "\"/opt/\\\\$HOME/AVADataMapper\"")]
    [InlineData("/opt/100%/AVADataMapper", "\"/opt/100%%/AVADataMapper\"")]
    public void Exec_quotes_the_path_as_the_spec_says(string path, string expected) =>
        Assert.Equal(expected, DesktopEntry.Quote(path));

    [Fact]
    public void Install_writes_the_entry_and_icon_and_uninstall_takes_them_away()
    {
        var home = Directory.CreateTempSubdirectory();
        try
        {
            var written = DesktopEntry.Install(home.FullName, "/opt/AVADataMapper/AVADataMapper", [1, 2, 3]);
            Assert.Equal([Path.Combine(home.FullName, "applications", "avadatamapper.desktop"),
                          Path.Combine(home.FullName, "icons", "hicolor", "512x512", "apps", "avadatamapper.png")], written);
            Assert.Contains("Icon=" + written[1], File.ReadAllText(written[0]));
            DesktopEntry.Install(home.FullName, "/elsewhere/AVADataMapper", [4]);       // after moving: replaced
            Assert.Contains("TryExec=/elsewhere/AVADataMapper", File.ReadAllText(written[0]));
            Assert.Equal(written, DesktopEntry.Uninstall(home.FullName));
            Assert.Empty(DesktopEntry.Uninstall(home.FullName));
        }
        finally { home.Delete(recursive: true); }
    }

    [Fact]
    public void The_commands_are_recognised_and_the_data_folder_is_XDGs()
    {
        Assert.True(DesktopEntry.IsCommand(["install-desktop"]));
        Assert.True(DesktopEntry.IsCommand(["UNINSTALL-DESKTOP"]));
        Assert.False(DesktopEntry.IsCommand(["--mcp"]));
        Assert.False(DesktopEntry.IsCommand(["map.dmap"]));
        Assert.False(DesktopEntry.IsCommand([]));
        Assert.Equal("/data", DesktopEntry.DataHome("/data", "/home/me"));
        Assert.Equal(Path.Combine("/home/me", ".local", "share"), DesktopEntry.DataHome(null, "/home/me"));
        Assert.Equal(Path.Combine("/home/me", ".local", "share"), DesktopEntry.DataHome("relative", "/home/me"));
    }
}
