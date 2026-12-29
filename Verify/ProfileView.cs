using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using FmEditor;
using FmLive;

// The foreground window and hotkey belong to this process. Only synthetic
// memory changes, while the visible title and text always identify someone else.
internal static class ProfileView
{
    [DllImport("user32.dll")]
    static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

    public static void Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var session = LiveFixture.Sample(out var fixture);
        int pid = Environment.ProcessId;
        fixture.ProcessId = pid;
        const string decoy = "云 教练  (ID: 20001)";
        var header = new TextBlock { Text = decoy, FontSize = 24, Foreground = Brushes.White,
            Margin = new Thickness(34, 34, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        var root = new Grid();
        root.Children.Add(header);
        var prompt = new TextBlock { Text = "请单击此测试窗口并保持前台，测试结束后会自动关闭。", FontSize = 18,
            Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        root.Children.Add(prompt);
        var game = new Window { Width = 880, Height = 475, Title = "FM27 · Profile test · " + decoy, Content = root,
            Background = new SolidColorBrush(Color.FromRgb(27, 35, 43)), WindowStartupLocation = WindowStartupLocation.CenterScreen };
        var editor = new MainWindow();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var follow = (CheckBox)editor.FindName("AutoFollow");
        var status = (TextBlock)editor.FindName("ProfileStatus");
        string Selected() => ((TextBlock)editor.FindName("TitleName")).Text;
        bool Located(uint uid) => Selected() == session.People.Single(p => p.Id == uid).Name && status.Text.Contains(uid.ToString());
        void Check(bool ok, string test)
        {
            if (!ok) throw new InvalidOperationException($"{test} / {Selected()} / {status.Text}");
            Console.WriteLine($"PASS  {test} / {Selected()} / {status.Text}");
        }
        async Task Until(Func<bool> ready, string test, int attempts = 100)
        {
            for (int i = 0; i < attempts && !ready(); i++) await Task.Delay(60);
            Check(ready(), test);
        }
        Exception? error = null;
        game.ContentRendered += async (_, _) =>
        {
            try
            {
                game.Activate();
                await Task.Delay(250);
                var handle = new WindowInteropHelper(game).Handle;
                game.Topmost = !ProfileWindow.Visible(handle, pid);
                await Until(() => ProfileWindow.Visible(handle, pid), "foreground fixture", 300);
                game.Topmost = false;
                prompt.Text = "正在测试人物跟随，请保持窗口在前台。";
                Check(ProfileWindow.Find(pid) == handle, "find synthetic game window");
                Check(!ProfileWindow.Visible(handle, -1), "wrong PID refused");
                editor.SetLanguage(0);
                typeof(MainWindow).GetMethod("Attach", flags)!.Invoke(editor, [session, null]);
                var key = (ProfileHotKey?)typeof(MainWindow).GetField("profileKey", flags)!.GetValue(editor);
                Check(key?.Registered == true, "registered F8");
                var hwnd = new WindowInteropHelper(editor).Handle;
                fixture.ViewProfile(10002);
                Check(PostMessage(hwnd, 0x0312, 0x2721, 0x77 << 16), "post test hotkey to own window");
                await Until(() => Located(10002), "one-shot F8 uses memory UID despite conflicting window text");
                fixture.ViewProfile(20002);
                follow.IsChecked = true;
                follow.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                await Until(() => Located(20002), "automatic player to staff");
                fixture.ViewProfile(0);
                await Task.Delay(1750);
                Check(Selected() == "刘理疗" && session.ViewedProfile().Status == ProfileStatusKind.NoProfile,
                    "non-person page leaves current selection intact");
                fixture.ViewProfile(10001);
                await Until(() => Located(10001), "automatic return to player after non-person page");
                fixture.ViewProfile(20003);
                await Until(() => Located(20003), "automatic follow identifies staff by UID despite common name");
                follow.IsChecked = false;
                follow.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                fixture.ViewProfile(10002);
                await Task.Delay(1750);
                Check(Selected() == "JS" && session.History.Count == 0 && session.UndoPreview == null && session.RedoPreview == null,
                    "follow stopped without edits");
                typeof(MainWindow).GetMethod("Disconnect", flags)!.Invoke(editor, ["end test"]);
                Check(!key!.Registered, "shortcut released");
            }
            catch (Exception ex) { error = ex; }
            finally { editor.Close(); game.Close(); app.Shutdown(); }
        };
        app.Run(game);
        if (error != null) throw error;
    }
}
