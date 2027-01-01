// The Rusty Safe window in two styles: Mac (macOS System Settings) and Windows (Windows 11 Settings). They are lookalikes, not official material.
// Corner radii on Mac: controls 7, cards 10, icon 15. On Windows: 4 everywhere. Only one accent at a time.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

partial class MainWindow : Window
{
    const string LockIcon = "\uE72E", UnlockIcon = "\uE785", KeyIcon = "\uE8D7", GearIcon = "\uE713";
    readonly string configFile, lookFile; string seenTheme, shownLanguage; static bool win;
    int minutes = 15; List<string> vaults = new List<string>(); readonly Dictionary<string, string> options = new Dictionary<string, string>();
    Helper helper; string openPath, letter; bool busy, quit, lockNow, warned, reminded, dark = true, glass, canGlass, installed;   // installed: settings are written to disk only from then on
    readonly Border body = new Border(), footer = new Border { Margin = new Thickness(0, 18, 0, 0) };
    readonly StackPanel content = new StackPanel(); readonly DockPanel outer = new DockPanel(); Button gear;
    readonly WindowChrome chrome = new WindowChrome { GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false };
    readonly TextBlock notice = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    readonly Control spinner = new Control { Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    readonly DockPanel noticeRow = new DockPanel { Margin = new Thickness(2, 14, 2, 0), Visibility = Visibility.Collapsed };
    readonly WF.NotifyIcon tray = new WF.NotifyIcon();
    readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
    readonly DispatcherTimer themeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

    public static string Config(string folder = "rustysafe") { return Path.Combine(Environment.GetEnvironmentVariable("RUSTYFILES_CONFIG_DIR") ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), folder, "config.txt"); }
    public MainWindow()
    {
        configFile = Config();
        lookFile = Environment.GetEnvironmentVariable("RUSTYFILES_LOOK");
        if (string.IsNullOrEmpty(lookFile)) { var d = Directory.GetParent(Channel.Exe).Parent; if (d != null && d.Parent != null) lookFile = Path.Combine(d.Parent.FullName, "look.json"); }
        if (lookFile == null || !File.Exists(lookFile)) lookFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"rustyfiles-addons\look.json");
        Load();

#if !INSTALLER
        installed = true;
#endif
        SizeToContent = SizeToContent.Height; MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Back"); SetResourceReference(ForegroundProperty, "Text");
        WindowChrome.SetWindowChrome(this, chrome);

        spinner.SetResourceReference(Control.TemplateProperty, "spinner");
        AutomationProperties.SetAutomationId(notice, "notice"); AutomationProperties.SetLiveSetting(notice, AutomationLiveSetting.Assertive);
        DockPanel.SetDock(spinner, Dock.Left); noticeRow.Children.Add(spinner); noticeRow.Children.Add(notice);
        content.Children.Add(body); content.Children.Add(noticeRow); content.Children.Add(footer);
        outer.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        Content = outer;
        ApplyLook();
        themeTimer.Tick += (s, e) => ReadTheme();
        IsVisibleChanged += (s, e) => { if (IsVisible) { ReadTheme(); themeTimer.Start(); } else themeTimer.Stop(); };
        SourceInitialized += (s, e) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, -16, GetWindowLong(h, -16) & ~0x80000);   // without the Windows buttons under the glass
            int r = 2; DwmSetWindowAttribute(h, 33, ref r, 4);          // rounded corners
            ApplyGlass(); InvalidateMeasure();
        };

        tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Channel.Exe);
        tray.DoubleClick += (s, e) => BringUp();

        clock.Tick += (s, e) => Watch();
        SystemEvents.SessionSwitch += (s, e) => Dispatcher.BeginInvoke((Action)(() =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock) { if (IsOn("lockscreen")) { lockNow = true; Watch(); } }
            else if (e.Reason == SessionSwitchReason.SessionUnlock) lockNow = false;
        }));
        // This cannot be asynchronous: Windows only waits until the handler returns (about 2 s before sleep, 5 s at shutdown).
        SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) LockNow(1800); };
        Application.Current.SessionEnding += (s, e) => LockNow(4000);   // the one in SystemEvents arrives after WPF has already closed the window
        Closing += (s, e) =>
        {
            if (quit) return;
            if (busy) { e.Cancel = true; return; }
            if (letter != null && Option("close", "keep") == "lock") { e.Cancel = true; Dispatcher.BeginInvoke((Action)Quit); return; }
            if (letter != null) { e.Cancel = true; Hide(); if (reminded) return; reminded = true; tray.ShowBalloonTip(4000, T("The vault stays open"), T("Use the icon next to the clock to lock it."), WF.ToolTipIcon.Info); }
        };
        Closed += (s, e) => { tray.Dispose(); if (helper != null) helper.Dispose(); Application.Current.Shutdown(); };
#if INSTALLER
        ShowInstall(null);
#else
        ShowList();
