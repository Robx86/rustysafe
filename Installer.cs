// Setup and removal. Only in RustySafe-Setup.exe and the copy it installs, never in the one from the rustyfiles store.
// The window runs without special rights. Only the copy to Program Files runs elevated, and it takes no paths from outside.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

static class Setup
{
    const string App = "Rusty Safe", OldName = "Cofre", UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + App + "-rustyfiles";
    static string T(string text, params object[] a) { return Texts.T(text, a); }
    static string Folder(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    // Program Files: only an administrator can write there. That matters because Rusty Safe asks for administrator permission when it opens a vault.
    public static readonly string Dir = Path.Combine(Folder(Environment.SpecialFolder.ProgramFiles), App), Target = Path.Combine(Dir, "rustysafe.exe");
    static readonly string StartLink = Path.Combine(Folder(Environment.SpecialFolder.CommonPrograms), App + ".lnk"), DesktopLink = Path.Combine(Folder(Environment.SpecialFolder.CommonDesktopDirectory), App + ".lnk");

    public static bool IsOpen() { Mutex m; if (!Mutex.TryOpenExisting(@"Local\cofre-unico", out m)) return false; m.Dispose(); return true; }
    // Asks the running copy to lock and quit. Never kills the process.
    public static bool CloseRunning(int ms)
    {
        if (!IsOpen()) return true;
        using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-sair"))
        using (var single = new Mutex(false, @"Local\cofre-unico"))
        {
            quit.Set(); bool free; try { free = single.WaitOne(ms); } catch (AbandonedMutexException) { free = true; }
            if (free) single.ReleaseMutex(); return free;
        }
    }

    // Side without special rights: closes Rusty Safe (locking it) and asks for permission.
    public static void RunElevated(string args)
    {
        if (!CloseRunning(25000)) throw new VaultException(T("Rusty Safe is in use and couldn't be locked. Close its files and try again."));
        int r;
        try { using (var p = Process.Start(new ProcessStartInfo(Channel.Exe, args) { UseShellExecute = true, Verb = "runas" })) { p.WaitForExit(); r = p.ExitCode; } }
        catch (Win32Exception e) { throw new VaultException(e.NativeErrorCode == 1223 ? T("Without Windows permission, nothing was changed.") : e.Message); }
        if (r == 2) throw new VaultException(T("The program is still in use. Close Rusty Safe and try again."));
        if (r == 5) throw new VaultException(T("Another program called Rusty Safe already exists in {0}. Nothing was changed.", Dir));
        if (r != 0) throw new VaultException(T("It didn't work (code {0}).", r));
    }

    // Elevated side.
    public static int Install(bool desktop)
    {
        byte[] data;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("rustysafe.exe")) { if (s == null) return 3; using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); } }
        if (File.Exists(Target) && FileVersionInfo.GetVersionInfo(Target).Comments != Program.Signature) return 5;
        Directory.CreateDirectory(Dir);
        string newFile = Target + ".new"; File.WriteAllBytes(newFile, data);
        using (var h = SHA256.Create()) if (!h.ComputeHash(data).SequenceEqual(h.ComputeHash(File.ReadAllBytes(newFile)))) { File.Delete(newFile); return 4; }
        for (int i = 0; ; i++)   // the previous version's helper can take a moment to exit
        {
            try { File.Delete(Target); File.Move(newFile, Target); break; }
            catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i == 20) { File.Delete(newFile); return 2; } Thread.Sleep(500); }
        }
        desktop |= RemoveOldVersion(); CreateShortcut(StartLink); if (desktop) CreateShortcut(DesktopLink);
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = b.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", App); k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); k.SetValue("DisplayIcon", Target);
            k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + Target + "\" --remove");
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", data.Length / 1024);
        }
        return 0;
    }
    // Removes the 0.2.0 installed when the program was still called Cofre. Returns whether it had a desktop shortcut.
    static bool RemoveOldVersion()
    {
        string d = Path.Combine(Folder(Environment.SpecialFolder.ProgramFiles), OldName), x = Path.Combine(d, "cofre.exe"), m = Path.Combine(Folder(Environment.SpecialFolder.CommonDesktopDirectory), OldName + ".lnk");
        if (!File.Exists(x) || FileVersionInfo.GetVersionInfo(x).ProductName != "Cofre") return false;
        for (int i = 0; ; i++) try { File.Delete(x); break; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i == 20) return false; Thread.Sleep(500); }
        try { Directory.Delete(d); } catch (IOException) { }   // something in it is not ours: it stays
        bool had = File.Exists(m); File.Delete(m); File.Delete(Path.Combine(Folder(Environment.SpecialFolder.CommonPrograms), OldName + ".lnk"));
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) b.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + OldName, false);
        return had;
    }
    static void CreateShortcut(string lnk)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
        object a = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        Action<string, object> set = (n, v) => a.GetType().InvokeMember(n, BindingFlags.SetProperty, null, a, new[] { v });
        set("TargetPath", Target); set("WorkingDirectory", Dir); set("Description", T("Password-protected drive"));
        a.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }

    // Called by Windows from "Installed apps". Vaults and settings belong to the user, so they stay.
    public static int Uninstall()
    {
        try { Texts.Use(File.ReadAllLines(MainWindow.Config()).Where(x => x.StartsWith("language=")).Select(x => x.Substring(9)).FirstOrDefault()); } catch (IOException) { }
        if (MessageBox.Show(T("Remove Rusty Safe from this PC?\n\nYour vaults and their list are not deleted. To open them without the program, double-click the .vhdx file and enter the password."), App, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return 1;
        try { RunElevated("--remove-machine"); return 0; }
        catch (VaultException e) { MessageBox.Show(e.Message, App, MessageBoxButton.OK, MessageBoxImage.Warning); return 1; }
    }
    public static int UninstallElevated()
    {
        if (!string.Equals(Channel.Exe, Target, StringComparison.OrdinalIgnoreCase)) return 3;
        File.Delete(StartLink); File.Delete(DesktopLink);
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) b.DeleteSubKeyTree(UninstallKey, false);
        // A program cannot delete itself: the system's cmd waits for it to exit. Only fixed paths go into the command.
        string systemDir = Environment.SystemDirectory;
        Process.Start(new ProcessStartInfo(Path.Combine(systemDir, "cmd.exe"), "/d /s /c \"for /l %i in (1,1,20) do @if exist \"" + Target + "\" (del /f /q \"" + Target + "\" & \"" + Path.Combine(systemDir, "ping.exe") + "\" -n 2 127.0.0.1 >nul)& rmdir \"" + Dir + "\"\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = systemDir });
        return 0;
    }

    // The first version was called Cofre and lived in the user's folder, without an installer.
    public static void RemoveOldUserCopy()
    {
        string d = Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), "Programs", OldName), x = Path.Combine(d, "cofre.exe"); if (!File.Exists(x)) return;
        for (int i = 0; i < 10; i++) try { File.Delete(x); File.Delete(Path.Combine(Folder(Environment.SpecialFolder.Programs), OldName + ".lnk")); Directory.Delete(d); return; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(300); }
    }
}

