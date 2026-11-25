// Claude usage widget for Windows 10/11, C# 5 / .NET Framework 4.8 (WinForms).
// Uses only what ships with Windows: no packages, no downloads.
//
// Shows a small "pill" on the taskbar, just left of the system tray, with the
// 5-hour session and weekly usage percentages, plus per-model weekly limits
// such as Fable when the plan has them. When the taskbar buttons leave too
// little room next to the tray, it becomes a small square instead: the Claude
// star with a ring per limit around it. A left click opens a panel with
// progress bars and reset times; its gear button and a right-click on the
// pill open the menu. It starts with Windows and stays on; a Claude Code
// SessionStart hook (see install.ps1) starts it again if it was closed.
// With "Only while Claude runs" it closes itself when no Claude program or
// VS Code runs.
//
// Data source: GET https://api.anthropic.com/api/oauth/usage, authenticated
// with the OAuth access token that Claude Code stores in
// %USERPROFILE%\.claude\.credentials.json. The token is only read and only
// sent to api.anthropic.com. When it has expired, claude.exe is asked to renew
// it (see Renewer); this program never reads or writes the refresh token.
//
// More accounts (menu Accounts > Add account...): each extra account gets a
// Claude Code configuration folder of its own under
// %LOCALAPPDATA%\ClaudeUsageWidget\accounts, in which "claude auth login"
// keeps a separate login (CLAUDE_CONFIG_DIR, Claude Code's own way to use
// several accounts). The arrows in the panel switch between the accounts.
//
// Build: see build.ps1 (uses C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Uia = System.Windows.Automation;