#endif
    }

    // ---------- screens ----------
    void ShowList()
    {
        var t = NewScreen(LockIcon, false, T("Vaults"), vaults.Count == 0 ? T("A password-protected drive for the files no one else should see.") : T("Choose a vault to open."));
        if (vaults.Count > 0) t.Children.Add(Card(vaults.ToList().Select(path =>
        {
            bool exists = File.Exists(path);
            var b = NewButton(exists ? T("Open") : T("Remove from list"), false, () => { if (exists) ShowUnlock(path, false); else { vaults.Remove(path); Save(); ShowList(); } });
            return Row(VaultName(path), exists ? Path.GetDirectoryName(path) : T("File not found"), b);
        }).ToArray()));
        Footer(vaults.Count > 0 ? ExistingButton(T("Add an existing vault")) : null, NewButton(T("Create vault"), true, ShowCreate));
        gear.Visibility = Visibility.Visible;
    }

    // With no vault in the list, this option only shows on the create screen, for people who brought the file from another PC.
    Button ExistingButton(string text)
    {
        return NewButton(text, false, () =>
        {
            var d = new OpenFileDialog { Filter = T("Vault (*.vhdx)") + "|*.vhdx" };
            if (d.ShowDialog(this) == true) { Remember(d.FileName); ShowList(); }
        });
    }

    void ShowCreate()
    {
        var t = NewScreen(LockIcon, false, T("Create vault"), null);
        var name = TextField(T("Name"), "name"); name.Text = T("My vault");
        string folder = Folder();
        var size = ChoiceList(T("Maximum size"), "size", new[] { 1, 2, 5, 10, 25, 50, 100, 250, 0 }, g => g == 0 ? T("Custom…") : g + " GB", 5);
        var amount = TextField(T("Custom size, in numbers"), "sizeValue"); amount.Text = "500"; amount.Width = 90;
        var unit = ChoiceList(T("Size unit"), "unit", new[] { 1, 1024 }, u => u == 1 ? "MB" : "GB", 1); unit.MinWidth = 78; unit.Margin = new Thickness(8, 0, 0, 0);
        var pair = new StackPanel { Orientation = Orientation.Horizontal }; pair.Children.Add(amount); pair.Children.Add(unit);
        var extra = Card(Row(T("How much?"), T("At least 128 MB"), pair)); extra.Visibility = Visibility.Collapsed;
        size.SelectionChanged += (s, e) => { bool p = ValueOf(size) == 0; extra.Visibility = p ? Visibility.Visible : Visibility.Collapsed; if (p) Dispatcher.BeginInvoke((Action)(() => { amount.Focus(); amount.SelectAll(); }), DispatcherPriority.Input); };
        t.Children.Add(Card(Row(T("Name"), null, name), Row(T("Maximum size"), null, size)));
        t.Children.Add(extra);
        t.Children.Add(Note(T("The file grows as you use it. The maximum can't be raised later.")));
        var s1 = PasswordField(T("Password (at least 8 characters)"), "password"); var s2 = PasswordField(T("Repeat password"), "password2");
        t.Children.Add(Card(Row(T("Password"), null, s1), Row(T("Repeat password"), null, s2)));
        t.Children.Add(Note(T("Use at least 8 characters.")));
        Footer(vaults.Count == 0 ? ExistingButton(T("I already have a vault")) : null, BackButton(T("Back"), ShowList), Default(NewButton(T("Create"), true, () =>
        {
            string n = name.Text.Trim(); int mb = ValueOf(size) == 0 ? ToMegabytes(amount.Text, ValueOf(unit)) : ValueOf(size) * 1024;
            if (n == "" || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || n.EndsWith(".")) { Notify(T("Choose a name without symbols such as / : * ?"), true); return; }
            if (mb == 0) { Notify(T("Enter the size in numbers, such as 500 MB or 1.5 GB."), true); amount.Focus(); return; }
            if (mb < 128) { Notify(T("The minimum size is 128 MB."), true); amount.Focus(); return; }
            if (s1.Password.Length < 8) { Notify(T("The password must have at least 8 characters."), true); return; }
            if (s1.Password != s2.Password) { Notify(T("The two passwords don't match."), true); return; }
            string path = Path.Combine(folder, n + ".vhdx"), password = s1.Password;
            if (File.Exists(path)) { Notify(T("A vault with that name already exists."), true); return; }
            try
            {
                if (new DriveInfo(folder.Substring(0, 1)).AvailableFreeSpace < ((long)mb << 20)) { Notify(T("The disk doesn't have enough free space for that size."), true); return; }
                Directory.CreateDirectory(folder);
            }
            catch (Exception e) { Notify(T("Couldn't use the folder {0}: {1}", folder, e.Message), true); return; }
            RunTask(T("Waiting for Windows permission…"), progress => { EnsureHelper(); return helper.Request(progress, "create", path, mb.ToString(), password, UsedLetters()); },
                r => { Remember(path); Opened(path, r[1]); ShowKey(r[2], true); });
        })));
        s1.Focus();
    }

    void ShowUnlock(string path, bool useKey)
    {
        var t = NewScreen(useKey ? KeyIcon : LockIcon, false, VaultName(path), useKey ? T("Enter the 48 digits of the recovery key.") : T("Enter the password to open it."));
        PasswordBox s = null; TextBox k = null; Control field;
        if (useKey) field = k = TextField(T("Recovery key"), "key"); else field = s = PasswordField(T("Password"), "password");
        field.Width = useKey || win ? double.NaN : 260; field.Margin = new Thickness(0, 14, 0, 0); t.Children.Add(field);
        Footer(NewButton(useKey ? T("Use password") : T("Forgot password"), false, () => ShowUnlock(path, !useKey)), BackButton(T("Back"), ShowList), Default(NewButton(T("Open"), true, () =>
        {
            string secret = useKey ? k.Text : s.Password;
            if (useKey)
            {
                string d = Regex.Replace(secret, @"\D", "");
                if (d.Length != 48) { Notify(T("The key has 48 digits. You entered {0}.", d.Length), true); return; }
                secret = string.Join("-", Enumerable.Range(0, 8).Select(i => d.Substring(i * 6, 6)));
            }
            if (secret == "") { Notify(T("Enter the password."), true); return; }
            RunTask(T("Opening… Windows may ask for permission."), progress => { EnsureHelper(); return helper.Request(progress, "open", path, secret, useKey ? "1" : "0", UsedLetters()); },
                r => { Opened(path, r[1]); if (useKey) ShowPassword(T("Now create a new password to replace the forgotten one.")); else { ShowOpen(); if (IsOn("explore")) ShowFolder(); } },
                () => { Shake(field); field.Focus(); if (s != null) s.SelectAll(); });
        })));
        field.Focus();
    }

    void ShowOpen()
    {
        var t = NewScreen(UnlockIcon, true, VaultName(openPath), T("Open on drive {0}. Everything you store there is protected.", letter.Substring(0, 1)));
        t.Children.Add(Card(Row(T("Lock when PC is idle for"), null, IdleList())));
        t.Children.Add(Note(IsOn("lockscreen") ? T("It also locks when the screen locks or the PC sleeps. If files are open, it waits for you to close them.") : T("It also locks when the PC sleeps. If files are open, it waits for you to close them.")));
        t.Children.Add(Card(
            Row(T("Password"), null, NewButton(T("Change"), false, () => ShowPassword(null), T("Change password"))),
            Row(T("Recovery key"), null, NewButton(T("View"), false, () => RunTask(T("Reading the key…"), p => helper.Request(p, "key"), r => ShowKey(r[1], false)), T("View recovery key")))));
        Footer(null, NewButton(T("Open folder"), false, ShowFolder), NewButton(T("Lock now"), true, () => Lock(false, null)));
        gear.Visibility = Visibility.Visible;
    }

    void ShowPassword(string reason)
    {
        var t = NewScreen(KeyIcon, false, T("New password"), reason);
        var s1 = PasswordField(T("New password (at least 8 characters)"), "password"); var s2 = PasswordField(T("Repeat password"), "password2");
        t.Children.Add(Card(Row(T("New password"), null, s1), Row(T("Repeat password"), null, s2)));
        t.Children.Add(Note(T("Use at least 8 characters.")));
        Footer(null, BackButton(T("Not now"), ShowOpen), Default(NewButton(T("Save password"), true, () =>
        {
            if (s1.Password.Length < 8) { Notify(T("The password must have at least 8 characters."), true); return; }
            if (s1.Password != s2.Password) { Notify(T("The two passwords don't match."), true); return; }
            string n = s1.Password;
            RunTask(T("Saving…"), p => helper.Request(p, "password", n), r => { ShowOpen(); Notify(T("Password changed."), false); });
        })));
        s1.Focus();
    }

    void ShowKey(string key, bool isNew)
    {
        var t = NewScreen(KeyIcon, false, T("Recovery key"), T("If you forget the password, only this key opens the vault. Without both, the files are lost forever."));
        var k = TextField(T("Recovery key"), "key"); k.Text = key.Substring(0, 27) + "\n" + key.Substring(28);
        k.IsReadOnly = true; k.AcceptsReturn = true; k.FontFamily = new FontFamily("Consolas"); k.FontSize = 17; k.TextAlignment = TextAlignment.Center;
        k.Width = double.NaN; k.Padding = new Thickness(8, 12, 8, 12); k.Margin = new Thickness(0, 14, 0, 10); t.Children.Add(k);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = win ? HorizontalAlignment.Left : HorizontalAlignment.Center };
        actions.Children.Add(NewButton(T("Save to a file"), false, () =>
        {
            var d = new SaveFileDialog { Filter = T("Text (*.txt)") + "|*.txt", FileName = T("Vault key {0}", VaultName(openPath)) + ".txt" };
            if (d.ShowDialog(this) != true) return;
            if (letter != null && d.FileName.StartsWith(letter, StringComparison.OrdinalIgnoreCase)) { Notify(T("Keep the key outside the vault, or it will be locked in too."), true); return; }
            try { File.WriteAllText(d.FileName, T("Vault file") + ": " + openPath + "\r\n" + T("Recovery key") + ": " + key + "\r\n"); Notify(T("Key saved. Ideally, move the file to a USB drive."), false); }
            catch (Exception e) { Notify(e.Message, true); }
        }));
        var copy = NewButton(T("Copy"), false, () => { try { Clipboard.SetText(key); Notify(T("Key copied. Paste it somewhere safe."), false); } catch { Notify(T("Couldn't copy. Try again."), true); } });
        copy.Margin = new Thickness(8, 0, 0, 0); actions.Children.Add(copy); t.Children.Add(actions);
        var next = Default(NewButton(T("Continue"), true, () => { if (letter == null) ShowList(); else { ShowOpen(); if (isNew && IsOn("explore")) ShowFolder(); } }));
        CheckBox ok = null;
        if (isNew)
        {
            ok = new CheckBox { Content = T("I saved the key outside the vault") }; next.IsEnabled = false;
            ok.Checked += (s, e) => next.IsEnabled = true; ok.Unchecked += (s, e) => next.IsEnabled = false;
        }
        Footer(ok, next);
    }

    void ShowSettings() { ShowSettings(null); }
    void ShowSettings(string focus)
    {
        var t = NewScreen(GearIcon, false, T("Settings"), null);
        Action<string> rebuild = f => Dispatcher.BeginInvoke((Action)(() => { ApplyLook(); ShowSettings(f); }));
        var style = OptionList(T("Window style"), "style", new[] { "mac", "windows" }, new[] { "Mac", "Windows" }, () => rebuild("style")); var language = LanguageList(() => rebuild("language"));
        t.Children.Add(Heading(T("Appearance")));
        var tr = Switch(T("Transparency"), "glass", () => ReadTheme(true)); if (!canGlass) { tr.IsEnabled = false; tr.IsChecked = false; }
        t.Children.Add(Card(
            Row(T("Language"), null, language),
            Row(T("Style"), null, style),
            Row(T("Theme"), null, OptionList(T("Theme"), "theme", new[] { "pc", "light", "dark" }, new[] { Auto, T("Light"), T("Dark") }, () => ReadTheme(true))),
            Row(T("Transparency"), canGlass ? null : T("Turned off in Windows or rustyfiles"), tr)));
        t.Children.Add(Heading(T("Security")));
        t.Children.Add(Card(
            Row(T("Lock when PC is idle for"), null, IdleList()),
            Row(T("Lock when the screen locks"), null, Switch(T("Lock when the screen locks"), "lockscreen", null)),
            Row(T("When closing with the vault open"), null, OptionList(T("When closing with the vault open"), "close", new[] { "keep", "lock" }, new[] { T("Keep it open"), T("Lock and quit") }, null))));
        t.Children.Add(Heading(T("Usage")));
        t.Children.Add(Card(
            Row(T("Show the folder when opening the vault"), null, Switch(T("Show the folder when opening the vault"), "explore", null)),
            Row(T("Folder for new vaults"), Folder(), NewButton(T("Change"), false, ChangeFolder, T("Change the folder for new vaults")))));
        var ok = Default(NewButton(T("Done"), true, () => { if (letter != null) ShowOpen(); else ShowList(); })); ok.IsCancel = true;
        Footer(NewButton(T("Restore defaults"), false, () => { options.Clear(); minutes = 15; Save(); rebuild("style"); }), ok);
        if (focus != null) (focus == "language" ? language : style).Focus(); else ok.Focus();
    }
    void ChangeFolder()
    {
        using (var d = new WF.FolderBrowserDialog { Description = T("Where to keep new vaults. Existing ones stay where they are."), SelectedPath = Folder() })
        {
            if (d.ShowDialog() != WF.DialogResult.OK) return;
            string error = FolderProblem(d.SelectedPath);
            if (error != null) { Notify(error, true); return; }
            SetOption("folder", d.SelectedPath); ShowSettings();
        }
    }
    string FolderProblem(string p)
    {
        if (!Regex.IsMatch(p, @"^[A-Za-z]:\\")) return T("Choose a folder on a disk in this PC.");
        if (letter != null && p.StartsWith(letter, StringComparison.OrdinalIgnoreCase)) return T("Choose a folder outside the vault.");
        try { var u = new DriveInfo(p.Substring(0, 1)); if (u.DriveType == DriveType.Network || u.DriveFormat != "NTFS" && u.DriveFormat != "ReFS") return T("Choose a folder on an NTFS disk in this PC."); }
        catch (Exception e) { return e.Message; }
        return null;
    }

    // ---------- actions ----------
    void EnsureHelper() { if (helper == null || !helper.Alive) helper = new Helper(); }
    static string UsedLetters() { return string.Concat(DriveInfo.GetDrives().Select(d => d.Name[0])); }
    static string VaultName(string c) { return Path.GetFileNameWithoutExtension(c ?? ""); }
    void ShowFolder() { try { if (letter != null) Process.Start("explorer.exe", letter); } catch { } }
    void Opened(string path, string l) { openPath = path; letter = l; lockNow = warned = reminded = false; tray.Visible = true; clock.Start(); }
    // The helper stays alive as long as the window, so Windows asks for permission only once. A hidden window without an open vault closes everything.
    void Locked(string msg)
    {
        letter = null; tray.Visible = false; clock.Stop();
        if (!IsVisible) { quit = true; Close(); return; }
        ShowList(); if (msg != null) Notify(msg, false);
    }

    void Lock(bool force, Action then)
    {
        if (letter == null || busy) return;
        RunTask(T("Locking…"), p => helper.Request(p, "lock", force ? "1" : "0"), r =>
        {
            if (r[0] == "ok") { Locked(T("Vault locked.")); if (then != null) then(); return; }
            ShowOpen(); Notify(T("Files from the vault are open in another program. Close them and lock again."), true);
            Footer(NewButton(T("Lock anyway"), false, () => Lock(true, then), null, T("Unsaved changes in those files will be lost.")),
                NewButton(T("Open folder"), false, ShowFolder), NewButton(T("Lock now"), true, () => Lock(false, then)));
            ((StackPanel)body.Child).Children.Add(Note(T("Locking anyway loses unsaved changes in those files.")));
            if (!warned) { warned = true; if (!IsActive) tray.ShowBalloonTip(6000, T("The vault is still open"), T("Close its files so it can lock."), WF.ToolTipIcon.Warning); }
        });
    }

    // Locks without forcing and holds Windows until it finishes or runs out of time.
    // With a file in use, the engine writes everything to the disk and the vault stays open.
    void LockNow(int timeout)
    {
        var a = helper; if (letter == null || a == null) return;
        bool ok = false;
        var t = Task.Factory.StartNew(() => { try { ok = a.Request(null, "lock", "0", (timeout * 2 / 3).ToString())[0] == "ok"; } catch { } });
        t.Wait(timeout);
        t.ContinueWith(x => Dispatcher.BeginInvoke((Action)(() => { if (ok && letter != null) Locked(T("Vault locked.")); })));
    }

    void Watch()
    {
        if (letter == null || busy) return;
        if (!helper.Alive) { Locked(T("The vault was locked because its helper stopped.")); return; }
        var u = new LastInput { size = 8 }; GetLastInputInfo(ref u);
        if (lockNow || minutes > 0 && unchecked((uint)Environment.TickCount - u.tick) >= (uint)minutes * 60000) Lock(false, null); else warned = false;
    }

    public void Quit() { if (letter == null) { quit = true; Close(); } else { BringUp(); Lock(false, () => { quit = true; Close(); }); } }
    // A newer version was opened: give way to it if no vault is open.
    public void GiveWay() { if (letter == null && !busy) { quit = true; Close(); } else BringUp(); }
    public void BringUp() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

    void RunTask(string msg, Func<Action<string>, string[]> f, Action<string[]> ok, Action onFail = null)
    {
        if (busy) return;
        SetBusy(true); Notify(msg, false);
        Action<string> progress = s => Dispatcher.BeginInvoke((Action)(() => { if (busy) Notify(s, false); }));
        Task.Factory.StartNew(() => f(progress)).ContinueWith(t =>
        {
            SetBusy(false); Notify("", false);
            if (t.Exception == null) { ok(t.Result); return; }
            string m = t.Exception.GetBaseException().Message;
            if (letter != null && !helper.Alive) { Locked(m); return; }
            Notify(m, true); if (onFail != null) onFail();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    void SetBusy(bool v) { busy = v; body.IsEnabled = footer.IsEnabled = gear.IsEnabled = !v; spinner.Visibility = v ? Visibility.Visible : Visibility.Collapsed; }
    void Notify(string m, bool error)
    {
        notice.Text = m; noticeRow.Visibility = m == "" ? Visibility.Collapsed : Visibility.Visible;
        notice.SetResourceReference(TextBlock.ForegroundProperty, error ? "Danger" : "Text2");
    }

    // ---------- motion: only for a screen change and a refused password; follows the Windows setting ----------
    static void Shake(UIElement x)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var tr = new TranslateTransform(); x.RenderTransform = tr; var a = new DoubleAnimationUsingKeyFrames();
        int i = 0; foreach (double d in new[] { 0.0, -9, 8, -6, 5, -2, 0 }) a.KeyFrames.Add(new EasingDoubleKeyFrame(d, TimeSpan.FromMilliseconds(60 * i++)));
        tr.BeginAnimation(TranslateTransform.XProperty, a);
    }
    void FadeIn()
    {
        if (!SystemParameters.ClientAreaAnimation || !IsVisible) return;
        body.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
    }

    // ---------- parts ----------
    static string T(string text, params object[] a) { return Texts.T(text, a); }
    string Auto { get { return File.Exists(lookFile) ? T("Same as rustyfiles") : T("Same as PC"); } }
    // The language chosen here; otherwise the one in rustyfiles (English if we don't have it); without rustyfiles, the PC's.
    string PickLanguage(string look)
    {
        string l = Option("language", "pc"); if (l != "pc") return l;
        l = Find(look, "language").Split('-')[0].ToLowerInvariant(); return l == "" ? "pc" : Texts.Codes.Contains(l) ? l : "en";
    }
    // Rebuilds everything that depends on the chosen language and style.
    void ApplyLook()
    {
        string look = ""; try { if (File.Exists(lookFile)) look = File.ReadAllText(lookFile); } catch (IOException) { }
        Texts.Use(shownLanguage = PickLanguage(look)); Language = System.Windows.Markup.XmlLanguage.GetLanguage(Texts.Code);   // the language also picks the shape of Han characters
#if INSTALLER
        Title = T("Install Rusty Safe");
#else
        Title = "Rusty Safe";
#endif
        tray.Text = T("Vault open");
        tray.ContextMenu = new WF.ContextMenu(new[] { new WF.MenuItem(T("Show"), (s, e) => BringUp()), new WF.MenuItem(T("Lock now"), (s, e) => Lock(false, null)), new WF.MenuItem(T("Lock and quit"), (s, e) => Quit()) });
        win = Option("style", "mac") == "windows";
        Resources = (ResourceDictionary)XamlReader.Parse(Build());
        chrome.CaptionHeight = win ? 32 : 44; content.Margin = win ? new Thickness(24, 10, 24, 24) : new Thickness(20, 4, 20, 20);
        if (gear != null) outer.Children.RemoveAt(0);
        var bar = TitleBar(); DockPanel.SetDock(bar, Dock.Top); outer.Children.Insert(0, bar);
        ReadTheme(true);
    }
    UIElement TitleBar()
    {
        var g = new Grid { Height = win ? 32 : 44 }; var name = TextLine(Title, win ? 12 : 13, "Text", !win); name.VerticalAlignment = VerticalAlignment.Center;
        gear = BarButton(T("Settings"), GearIcon, "settings", "Bar", ShowSettings); gear.FontSize = win ? 14 : 15; gear.Focusable = true;
        var rightSide = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, win ? 0 : 10, 0) }; rightSide.Children.Add(gear); g.Children.Add(rightSide);
        if (win)
        {
            using (var badge = System.Drawing.Icon.ExtractAssociatedIcon(Channel.Exe))
                g.Children.Add(new Image { Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), Source = Imaging.CreateBitmapSourceFromHIcon(badge.Handle, Int32Rect.Empty, null) });
            name.Margin = new Thickness(40, 0, 0, 0); g.Children.Add(name);
            rightSide.Children.Add(BarButton(T("Minimize"), "\uE921", "light-Minimize", "Bar", () => WindowState = WindowState.Minimized)); rightSide.Children.Add(BarButton(T("Close"), "\uE8BB", "light-Close", "BarClose", Close));
            return g;
        }
        name.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(name);
        var lights = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Background = Brushes.Transparent };
        WindowChrome.SetIsHitTestVisibleInChrome(lights, true);
        lights.Children.Add(TrafficLight("Close", "#FF5F57", "\uE8BB", Close)); lights.Children.Add(TrafficLight("Minimize", "#FEBC2E", "\uE921", () => WindowState = WindowState.Minimized));
        var z = TrafficLight("Zoom", "#28C840", "", () => { }); z.IsEnabled = false; lights.Children.Add(z);
        g.Children.Add(lights); return g;
    }
    static Button BarButton(string name, string g, string id, string style, Action a)
    {
        var b = new Button { Content = g, ToolTip = name, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(StyleProperty, style); WindowChrome.SetIsHitTestVisibleInChrome(b, true); Identify(b, name, id); b.Click += (s, e) => a(); return b;
    }
    static Button TrafficLight(string name, string color, string g, Action a)
    {
        var b = new Button { Content = g, Background = (Brush)new BrushConverter().ConvertFromString(color), ToolTip = T(name), Focusable = false };
        b.SetResourceReference(StyleProperty, "Light"); Identify(b, T(name), "light-" + name); b.Click += (s, e) => a(); return b;
    }
    StackPanel NewScreen(string icon, bool active, string title, string sub)
    {
        var s = new StackPanel(); Notify("", false); gear.Visibility = Visibility.Collapsed;
        if (win)
        {
            var top = new DockPanel(); var g = TextLine(icon, 22, active ? "Accent" : "Text"); g.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0, 2, 12, 0);
            AutomationProperties.SetName(g, " "); top.Children.Add(g); var n = TextLine(title, 22, "Text", true); n.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(n); s.Children.Add(top);
            if (sub != null) { var x = TextLine(sub, 13, "Text2"); x.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(x); }
            body.Child = s; FadeIn(); return s;
        }
        var badge = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(15), HorizontalAlignment = HorizontalAlignment.Center, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 12) };
        badge.SetResourceReference(Border.BackgroundProperty, active ? "Accent" : "Metal"); badge.SetResourceReference(Border.BorderBrushProperty, "Shine");
        var glyph = TextLine(icon, 26, active ? "OnAccent" : "OnMetal"); glyph.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); glyph.HorizontalAlignment = HorizontalAlignment.Center; glyph.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(glyph, " "); badge.Child = glyph; s.Children.Add(badge);
        var h = TextLine(title, 20, "Text", true); h.TextAlignment = TextAlignment.Center; s.Children.Add(h);
        if (sub != null) { var x = TextLine(sub, 13, "Text2"); x.TextAlignment = TextAlignment.Center; x.Margin = new Thickness(12, 4, 12, 0); s.Children.Add(x); }
        body.Child = s; FadeIn(); return s;
    }
    void Footer(FrameworkElement left, params Button[] right)
    {
        var d = new DockPanel { LastChildFill = false };
        if (left != null) { left.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(left, Dock.Left); d.Children.Add(left); }
        if (win) Array.Reverse(right);   // on Windows the main action comes before Cancel
        foreach (var b in right.Reverse()) { b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
        // The visual order starts from the right; the Tab order has to follow reading order.
        int i = 0; if (left is Control) ((Control)left).TabIndex = i++; foreach (var b in right) b.TabIndex = i++;
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(d, System.Windows.Input.KeyboardNavigationMode.Local); footer.Child = d;
    }
    static FrameworkElement Card(params UIElement[] rows)
    {
        var s = new StackPanel();
        if (win)   // each row is a card, as in Windows 11 Settings
        {
            foreach (var l in rows) { var c = new Border { Child = l, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, s.Children.Count == 0 ? 0 : 3, 0, 0), BorderThickness = new Thickness(1) }; c.SetResourceReference(Border.BackgroundProperty, "Card"); c.SetResourceReference(Border.BorderBrushProperty, "Line"); s.Children.Add(c); }
            s.Margin = new Thickness(0, 14, 0, 0); return s;
        }
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) { var f = new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0) }; f.SetResourceReference(Border.BackgroundProperty, "Line"); s.Children.Add(f); }
            s.Children.Add(rows[i]);
        }
        var b = new Border { Child = s, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 14, 0, 0), BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b;
    }
    static UIElement Row(string label, string detail, FrameworkElement control)
    {
        var d = new DockPanel { Margin = new Thickness(12, 7, 8, 7), MinHeight = 30 };
        control.VerticalAlignment = VerticalAlignment.Center; control.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(control, Dock.Right); d.Children.Add(control);
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(TextLine(label, 13, "Text"));
        if (detail != null) { var x = TextLine(detail, 12, "Text2"); x.TextWrapping = TextWrapping.NoWrap; x.TextTrimming = TextTrimming.CharacterEllipsis; x.ToolTip = detail; s.Children.Add(x); }
        d.Children.Add(s); return d;
    }
    static TextBlock TextLine(string t, double size, string color, bool bold = false)
    {
        var x = new TextBlock { Text = t, FontSize = win && size == 13 ? 14 : size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        x.SetResourceReference(TextBlock.ForegroundProperty, color); return x;
    }
    static TextBlock Heading(string t) { var x = TextLine(t, 13, "Text", true); x.Margin = new Thickness(2, 18, 0, -8); return x; }
    static TextBlock Note(string t) { var x = TextLine(t, 12, "Text2"); x.Margin = new Thickness(13, 6, 13, 0); return x; }
    static Button NewButton(string t, bool primary, Action a, string name = null, string hint = null)
    {
        var b = new Button { Content = t, ToolTip = hint }; if (name != null) AutomationProperties.SetName(b, name);
        b.SetResourceReference(StyleProperty, primary ? (object)"Primary" : typeof(Button)); b.Click += (s, e) => a(); return b;
    }
    static Button Default(Button b) { b.IsDefault = true; return b; }
    static Button BackButton(string t, Action a) { var b = NewButton(t, false, a); b.IsCancel = true; return b; }
    static TextBox TextField(string r, string id) { var x = new TextBox { Width = 210 }; Identify(x, r, id); return x; }
    static PasswordBox PasswordField(string r, string id) { var x = new PasswordBox { MaxLength = 256, Width = 210 }; Identify(x, r, id); return x; }
    static ComboBox ChoiceList(string r, string id, int[] vals, Func<int, string> f, int current)
    {
        var c = new ComboBox { MinWidth = 120 }; Identify(c, r, id);
        foreach (int v in vals) { c.Items.Add(new ComboBoxItem { Content = f(v), Tag = v }); if (v == current) c.SelectedIndex = c.Items.Count - 1; }
        return c;
    }
    ComboBox IdleList()
    {
        var c = ChoiceList(T("Time until it locks by itself"), "minutes", MinuteChoices, m => m == 0 ? T("Never") : m == 1 ? T("1 minute") : T("{0} minutes", m), minutes);
        c.SelectionChanged += (s, e) => { minutes = ValueOf(c); Save(); }; return c;
    }
    // A named setting: the first value is the default.
    ComboBox OptionList(string r, string k, string[] vals, string[] names, Action then)
    {
        var c = ChoiceList(r, k, Enumerable.Range(0, vals.Length).ToArray(), i => names[i], Math.Max(0, Array.IndexOf(vals, Option(k, vals[0])))); c.MinWidth = 140;
        c.SelectionChanged += (s, e) => { SetOption(k, vals[ValueOf(c)]); if (then != null) then(); }; return c;
    }
    ComboBox LanguageList(Action then) { return OptionList(T("Language"), "language", new[] { "pc" }.Concat(Texts.Codes).ToArray(), new[] { Auto, "English", "Português", "Español", "Deutsch", "日本語" }, then); }
    CheckBox Switch(string r, string k, Action then)
    {
        var c = new CheckBox { IsChecked = IsOn(k) }; c.SetResourceReference(StyleProperty, "Switch"); Identify(c, r, k);
        RoutedEventHandler h = (s, e) => { SetOption(k, c.IsChecked == true ? "1" : "0"); if (then != null) then(); }; c.Checked += h; c.Unchecked += h; return c;
    }
    // "500", "501 MB", "1,5 GB", "1.500": returns MB, or 0 if it is not a size. A unit typed in wins over the one in the list.
    static int ToMegabytes(string t, int unit)
    {
        var m = Regex.Match(Regex.Replace(t.Trim(), @"(?<=^\d{1,3}(\.\d{3})*)\.(?=\d{3}(\D|$))", ""), @"^(\d+(?:[.,]\d+)?)\s*(MB|GB)?$", RegexOptions.IgnoreCase); if (!m.Success) return 0;
        if (m.Groups[2].Success) unit = m.Groups[2].Value.ToUpperInvariant() == "GB" ? 1024 : 1;
        double v = double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * unit; return v >= int.MaxValue ? int.MaxValue : (int)v;
    }
    static int ValueOf(ComboBox c) { return (int)((ComboBoxItem)c.SelectedItem).Tag; }
    static void Identify(DependencyObject x, string r, string id) { AutomationProperties.SetName(x, r); AutomationProperties.SetAutomationId(x, id); }

    // ---------- settings file: minutes on the first line, then "name=value" settings and vault paths ----------
    static readonly int[] MinuteChoices = { 1, 5, 15, 30, 60, 0 };
    string Option(string k, string fallback) { string v; return options.TryGetValue(k, out v) ? v : fallback; }
    bool IsOn(string k) { return Option(k, "1") != "0"; }
    void SetOption(string k, string v) { options[k] = v; Save(); }
    // People who already have the folder with the old name keep using it.
    string Folder() { string u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), a = Path.Combine(u, "Cofres"); return Option("folder", Directory.Exists(a) ? a : Path.Combine(u, "Vaults")); }
    // The first versions wrote their settings in Portuguese.
    static readonly string[] OldNames = { "idioma", "language", "estilo", "style", "tema", "theme", "vidro", "glass", "bloqueio", "lockscreen", "fechar", "close", "explorar", "explore", "pasta", "folder", "claro", "light", "escuro", "dark", "manter", "keep", "trancar", "lock" };
    static string NewName(string s) { int i = Array.IndexOf(OldNames, s); return i >= 0 && i % 2 == 0 ? OldNames[i + 1] : s; }
    void Load()
    {
        try
        {
            var l = File.ReadAllLines(File.Exists(configFile) ? configFile : Config("cofre")); int m;   // the first version was called Cofre
            if (l.Length > 0 && int.TryParse(l[0], out m) && MinuteChoices.Contains(m)) minutes = m;
            foreach (string x in l.Skip(1).Where(x => x.Trim() != ""))
            {
                var a = Regex.Match(x, "^([a-z]+)=(.+)$");
                if (a.Success) options[NewName(a.Groups[1].Value)] = NewName(a.Groups[2].Value); else if (!vaults.Contains(x, StringComparer.OrdinalIgnoreCase)) vaults.Add(x);
            }
        }
        catch (IOException) { }
    }
    void Save()
    {
        if (!installed) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(configFile)); File.WriteAllLines(configFile, new[] { minutes.ToString() }.Concat(options.Select(x => x.Key + "=" + x.Value)).Concat(vaults)); }
        catch (Exception e) { Notify(T("Couldn't save the settings: {0}", e.Message), true); }
    }
    void Remember(string c) { if (!vaults.Contains(c, StringComparer.OrdinalIgnoreCase)) { vaults.Add(c); Save(); } }

    // ---------- look: light or dark from Windows (or as chosen); rustyfiles colours when its theme matches, otherwise the Windows ones ----------
    void ReadTheme(bool force = false)
    {
        const string personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        object tr = Registry.GetValue(personalize, "EnableTransparency", 1), lt = Registry.GetValue(personalize, "AppsUseLightTheme", 1);
        string seen = File.GetLastWriteTimeUtc(lookFile).Ticks + "|" + tr + "|" + lt + "|" + SystemParameters.HighContrast, j = "";
        if (!force && seen == seenTheme) return;
        if (File.Exists(lookFile)) try { j = File.ReadAllText(lookFile); } catch (IOException) { if (seenTheme != null && !force) return; }
        seenTheme = seen;
        if (!force && PickLanguage(j) != shownLanguage)
        {
            // The gear only shows on screens with nothing typed in: only those are rebuilt right away. On the others, try again later.
            if (gear.Visibility == Visibility.Visible && !busy) { ApplyLook(); if (letter != null) ShowOpen(); else ShowList(); return; }
            seenTheme = null;
        }
        // A fixed theme in rustyfiles is the default. If it is set to follow the system, read Windows, because the file only changes while rustyfiles is open.
        string themeName = Find(j, "theme"), wanted = Option("theme", "pc"); bool pinned = themeName != "" && Find(j, "theme_setting") != "system";
        bool light = wanted == "light" || wanted == "pc" && (pinned ? themeName == "light" : !(lt is int && (int)lt == 0)); dark = !light;
        bool black = themeName == "black" && dark; string colors = themeName != "" && light == (themeName == "light") ? j : WindowsColors(light);
        // The blur of Windows itself. Solid if rustyfiles, Windows, high contrast or the user asks for it.
        canGlass = !black && Find(j, "material") != "solid" && !SystemParameters.HighContrast && !(tr is int && (int)tr == 0) && WindowsBuild() >= 22621;
        glass = canGlass && IsOn("glass");
        Color background = light ? (win ? Color.FromRgb(0xF3, 0xF3, 0xF3) : Color.FromRgb(0xEC, 0xEC, 0xEE)) : black ? Colors.Black : win ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0x24, 0x24, 0x26);
        background = ReadColor(colors, "window", "#00000000", background);   // a rustyfiles theme folder can have another window colour
        Color accent = ReadColor(colors, "accent", light ? "#005FB8" : "#60CDFF", background);
        SetColor("Back", Alpha(background, !glass ? 1 : win ? .35 : .72)); SetColor("Menu", light ? Color.FromRgb(0xF6, 0xF6, 0xF7) : Color.FromRgb(0x33, 0x33, 0x36));
        SetColor("Text", ReadColor(colors, "text", light ? "#000000E4" : "#FFFFFFF0", background));
        SetColor("Text2", ReadColor(colors, "text_secondary", light ? "#000000A6" : "#FFFFFFB3", background));
        SetColor("Accent", accent); SetColor("OnAccent", ReadColor(colors, "accent_text", light ? "#FFFFFF" : "#000000E6", accent));
        SetColor("Danger", ReadColor(colors, "danger", light ? "#C42B1C" : "#FF99A4", background));
        Color white = Colors.White, ink = Colors.Black;
        SetColor("Card", light ? Alpha(white, .62) : Alpha(white, .055)); SetColor("Line", light ? Alpha(ink, .09) : Alpha(white, .09));
        SetColor("ButtonFill", light ? white : Alpha(white, .15)); SetColor("Outline", light ? Alpha(ink, .2) : Alpha(white, .14));
        SetColor("Box", light ? white : Alpha(ink, .28)); SetColor("BoxLine", light ? Alpha(ink, .48) : Alpha(white, .42));
        SetColor("Dimmed", light ? Alpha(ink, .16) : Alpha(white, .2)); SetColor("Shine", light ? Alpha(ink, .12) : Alpha(white, .22));
        SetColor("Hover", light ? Alpha(ink, .07) : Alpha(white, .1));
        SetColor("OnMetal", Color.FromRgb(0xF4, 0xF4, 0xF6));
        var metal = new LinearGradientBrush(Color.FromRgb(0x7A, 0x7A, 0x82), Color.FromRgb(0x46, 0x46, 0x4D), 90); metal.Freeze(); Resources["Metal"] = metal;
        string f = Find(j, "font"); FontFamily = new FontFamily((string.IsNullOrEmpty(f) ? "" : f + ", ") + "Segoe UI Variable Text, Segoe UI, Yu Gothic UI");
        double pc; double scale = double.TryParse(Find(j, "text_percent"), out pc) ? Math.Max(80, Math.Min(150, pc)) / 100 : 1;
        FontSize = win ? 14 : 13; Width = (win ? 480 : 440) * scale; content.LayoutTransform = new ScaleTransform(scale, scale);
        ApplyGlass();
    }
    void ApplyGlass()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
        int v = dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref v, 4);
        HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = glass ? Colors.Transparent : Colors.Black;
        int m = !glass ? 1 : win ? 2 : 3;   // Mica on Windows, acrylic on Mac
        DwmSetWindowAttribute(h, 38, ref m, 4);
    }
    // The Windows accent palette: 8 RGBA colours, from lightest to darkest.
    static string WindowsColors(bool light)
    {
        var p = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) as byte[]; int i = light ? 16 : 4; if (p == null || p.Length < 32) return "";
        return string.Format("\"accent\":\"#{0:X2}{1:X2}{2:X2}\",\"accent_text\":\"{3}\"", p[i], p[i + 1], p[i + 2], p[i] * .299 + p[i + 1] * .587 + p[i + 2] * .114 > 150 ? "#000000E6" : "#FFFFFF");
    }
    static int WindowsBuild() { int n; return int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out n) ? n : 0; }
    void SetColor(string k, Color c) { var b = new SolidColorBrush(c); b.Freeze(); Resources[k] = b; }
    static Color Alpha(Color c, double a) { return Color.FromArgb((byte)(255 * a), c.R, c.G, c.B); }
    static string Find(string j, string k) { var m = Regex.Match(j, "\"" + k + "\"\\s*:\\s*\"?([^\",}]*)"); return m.Success ? m.Groups[1].Value.Trim() : ""; }
    static Color ReadColor(string j, string k, string fallback, Color behind)
    {
        string h = Find(j, k); if (!Regex.IsMatch(h, "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")) h = fallback;
        Func<int, double> b = i => Convert.ToInt32(h.Substring(i, 2), 16); double a = h.Length == 9 ? b(7) / 255 : 1;
        return Color.FromRgb((byte)(b(1) * a + behind.R * (1 - a)), (byte)(b(3) * a + behind.G * (1 - a)), (byte)(b(5) * a + behind.B * (1 - a)));
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint size, tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput e);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);

    // What differs between the styles: marker, Mac, Windows. The rest of the XAML is the same.
    static readonly string[] StyleParts =
    {
        "AR", "10", "6", "AT", "3", "2", "AC", "Accent", "Text", "AO", ".6", "1", "R", "7", "4", "H", "30", "32", "P", "14,0", "16,0",
        "IH", "22", "20", "IK", "16", "12", "IM", "3", "4", "IF", "BoxLine", "Box", "IB", "White", "{DynamicResource Text2}",
        "BW", "32", "46", "BH", "28", "32", "BR", "6", "0", "HOVER", "Accent", "Hover", "ONHOVER", "OnAccent", "Text",
        "BOX", @"<ControlTemplate x:Key='box' TargetType='Control'><Grid><Border x:Name='ring' Style='{StaticResource ring}'/><Border Background='{DynamicResource Box}' BorderBrush='{DynamicResource BoxLine}' BorderThickness='1' CornerRadius='7' MinHeight='30' Padding='{TemplateBinding Padding}'><ScrollViewer x:Name='PART_ContentHost' Focusable='False' VerticalAlignment='Center'/></Border></Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='ring' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate>",
            @"<ControlTemplate x:Key='box' TargetType='Control'><Border Background='{DynamicResource Box}' BorderBrush='{DynamicResource Outline}' BorderThickness='1' CornerRadius='4' MinHeight='32'><Grid><Border x:Name='l' Height='1' VerticalAlignment='Bottom' CornerRadius='0,0,3,3' Background='{DynamicResource BoxLine}'/><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' Focusable='False' VerticalAlignment='Center'/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='l' Property='Height' Value='2'/><Setter TargetName='l' Property='Background' Value='{DynamicResource Accent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>",
        "MARK", @"<TextBlock x:Name='g' Text='&#xE73E;' Width='18' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' VerticalAlignment='Center' Visibility='Hidden'/>", @"<Border x:Name='g' Width='3' Height='16' Margin='0,0,9,0' CornerRadius='1.5' Background='{DynamicResource Accent}' Visibility='Hidden'/>",
        "ARROW", @"<Border HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,5,0' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource Accent}'><TextBlock Text='&#xEC8F;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' Foreground='{DynamicResource OnAccent}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>", @"<TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' Foreground='{DynamicResource Text2}' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>"
    };
    static string Build()
    {
        string x = StyleXaml; for (int i = 0; i < StyleParts.Length; i += 3) x = x.Replace("%" + StyleParts[i] + "%", StyleParts[i + (win ? 2 : 1)]); return x;
    }

    const string StyleXaml = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style x:Key='ring' TargetType='Border'><Setter Property='Margin' Value='-3'/><Setter Property='CornerRadius' Value='%AR%'/><Setter Property='BorderThickness' Value='%AT%'/><Setter Property='BorderBrush' Value='{DynamicResource %AC%}'/><Setter Property='Opacity' Value='%AO%'/><Setter Property='IsHitTestVisible' Value='False'/><Setter Property='Visibility' Value='Hidden'/></Style>