#if INSTALLER
partial class MainWindow
{
    bool desktop;
    void ShowInstall(string focus)
    {
        bool update = File.Exists(Setup.Target), running = Setup.IsOpen();
        var t = NewScreen(LockIcon, false, update ? T("Update Rusty Safe") : T("Install Rusty Safe"), T("Choose the look. You can change it later in Settings."));
        Action<string> rebuild = f => Dispatcher.BeginInvoke((Action)(() => { ApplyLook(); ShowInstall(f); }));
        var style = OptionList(T("Window style"), "style", new[] { "mac", "windows" }, new[] { "Mac", "Windows" }, () => rebuild("style")); var language = LanguageList(() => rebuild("language"));
        t.Children.Add(Card(Row(T("Language"), null, language), Row(T("Style"), null, style), Row(T("Theme"), null, OptionList(T("Theme"), "theme", new[] { "pc", "light", "dark" }, new[] { Auto, T("Light"), T("Dark") }, () => ReadTheme(true)))));
        var c = new CheckBox { Content = T("Create a desktop shortcut"), IsChecked = desktop, Margin = new Thickness(win ? 0 : 10, 10, 0, 0) }; c.Checked += (s, e) => desktop = true; c.Unchecked += (s, e) => desktop = false; t.Children.Add(c);
        t.Children.Add(Note(T("It goes to {0}, where only an administrator can replace the program. Windows will ask for permission. Your vaults aren't changed.", Setup.Dir)));
        if (running) t.Children.Add(Note(T("Rusty Safe is open. It will be locked and closed first.")));
        if (((Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "") as string) ?? "").StartsWith("Core")) t.Children.Add(Note(T("This is Windows Home. Creating vaults requires Pro, Enterprise or Education.")));
        var ok = Default(NewButton(update ? T("Update") : T("Install"), true, () => RunTask(T("Waiting for Windows permission…"), p => { Setup.RunElevated("--install-machine " + (desktop ? "1" : "0")); Setup.RemoveOldUserCopy(); return new string[0]; }, r =>
        {
            // Rusty Safe may have changed the list after this window opened: read it again and write only the look on top.
            var visual = new[] { "language", "style", "theme" }.Where(options.ContainsKey).ToDictionary(k => k, k => options[k]);
            options.Clear(); vaults.Clear(); Load(); foreach (var v in visual) options[v.Key] = v.Value;
            installed = true; Save(); ShowInstalled();
        })));
        Footer(null, BackButton(T("Cancel"), Close), ok);
        if (focus != null) (focus == "language" ? language : style).Focus(); else ok.Focus();
    }
    void ShowInstalled()
    {
        NewScreen(UnlockIcon, true, T("Rusty Safe is installed"), T("It's in the Start menu. To remove it, use Installed apps in Windows Settings."));
        var a = Default(NewButton(T("Open Rusty Safe"), true, () => { Process.Start(new ProcessStartInfo(Setup.Target) { UseShellExecute = true }); Close(); }));
        Footer(null, BackButton(T("Close"), Close), a); a.Focus();
    }
}
#endif