[assembly: AssemblyTitle("Claude Usage Widget")]
[assembly: AssemblyProduct("Claude Usage Widget")]
[assembly: AssemblyVersion(ClaudeUsageWidget.AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(ClaudeUsageWidget.AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(ClaudeUsageWidget.AppInfo.Version)]

namespace ClaudeUsageWidget
{
    // The version of the widget. It is shown at the bottom of the menu and in
    // the file properties of ClaudeUsage.exe, and release.ps1 puts it in the
    // name of the zip. Raise it for every release (major.minor.patch).
    internal static class AppInfo
    {
        public const string Version = "1.0.0";
    }

    internal sealed class Limit
    {
        public bool Valid;        // utilization was present in the response
        public double Pct;        // utilization in percent (0..100)
        public bool HasReset;     // resets_at was present
        public DateTime ResetsUtc;
    }

    // A weekly limit for one model, such as the separate Fable limit that some
    // plans have. The server lists these in "limits" as kind "weekly_scoped".
    internal sealed class ScopedLimit
    {
        public string Name = "";  // the model's display name, for example "Fable"
        public Limit Lim = new Limit();

        // One or two letters for the taskbar: "F" for Fable. "W" is taken by
        // the weekly limit, so a name starting with W gets two letters.
        public string Short
        {
            get
            {
                if (Name.Length == 0) return "?";
                string s = Name.Substring(0, 1).ToUpperInvariant();
                if (s == "W" && Name.Length > 1) s += Name.Substring(1, 1).ToLowerInvariant();
                return s;
            }
        }
    }

    internal sealed class UsageData
    {
        public bool Ok;
        public Limit Session = new Limit();
        public Limit Weekly = new Limit();
        public List<ScopedLimit> Scoped = new List<ScopedLimit>(); // per-model weekly limits, often none
        public string Plan = "";
        public string Error = "";
        public bool RateLimited;
        public bool NoConnection;
        public bool LoggedOut;    // no login in the account's folder
        public int RetryAfterSec; // from the Retry-After header, 0 when absent
        public string Email = ""; // the account's e-mail address, "" when unknown
        public DateTime CredStampUtc; // last change of the login file, read after the fetch
    }

    // One Claude login the widget can show. The main one is Claude Code's own
    // folder (%USERPROFILE%\.claude, or CLAUDE_CONFIG_DIR when that is set).
    // Each extra account has a folder of its own (see Accounts), in which
    // Claude Code keeps a separate login.
    internal sealed class Account
    {
        public string Key = "";   // "" for the main login, else the folder name
        public string Dir = "";   // the Claude Code configuration folder
        public string Label = ""; // the short name shown on the widget

        public bool IsMain { get { return Key.Length == 0; } }

        public string CredentialsPath { get { return Path.Combine(Dir, ".credentials.json"); } }

        // Claude Code keeps the account details (the e-mail address) in
        // .claude.json: in the user folder for its default folder, and inside
        // the folder that CLAUDE_CONFIG_DIR chooses (checked with claude.exe
        // 2.1.325).
        public string ProfilePath
        {
            get
            {
                if (IsMain && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")))
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude.json");
                return Path.Combine(Dir, ".claude.json");
            }
        }
    }

    // The accounts: the main login, plus one folder per extra account under
    // %LOCALAPPDATA%\ClaudeUsageWidget\accounts. Claude Code's documentation
    // describes this as the way to use several accounts: a configuration
    // folder per account, chosen with CLAUDE_CONFIG_DIR. Nothing is copied
    // between the folders; Claude Code renews each login in its own folder.
    internal static class Accounts
    {
        public const string MainLabel = "Main";

        public static string Root
        {
            get
            {
#if FETCH_TEST
                return Path.Combine(Environment.GetEnvironmentVariable("CUW_TEST_DIR"), "accounts");
#else
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    "ClaudeUsageWidget", "accounts");
#endif
            }
        }

        // Claude Code's own configuration folder.
        public static string MainDir()
        {
            string dir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            return dir;
        }

        // A folder name for a new account: letters, digits, - and _, at most
        // 12 characters, and not a name that Windows keeps for itself.
        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 12) return false;
            if (!Regex.IsMatch(name, @"^[A-Za-z0-9_\-]+$")) return false;
            return !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", RegexOptions.IgnoreCase);
        }

        // The name shown on the widget: 1 to 12 characters, no control characters.
        public static bool IsValidLabel(string label)
        {
            return !string.IsNullOrEmpty(label) && label.Length <= 12 && !Regex.IsMatch(label, @"[\x00-\x1F\x7F]");
        }

        public static bool Exists(string name)
        {
            try { return Directory.Exists(Path.Combine(Root, name)); }
            catch (Exception) { return false; }
        }

        private static string LabelValue(string key) { return "AccountLabel:" + key; }

        public static string LabelFor(string key)
        {
            string l = Settings.Get(LabelValue(key)) as string;
            if (IsValidLabel(l)) return l;
            return key.Length == 0 ? MainLabel : key;
        }

        public static void SetLabel(string key, string label)
        {
            string dflt = key.Length == 0 ? MainLabel : key;
            if (!IsValidLabel(label) || label == dflt) Settings.Delete(LabelValue(key));
            else Settings.Set(LabelValue(key), label, RegistryValueKind.String);
        }

        // The account shown ("" for the main login).
        public static string CurrentKey
        {
            get { return Settings.Get("Account") as string ?? ""; }
            set
            {
                if (string.IsNullOrEmpty(value)) Settings.Delete("Account");
                else Settings.Set("Account", value, RegistryValueKind.String);
            }
        }

        // The main login first, then the extra accounts by name.
        public static List<Account> All()
        {
            List<Account> list = new List<Account>();
            list.Add(Make("", MainDir()));
            try
            {
                if (Directory.Exists(Root))
                {
                    List<string> names = new List<string>();
                    foreach (string d in Directory.GetDirectories(Root))
                    {
                        string n = Path.GetFileName(d);
                        if (IsValidName(n)) names.Add(n);
                    }
                    names.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string n in names) list.Add(Make(n, Path.Combine(Root, n)));
                }
            }
            catch (Exception) { }
            return list;
        }

        private static Account Make(string key, string dir)
        {
            Account a = new Account();
            a.Key = key;
            a.Dir = dir;
            a.Label = LabelFor(key);
            return a;
        }

        // Makes the (empty) folder for a new account. Returns false with a
        // reason when that did not work.
        public static bool Create(string name, out string error)
        {
            error = "";
            try
            {
                Directory.CreateDirectory(Path.Combine(Root, name));
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        // Deletes the folder of an extra account, with the login in it. This
        // happens only on this computer: the account itself, and its logins
        // on other computers, stay as they are.
        public static bool Remove(Account a, out string error)
        {
            error = "";
            if (a.IsMain) { error = "The main login cannot be removed here."; return false; }
            try
            {
                if (Directory.Exists(a.Dir)) Directory.Delete(a.Dir, true);
                Settings.Delete(LabelValue(a.Key));
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }

    // What the widget knows about one account: the last data, and when to
    // fetch again.
    internal sealed class AccountState
    {
        public UsageData Usage = new UsageData();
        public bool HasData;
        public string Error = "";
        public DateTime Updated;
        public DateTime NextAutoFetch = DateTime.MinValue;
        public int BackoffSec;       // grows while the server keeps answering 429
        public string Email = "";
        public DateTime CredStampUtc = DateTime.MinValue; // login file at the last fetch
        public DateTime LoginOpenedUtc = DateTime.MinValue; // when a login window was opened for it
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong32(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr64(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "GetWindowBand")] private static extern bool GetWindowBandRaw(IntPtr hwnd, out uint band);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;
        public const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const int GWL_EXSTYLE = -20, GWL_HWNDPARENT = -8;
        public const uint GW_HWNDPREV = 3, GW_OWNER = 4;

        // Makes 'owner' the owner window of the top-level window 'hwnd'.
        public static void SetOwner(IntPtr hwnd, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hwnd, GWL_HWNDPARENT, owner);
            else SetWindowLong32(hwnd, GWL_HWNDPARENT, owner.ToInt32());
        }

        // The z-band a window is in. 1 is the normal desktop band. While the
        // Start menu or Search is open, Windows moves the taskbar (and the
        // windows it owns) to a higher band, 6, above the Start menu. Returns 0
        // when Windows cannot tell (GetWindowBand is not documented).
        public static uint Band(IntPtr hwnd)
        {
            try
            {
                uint b;
                return GetWindowBandRaw(hwnd, out b) ? b : 0;
            }
            catch (Exception) { return 0; }
        }

        // Notification when another window becomes the foreground window.
        public delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint evtMin, uint evtMax, IntPtr hmod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr param);
        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003, WINEVENT_OUTOFCONTEXT = 0x0000, WINEVENT_SKIPOWNPROCESS = 0x0002;

        public static IntPtr Taskbar()
        {
#if TASKBAR_TEST
            // Test builds only (csc /define:TASKBAR_TEST): a stand-in window plays the taskbar.
            return FindWindow(null, "CUW-TestBar");
#else
            return FindWindow("Shell_TrayWnd", null);
#endif
        }

        public static bool IsTopmost(IntPtr hwnd) { return (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0; }

        // True when the taskbar lies above 'widget' in the z-order, which means
        // it covers the widget (this is the "flicker"). Walks up from the widget.
        public static bool CoveredBy(IntPtr widget, IntPtr taskbar)
        {
            int guardCount = 0;
            for (IntPtr h = GetWindow(widget, GW_HWNDPREV); h != IntPtr.Zero && guardCount < 2000; h = GetWindow(h, GW_HWNDPREV), guardCount++)
                if (h == taskbar) return true;
            return false;
        }

        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("ntdll.dll")]
        public static extern int NtQueryInformationProcess(IntPtr h, int cls, IntPtr buf, int len, out int retLen);
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const int ProcessCommandLineInformation = 60; // Windows 8.1 and later
        public const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);

        // The command line of a process, or null when it cannot be read (for
        // example a protected process, or one that has just exited).
        public static string CommandLine(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                int len = 2048;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    IntPtr buf = Marshal.AllocHGlobal(len);
                    try
                    {
                        int needed;
                        int st = NtQueryInformationProcess(h, ProcessCommandLineInformation, buf, len, out needed);
                        if (st == 0)
                        {
                            // A UNICODE_STRING (length in bytes, then a pointer that
                            // points into the same buffer), followed by the text.
                            int bytes = (ushort)Marshal.ReadInt16(buf, 0);
                            IntPtr text = Marshal.ReadIntPtr(buf, IntPtr.Size);
                            return text == IntPtr.Zero ? "" : Marshal.PtrToStringUni(text, bytes / 2);
                        }
                        if (st != STATUS_INFO_LENGTH_MISMATCH) return null;
                        len = Math.Max(len * 2, needed);
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
                return null;
            }
            finally { CloseHandle(h); }
        }

        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

        // The taskbar rectangle and the left edge of its system tray area (the
        // "^" button, tray icons and clock). False when there is no taskbar.
        public static bool TrayArea(out RECT taskbar, out int trayLeft)
        {
            trayLeft = 0;
            IntPtr tray = Taskbar();
            if (tray == IntPtr.Zero || !GetWindowRect(tray, out taskbar)) { taskbar = new RECT(); return false; }
            trayLeft = taskbar.Right - Ui.S(300);
            IntPtr notify = FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
            RECT nr;
            if (notify != IntPtr.Zero && GetWindowRect(notify, out nr) && nr.Left > taskbar.Left && nr.Right > nr.Left)
                trayLeft = nr.Left;
            return true;
        }

        public static void RoundCorners(IntPtr hwnd, int pref)
        {
            try { DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int)); } // DWMWA_WINDOW_CORNER_PREFERENCE
            catch (Exception) { }
        }
    }

    internal static class Ui
    {
        public const int RefreshIntervalMs = 300 * 1000;   // normal refresh: every 5 minutes
        public const int NoConnectionRetrySec = 60;        // retry sooner after a network error
        public const int ManualRefreshMinSec = 10;         // ignore refresh clicks closer together
        public const int RepaintIntervalMs = 20 * 1000;
        public const int TopmostIntervalMs = 1000;
        public const int SyncIntervalMs = 250;             // follow the taskbar (position, full screen)
        public const int TrayGap = 8;                      // space between widget and tray (at 100% scale)
        public const int SnapDistance = 40;                // drop this close to the tray to dock again

        public const int PillW = 140, PillH = 30, PanelW = 300; // PillW is the smallest width
        public const int CompactSize = 40;                 // the compact widget (a square) when the taskbar is full
        public const int SpaceMargin = 8;                  // room kept free next to the last taskbar button
        public const int SpaceHysteresis = 24;             // extra room needed before growing back

        public static readonly Color Bg = Color.FromArgb(32, 32, 32);
        public static readonly Color TextCol = Color.White;
        public static readonly Color Dim = Color.FromArgb(160, 160, 160);
        public static readonly Color Track = Color.FromArgb(62, 62, 62);
        public static readonly Color Blue = Color.FromArgb(59, 130, 196);
        public static readonly Color Orange = Color.FromArgb(217, 119, 87);
        public static readonly Color Red = Color.FromArgb(214, 69, 69);

        public static float Scale = 1f;
        public static Font Title, Text, Bold, Small, Pill, Icon, Symbol;

        public const TextFormatFlags Tf = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.SingleLine | TextFormatFlags.NoClipping;

        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static void Init()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiY / 96f;
            Title = new Font("Segoe UI Semibold", S(15), FontStyle.Regular, GraphicsUnit.Pixel);
            Text = new Font("Segoe UI", S(13), FontStyle.Regular, GraphicsUnit.Pixel);
            Bold = new Font("Segoe UI Semibold", S(13), FontStyle.Regular, GraphicsUnit.Pixel);
            Small = new Font("Segoe UI", S(11), FontStyle.Regular, GraphicsUnit.Pixel);
            Pill = new Font("Segoe UI Semibold", S(12), FontStyle.Regular, GraphicsUnit.Pixel);
            Icon = new Font("Segoe MDL2 Assets", S(14), FontStyle.Regular, GraphicsUnit.Pixel);
            Symbol = new Font("Segoe UI Symbol", S(12), FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Color BarColor(double pct)
        {
            if (pct >= 90.0) return Red;
            if (pct >= 75.0) return Orange;
            return Blue;
        }

        private static void FillRound(Graphics g, int x, int y, int w, int h, Color c)
        {
            if (w < h) w = h;
            using (GraphicsPath p = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(c))
            {
                p.AddArc(x, y, h, h, 90, 180);
                p.AddArc(x + w - h, y, h, h, 270, 180);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }

        public static void DrawBar(Graphics g, int x, int y, int w, int h, Limit lim)
        {
            double pct = lim.Valid ? lim.Pct : 0.0;
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            FillRound(g, x, y, w, h, Track);
            if (pct > 0) FillRound(g, x, y, (int)Math.Round(w * pct / 100.0), h, BarColor(pct));
            g.SmoothingMode = old;
        }

        public static string PctText(Limit lim)
        {
            return lim.Valid ? ((int)Math.Round(lim.Pct)).ToString(CultureInfo.InvariantCulture) + "%" : "--";
        }

        public static string Countdown(Limit lim)
        {
            // No 5-hour window runs yet: it starts with the first message.
            if (!lim.HasReset) return lim.Valid ? "Starts with your next message" : "";
            TimeSpan d = lim.ResetsUtc - DateTime.UtcNow;
            if (d <= TimeSpan.Zero) return "Resets now, updating...";
            long mins = (long)Math.Ceiling(d.TotalMinutes);
            if (mins >= 1440)
                return string.Format(CultureInfo.InvariantCulture, "Resets in {0}d {1}h", mins / 1440, (mins % 1440) / 60);
            return string.Format(CultureInfo.InvariantCulture, "Resets in {0}h{1:00}m", mins / 60, mins % 60);
        }

        public static string Weekday(Limit lim)
        {
            if (!lim.HasReset) return "";
            DateTime loc = lim.ResetsUtc.ToLocalTime();
            return "Resets " + loc.ToString("ddd HH:mm", CultureInfo.InvariantCulture);
        }
    }

    // The widget's own settings, kept per user in the registry under
    // HKEY_CURRENT_USER\Software\ClaudeUsageWidget, plus "Start with Windows".
    internal static class Settings
    {
#if FETCH_TEST
        public const string RegKey = @"Software\ClaudeUsageWidget-Test"; // test builds keep their own settings
#else
        public const string RegKey = @"Software\ClaudeUsageWidget";
#endif
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        public const string RunValue = "ClaudeUsageWidget";

        public static object Get(string name)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey))
                    return k == null ? null : k.GetValue(name);
            }
            catch (Exception) { return null; }
        }

        public static void Set(string name, object value, RegistryValueKind kind)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
                    k.SetValue(name, value, kind);
            }
            catch (Exception) { }
        }

        public static void Delete(string name)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey, true))
                    if (k != null) k.DeleteValue(name, false);
            }
            catch (Exception) { }
        }

        public static bool GetBool(string name, bool dflt)
        {
            object v = Get(name);
            return v is int ? (int)v != 0 : dflt;
        }

        public static void SetBool(string name, bool value) { Set(name, value ? 1 : 0, RegistryValueKind.DWord); }

        // Close the widget when no Claude program runs (off: the widget stays on).
        public static bool OnlyWhileClaude
        {
            get { return GetBool("OnlyWhileClaude", false); }
            set { SetBool("OnlyWhileClaude", value); }
        }

        // Always the compact widget (off: compact only when the taskbar is full).
        public static bool AlwaysCompact
        {
            get { return GetBool("AlwaysCompact", false); }
            set { SetBool("AlwaysCompact", value); }
        }

        // "default" (next to the clock, follows the tray) or "saved".
        public static string PositionMode
        {
            get { return Get("PositionMode") as string == "saved" ? "saved" : "default"; }
            set { Set("PositionMode", value, RegistryValueKind.String); }
        }

        // "Start with Windows": a value under ...\CurrentVersion\Run. Windows
        // also lets people switch it off in Task Manager (Startup apps); that
        // is stored under StartupApproved with first byte 3, and counts as off.
        public static bool StartWithWindows
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                        if (k == null || k.GetValue(RunValue) == null) return false;
                    using (RegistryKey a = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                    {
                        byte[] b = a == null ? null : a.GetValue(RunValue) as byte[];
                        if (b != null && b.Length > 0 && (b[0] & 1) == 1) return false; // disabled in Task Manager
                    }
                    return true;
                }
                catch (Exception) { return false; }
            }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                        else k.DeleteValue(RunValue, false);
                    }
                    // Clear a "disabled" mark from Task Manager, so the choice made here counts.
                    using (RegistryKey a = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                        if (a != null) a.DeleteValue(RunValue, false);
                }
                catch (Exception) { }
            }
        }
    }

    // A small window to type one line: a model name for the login renewal,
    // or the name of an account. 'check' returns null when the text is fine,
    // else what is wrong with it.
    internal sealed class InputDialog : Form
    {
        private readonly TextBox box = new TextBox();
        public string Value { get { return box.Text.Trim(); } }

        public InputDialog(string title, string prompt, string current, Func<string, string> check)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(380, 150);

            Label l = new Label();
            l.Text = prompt;
            l.SetBounds(12, 12, 356, 40);
            box.SetBounds(12, 58, 356, 24);
            box.Text = current;
            Button ok = new Button();
            ok.Text = "OK";
            ok.SetBounds(212, 108, 75, 28);
            ok.Click += delegate
            {
                string problem = check(Value);
                if (problem != null)
                {
                    MessageBox.Show(this, problem, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            Button cancel = new Button();
            cancel.Text = "Cancel";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(293, 108, 75, 28);
            Controls.AddRange(new Control[] { l, box, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    // Renews the Claude Code login by letting the official claude.exe make one
    // minimal request. Claude Code then refreshes and saves its own token; this
    // program never touches the refresh token itself.
    internal static class Renewer
    {
        public const string DefaultModel = "claude-haiku-5-5"; // Claude Haiku 5.5
        public const string NewestHaiku = "haiku";             // Claude Code's alias for the newest Haiku
        public const string Effort = "low";
        private const int TimeoutMs = 120 * 1000;
        private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(30);

        // A model name goes onto claude.exe's command line, so only plain
        // characters are allowed (no spaces or quotes).
        public static bool IsValidModel(string m)
        {
            return !string.IsNullOrEmpty(m) && m.Length <= 64 &&
                   System.Text.RegularExpressions.Regex.IsMatch(m, @"^[A-Za-z0-9._\-\[\]]+$");
        }

        // The model chosen in the menu ("Login renewal"), Claude Haiku 5.5 by default.
        public static string Model
        {
            get
            {
                string m = Settings.Get("RenewModel") as string;
                return IsValidModel(m) ? m : DefaultModel;
            }
            set
            {
                if (value == DefaultModel || !IsValidModel(value)) Settings.Delete("RenewModel");
                else Settings.Set("RenewModel", value, RegistryValueKind.String);
            }
        }

        // --restricted ignores user/project/local settings (no hooks or plugins),
        // --tools "" and --strict-mcp-config keep the request as small as possible.
        private static string Args(string model)
        {
            return "-p \"Reply with the single word ok.\" --model " + model + " --effort " + Effort +
                   " --restricted --tools \"\" --strict-mcp-config --disable-slash-commands" +
                   " --no-session-persistence --output-format json --system-prompt \"Reply with one word.\"";
        }

        private static readonly object Sync = new object();
        // Per account (Account.Key): the last attempt, and the local time of
        // the last success.
        private static readonly Dictionary<string, DateTime> lastAttemptUtc =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> lastSuccess =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static int currentPid;

        // Process id of a running renewal call (0 when none), so the presence
        // check does not mistake it for the user running Claude.
        public static int CurrentPid { get { return Thread.VolatileRead(ref currentPid); } }

        private const string RegKey = Settings.RegKey;

        public static bool Enabled
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey))
                    {
                        object v = k == null ? null : k.GetValue("AutoRenew");
                        return !(v is int) || (int)v != 0; // on unless switched off
                    }
                }
                catch (Exception) { return true; }
            }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
                        k.SetValue("AutoRenew", value ? 1 : 0, RegistryValueKind.DWord);
                }
                catch (Exception) { }
            }
        }

        // Local time of the last successful renewal of this account, or "" when none yet.
        public static string LastSuccess(Account a)
        {
            lock (Sync)
            {
                string s;
                return lastSuccess.TryGetValue(a.Key, out s) ? s : "";
            }
        }

        private static void Succeeded(Account a)
        {
            lock (Sync) lastSuccess[a.Key] = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        // How the renewal log names an account.
        private static string Who(Account a) { return a.IsMain ? "main" : a.Key; }

        private static string FindClaude()
        {
#if FETCH_TEST
            // Test builds only (csc /define:FETCH_TEST): a stand-in claude.exe.
            return Environment.GetEnvironmentVariable("CUW_TEST_CLAUDE");
#endif
            return FindClaudeOnDisk(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                    Environment.GetEnvironmentVariable("PATH") ?? "");
        }

        // Where claude.exe can be, in this order: the terminal version from
        // Anthropic's installer, any claude.exe on PATH, and the copy that the
        // Claude Code extension for VS Code (or VS Code Insiders) brings along.
        // All of them use the same login file. Returns null when none exists.
        internal static string FindClaudeOnDisk(string userProfile, string path)
        {
            string p = Path.Combine(userProfile, @".local\bin\claude.exe");
            if (File.Exists(p)) return p;
            foreach (string dir in path.Split(';'))
            {
                try
                {
                    if (dir.Trim().Length == 0) continue;
                    string c = Path.Combine(dir.Trim(), "claude.exe");
                    if (File.Exists(c)) return c;
                }
                catch (Exception) { }
            }
            return FindInVsCodeExtensions(userProfile);
        }

        // The claude.exe of the newest installed Claude Code extension, in
        // <profile>\.vscode\extensions\anthropic.claude-code-<version>-<platform>\
        // resources\native-binary\claude.exe. VS Code keeps older versions for a
        // while after an update, so compare the version numbers.
        internal static string FindInVsCodeExtensions(string userProfile)
        {
            string best = null;
            Version bestVersion = null;
            foreach (string root in new[] { ".vscode", ".vscode-insiders" })
            {
                try
                {
                    string ext = Path.Combine(userProfile, root, "extensions");
                    if (!Directory.Exists(ext)) continue;
                    foreach (string dir in Directory.GetDirectories(ext, "anthropic.claude-code-*"))
                    {
                        string exe = Path.Combine(dir, @"resources\native-binary\claude.exe");
                        if (!File.Exists(exe)) continue;
                        string rest = Path.GetFileName(dir).Substring("anthropic.claude-code-".Length);
                        int dash = rest.IndexOf('-');
                        Version v;
                        if (!Version.TryParse(dash > 0 ? rest.Substring(0, dash) : rest, out v)) v = new Version(0, 0);
                        if (bestVersion == null || v > bestVersion) { best = exe; bestVersion = v; }
                    }
                }
                catch (Exception) { }
            }
            return best;
        }

        private static string LogPath()
        {
#if FETCH_TEST
            return Path.Combine(Environment.GetEnvironmentVariable("CUW_TEST_DIR"), "renew.log");
#endif
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                "ClaudeUsageWidget", "renew.log");
        }

        // Appends one line to renew.log (never any token). Keeps the file small.
        private static void Log(string line)
        {
            try
            {
                string p = LogPath();
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                if (File.Exists(p) && new FileInfo(p).Length > 100 * 1024) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                                      "  " + line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception) { }
        }

        private static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            int i = s.IndexOfAny(new[] { '\r', '\n' });
            if (i >= 0) s = s.Substring(0, i);
            return s.Length > 120 ? s.Substring(0, 120) : s;
        }

        // claude.exe ran and reported an error, but the login file holds a new,
        // valid token afterwards. Claude Code renews the token before it sends
        // its request, so this is what happens when the request itself is
        // refused, for example because the 5-hour limit is full.
        public static void RenewedDespite(Account a, string reason, string why)
        {
            Succeeded(a);
            Log("OK (" + Who(a) + ", " + reason + "): login renewed, although the request itself was refused: " + why);
        }

        // Runs claude.exe once for this account. Returns true when it finished
        // without error. 'ran' is true when claude.exe was actually started
        // (false when it was not found or the last attempt was too recent).
        public static bool TryRenew(Account a, string reason, out string why, out bool ran)
        {
            ran = false;
            lock (Sync)
            {
                DateTime last;
                if (lastAttemptUtc.TryGetValue(a.Key, out last) && DateTime.UtcNow - last < Cooldown)
                {
                    why = "next try " + (last + Cooldown).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
                    return false;
                }
                lastAttemptUtc[a.Key] = DateTime.UtcNow;
            }
            return Run(a, Model, reason, out why, out ran);
        }

        // True when a model other than Claude Haiku 5.5 is chosen.
        public static bool CustomModel { get { return Model != DefaultModel; } }

        // Called right after TryRenew failed with a model chosen in the menu
        // and the login is still expired: try once more with Claude Haiku 5.5.
        public static bool TryDefaultModel(Account a, string reason, out string why, out bool ran)
        {
            Log("Retrying with " + DefaultModel + " because " + Model + " did not renew the login (" + Who(a) + ")");
            return Run(a, DefaultModel, reason + ", fallback", out why, out ran);
        }

        // An extra account's claude.exe uses that account's folder. The main
        // login keeps the environment the widget has (CLAUDE_CONFIG_DIR when
        // the user set it, else Claude Code's default folder).
        private static void UseAccount(ProcessStartInfo psi, Account a)
        {
            if (!a.IsMain) psi.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = a.Dir;
        }

        // Opens a console window in which Claude Code logs in to this account
        // ("claude auth login", which opens the browser). The window stays
        // open at the end, so a problem can be read there.
        public static bool OpenLogin(Account a, out string why)
        {
            why = "";
            string exe = FindClaude();
            if (exe == null) { why = "claude.exe was not found. Install Claude Code first."; return false; }
            try
            {
                string shell = Environment.GetEnvironmentVariable("ComSpec");
                if (string.IsNullOrEmpty(shell)) shell = "cmd.exe";
                // /s: cmd removes only the outer quotes, so the quoted path stays intact.
                string script = "title Claude login & " +
                                "echo Log in to Claude in the browser window that opens. & " +
                                "echo The widget shows this account as soon as the login is done. & echo. & " +
                                "\"" + exe + "\" auth login & echo. & if not defined CUW_NOPAUSE pause";
                ProcessStartInfo psi = new ProcessStartInfo(shell, "/s /c \"" + script + "\"");
                psi.UseShellExecute = false; // needed to give it the account's folder
                psi.WorkingDirectory = Path.GetTempPath();
                UseAccount(psi, a);
                Process.Start(psi).Dispose();
                Log("Login window opened (" + Who(a) + ")");
                return true;
            }
            catch (Exception ex) { why = FirstLine(ex.Message); return false; }
        }

        private static bool Run(Account a, string model, string reason, out string why, out bool ran)
        {
            ran = false;
            reason = Who(a) + ", " + reason;
            string exe = FindClaude();
            if (exe == null)
            {
                why = "claude.exe not found";
                Log("FAILED (" + reason + "): claude.exe not found");
                return false;
            }

            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "ClaudeUsageWidget-renew");
                Directory.CreateDirectory(dir); // empty folder: no project settings apply

                ProcessStartInfo psi = new ProcessStartInfo(exe, Args(model));
                psi.WorkingDirectory = dir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                UseAccount(psi, a);

                DateTime start = DateTime.UtcNow;
                using (Process p = Process.Start(psi))
                try
                {
                    ran = true;
                    Thread.VolatileWrite(ref currentPid, p.Id);
                    var stdout = p.StandardOutput.ReadToEndAsync();
                    var stderr = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(TimeoutMs))
                    {
                        try { p.Kill(); } catch (Exception) { }
                        why = "timed out";
                        Log("FAILED (" + reason + "): claude.exe timed out");
                        return false;
                    }
                    int secs = (int)(DateTime.UtcNow - start).TotalSeconds;
                    string outText = stdout.Wait(5000) ? stdout.Result : "";
                    string errText = stderr.Wait(5000) ? stderr.Result : "";

                    bool isError = p.ExitCode != 0;
                    string result = "";
                    try
                    {
                        Dictionary<string, object> r = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(outText);
                        object v;
                        if (r.TryGetValue("is_error", out v) && v is bool && (bool)v) isError = true;
                        if (r.TryGetValue("result", out v) && v is string) result = (string)v;
                    }
                    catch (Exception) { result = outText; }

                    if (isError)
                    {
                        why = FirstLine(result.Length > 0 ? result : errText);
                        if (why.Length == 0) why = "exit code " + p.ExitCode;
                        Log("FAILED (" + reason + ", " + model + ", effort " + Effort + ", " + secs + " s): " + why);
                        return false;
                    }
                    Succeeded(a);
                    Log("OK (" + reason + ", " + model + ", effort " + Effort + ", " + secs + " s)");
                    why = "";
                    return true;
                }
                finally
                {
                    Thread.VolatileWrite(ref currentPid, 0);
                }
            }
            catch (Exception ex)
            {
                why = FirstLine(ex.Message);
                Log("FAILED (" + reason + "): " + why);
                return false;
            }
        }
    }

    // Decides whether a Claude client is in use on this computer: the Claude
    // desktop app, Claude Code (terminal, desktop Code tab or VS Code extension;
    // all run as claude.exe) or VS Code itself.
    internal static class Presence
    {
        public const int CheckIntervalMs = 10 * 1000;

        // Process names without ".exe".
        private static readonly string[] Apps = { "Code", "Code - Insiders" };
        private const string ClaudeName = "claude";

        public static bool ClaudeRunning()
        {
#if PRESENCE_TEST
            // Test builds only (csc /define:PRESENCE_TEST): a flag file stands in for Claude.
            return File.Exists(Path.Combine(Path.GetTempPath(), "ClaudeUsageWidget-presence-test.flag"));
#else
            return AnyRunning(Apps, ClaudeName);
#endif
        }

        // True when a process named in 'apps' runs, or a 'claudeName' process
        // that is neither our own renewal call nor the Claude in Chrome bridge.
        // Earlier versions asked WMI for the command line of these processes.
        // Measured with about 360 processes, that cost about 50 ms of CPU in
        // WmiPrvSE.exe plus 2 to 4 ms here per check; this way costs about
        // 8 ms here and nothing in WMI.
        internal static bool AnyRunning(string[] apps, string claudeName)
        {
            int self = Renewer.CurrentPid;
            Process[] all = Process.GetProcesses(); // one snapshot of all processes
            try
            {
                List<int> claudes = new List<int>();
                foreach (Process p in all)
                {
                    string name = p.ProcessName;
                    foreach (string app in apps)
                        if (string.Equals(name, app, StringComparison.OrdinalIgnoreCase)) return true;
                    if (string.Equals(name, claudeName, StringComparison.OrdinalIgnoreCase) && p.Id != self)
                        claudes.Add(p.Id); // not our own renewal call
                }
                foreach (int pid in claudes)
                {
                    // Claude in Chrome's browser bridge runs all day while the
                    // browser is open; it does not mean Claude is being used.
                    // A command line that cannot be read counts as Claude: when
                    // unsure, stay open.
                    string cmd = Native.CommandLine(pid);
                    if (cmd != null && cmd.IndexOf("--chrome-native-host", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    return true;
                }
                return false;
            }
            finally { foreach (Process p in all) p.Dispose(); }
        }
    }

    internal static class Fetcher
    {
#if FETCH_TEST
        // Test builds only (csc /define:FETCH_TEST): a local stand-in server.
        private static readonly string UsageUrl = Environment.GetEnvironmentVariable("CUW_TEST_USAGE_URL");
#else
        private const string UsageUrl = "https://api.anthropic.com/api/oauth/usage";
#endif

        // What to do about a missing or expired login. The main login is
        // Claude Code's own; an extra account logs in from the widget's menu.
        private static string Fix(Account a)
        {
            return a.IsMain ? "run 'claude auth login'" : "choose Accounts > Log in again";
        }

        // When the account's login file last changed (1601-01-01 when there is none).
        public static DateTime Stamp(Account a)
        {
            try { return File.GetLastWriteTimeUtc(a.CredentialsPath); }
            catch (Exception) { return DateTime.MinValue; }
        }

        // The account's e-mail address from Claude Code's .claude.json, "" when unknown.
        private static string ReadEmail(JavaScriptSerializer json, Account a)
        {
            try
            {
                Dictionary<string, object> root = ReadJsonShared(json, a.ProfilePath);
                object o;
                if (root == null || !root.TryGetValue("oauthAccount", out o)) return "";
                return Str(o as Dictionary<string, object>, "emailAddress");
            }
            catch (Exception) { return ""; }
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v as string ?? "";
            return "";
        }

        private static string PlanLabel(Dictionary<string, object> oauth)
        {
            string tier = Str(oauth, "rateLimitTier"), sub = Str(oauth, "subscriptionType");
            if (tier.Contains("20x")) return "Max 20x";
            if (tier.Contains("5x")) return "Max 5x";
            if (sub.Length > 0) return char.ToUpperInvariant(sub[0]) + sub.Substring(1);
            return "";
        }

        private static Limit ParseLimit(Dictionary<string, object> root, string key)
        {
            Limit lim = new Limit();
            object o;
            if (!root.TryGetValue(key, out o)) return lim;
            Dictionary<string, object> obj = o as Dictionary<string, object>;
            if (obj == null) return lim;
            object u;
            if (obj.TryGetValue("utilization", out u) && u != null)
            {
                try { lim.Pct = Convert.ToDouble(u, CultureInfo.InvariantCulture); lim.Valid = true; }
                catch (Exception) { }
            }
            string when = Str(obj, "resets_at");
            DateTimeOffset dto;
            if (when.Length > 0 && DateTimeOffset.TryParse(when, CultureInfo.InvariantCulture,
                                                           DateTimeStyles.AssumeUniversal, out dto))
            {
                lim.ResetsUtc = dto.UtcDateTime;
                lim.HasReset = true;
            }
            return lim;
        }

        // Per-model weekly limits (for example Fable on some plans). The server
        // lists all limits in "limits"; the per-model ones have kind
        // "weekly_scoped", the model name in scope.model.display_name and the
        // used percentage in "percent" (checked against a live answer: for the
        // other kinds "percent" equals the "utilization" of five_hour and
        // seven_day). Older answers had separate seven_day_opus and
        // seven_day_sonnet objects; those are read too when they hold a value.
        internal static List<ScopedLimit> ParseScoped(Dictionary<string, object> root)
        {
            List<ScopedLimit> list = new List<ScopedLimit>();
            object o;
            if (root.TryGetValue("limits", out o) && o is IEnumerable && !(o is string))
            {
                foreach (object item in (IEnumerable)o)
                {
                    Dictionary<string, object> e = item as Dictionary<string, object>;
                    if (e == null || Str(e, "kind") != "weekly_scoped") continue;
                    object so, mo;
                    Dictionary<string, object> scope = e.TryGetValue("scope", out so) ? so as Dictionary<string, object> : null;
                    Dictionary<string, object> model = scope != null && scope.TryGetValue("model", out mo) ? mo as Dictionary<string, object> : null;
                    string name = Str(model, "display_name");
                    if (name.Length == 0) name = Str(model, "id");
                    if (name.Length == 0) continue;
                    ScopedLimit s = new ScopedLimit();
                    s.Name = name;
                    object p;
                    if (e.TryGetValue("percent", out p) && p != null)
                    {
                        try { s.Lim.Pct = Convert.ToDouble(p, CultureInfo.InvariantCulture); s.Lim.Valid = true; }
                        catch (Exception) { }
                    }
                    string when = Str(e, "resets_at");
                    DateTimeOffset dto;
                    if (when.Length > 0 && DateTimeOffset.TryParse(when, CultureInfo.InvariantCulture,
                                                                   DateTimeStyles.AssumeUniversal, out dto))
                    {
                        s.Lim.ResetsUtc = dto.UtcDateTime;
                        s.Lim.HasReset = true;
                    }
                    list.Add(s);
                }
            }
            foreach (string[] legacy in new[] { new[] { "seven_day_opus", "Opus" }, new[] { "seven_day_sonnet", "Sonnet" } })
            {
                Limit lim = ParseLimit(root, legacy[0]);
                if (!lim.Valid || list.Exists(x => string.Equals(x.Name, legacy[1], StringComparison.OrdinalIgnoreCase))) continue;
                ScopedLimit s = new ScopedLimit();
                s.Name = legacy[1];
                s.Lim = lim;
                list.Add(s);
            }
            return list;
        }

        // Reads the file while Claude Code may be writing it: shared access, and
        // a few retries when it is locked or half-written.
        private static Dictionary<string, object> ReadJsonShared(JavaScriptSerializer json, string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    string text;
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                                          FileShare.ReadWrite | FileShare.Delete))
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                        text = sr.ReadToEnd();
                    return json.Deserialize<Dictionary<string, object>>(text);
                }
                catch (FileNotFoundException) { throw; }
                catch (DirectoryNotFoundException) { throw; }
                catch (Exception)
                {
                    if (attempt >= 3) throw;
                    Thread.Sleep(300);
                }
            }
        }

        private static bool NotLoggedIn(Account a, UsageData u)
        {
            u.Error = "Not logged in: " + Fix(a);
            u.LoggedOut = true;
            return false;
        }

        // Reads token, plan and expiry. Returns false (with u.Error set) when unusable.
        private static bool ReadCredentials(JavaScriptSerializer json, Account a, UsageData u, out string token, out long expiresMs)
        {
            token = "";
            expiresMs = long.MaxValue;
            try
            {
                Dictionary<string, object> creds = ReadJsonShared(json, a.CredentialsPath);
                object o = null;
                if (creds != null) creds.TryGetValue("claudeAiOauth", out o);
                Dictionary<string, object> oauth = o as Dictionary<string, object>;
                token = Str(oauth, "accessToken");
                u.Plan = PlanLabel(oauth);
                if (token.Length == 0) return NotLoggedIn(a, u);
                object exp;
                if (oauth.TryGetValue("expiresAt", out exp) && exp != null)
                {
                    try { expiresMs = Convert.ToInt64(exp, CultureInfo.InvariantCulture); }
                    catch (Exception) { }
                }
                return true;
            }
            catch (FileNotFoundException) { return NotLoggedIn(a, u); }
            catch (DirectoryNotFoundException) { return NotLoggedIn(a, u); }
            catch (Exception) { u.Error = "Cannot read the Claude Code login file"; return false; }
        }

        // True when the token is expired or expires within a minute.
        private static bool Expired(long expiresMs)
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > expiresMs - 60000;
        }

        // Fetches the usage of one account. Also reads its e-mail address and
        // when its login file last changed (after a renewal, if there was one).
        public static UsageData Fetch(Account a)
        {
            JavaScriptSerializer json = new JavaScriptSerializer();
            json.MaxJsonLength = int.MaxValue; // .claude.json can be large
            UsageData u = FetchUsage(json, a);
            u.Email = ReadEmail(json, a);
            u.CredStampUtc = Stamp(a);
            return u;
        }

        private static UsageData FetchUsage(JavaScriptSerializer json, Account a)
        {
            UsageData u = new UsageData();
            string token;
            long expiresMs;
            if (!ReadCredentials(json, a, u, out token, out expiresMs)) return u;

            // Claude Code renews and saves its token before it sends any request
            // (checked in claude.exe 2.1.326). So even when the renewal call
            // fails, for example because the 5-hour limit is full and the
            // request is refused, the login file may hold a new token: always
            // read it again before giving up.
            if (Expired(expiresMs))
            {
                // An expired token is useless for this request. Let Claude Code renew it.
                if (!Renewer.Enabled) { u.Error = "Login expired: " + Fix(a) + "."; return u; }
                string oldToken = token, why;
                bool ran;
                bool renewed = Renewer.TryRenew(a, "token expired", out why, out ran);
                if (!ReadCredentials(json, a, u, out token, out expiresMs)) return u;
                if (Expired(expiresMs) && !renewed && ran && Renewer.CustomModel)
                {
                    // The model chosen in the menu did not work: try Claude Haiku 5.5 once.
                    renewed = Renewer.TryDefaultModel(a, "token expired", out why, out ran);
                    if (!ReadCredentials(json, a, u, out token, out expiresMs)) return u;
                }
                if (Expired(expiresMs))
                {
                    u.Error = renewed ? "Login expired, auto-renew did not refresh it: " + Fix(a) + "."
                                      : "Login expired, auto-renew failed (" + why + "): " + Fix(a) + ".";
                    return u;
                }
                if (!renewed && ran && token != oldToken) Renewer.RenewedDespite(a, "token expired", why);
            }

            int status;
            UsageData result = Request(json, token, u.Plan, Fix(a), out status);
            if (status == 401 && Renewer.Enabled)
            {
                // The server rejected a token that had not expired yet (for example
                // after a new login elsewhere). Let Claude Code renew it once.
                string why;
                bool ran;
                bool renewed = Renewer.TryRenew(a, "token rejected", out why, out ran);
                string newToken;
                UsageData again = new UsageData();
                if (!ReadCredentials(json, a, again, out newToken, out expiresMs)) return again;
                if (newToken == token || Expired(expiresMs))
                {
                    result.Error = renewed ? "Login rejected: " + Fix(a) + "."
                                           : "Login rejected, auto-renew failed (" + why + "): " + Fix(a) + ".";
                    return result;
                }
                if (!renewed && ran) Renewer.RenewedDespite(a, "token rejected", why);
                result = Request(json, newToken, again.Plan, Fix(a), out status);
            }
            return result;
        }

        // One request to the usage endpoint. 'status' is the HTTP status code,
        // or 0 when there was no answer from the server.
        private static UsageData Request(JavaScriptSerializer json, string token, string plan, string fix, out int status)
        {
            UsageData u = new UsageData();
            u.Plan = plan;
            status = 0;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(UsageUrl);
                req.Method = "GET";
                req.Accept = "application/json";
                req.UserAgent = "claude-usage-widget/" + AppInfo.Version;
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;
                req.AllowAutoRedirect = false; // never forward the token to another host
                if (req.Proxy != null) req.Proxy.Credentials = CredentialCache.DefaultCredentials; // company proxies
                req.Headers["Authorization"] = "Bearer " + token;
                req.Headers["anthropic-beta"] = "oauth-2025-04-20";
                string body;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    status = (int)resp.StatusCode;
                    if (resp.StatusCode != HttpStatusCode.OK)
                    {
                        u.Error = "HTTP " + status;
                        return u;
                    }
                    body = sr.ReadToEnd();
                }
                Dictionary<string, object> root = json.Deserialize<Dictionary<string, object>>(body);
                u.Session = ParseLimit(root, "five_hour");
                u.Weekly = ParseLimit(root, "seven_day");
                u.Scoped = ParseScoped(root);
                if (u.Session.Valid || u.Weekly.Valid) u.Ok = true;
                else u.Error = "Unexpected response format";
            }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r == null)
                {
                    u.NoConnection = true;
                    u.Error = "No connection";
                }
                else
                {
                    int code = (int)r.StatusCode;
                    status = code;
                    if (code == 401 || code == 403) u.Error = "Login expired: " + fix + ".";
                    else if (code == 429)
                    {
                        u.RateLimited = true;
                        u.Error = "Rate limited (HTTP 429).";
                        int secs;
                        if (int.TryParse(r.Headers["Retry-After"], NumberStyles.Integer, CultureInfo.InvariantCulture, out secs) && secs > 0)
                            u.RetryAfterSec = secs;
                    }
                    else u.Error = "HTTP " + code + ".";
                    try
                    {
                        // Show the server's own explanation, when it sends one.
                        using (StreamReader sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                        {
                            Dictionary<string, object> d = json.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                            object eo;
                            if (d != null && d.TryGetValue("error", out eo))
                            {
                                string m = Str(eo as Dictionary<string, object>, "message");
                                if (m.Length > 0 && code != 401 && code != 403) u.Error += " " + m;
                            }
                        }
                    }
                    catch (Exception) { }
                    r.Close();
                }
            }
            catch (Exception) { u.Error = "Unexpected response format"; }
            return u;
        }
    }

    // Watches, on its own thread, whether the taskbar has come to lie above the
    // widget, and puts the widget back on top at once. Normally it looks every
    // 50 ms. For 1.5 s after another window became active (that is when the
    // taskbar brings itself to the front: a click on "^", the Start menu) it
    // looks every millisecond, so a cover-up lasts at most a few milliseconds.
    internal sealed class TopGuard
    {
        private const int IdleMs = 50, AlertMs = 1500;
        private readonly IntPtr hwnd;
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private volatile bool stop;
        private volatile bool active;
        private long alertUntil; // Stopwatch timestamp

        public bool Active { get { return active; } set { active = value; } }

        public TopGuard(IntPtr hwnd)
        {
            this.hwnd = hwnd;
            Thread t = new Thread(Run);
            t.IsBackground = true;
            t.Name = "TopGuard";
            t.Start();
        }

        public void Alert()
        {
            Interlocked.Exchange(ref alertUntil, Stopwatch.GetTimestamp() + Stopwatch.Frequency * AlertMs / 1000);
            signal.Set();
        }

        public void Stop() { stop = true; signal.Set(); }

        private void Run()
        {
            bool fine = false; // 1 ms timer resolution switched on (only while alert)
            IntPtr taskbar = IntPtr.Zero;
            long nextLookup = 0;
            try
            {
                while (!stop)
                {
                    long now = Stopwatch.GetTimestamp();
                    bool alert = now < Interlocked.Read(ref alertUntil);
                    if (alert != fine)
                    {
                        if (alert) Native.timeBeginPeriod(1); else Native.timeEndPeriod(1);
                        fine = alert;
                    }
                    if (taskbar == IntPtr.Zero || now >= nextLookup)
                    {
                        taskbar = Native.Taskbar(); // again once a second: Explorer may have restarted
                        nextLookup = now + Stopwatch.Frequency;
                    }
                    if (active && taskbar != IntPtr.Zero && Native.CoveredBy(hwnd, taskbar))
                        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                    signal.WaitOne(alert ? 1 : IdleMs);
                }
            }
            catch (Exception) { }
            finally { if (fine) Native.timeEndPeriod(1); }
        }
    }

    // Finds where the last taskbar button ends, so the widget knows how much
    // room there is between the buttons and the system tray. Windows 11 draws
    // its taskbar buttons itself, so their places cannot be read from window
    // positions; UI Automation (the accessibility interface of Windows, part
    // of .NET Framework) does report them. One query takes about 25 ms; it
    // runs on a pool thread, never on the thread that draws the widget.
    internal static class TaskbarSpace
    {
        // The right edge, in screen pixels, of the last button left of the
        // tray (Widgets, Start, Search, Task View, the app buttons, an
        // overflow button). -1 when it cannot be found out.
        public static int LastButtonRight(IntPtr taskbar, Native.RECT bar, int trayLeft)
        {
            if (taskbar == IntPtr.Zero) return -1;
            try { return Query(taskbar, bar, trayLeft); }
            catch (Exception) { return -1; } // also when UI Automation cannot be loaded
        }

        // Separate, so a missing UI Automation library only fails here.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int Query(IntPtr taskbar, Native.RECT bar, int trayLeft)
        {
            Uia.AutomationElement root = Uia.AutomationElement.FromHandle(taskbar);
            Uia.CacheRequest cache = new Uia.CacheRequest();
            cache.Add(Uia.AutomationElement.BoundingRectangleProperty);
            cache.AutomationElementMode = Uia.AutomationElementMode.None;
            Uia.Condition buttons = new Uia.PropertyCondition(Uia.AutomationElement.ControlTypeProperty,
                                                              Uia.ControlType.Button);
            Uia.AutomationElementCollection found;
            using (cache.Activate())
                found = root.FindAll(Uia.TreeScope.Descendants, buttons);
            int right = -1;
            foreach (Uia.AutomationElement e in found)
            {
                System.Windows.Rect r = e.Cached.BoundingRectangle;
                if (r.IsEmpty || r.Width < 1) continue;
                if (r.Right > trayLeft + 1) continue;                     // a tray button
                if (r.Bottom <= bar.Top || r.Top >= bar.Bottom) continue; // not on the taskbar
                right = Math.Max(right, (int)Math.Ceiling(r.Right));
            }
            return right;
        }
    }

    internal sealed class PanelForm : Form
    {
        private readonly PillForm owner;
        public int HiddenTick;

        public PanelForm(PillForm owner)
        {
            this.owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg;
            KeyPreview = true;
            Text = "Claude usage";
            Size = new Size(Ui.S(Ui.PanelW), Ui.S(216));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle, 2); // DWMWCP_ROUND
        }

        private Rectangle RefreshRect()
        {
            int s = Ui.S(26);
            return new Rectangle(ClientSize.Width - Ui.S(10) - s, Ui.S(8), s, s);
        }

        // The options button (a gear), left of the refresh button. It opens the
        // same menu as a right-click on the widget.
        private Rectangle GearRect()
        {
            Rectangle r = RefreshRect();
            r.Offset(-Ui.S(30), 0);
            return r;
        }

        // Layout: a line with the account (its name and arrows when there is
        // more than one account, else only its e-mail address), one row per
        // limit (5-hour, weekly, and per-model limits such as Fable), a note
        // when the plan has no per-model limit, and the status text at the
        // bottom.
        private const int RowTop = 44, RowStep = 60, NoteH = 22, AccountTop = 38, AccountH = 26;

        private static int Rows(UsageData u) { return 2 + u.Scoped.Count; }

        private bool ShowNote(UsageData u) { return owner.HasData && u.Scoped.Count == 0; }

        private bool Arrows() { return owner.AccountCount > 1; }

        private bool AccountLine() { return Arrows() || owner.Email.Length > 0; }

        // The top of the first limit row (at 100% scale).
        private int FirstRow() { return RowTop + (AccountLine() ? AccountH : 0); }

        private int StatusTop(UsageData u)
        {
            return Ui.S(FirstRow() + RowStep * Rows(u) - 1 + (ShowNote(u) ? NoteH : 0));
        }

        private Rectangle PrevRect() { return new Rectangle(Ui.S(6), Ui.S(AccountTop), Ui.S(26), Ui.S(24)); }

        private Rectangle NextRect()
        {
            return new Rectangle(ClientSize.Width - Ui.S(6) - Ui.S(26), Ui.S(AccountTop), Ui.S(26), Ui.S(24));
        }

        // Sets the height that fits the current data.
        public void FitHeight()
        {
            int h = StatusTop(owner.Usage) + Ui.S(53);
            if (Height != h) Height = h;
        }

        public void HidePanel()
        {
            if (Visible)
            {
                Hide();
                HiddenTick = Environment.TickCount;
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            HidePanel();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) HidePanel();
            else if (e.KeyCode == Keys.F5) owner.RefreshNow();
        }

        // The arrow keys switch accounts, like the arrows in the panel.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData == Keys.Left || keyData == Keys.Right) && Arrows())
            {
                owner.SwitchAccount(keyData == Keys.Left ? -1 : 1);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (RefreshRect().Contains(e.Location)) owner.RefreshNow();
            else if (GearRect().Contains(e.Location))
            {
                Rectangle g = GearRect();
                owner.ShowMenu(PointToScreen(new Point(g.Left, g.Bottom)), ToolStripDropDownDirection.BelowRight);
            }
            else if (Arrows() && PrevRect().Contains(e.Location)) owner.SwitchAccount(-1);
            else if (Arrows() && NextRect().Contains(e.Location)) owner.SwitchAccount(1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool button = RefreshRect().Contains(e.Location) || GearRect().Contains(e.Location) ||
                          (Arrows() && (PrevRect().Contains(e.Location) || NextRect().Contains(e.Location)));
            Cursor = button ? Cursors.Hand : Cursors.Default;
        }

        private static void DrawLeft(Graphics g, string s, Font f, Color c, int x, int y)
        {
            TextRenderer.DrawText(g, s, f, new Point(x, y), c, Ui.Tf);
        }

        private static void DrawRight(Graphics g, string s, Font f, Color c, int right, int y)
        {
            Size sz = TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), Ui.Tf);
            TextRenderer.DrawText(g, s, f, new Point(right - sz.Width, y), c, Ui.Tf);
        }

        private static void DrawIcon(Graphics g, string glyph, Rectangle r, Color c)
        {
            TextRenderer.DrawText(g, glyph, Ui.Icon, r, c,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                  TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        // One limit: name and percentage, a bar, and when it resets.
        private static void DrawRow(Graphics g, int top, int row, string label, Limit lim, string reset, int pad, int w, int right)
        {
            int y = Ui.S(top + RowStep * row);
            DrawLeft(g, label, Ui.Text, Ui.TextCol, pad, y);
            DrawRight(g, Ui.PctText(lim), Ui.Bold, Ui.TextCol, right, y);
            Ui.DrawBar(g, pad, y + Ui.S(24), w, Ui.S(6), lim);
            DrawLeft(g, reset, Ui.Small, Ui.Dim, pad, y + Ui.S(35));
        }

        // The account line. With more than one account: arrows on both sides
        // and in between the account's name and e-mail address, centred.
        // With one account: only the e-mail address, so you can see which
        // login the widget shows.
        private void DrawAccount(Graphics g, int pad, int w)
        {
            const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            int top = Ui.S(AccountTop), h = Ui.S(24);
            string mail = owner.Email;
            if (!Arrows())
            {
                TextRenderer.DrawText(g, mail, Ui.Small, new Rectangle(pad, top, w, h), Ui.Dim, One);
                return;
            }
            DrawIcon(g, "\uE76B", PrevRect(), Ui.TextCol); // ChevronLeft
            DrawIcon(g, "\uE76C", NextRect(), Ui.TextCol); // ChevronRight
            Rectangle line = Rectangle.FromLTRB(PrevRect().Right + Ui.S(4), top, NextRect().Left - Ui.S(4), top + h);
            Size big = new Size(int.MaxValue, int.MaxValue);
            string label = owner.ShownAccount.Label;
            int labelW = Math.Min(TextRenderer.MeasureText(g, label, Ui.Bold, big, One).Width, line.Width);
            int gap = Ui.S(8);
            int mailW = 0;
            if (mail.Length > 0)
                mailW = Math.Max(0, Math.Min(TextRenderer.MeasureText(g, mail, Ui.Small, big, One).Width,
                                             line.Width - labelW - gap));
            int total = labelW + (mailW > 0 ? gap + mailW : 0);
            int x = line.Left + Math.Max(0, (line.Width - total) / 2);
            TextRenderer.DrawText(g, label, Ui.Bold, new Rectangle(x, top, labelW, h), Ui.TextCol, One);
            if (mailW > 0)
                TextRenderer.DrawText(g, mail, Ui.Small, new Rectangle(x + labelW + gap, top, mailW, h), Ui.Dim, One);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.Bg);
            UsageData u = owner.Usage;
            int pad = Ui.S(14), w = ClientSize.Width - 2 * pad, right = pad + w;

            DrawLeft(g, u.Plan.Length > 0 ? "Claude \u00B7 " + u.Plan : "Claude", Ui.Title, Ui.TextCol, pad, Ui.S(11));
            DrawIcon(g, "\uE72C", RefreshRect(), owner.Fetching ? Ui.Dim : Ui.TextCol);
            DrawIcon(g, "\uE713", GearRect(), Ui.TextCol);
            if (AccountLine()) DrawAccount(g, pad, w);

            int top = FirstRow(), row = 0;
            DrawRow(g, top, row++, "5-hour session", u.Session, Ui.Countdown(u.Session), pad, w, right);
            DrawRow(g, top, row++, "Weekly", u.Weekly, Ui.Weekday(u.Weekly), pad, w, right);
            foreach (ScopedLimit s in u.Scoped)
                DrawRow(g, top, row++, s.Name + " (weekly)", s.Lim, Ui.Weekday(s.Lim), pad, w, right);
            if (ShowNote(u))
                DrawLeft(g, "Fable: no separate weekly limit on this plan", Ui.Small, Ui.Dim, pad,
                         Ui.S(top + RowStep * row - 4));

            string status;
            DateTime updated = owner.Updated;
            if (owner.Error.Length > 0)
            {
                status = owner.Error;
                if (owner.HasData)
                    status += " Showing data from " + updated.ToString("HH:mm", CultureInfo.InvariantCulture) + ".";
            }
            else if (owner.HasData)
            {
                status = "Updated " + updated.ToString("HH:mm", CultureInfo.InvariantCulture);
                string renewed = Renewer.LastSuccess(owner.ShownAccount);
                if (renewed.Length > 0) status += ", login renewed " + renewed;
            }
            else status = "Loading...";
            TextRenderer.DrawText(g, status, Ui.Small, new Rectangle(pad, StatusTop(u), w, Ui.S(46)),
                                  owner.Error.Length > 0 ? Ui.Orange : Ui.Dim,
                                  TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak |
                                  TextFormatFlags.EndEllipsis | TextFormatFlags.Left | TextFormatFlags.Top);
        }
    }

    internal sealed class PillForm : Form
    {
        // The accounts, the one shown now, and what is known about each.
        private List<Account> accounts = new List<Account>();
        private Account shown;
        private AccountState st;
        private readonly Dictionary<string, AccountState> states =
            new Dictionary<string, AccountState>(StringComparer.OrdinalIgnoreCase);

        public Account ShownAccount { get { return shown; } }
        public int AccountCount { get { return accounts.Count; } }
        public UsageData Usage { get { return st.Usage; } }
        public bool HasData { get { return st.HasData; } }
        public string Error { get { return st.Error; } }
        public DateTime Updated { get { return st.Updated; } }
        public string Email { get { return st.Email; } }
        private int fetching;
        public bool Fetching { get { return fetching != 0; } }

        private readonly PanelForm panel;
        private readonly EventWaitHandle wake;
        private readonly System.Windows.Forms.Timer refreshTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer repaintTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer topmostTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer presenceTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer syncTimer = new System.Windows.Forms.Timer();
        private bool pressed, dragging;
        private Point downCursor, downWin;
        private DateTime lastFetchStartUtc = DateTime.MinValue;
        private int misses;             // presence checks in a row that found no Claude program
        private int checking;            // a presence check is in progress
        private bool docked;             // true: follows the tray; false: a place the user dragged it to
        private bool hiddenForFullScreen; // hidden because a full-screen program is in front
        private IntPtr winHook = IntPtr.Zero;
        private Native.WinEventProc winHookProc; // kept in a field so it is not garbage collected
        private TopGuard guard;
        private int stuckTicks;          // syncs in a row with the widget in a higher z-band than the taskbar
        private bool compact;            // small round widget: the taskbar has too little room, or "Always compact"
        private bool alwaysCompact;      // menu "Always compact"
        private int spaceBusy;           // 1 while a TaskbarSpace query runs
        private string spaceSig = "";
        private DateTime spaceDue = DateTime.MinValue, spaceFollowUp = DateTime.MinValue, spaceLast = DateTime.MinValue;
        private readonly System.Windows.Forms.Timer spaceTimer = new System.Windows.Forms.Timer();
        private readonly ToolTip tip = new ToolTip();
        private readonly System.Windows.Forms.Timer fastSyncTimer = new System.Windows.Forms.Timer();
        private int fastSyncLeft;

        public PillForm(EventWaitHandle wake)
        {
            this.wake = wake;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg;
            Text = "Claude usage";
            LoadAccounts();
            alwaysCompact = Settings.AlwaysCompact;
            compact = alwaysCompact;
            Size = compact ? new Size(CompactSide(), CompactSide()) : new Size(Ui.S(Ui.PillW), Ui.S(Ui.PillH));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            Location = FirstPosition();
            UpdateTip();

            panel = new PanelForm(this);

            refreshTimer.Interval = 5 * 1000;
            refreshTimer.Tick += delegate { RefreshTick(); };
            presenceTimer.Interval = Presence.CheckIntervalMs;
            presenceTimer.Tick += delegate { CheckPresence(); };
            repaintTimer.Interval = Ui.RepaintIntervalMs;
            repaintTimer.Tick += delegate { Invalidate(); if (panel.Visible) panel.Invalidate(); };
            topmostTimer.Interval = Ui.TopmostIntervalMs;
            topmostTimer.Tick += delegate { KeepOnTop(); };
            syncTimer.Interval = Ui.SyncIntervalMs;
            syncTimer.Tick += delegate { SyncWithTaskbar(); };
            fastSyncTimer.Interval = 50;
            fastSyncTimer.Tick += delegate
            {
                SyncWithTaskbar();
                if (--fastSyncLeft <= 0) fastSyncTimer.Stop();
            };
            spaceTimer.Interval = 500;
            spaceTimer.Tick += delegate { SpaceTick(); };
            tip.ShowAlways = true; // the widget is never the active window
#if FETCH_TEST
            testTimer.Interval = 300;
            testTimer.Tick += delegate { TestTick(); };
            testTimer.Start();
#endif
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                // Owned by the taskbar (see KeepOwnedByTaskbar).
                IntPtr tb = Native.Taskbar();
                if (tb != IntPtr.Zero) cp.Parent = tb;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            stuckTicks = 0;
            Native.RoundCorners(Handle, 3); // DWMWCP_ROUNDSMALL
            refreshTimer.Start();
            repaintTimer.Start();
            topmostTimer.Start();
            presenceTimer.Start();
            syncTimer.Start();
            spaceTimer.Start();
            spaceDue = DateTime.UtcNow.AddSeconds(1); // first look at the taskbar soon after the start
            winHookProc = OnForegroundChanged;
            winHook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                                             IntPtr.Zero, winHookProc, 0, 0,
                                             Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            guard = new TopGuard(Handle);
            guard.Active = true;
            BeginInvoke(new Action(CheckPresence)); // first check right away
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (guard != null) { guard.Stop(); guard = null; }
            if (winHook != IntPtr.Zero) { Native.UnhookWinEvent(winHook); winHook = IntPtr.Zero; }
            base.OnHandleDestroyed(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            KeepOwnedByTaskbar(Native.Taskbar());
            StartFetch();
        }

        // ---- staying on the taskbar ----

        // Puts the widget back on top of the topmost band (a slow safeguard;
        // TopGuard does the fast work).
        private void KeepOnTop()
        {
            if (!pressed && IsHandleCreated && Visible)
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }

        // Another window became active (a click on "^", the Start menu, an app).
        // That is when the taskbar brings itself to the front, so let the guard
        // watch closely for the next 1.5 seconds.
        private void OnForegroundChanged(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (guard != null) guard.Alert();
            SyncWithTaskbar();
            // Windows changes the taskbar's full-screen state a moment after the
            // switch; look again a few times during the next 0.3 s.
            fastSyncLeft = 6;
            fastSyncTimer.Start();
        }

        // Runs four times a second and whenever another window becomes active.
        private void SyncWithTaskbar()
        {
            if (pressed) return;
            IntPtr tb = Native.Taskbar();
            if (!KeepOwnedByTaskbar(tb)) return; // the window was just made anew

            // A program in full screen (a video, a presentation, a game) makes
            // Windows drop the taskbar from the topmost band. Hide the widget
            // as long as that lasts, just like the taskbar itself.
            bool fullScreen = tb != IntPtr.Zero && Native.IsWindowVisible(tb) && !Native.IsTopmost(tb);
            if (fullScreen != hiddenForFullScreen)
            {
                hiddenForFullScreen = fullScreen;
                if (fullScreen) { panel.HidePanel(); Visible = false; }
                else { Visible = true; Invalidate(); KeepOnTop(); }
            }
            if (guard != null) guard.Active = Visible && !pressed;
            if (hiddenForFullScreen) return;
            KeepClearOfTray();
        }

        // The widget is owned by the taskbar. When the Start menu or Search
        // opens, Windows moves the taskbar to a higher z-band (6) so that it
        // stays visible above the Start menu, and takes the windows it owns
        // along; when it closes, both go back to the normal band (1). A widget
        // that is not owned stays behind in band 1 and is covered by the
        // taskbar as long as the Start menu is open.
        //  - The owner can get lost: Explorer restarts (a new taskbar window),
        //    or WinForms resets it. Set it again, but only while both are in
        //    band 1: during the Start menu Windows reports a different owner,
        //    and changing it then would leave the widget behind in band 6.
        //  - A widget left in band 6 after the Start menu closed is invisible
        //    (band 6 is only shown while the Start menu is open). It cannot be
        //    moved back, so the window is made anew; a new window starts in
        //    band 1. Returns false when that happened.
        private bool KeepOwnedByTaskbar(IntPtr tb)
        {
            if (tb == IntPtr.Zero || !IsHandleCreated) return true;
            uint mine = Native.Band(Handle), theirs = Native.Band(tb);
            if (mine > 1 && theirs <= 1)
            {
                // Two syncs in a row (at least a quarter of a second), so a
                // moment in the middle of the switch does not count.
                if (++stuckTicks >= 2)
                {
                    stuckTicks = 0;
                    RecreateHandle();
                    return false;
                }
                return true;
            }
            stuckTicks = 0;
            if (mine <= 1 && theirs <= 1 && Native.GetWindow(Handle, Native.GW_OWNER) != tb)
                Native.SetOwner(Handle, tb);
            return true;
        }

        // ---- presence: with "Only while Claude runs" switched on, the widget
        //      closes itself once no Claude program runs. Off (the default):
        //      it stays on, and nothing is checked. ----

        private void CheckPresence()
        {
            if (!Settings.OnlyWhileClaude) { misses = 0; return; }
            if (Interlocked.CompareExchange(ref checking, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool running;
                try { running = Presence.ClaudeRunning(); }
                catch (Exception) { running = true; } // when unsure, stay open
                try { BeginInvoke(new Action<bool>(ApplyPresence), running); }
                catch (Exception) { Interlocked.Exchange(ref checking, 0); }
            });
        }

        private void ApplyPresence(bool running)
        {
            Interlocked.Exchange(ref checking, 0);
            // A new Claude Code session signals 'wake' (see Program): stay open.
            bool woken = false;
            try { woken = wake != null && wake.WaitOne(0); } catch (Exception) { }
            if (running || woken || !Settings.OnlyWhileClaude) { misses = 0; return; }
            // Two checks in a row (about 20 seconds) before closing, so a
            // program that restarts does not make the widget disappear.
            if (++misses >= 2) Application.Exit();
        }

        // ---- accounts ----

        private AccountState StateOf(string key)
        {
            AccountState s;
            if (!states.TryGetValue(key, out s)) { s = new AccountState(); states[key] = s; }
            return s;
        }

        // Reads the list of accounts again (one may have been added, removed
        // or renamed). Keeps the account shown, or falls back to the main
        // login when its folder is gone.
        private void LoadAccounts()
        {
            accounts = Accounts.All();
            string key = shown != null ? shown.Key : Accounts.CurrentKey;
            Account found = accounts.Find(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            if (found == null) found = accounts[0];
            shown = found;
            st = StateOf(found.Key);
        }

        // The arrows in the panel (and the arrow keys): the previous or next
        // account, round and round.
        public void SwitchAccount(int step)
        {
            LoadAccounts();
            if (accounts.Count < 2) { AfterAccountChange(); return; }
            int i = accounts.FindIndex(x => x.Key == shown.Key);
            i = ((i + step) % accounts.Count + accounts.Count) % accounts.Count;
            ShowAccount(accounts[i]);
        }

        private void ShowAccount(Account a)
        {
            shown = a;
            st = StateOf(a.Key);
            Accounts.CurrentKey = a.Key;
            // Fetch now, unless the data is less than a minute old or the
            // server asked to wait (429).
            if (st.BackoffSec == 0 && (!st.HasData || DateTime.Now - st.Updated > TimeSpan.FromMinutes(1)))
                st.NextAutoFetch = DateTime.MinValue;
            if (DateTime.UtcNow >= st.NextAutoFetch) StartFetch();
            AfterAccountChange();
        }

        private void AfterAccountChange()
        {
            FitSize();
            UpdateTip();
            if (panel.Visible) PlacePanel(); // the account line may have appeared or gone
            Invalidate();
            panel.Invalidate();
        }

        // A free name to suggest for a new account: C2, C3, ...
        private string SuggestName()
        {
            for (int n = accounts.Count + 1; n < 100; n++)
                if (!Accounts.Exists("C" + n)) return "C" + n;
            return "";
        }

        // Menu Accounts > "Add account...": a name, a folder, and the login window.
        private void AddAccount()
        {
            string name;
            using (InputDialog d = new InputDialog("Add account",
                "A short name for the account, for example C2 or Work\r\n(letters, digits, - and _; at most 12 characters).",
                SuggestName(), delegate(string v)
                {
                    if (!Accounts.IsValidName(v)) return "Use only letters, digits, - and _ (at most 12 characters).";
                    if (Accounts.Exists(v)) return "There is an account named " + v + " already.";
                    return null;
                }))
            {
                if (d.ShowDialog() != DialogResult.OK) return;
                name = d.Value;
            }
            AddAccountNamed(name);
        }

        private void AddAccountNamed(string name)
        {
            string error;
            if (!Accounts.Create(name, out error))
            {
                MessageBox.Show("Could not make the folder for this account: " + error, "Add account",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            accounts = Accounts.All();
            Account a = accounts.Find(x => string.Equals(x.Key, name, StringComparison.OrdinalIgnoreCase));
            if (a == null) return;
            ShowAccount(a);
            LogIn(a);
        }

        // Menu Accounts > "Log in again...": Claude Code's own login, in a
        // window of its own, for the account shown.
        private void LogIn(Account a)
        {
            string why;
            if (!Renewer.OpenLogin(a, out why))
            {
                MessageBox.Show("Could not start the login: " + why, "Claude usage",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            AccountState s = StateOf(a.Key);
            s.LoginOpenedUtc = DateTime.UtcNow;
            if (!s.HasData) s.Error = LoginPending;
            AfterAccountChange();
        }

        private const string LoginPending = "Log in in the window that opened. The widget shows this account as soon as that is done.";

        // Menu Accounts > "Rename...": only the name the widget shows.
        private void RenameAccount(Account a)
        {
            using (InputDialog d = new InputDialog("Rename account",
                "The name the widget shows for this account\r\n(at most 12 characters).", a.Label,
                delegate(string v) { return Accounts.IsValidLabel(v) ? null : "Use 1 to 12 characters."; }))
            {
                if (d.ShowDialog() != DialogResult.OK) return;
                Accounts.SetLabel(a.Key, d.Value);
            }
            LoadAccounts();
            AfterAccountChange();
        }

        // Menu Accounts > "Remove...": only for an extra account. Deletes its
        // folder on this computer; the account itself stays.
        private void RemoveAccount(Account a, bool ask)
        {
            if (a.IsMain) return;
            if (ask && MessageBox.Show(
                    "Remove \"" + a.Label + "\" from the widget?\r\n\r\n" +
                    "This deletes the folder with its login on this computer:\r\n" + a.Dir + "\r\n\r\n" +
                    "The account itself, and its login on other computers, stay as they are.",
                    "Remove account", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string error;
            if (!Accounts.Remove(a, out error))
            {
                MessageBox.Show("Could not remove the folder: " + error, "Remove account",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            states.Remove(a.Key);
            bool wasShown = shown != null && shown.Key == a.Key;
            LoadAccounts(); // falls back to the main login when the removed one was shown
            if (wasShown) ShowAccount(shown);
            else AfterAccountChange();
        }

        // ---- data ----

        // Every 5 seconds: fetch when it is time. A new login (or a logout)
        // for the account shown changes its login file; then fetch at once,
        // not only at the next 5-minute update (not during a 429 back-off).
        private void RefreshTick()
        {
            if (!Fetching && st.BackoffSec == 0 && Fetcher.Stamp(shown) != st.CredStampUtc)
                st.NextAutoFetch = DateTime.MinValue;
            if (DateTime.UtcNow >= st.NextAutoFetch) StartFetch();
        }

        // The refresh button, F5 and "Refresh now": not during a 429 back-off,
        // and not twice within a few seconds.
        public void RefreshNow()
        {
            if (st.BackoffSec > 0 && DateTime.UtcNow < st.NextAutoFetch) return;
            if (DateTime.UtcNow - lastFetchStartUtc < TimeSpan.FromSeconds(Ui.ManualRefreshMinSec)) return;
            StartFetch();
        }

        public void StartFetch()
        {
            if (Interlocked.CompareExchange(ref fetching, 1, 0) != 0) return;
            lastFetchStartUtc = DateTime.UtcNow;
            Account a = shown;
            panel.Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                UsageData u;
                try { u = Fetcher.Fetch(a); }
                catch (Exception) { u = new UsageData(); u.Error = "Unexpected error"; }
                try { BeginInvoke(new Action<Account, UsageData>(OnFetched), a, u); }
                catch (Exception) { Interlocked.Exchange(ref fetching, 0); }
            });
        }

        private void OnFetched(Account a, UsageData u)
        {
            AccountState s = StateOf(a.Key);
            // Another login in this folder (or none at all): the old numbers
            // belong to another account, so do not show them any more.
            bool otherLogin = u.Email.Length > 0 && s.Email.Length > 0 &&
                              !string.Equals(u.Email, s.Email, StringComparison.OrdinalIgnoreCase);
            if (u.LoggedOut || otherLogin) { s.HasData = false; s.Usage = new UsageData(); }
            s.Email = u.Email;
            s.CredStampUtc = u.CredStampUtc;

            double waitSec = Ui.RefreshIntervalMs / 1000;
            if (u.Ok)
            {
                s.Usage = u;
                s.HasData = true;
                s.Error = "";
                s.Updated = DateTime.Now;
                s.BackoffSec = 0;
                // Fetch again shortly after a limit resets, so the widget does
                // not keep showing the old percentage for up to five minutes.
                List<Limit> limits = new List<Limit> { u.Session, u.Weekly };
                foreach (ScopedLimit sl in u.Scoped) limits.Add(sl.Lim);
                foreach (Limit lim in limits)
                {
                    if (!lim.HasReset) continue;
                    double untilReset = (lim.ResetsUtc - DateTime.UtcNow).TotalSeconds + 30;
                    if (untilReset > 0 && untilReset < waitSec) waitSec = untilReset;
                }
            }
            else
            {
                s.Error = u.Error;
                // Not logged in yet, but a login window was opened a moment ago.
                if (u.LoggedOut && DateTime.UtcNow - s.LoginOpenedUtc < TimeSpan.FromMinutes(10)) s.Error = LoginPending;
                if (u.Plan.Length > 0) s.Usage.Plan = u.Plan;
                if (u.RateLimited)
                {
                    // Back off: 10, 20, 40, 60 minutes, or longer if the server asks for it.
                    s.BackoffSec = s.BackoffSec == 0 ? 600 : Math.Min(s.BackoffSec * 2, 3600);
                    waitSec = Math.Max(s.BackoffSec, u.RetryAfterSec);
                    s.Error += " Next try " + DateTime.Now.AddSeconds(waitSec).ToString("HH:mm", CultureInfo.InvariantCulture) + ".";
                }
                else if (u.NoConnection) waitSec = Ui.NoConnectionRetrySec; // for example right after sleep
            }
            s.NextAutoFetch = DateTime.UtcNow.AddSeconds(waitSec);
            Interlocked.Exchange(ref fetching, 0);
            if (s != st)
            {
                // Another account was chosen during the fetch: fetch that one now.
                if (DateTime.UtcNow >= st.NextAutoFetch) StartFetch();
                return;
            }
            FitSize();
            UpdateTip();
            if (panel.Visible) PlacePanel(); // a Fable row may have appeared or gone
            Invalidate();
            panel.Invalidate();
        }

#if FETCH_TEST
        // Test builds only: commands from CUW_TEST_DIR\cmd.txt (one per line),
        // and the widget's state written back on "dump <name>".
        private readonly System.Windows.Forms.Timer testTimer = new System.Windows.Forms.Timer();

        private void TestTick()
        {
            string dir = Environment.GetEnvironmentVariable("CUW_TEST_DIR");
            string cmdPath = Path.Combine(dir, "cmd.txt");
            if (!File.Exists(cmdPath)) return;
            string[] lines;
            try { lines = File.ReadAllLines(cmdPath); File.Delete(cmdPath); }
            catch (Exception) { return; }
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int sp = line.IndexOf(' ');
                string verb = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
                try
                {
                    switch (verb)
                    {
                        case "next": SwitchAccount(1); break;
                        case "prev": SwitchAccount(-1); break;
                        case "add": AddAccountNamed(arg); break;
                        case "login": LogIn(shown); break;
                        case "rename": Accounts.SetLabel(shown.Key, arg); LoadAccounts(); AfterAccountChange(); break;
                        case "remove": RemoveAccount(accounts.Find(x => x.Key == arg), false); break;
                        case "panel": ShowPanel(); break;
                        case "hidepanel": panel.HidePanel(); break;
                        case "compact": alwaysCompact = arg == "on"; SetCompact(alwaysCompact); break;
                        case "refresh": st.NextAutoFetch = DateTime.MinValue; RefreshTick(); break;
                        case "dump": TestDump(Path.Combine(dir, arg + ".txt")); break;
                        case "snap": TestSnap(dir, arg); break;
                        case "menu": TestMenu(Path.Combine(dir, arg + ".txt")); break;
                        case "exit": Application.Exit(); break;
                    }
                }
                catch (Exception ex) { File.AppendAllText(Path.Combine(dir, "errors.txt"), line + ": " + ex + "\r\n"); }
            }
        }

        private void TestDump(string path)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("shown=" + (shown.IsMain ? "(main)" : shown.Key) + " label=" + shown.Label + " count=" + accounts.Count);
            b.AppendLine("email=" + st.Email + " hasData=" + st.HasData + " fetching=" + Fetching);
            b.AppendLine("error=" + st.Error);
            b.AppendLine("pct=" + Ui.PctText(Usage.Session) + "/" + Ui.PctText(Usage.Weekly) +
                         (Usage.Scoped.Count > 0 ? "/" + Usage.Scoped[0].Name + " " + Ui.PctText(Usage.Scoped[0].Lim) : ""));
            b.AppendLine("plan=" + Usage.Plan + " renewed=" + Renewer.LastSuccess(shown));
            b.AppendLine("size=" + Width + "x" + Height + " compact=" + compact + " tag=" + AccountTag());
            b.AppendLine("tip=" + (tip.GetToolTip(this) ?? "").Replace("\n", " | "));
            b.AppendLine("registryAccount=" + Accounts.CurrentKey);
            File.WriteAllText(path, b.ToString());
        }

        private void TestSnap(string dir, string name)
        {
            using (Bitmap bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.Combine(dir, name + "-pill.png"));
            }
            if (!panel.Visible) return;
            using (Bitmap bmp = new Bitmap(panel.Width, panel.Height))
            {
                panel.DrawToBitmap(bmp, new Rectangle(0, 0, panel.Width, panel.Height));
                bmp.Save(Path.Combine(dir, name + "-panel.png"));
            }
        }

        private void TestMenu(string path)
        {
            StringBuilder b = new StringBuilder();
            using (ContextMenuStrip menu = BuildMenu())
                foreach (ToolStripItem i in menu.Items)
                {
                    b.AppendLine(i.Text + (i is ToolStripMenuItem && ((ToolStripMenuItem)i).Checked ? " [x]" : ""));
                    ToolStripMenuItem m = i as ToolStripMenuItem;
                    if (m == null) continue;
                    foreach (ToolStripItem c in m.DropDownItems)
                        b.AppendLine("    " + c.Text + (c is ToolStripMenuItem && ((ToolStripMenuItem)c).Checked ? " [x]" : "") +
                                     (c.Enabled ? "" : " (disabled)"));
                }
            File.WriteAllText(path, b.ToString());
        }
#endif

        // ---- painting ----

        // " 17% \u00B7 W 3%", plus " \u00B7 F 11%" for each per-model limit such as Fable.
        private string PillText()
        {
            string t = " " + Ui.PctText(Usage.Session) + " \u00B7 W " + Ui.PctText(Usage.Weekly);
            foreach (ScopedLimit s in Usage.Scoped) t += " \u00B7 " + s.Short + " " + Ui.PctText(s.Lim);
            return t;
        }

        // With more than one account, the normal widget starts with the name
        // of the account it shows ("" otherwise).
        private string AccountTag() { return accounts.Count > 1 ? shown.Label : ""; }

        private const int TagGap = 6; // between the account name and the star (at 100% scale)

        // The width the normal widget needs for its text (at least PillW), so
        // an extra "\u00B7 F 11%" (and the account name) fits.
        private int NormalWidth()
        {
            Size big = new Size(int.MaxValue, int.MaxValue);
            int text = TextRenderer.MeasureText("\u273b", Ui.Symbol, big, Ui.Tf).Width +
                       TextRenderer.MeasureText(PillText(), Ui.Pill, big, Ui.Tf).Width;
            string tag = AccountTag();
            if (tag.Length > 0) text += TextRenderer.MeasureText(tag, Ui.Pill, big, Ui.Tf).Width + Ui.S(TagGap);
            return Math.Max(Ui.S(Ui.PillW), text + Ui.S(28));
        }

        // The size of the compact widget: a square, smaller on a low taskbar.
        private int CompactSide()
        {
            int s = Ui.S(Ui.CompactSize);
            Native.RECT bar;
            int trayLeft;
            if (Native.TrayArea(out bar, out trayLeft) && bar.Bottom - bar.Top > Ui.S(20))
                s = Math.Min(s, bar.Bottom - bar.Top - Ui.S(4));
            return s;
        }

        // Gives the widget the size it needs now: normal (as wide as its
        // text) or compact. When it follows the tray it keeps its right edge
        // next to the tray.
        private void FitSize()
        {
            int w = compact ? CompactSide() : NormalWidth();
            int h = compact ? w : Ui.S(Ui.PillH);
            if (w == Width && h == Height) return;
            if (docked) Bounds = new Rectangle(DockedPos(w, h), new Size(w, h));
            else Size = new Size(w, h);
        }

        // Compact, the numbers are not visible, so they are in a tooltip.
        private void UpdateTip()
        {
            if (!compact) { tip.SetToolTip(this, null); return; }
            string tag = AccountTag();
            string t = (tag.Length > 0 ? tag + ": " : "") +
                       "5-hour " + Ui.PctText(Usage.Session) + " \u00B7 Weekly " + Ui.PctText(Usage.Weekly);
            foreach (ScopedLimit s in Usage.Scoped) t += " \u00B7 " + s.Name + " " + Ui.PctText(s.Lim);
            if (Error.Length > 0) t += "\n" + Error;
            tip.SetToolTip(this, t);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (compact) { PaintCompact(g); return; }
            g.Clear(Ui.Bg);
            int pad = Ui.S(8);
            Ui.DrawBar(g, pad, Ui.S(4), ClientSize.Width - 2 * pad, Ui.S(3), Usage.Session);

            string star = "\u273b";
            string rest = PillText();
            Size big = new Size(int.MaxValue, int.MaxValue);
            Size a = TextRenderer.MeasureText(g, star, Ui.Symbol, big, Ui.Tf);
            Size b = TextRenderer.MeasureText(g, rest, Ui.Pill, big, Ui.Tf);
            string tag = AccountTag();
            int tagW = tag.Length > 0 ? TextRenderer.MeasureText(g, tag, Ui.Pill, big, Ui.Tf).Width + Ui.S(TagGap) : 0;
            int x = (ClientSize.Width - (tagW + a.Width + b.Width)) / 2;
            int y = Ui.S(9) + (ClientSize.Height - Ui.S(9) - b.Height) / 2;
            if (tagW > 0)
            {
                TextRenderer.DrawText(g, tag, Ui.Pill, new Point(x, y), Ui.Dim, Ui.Tf);
                x += tagW;
            }
            // A grey star means: the last update failed; open the panel for details.
            TextRenderer.DrawText(g, star, Ui.Symbol, new Point(x, y), Error.Length > 0 ? Ui.Dim : Ui.Orange, Ui.Tf);
            TextRenderer.DrawText(g, rest, Ui.Pill, new Point(x + a.Width, y), HasData ? Ui.TextCol : Ui.Dim, Ui.Tf);
        }

        // The compact widget: the Claude star with a ring around it for each
        // limit, filled as far as that limit is used. Outside the 5-hour
        // session, then the week, and inside those Fable (only when the plan
        // has a separate Fable limit; otherwise the first per-model limit).
        private void PaintCompact(Graphics g)
        {
            g.Clear(Ui.Bg);
            List<Limit> rings = new List<Limit> { Usage.Session, Usage.Weekly };
            if (Usage.Scoped.Count > 0) rings.Add(Usage.Scoped[0].Lim);
            float thick = 2.5f * Ui.Scale, gap = 1.25f * Ui.Scale;
            float cx = ClientSize.Width / 2f, cy = ClientSize.Height / 2f;
            float r = Math.Min(cx, cy) - 2.5f * Ui.Scale - thick / 2f; // centre line of the outer ring
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Limit lim in rings)
            {
                RectangleF box = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
                using (Pen track = new Pen(Ui.Track, thick)) g.DrawEllipse(track, box);
                if (HasData && lim.Valid && lim.Pct > 0)
                    using (Pen fill = new Pen(Ui.BarColor(lim.Pct), thick))
                        g.DrawArc(fill, box, -90f, (float)(360.0 * Math.Min(lim.Pct, 100.0) / 100.0));
                r -= thick + gap;
            }
            // The star fills the room inside the innermost ring. Grey means:
            // the last update failed, as on the normal widget.
            float room = r + thick / 2f;
            Color starCol = Error.Length > 0 ? Ui.Dim : Ui.Orange;
            try
            {
                using (GraphicsPath star = new GraphicsPath())
                using (FontFamily fam = new FontFamily("Segoe UI Symbol"))
                {
                    star.AddString("\u273b", fam, (int)FontStyle.Regular, 100f, PointF.Empty, StringFormat.GenericTypographic);
                    RectangleF b = star.GetBounds();
                    float k = 2f * room * 0.95f / Math.Max(1f, Math.Max(b.Width, b.Height));
                    using (Matrix m = new Matrix())
                    {
                        m.Translate(cx, cy);
                        m.Scale(k, k);
                        m.Translate(-(b.Left + b.Width / 2f), -(b.Top + b.Height / 2f));
                        star.Transform(m);
                    }
                    using (SolidBrush br = new SolidBrush(starCol)) g.FillPath(br, star);
                }
            }
            catch (Exception)
            {
                // No Segoe UI Symbol font: a plain dot instead of the star.
                using (SolidBrush br = new SolidBrush(starCol))
                    g.FillEllipse(br, cx - room / 2f, cy - room / 2f, room, room);
            }
            g.SmoothingMode = oldMode;
        }

        // ---- room on the taskbar: with too little room between the taskbar
        //      buttons and the tray, the widget becomes compact (only while it
        //      follows the tray; at a place of its own it stays normal).
        //      With "Always compact" it is compact everywhere. ----

        // Runs twice a second. Asking UI Automation costs about 25 ms, so that
        // only happens when something changed: a window that can have a
        // taskbar button opened or closed, or the taskbar or tray changed
        // size. Pinned apps and settings do not show up that way, so it also
        // looks every 20 seconds.
        private void SpaceTick()
        {
            if (alwaysCompact) { SetCompact(true); return; }
            if (!docked) { SetCompact(false); return; }
            if (pressed || hiddenForFullScreen || !Visible) return;
            DateTime now = DateTime.UtcNow;
            string sig = TaskbarSignature();
            if (sig != spaceSig)
            {
                // The taskbar adds or removes a button with a short animation:
                // look after 0.7 s, and once more after 2.5 s.
                spaceSig = sig;
                spaceDue = now.AddMilliseconds(700);
                spaceFollowUp = now.AddMilliseconds(2500);
            }
            if (spaceDue != DateTime.MinValue && now >= spaceDue) { spaceDue = DateTime.MinValue; QuerySpace(); }
            else if (spaceFollowUp != DateTime.MinValue && now >= spaceFollowUp) { spaceFollowUp = DateTime.MinValue; QuerySpace(); }
            else if (now - spaceLast >= TimeSpan.FromSeconds(20)) QuerySpace();
        }

        // Changes when a window that can get a taskbar button (visible, no
        // owner, not a tool window) opens or closes, or when the taskbar or
        // tray changes. Cheap: no UI Automation.
        private string TaskbarSignature()
        {
            Native.RECT bar;
            int trayLeft;
            Native.TrayArea(out bar, out trayLeft);
            int count = 0;
            long sum = 0;
            Native.EnumWindows(delegate (IntPtr h, IntPtr p)
            {
                if (Native.IsWindowVisible(h) && Native.GetWindow(h, Native.GW_OWNER) == IntPtr.Zero &&
                    (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) == 0)
                {
                    count++;
                    sum += h.ToInt64();
                }
                return true;
            }, IntPtr.Zero);
            return count + "/" + sum + "/" + bar.Left + "," + bar.Top + "," + bar.Right + "/" + trayLeft;
        }

        private void QuerySpace()
        {
            Native.RECT bar;
            int trayLeft;
            if (!Native.TrayArea(out bar, out trayLeft)) return;
            if (Interlocked.CompareExchange(ref spaceBusy, 1, 0) != 0) return;
            spaceLast = DateTime.UtcNow;
            IntPtr tb = Native.Taskbar();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int right = TaskbarSpace.LastButtonRight(tb, bar, trayLeft);
                    BeginInvoke(new Action<int, int>(ApplySpace), right, trayLeft);
                }
                catch (Exception) { }
                finally { Interlocked.Exchange(ref spaceBusy, 0); }
            });
        }

        // 'right': where the last taskbar button ends (-1: unknown).
        private void ApplySpace(int right, int trayLeft)
        {
            if (right < 0 || !docked || alwaysCompact) return; // unknown, or not up to the room: leave it as it is
            int free = trayLeft - right;
            int need = NormalWidth() + Ui.S(Ui.TrayGap) + Ui.S(Ui.SpaceMargin);
            // Growing back needs a little more room than shrinking, so the
            // widget does not switch back and forth at the edge.
            SetCompact(compact ? free < need + Ui.S(Ui.SpaceHysteresis) : free < need);
        }

        // Menu "Always compact". Switched off, the widget goes back to normal
        // at once when it is not next to the clock; next to the clock it looks
        // at the room on the taskbar first, so it does not grow over buttons.
        private void ToggleAlwaysCompact()
        {
            alwaysCompact = !alwaysCompact;
            Settings.AlwaysCompact = alwaysCompact;
            if (alwaysCompact) SetCompact(true);
            else if (!docked) SetCompact(false);
            else QuerySpace();
        }

        private void SetCompact(bool value)
        {
            if (value == compact) return;
            compact = value;
            FitSize();
            UpdateTip();
            Invalidate();
            if (panel.Visible) PlacePanel();
        }

        // ---- mouse ----

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressed = true;
            if (guard != null) guard.Active = false; // do not fight the drag
            dragging = false;
            downCursor = Cursor.Position;
            downWin = Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed) return;
            Point c = Cursor.Position;
            if (!dragging && (Math.Abs(c.X - downCursor.X) > Ui.S(4) || Math.Abs(c.Y - downCursor.Y) > Ui.S(4)))
            {
                dragging = true;
                panel.HidePanel();
            }
            if (dragging) Location = new Point(downWin.X + c.X - downCursor.X, downWin.Y + c.Y - downCursor.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { ShowMenu(Cursor.Position, ToolStripDropDownDirection.AboveLeft); return; }
            if (e.Button != MouseButtons.Left || !pressed) return;
            pressed = false;
            if (guard != null) guard.Active = Visible;
            if (dragging) DropAfterDrag();
            else if (panel.Visible) panel.HidePanel();
            else if (unchecked(Environment.TickCount - panel.HiddenTick) > 250) ShowPanel();
            dragging = false;
        }

        // Mouse capture lost in the middle of a drag (for example a dialog popped up).
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (pressed && dragging) DropAfterDrag();
            pressed = false;
            dragging = false;
            if (guard != null) guard.Active = Visible;
        }

        // Sizes the panel for the current data and puts it above the widget.
        private void PlacePanel()
        {
            panel.FitHeight();
            Rectangle pr = Bounds;
            Rectangle mon = Screen.FromRectangle(pr).Bounds;
            int w = panel.Width, h = panel.Height, m = Ui.S(8);
            int x = pr.Left + pr.Width / 2 - w / 2;
            int y = pr.Top - h - m;
            if (y < mon.Top) y = pr.Bottom + m;
            if (x + w > mon.Right - m) x = mon.Right - m - w;
            if (x < mon.Left + m) x = mon.Left + m;
            panel.Location = new Point(x, y);
        }

        private void ShowPanel()
        {
            PlacePanel();
            panel.Show();
            panel.Activate();
            panel.Invalidate();
        }

        private static ToolStripMenuItem Item(string text, bool check, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text);
            i.Checked = check;
            if (click != null) i.Click += click;
            return i;
        }

        // A menu text as it should appear: "&" would otherwise underline the next letter.
        private static string MenuText(string s) { return s.Replace("&", "&&"); }

        // The Accounts submenu: one item per account (click to show it), and
        // adding, logging in again, renaming and removing.
        private ToolStripMenuItem AccountsMenu()
        {
            LoadAccounts();
            Account cur = shown;
            ToolStripMenuItem acc = new ToolStripMenuItem("Accounts");
            foreach (Account a in accounts)
            {
                Account target = a;
                string mail = StateOf(a.Key).Email;
                string text = a.Label + (mail.Length > 0 ? "  (" + mail + ")" : "");
                acc.DropDownItems.Add(Item(MenuText(text), a.Key == cur.Key, delegate
                {
                    if (target.Key != shown.Key) ShowAccount(target);
                }));
            }
            acc.DropDownItems.Add(new ToolStripSeparator());
            acc.DropDownItems.Add(Item("Add account...", false, delegate { AddAccount(); }));
            acc.DropDownItems.Add(Item(MenuText("Log in again (" + cur.Label + ")..."), false, delegate { LogIn(cur); }));
            acc.DropDownItems.Add(Item(MenuText("Rename \"" + cur.Label + "\"..."), false, delegate { RenameAccount(cur); }));
            ToolStripMenuItem remove = Item(MenuText("Remove \"" + cur.Label + "\"..."), false, delegate { RemoveAccount(cur, true); });
            remove.Enabled = !cur.IsMain; // the main login is Claude Code's own
            acc.DropDownItems.Add(remove);
            return acc;
        }

        // The menu of a right-click on the widget, and of the gear in the panel.
        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Refresh now", null, delegate { RefreshNow(); });
            menu.Items.Add(AccountsMenu());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("Start with Windows", Settings.StartWithWindows,
                                delegate { Settings.StartWithWindows = !Settings.StartWithWindows; }));
            menu.Items.Add(Item("Only while Claude runs", Settings.OnlyWhileClaude, delegate
            {
                Settings.OnlyWhileClaude = !Settings.OnlyWhileClaude;
                misses = 0;
            }));

            menu.Items.Add(Item("Always compact", alwaysCompact, delegate { ToggleAlwaysCompact(); }));

            // Position: next to the clock (default) or a saved place.
            Point saved;
            bool hasSaved = LoadSaved(out saved);
            bool savedMode = Settings.PositionMode == "saved" && hasSaved;
            ToolStripMenuItem pos = new ToolStripMenuItem("Position");
            pos.DropDownItems.Add(Item("Next to the clock (default)", !savedMode, delegate { UseDefaultPosition(); }));
            ToolStripMenuItem savedItem = Item("Saved position", savedMode, delegate { UseSavedPosition(); });
            savedItem.Enabled = hasSaved;
            pos.DropDownItems.Add(savedItem);
            pos.DropDownItems.Add(new ToolStripSeparator());
            pos.DropDownItems.Add(Item("Save current position", false, delegate { SaveCurrentPosition(); }));
            menu.Items.Add(pos);

            // Login renewal: on/off and which model claude.exe uses for it.
            string model = Renewer.Model;
            bool isDefault = model == Renewer.DefaultModel, isNewest = model == Renewer.NewestHaiku;
            ToolStripMenuItem renew = new ToolStripMenuItem("Login renewal");
            renew.DropDownItems.Add(Item("Auto-renew login", Renewer.Enabled, delegate { Renewer.Enabled = !Renewer.Enabled; }));
            renew.DropDownItems.Add(new ToolStripSeparator());
            renew.DropDownItems.Add(Item("Claude Haiku 5.5 (default)", isDefault, delegate { Renewer.Model = Renewer.DefaultModel; }));
            renew.DropDownItems.Add(Item("Newest Haiku (follows new versions)", isNewest, delegate { Renewer.Model = Renewer.NewestHaiku; }));
            renew.DropDownItems.Add(Item(isDefault || isNewest ? "Other model..." : "Other model: " + model + "...",
                                         !isDefault && !isNewest, delegate { AskModel(); }));
            menu.Items.Add(renew);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem version = new ToolStripMenuItem("Claude Usage Widget " + AppInfo.Version);
            version.Enabled = false; // only shows which version this is
            menu.Items.Add(version);
            menu.Items.Add("Exit", null, delegate { Application.Exit(); });
            return menu;
        }

        public void ShowMenu(Point where, ToolStripDropDownDirection direction)
        {
            ContextMenuStrip menu = BuildMenu();
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(where, direction);
        }

        private void AskModel()
        {
            using (InputDialog d = new InputDialog("Login renewal model",
                "Model name for claude.exe, for example claude-haiku-5-5 or haiku\r\n" +
                "(\"haiku\" always uses the newest Haiku model).", Renewer.Model,
                delegate(string v)
                {
                    return Renewer.IsValidModel(v) ? null : "Use only letters, digits and . - _ [ ] (at most 64 characters).";
                }))
                if (d.ShowDialog() == DialogResult.OK) Renewer.Model = d.Value;
        }

        // ---- position and registry ----

        // The default place: just left of the system tray (the "^" button),
        // centred on the taskbar.
        private Point DockedPos() { return DockedPos(Width, Height); }

        private Point DockedPos(int w, int h)
        {
            Native.RECT tb;
            int trayLeft;
            if (Native.TrayArea(out tb, out trayLeft))
                return new Point(trayLeft - w - Ui.S(Ui.TrayGap), tb.Top + ((tb.Bottom - tb.Top) - h) / 2);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            return new Point(wa.Right - w - Ui.S(16), wa.Bottom - h - Ui.S(16));
        }

        // Menu Position > "Next to the clock (default)": follow the tray again,
        // also after a restart. A saved position is kept for later.
        private void UseDefaultPosition()
        {
            Settings.PositionMode = "default";
            DockToTray();
        }

        // Menu Position > "Saved position".
        private void UseSavedPosition()
        {
            Point p;
            if (!LoadSaved(out p)) return;
            Settings.PositionMode = "saved";
            docked = false;
            Location = p;
        }

        // Menu Position > "Save current position": this place becomes the
        // saved position, and the widget appears here after a restart.
        private void SaveCurrentPosition()
        {
            Settings.Set("SavedX", Location.X, RegistryValueKind.DWord);
            Settings.Set("SavedY", Location.Y, RegistryValueKind.DWord);
            Settings.PositionMode = "saved";
            docked = false;
        }

        // Follow the tray, for now (dragging it back next to the clock).
        private void DockToTray()
        {
            docked = true;
            Location = DockedPos();
            spaceDue = DateTime.UtcNow; // is there room for the normal widget here?
        }

        // The place where the widget appears when it starts.
        private Point FirstPosition()
        {
            MigrateOldPosition();
            Point p;
            if (Settings.PositionMode == "saved" && LoadSaved(out p)) { docked = false; return p; }
            docked = true;
            return DockedPos(Width, Height);
        }

        // Earlier versions saved the place where the widget was dragged as
        // "x" and "y". Keep that place: it becomes the saved position.
        private static void MigrateOldPosition()
        {
            object x = Settings.Get("x"), y = Settings.Get("y");
            if (x is int && y is int && Settings.Get("SavedX") == null)
            {
                Settings.Set("SavedX", (int)x, RegistryValueKind.DWord);
                Settings.Set("SavedY", (int)y, RegistryValueKind.DWord);
                Settings.PositionMode = "saved";
            }
            Settings.Delete("x");
            Settings.Delete("y");
        }

        // The saved position, if there is one and it is on a screen that is
        // connected now.
        private static bool LoadSaved(out Point pt)
        {
            pt = Point.Empty;
            object x = Settings.Get("SavedX"), y = Settings.Get("SavedY");
            if (!(x is int) || !(y is int)) return false;
            pt = new Point((int)x, (int)y);
            Point c = new Point(pt.X + Ui.S(Ui.PillW) / 2, pt.Y + Ui.S(Ui.PillH) / 2);
            foreach (Screen s in Screen.AllScreens)
                if (s.Bounds.Contains(c)) return true;
            return false;
        }

        // Docked: follow the tray when it grows or shrinks (icons added or
        // removed) and when an auto-hiding taskbar slides in or out. Placed by
        // the user: stay there, unless the tray has grown underneath the
        // widget; then move just left of it.
        private void KeepClearOfTray()
        {
            if (pressed || !Visible) return;
            if (docked)
            {
                Point p = DockedPos();
                if (p != Location) Location = p;
                return;
            }
            Native.RECT tb;
            int trayLeft;
            if (!Native.TrayArea(out tb, out trayLeft)) return;
            Rectangle me = Bounds;
            bool onTaskbar = me.Bottom > tb.Top && me.Top < tb.Bottom && me.Left < tb.Right;
            if (onTaskbar && me.Right > trayLeft)
                Location = new Point(trayLeft - me.Width - Ui.S(Ui.TrayGap), me.Top);
        }

        // After dragging: dropped on or close to the tray means "follow the
        // tray again". Anywhere else the widget stays for now; it is only
        // remembered when you choose Position > "Save current position".
        private void DropAfterDrag()
        {
            Native.RECT tb;
            int trayLeft;
            Rectangle me = Bounds;
            if (Native.TrayArea(out tb, out trayLeft) &&
                me.Bottom > tb.Top && me.Top < tb.Bottom &&
                me.Right > trayLeft - Ui.S(Ui.TrayGap) - Ui.S(Ui.SnapDistance))
            {
                DockToTray();
                return;
            }
            docked = false;
        }
    }

    internal static class Program
    {
#if FETCH_TEST
        private const string MutexName = "ClaudeUsageWidget.Test.SingleInstance"; // runs next to the real widget
        private const string WakeName = "ClaudeUsageWidget.Test.Wake";
#else
        private const string MutexName = "ClaudeUsageWidget.SingleInstance";
        private const string WakeName = "ClaudeUsageWidget.Wake";
#endif

        // Started from a Claude Code hook, this process inherits that session's
        // environment (for example CLAUDECODE, CLAUDE_CODE_ENTRYPOINT or tokens
        // of the desktop app). Those belong to that one session and could change
        // how the renewal call to claude.exe behaves, so every CLAUDE*/ANTHROPIC*
        // variable is reset to its permanent user or machine value, or removed
        // when it has none. CLAUDE_CONFIG_DIR is kept: it says where the login is.
        internal static void CleanInheritedEnvironment()
        {
            try
            {
                IDictionary user = Environment.GetEnvironmentVariables(EnvironmentVariableTarget.User);
                IDictionary machine = Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Machine);
                List<string> names = new List<string>();
                foreach (DictionaryEntry e in Environment.GetEnvironmentVariables()) names.Add((string)e.Key);
                foreach (string name in names)
                {
                    string upper = name.ToUpperInvariant();
                    if (!upper.StartsWith("CLAUDE") && !upper.StartsWith("ANTHROPIC")) continue;
                    if (upper == "CLAUDE_CONFIG_DIR") continue;
                    string permanent = Lookup(user, name) ?? Lookup(machine, name);
                    Environment.SetEnvironmentVariable(name, permanent);
                }
            }
            catch (Exception) { }
        }

        private static string Lookup(IDictionary vars, string name)
        {
            foreach (DictionaryEntry e in vars)
                if (string.Equals((string)e.Key, name, StringComparison.OrdinalIgnoreCase)) return e.Value as string;
            return null;
        }

        private static bool Running()
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(MutexName, out m)) return false;
            m.Dispose();
            return true;
        }

        // "--launch" is what the Claude Code hook runs: make sure exactly one
        // widget runs, then exit at once so the hook finishes.
        private static void Launch()
        {
            if (Running())
            {
                // Tell the running widget a new session started, so it does not
                // close itself. If it was closing just now, wait and start anew.
                try
                {
                    using (EventWaitHandle w = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName)) w.Set();
                }
                catch (Exception) { }
                Stopwatch sw = Stopwatch.StartNew();
                while (Running())
                {
                    if (sw.ElapsedMilliseconds > 1500) return;
                    Thread.Sleep(100);
                }
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath);
                psi.UseShellExecute = true; // no handles shared with the hook
                psi.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                Process.Start(psi);
            }
            catch (Exception) { }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            CleanInheritedEnvironment();
            if (Array.IndexOf(args, "--launch") >= 0) { Launch(); return; }

            bool created;
            using (Mutex mutex = new Mutex(true, MutexName, out created))
            {
                if (!created) return;
                using (EventWaitHandle wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName))
                {
                    wake.Reset();
                    Native.SetProcessDPIAware();
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Ui.Init();
                    Application.Run(new PillForm(wake));
                }
            }
        }
    }
}