<Style TargetType='Button'><Setter Property='Background' Value='{DynamicResource ButtonFill}'/><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='BorderBrush' Value='{DynamicResource Outline}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid><Border x:Name='ring' Style='{StaticResource ring}'/><Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='%R%' Padding='%P%' Height='%H%'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></Grid>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.9'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.65'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Foreground' Value='{DynamicResource OnAccent}'/><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='FontWeight' Value='SemiBold'/></Style>
<Style x:Key='Light' TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid Width='20' Height='24' Background='Transparent'><Ellipse x:Name='e' Width='12' Height='12' Fill='{TemplateBinding Background}'/><TextBlock x:Name='g' Text='{TemplateBinding Content}' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='7' FontWeight='Bold' Foreground='#99000000' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/></Grid>
<ControlTemplate.Triggers><DataTrigger Binding='{Binding IsActive,RelativeSource={RelativeSource AncestorType=Window}}' Value='False'><Setter TargetName='e' Property='Fill' Value='{DynamicResource Dimmed}'/></DataTrigger><DataTrigger Binding='{Binding IsMouseOver,RelativeSource={RelativeSource AncestorType=StackPanel}}' Value='True'><Setter TargetName='g' Property='Visibility' Value='Visible'/><Setter TargetName='e' Property='Fill' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/></DataTrigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='e' Property='Opacity' Value='.7'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='e' Property='Fill' Value='{DynamicResource Dimmed}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
%BOX%
<Style TargetType='TextBox'><Setter Property='Template' Value='{StaticResource box}'/><Setter Property='Padding' Value='6,3'/><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='CaretBrush' Value='{DynamicResource Text}'/><Setter Property='SelectionBrush' Value='{DynamicResource Accent}'/></Style>
<Style TargetType='PasswordBox'><Setter Property='Template' Value='{StaticResource box}'/><Setter Property='Padding' Value='6,3'/><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='CaretBrush' Value='{DynamicResource Text}'/><Setter Property='SelectionBrush' Value='{DynamicResource Accent}'/></Style>
<Style TargetType='CheckBox'><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Grid Width='16' Height='16' Margin='3,6,8,6'><Border x:Name='ring' Style='{StaticResource ring}' CornerRadius='7'/><Border x:Name='b' CornerRadius='4' BorderThickness='1' Background='{DynamicResource Box}' BorderBrush='{DynamicResource BoxLine}'/><TextBlock x:Name='g' Text='&#xE73E;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' FontWeight='Bold' Foreground='{DynamicResource OnAccent}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/></Grid><ContentPresenter VerticalAlignment='Center'/></StackPanel>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='b' Property='BorderBrush' Value='Transparent'/><Setter TargetName='g' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Switch' TargetType='CheckBox'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid Width='40' Height='%IH%' Background='Transparent'><Border x:Name='ring' Style='{StaticResource ring}' CornerRadius='14'/><Border x:Name='b' CornerRadius='11' BorderThickness='1' Background='{DynamicResource %IF%}' BorderBrush='{DynamicResource BoxLine}'/><Ellipse x:Name='k' Width='%IK%' Height='%IK%' Margin='%IM%,0' HorizontalAlignment='Left' VerticalAlignment='Center' Fill='%IB%'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='b' Property='BorderBrush' Value='Transparent'/><Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='k' Property='Fill' Value='{DynamicResource OnAccent}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Bar' TargetType='Button'><Setter Property='FontFamily' Value='Segoe Fluent Icons, Segoe MDL2 Assets'/><Setter Property='FontSize' Value='10'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='BorderBrush' Value='{DynamicResource Hover}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='b' Width='%BW%' Height='%BH%' CornerRadius='%BR%' Background='Transparent' BorderThickness='2' BorderBrush='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{Binding BorderBrush,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.7'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource %AC%}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='BarClose' TargetType='Button' BasedOn='{StaticResource Bar}'><Setter Property='BorderBrush' Value='#C42B1C'/><Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='White'/></Trigger></Style.Triggers></Style>
<Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='b' Padding='6,5,16,5' CornerRadius='5' Background='Transparent'><DockPanel>%MARK%<ContentPresenter/></DockPanel></Border><ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='g' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource %HOVER%}'/><Setter Property='Foreground' Value='{DynamicResource %ONHOVER%}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBox'><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><Border x:Name='ring' Style='{StaticResource ring}'/>
<ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='{DynamicResource ButtonFill}' BorderBrush='{DynamicResource Outline}' BorderThickness='1' CornerRadius='%R%' Height='%H%'>%ARROW%</Border></ControlTemplate></ToggleButton.Template></ToggleButton>
<ContentPresenter IsHitTestVisible='False' Margin='11,0,32,0' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}'/>
<Popup IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' VerticalOffset='4'><Border Background='{DynamicResource Menu}' BorderBrush='{DynamicResource Outline}' BorderThickness='1' CornerRadius='8' Padding='5' MinWidth='{TemplateBinding ActualWidth}'><ItemsPresenter/></Border></Popup></Grid>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<ControlTemplate x:Key='spinner' TargetType='Control'><Grid RenderTransformOrigin='.5,.5'><Grid.RenderTransform><RotateTransform x:Name='r'/></Grid.RenderTransform><Ellipse Stroke='{DynamicResource Text2}' StrokeThickness='2' StrokeDashArray='11 8'/></Grid><ControlTemplate.Triggers><MultiDataTrigger><MultiDataTrigger.Conditions><Condition Binding='{Binding IsVisible,RelativeSource={RelativeSource Self}}' Value='True'/><Condition Binding='{Binding Source={x:Static SystemParameters.ClientAreaAnimation}}' Value='True'/></MultiDataTrigger.Conditions><MultiDataTrigger.EnterActions><BeginStoryboard x:Name='spin'><Storyboard><DoubleAnimation Storyboard.TargetName='r' Storyboard.TargetProperty='Angle' From='0' To='360' Duration='0:0:0.9' RepeatBehavior='Forever'/></Storyboard></BeginStoryboard></MultiDataTrigger.EnterActions><MultiDataTrigger.ExitActions><StopStoryboard BeginStoryboardName='spin'/></MultiDataTrigger.ExitActions></MultiDataTrigger></ControlTemplate.Triggers></ControlTemplate>
</ResourceDictionary>";
}
