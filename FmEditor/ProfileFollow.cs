using FmLive;
using FmSave;
using System.Windows;
using System.Windows.Threading;

namespace FmEditor;

public partial class MainWindow
{
    readonly DispatcherTimer profileTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    ProfileHotKey? profileKey;
    LiveSession? profileSession;
    Task profileScan = Task.CompletedTask;
    long retryKeyAt;
    int profileGeneration;

    void ConfigureProfileFollow(LiveSession? session)
    {
        ProfileTools.Visibility = ShowIf(session != null);
        if (profileSession != session)
        {
            profileGeneration++;
            profileTimer.Stop();
            profileTimer.Tick -= ProfileTick;
            profileKey?.Dispose();
            profileKey = null;
            profileSession = session;
            AutoFollow.IsChecked = false;
            if (session?.GameProcessId != null)
            {
                profileTimer.Tick += ProfileTick;
                profileTimer.Start();
                UpdateProfileKey(ProfileWindow.ForegroundProcess);
            }
        }
        if (session != null)
            ProfileStatus.Text = profileKey is { Registered: false } ? T("F8 已被占用，请使用定位按钮") :
                T("请在游戏中打开球员或职员资料页");
    }

    void UpdateProfileKey(int foreground)
    {
        // Release the system shortcut while another application has focus.
        if (foreground == Environment.ProcessId || foreground == Live?.GameProcessId)
        {
            bool retry = profileKey != null;
            if (profileKey != null && (profileKey.Registered || Environment.TickCount64 < retryKeyAt)) return;
            profileKey?.Dispose();
            profileKey = new(this, LocateProfileNow);
            ProfileKey.Visibility = ShowIf(profileKey.Registered);
            if (!profileKey.Registered)
            {
                retryKeyAt = Environment.TickCount64 + 2000;
                if (!retry) ProfileStatus.Text = T("F8 已被占用，请使用定位按钮");
            }
            else if (ProfileStatus.Text == T("F8 已被占用，请使用定位按钮"))
                ProfileStatus.Text = T("请在游戏中打开球员或职员资料页");
        }
        else
        {
            profileKey?.Dispose();
            profileKey = null;
        }
    }

    bool CanLocate(LiveSession session) => Live == session && !working && syncing == null && session.IsAlive &&
        !session.NeedsRefresh && Workspace.IsEnabled && IsEnabled && !OwnedWindows.Cast<Window>().Any(w => w.IsVisible);

    void ToggleFollow(object sender, RoutedEventArgs e)
    {
        profileGeneration++;
        ProfileStatus.Text = AutoFollow.IsChecked == true ? T("请切回游戏，等待识别当前人物") : T("请在游戏中打开球员或职员资料页");
    }

    void LocateClick(object sender, RoutedEventArgs e) => LocateProfileNow();

    void LocateProfileNow()
    {
        if (Live is not { GameProcessId: int pid } session || !CanLocate(session)) return;
        int foreground = ProfileWindow.ForegroundProcess;
        if (foreground != pid && foreground != Environment.ProcessId) return;
        profileGeneration++;
        profileScan = LocateAsync(session, pid, true);
    }

    void ProfileTick(object? sender, EventArgs e)
    {
        if (Live is not { GameProcessId: int pid } session) return;
        int foreground = ProfileWindow.ForegroundProcess;
        UpdateProfileKey(foreground);
        if (foreground == pid && AutoFollow.IsChecked == true && profileScan.IsCompleted && CanLocate(session))
            profileScan = LocateAsync(session, pid, false);
    }

    async Task LocateAsync(LiveSession session, int pid, bool manual)
    {
        int generation = profileGeneration, revision = session.Revision;
        var initial = person;
        bool Current() => generation == profileGeneration && Live == session && revision == session.Revision && person == initial;
        bool Active()
        {
            if (!Current() || !CanLocate(session)) return false;
            int foreground = ProfileWindow.ForegroundProcess;
            return foreground == pid || manual && foreground == Environment.ProcessId;
        }
        try
        {
            var first = session.ViewedProfile();
            if (first.Status is ProfileStatusKind.NoProfile or ProfileStatusKind.Unavailable)
            {
                ProfileStatus.Text = first.Status == ProfileStatusKind.NoProfile
                    ? T("请在游戏中打开球员或职员资料页") : T("暂时无法读取游戏中的人物 UID");
                return;
            }

            // Keep both reads on the session's dispatcher. A new request, a
            // roster reload or a manual selection invalidates the first read.
            await Task.Delay(150);
            if (!Active()) return;
            var confirmation = session.ViewedProfile();
            if (!Active()) return;
            if (first == confirmation && first.MissingUid is uint uid)
            {
                ProfileStatus.Text = $"UID {uid} · {T("当前在线名单中没有此人物")}";
                return;
            }
            if (confirmation != first || first.Person is not { } target)
            {
                ProfileStatus.Text = T("未找到唯一匹配的人物，已保留当前选择");
                return;
            }
            if ((manual || person != target) && !SelectProfile(session, target)) return;
            ProfileStatus.Text = $"{T("已定位")} · {target.Name} · UID {target.Id}";
        }
        catch (Exception ex)
        {
            if (Current())
            {
                ProfileStatus.Text = T("暂时无法读取游戏中的人物 UID");
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }
    }

    bool SelectProfile(LiveSession session, Person target)
    {
        if (!CanLocate(session) || !ReadLive(session, target)) return false;
        if (person == target) Draw();
        else if (role == target.Role && Roster.Items.Cast<Row>().FirstOrDefault(r => r.Item == target) is { } row)
        {
            Roster.SelectedItem = row;
            Roster.ScrollIntoView(row);
        }
        else
        {
            if (target.Team != home) onlyHome[(int)target.Role] = false;
            SwitchView(target.Role, target.Id, target);
        }
        return person == target && Live == session && !session.NeedsRefresh;
    }
}
