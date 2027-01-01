// Rusty Safe, an add-on for rustyfiles. A window without special rights plus an elevated helper (the same .exe) that lives only as long as the window.
// Limit: one open vault at a time. More would need a list of Helper objects.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

[assembly: AssemblyTitle("Rusty Safe")]
[assembly: AssemblyProduct("Rusty Safe")]
[assembly: AssemblyDescription(Setup.Signature)]
[assembly: AssemblyVersion("0.2.1.0")]

// ---------------- channel between the window and the helper: one line per message, fields in base64 ----------------
static class Channel
{
    public static string Pack(params string[] c) { return string.Join(" ", c.Select(x => "." + Convert.ToBase64String(Encoding.UTF8.GetBytes(x ?? "")))); }
    public static string[] Unpack(string l) { return l.Split(' ').Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x.Substring(1)))).ToArray(); }
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h, out uint pid);
    public static string Exe { get { return Process.GetCurrentProcess().MainModule.FileName; } }

    // Elevated side.
    public static int Serve(string name, uint parent)
    {
        using (var p = new NamedPipeClientStream(".", name, PipeDirection.InOut))
        {
            p.Connect(15000);
            uint pid;
            // Only obeys the window that started it, and only if that window is this same program.
            if (!GetNamedPipeServerProcessId(p.SafePipeHandle, out pid) || pid != parent) return 2;
            if (!string.Equals(Process.GetProcessById((int)pid).MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) return 3;
            var r = new StreamReader(p); var w = new StreamWriter(p) { AutoFlush = true };
            using (var m = new Engine())
            {
                try
                {
                    string l;
                    while ((l = r.ReadLine()) != null)
                    {
                        string reply;
                        try { reply = Reply(m, Unpack(l), s => w.WriteLine(Pack("progress", s))); }
                        catch (VaultException e) { reply = Pack("error", e.Message); }
                        catch (Exception e) { reply = Pack("error", "Unexpected error: " + e.Message); }
                        w.WriteLine(reply);
                    }
                }
                catch (IOException) { }
                // The window is gone: lock without forcing and keep trying, so open files are not lost.
                while (m.IsOpen) { try { if (m.Lock(false)) break; } catch { } Thread.Sleep(5000); }
            }
        }
        return 0;
    }

    static string Reply(Engine m, string[] c, Action<string> progress)
    {
        switch (c[0])
        {
            case "create": { string k = m.Create(c[1], int.Parse(c[2]), c[3], c[4], progress); return Pack("ok", m.Letter, k); }
            case "open": m.Open(c[1], c[2], c[3] == "1", c[4]); return Pack("ok", m.Letter);
            case "lock": return m.Lock(c[1] == "1", c.Length > 2 ? int.Parse(c[2]) : 15000) ? Pack("ok") : Pack("in use");
            case "password": m.ChangePassword(c[1]); return Pack("ok");
            case "key": return Pack("ok", m.RecoveryKey());
        }
        throw new VaultException("Unknown request.");
    }
}

// Window side.
class Helper : IDisposable
{
    NamedPipeServerStream p; StreamReader r; StreamWriter w; Process process;
    public bool Alive { get { return process != null && !process.HasExited; } }

    public Helper()
    {
        string name = "rustysafe-" + Guid.NewGuid().ToString("N");
        var sec = new PipeSecurity();
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        p = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, sec);
        try
        {
            process = Process.Start(new ProcessStartInfo(Channel.Exe, "--helper " + name + " " + Process.GetCurrentProcess().Id) { UseShellExecute = true, Verb = "runas" });
            var ar = p.BeginWaitForConnection(null, null);
            if (!ar.AsyncWaitHandle.WaitOne(20000)) throw new VaultException(Texts.T("The helper didn't respond."));
            p.EndWaitForConnection(ar);
            uint pid;
            if (!Channel.GetNamedPipeClientProcessId(p.SafePipeHandle, out pid) || pid != process.Id) throw new VaultException(Texts.T("Unexpected connection refused."));
            r = new StreamReader(p); w = new StreamWriter(p) { AutoFlush = true };
        }
        catch (Win32Exception e) { Dispose(); throw new VaultException(e.NativeErrorCode == 1223 ? Texts.T("The vault can't open without Windows permission.") : e.Message); }
        catch { Dispose(); throw; }
    }

    public string[] Request(Action<string> progress, params string[] c)
    {
        lock (this)
        {
            try
            {
                w.WriteLine(Channel.Pack(c));
                while (true)
                {
                    string l = r.ReadLine();
                    if (l == null) throw new IOException();
                    var x = Channel.Unpack(l);
                    if (x[0] == "progress") { if (progress != null) progress(Texts.Translate(x[1])); continue; }
                    if (x[0] == "error") throw new VaultException(Texts.Translate(x[1]));
                    return x;
                }
            }
            catch (IOException) { throw new VaultException(Texts.T("The helper was closed. Windows locked the vault.")); }
        }
    }
    public void Dispose() { try { if (p != null) p.Dispose(); } catch { } }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        if (a.Length == 3 && a[0] == "--helper") return Channel.Serve(a[1], uint.Parse(a[2]));
#if INSTALLER
        if (a.Length == 2 && a[0] == "--install-machine") return Setup.Install(a[1] == "1");
        var setupApp = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; new MainWindow().Show(); setupApp.Run(); return 0;
#else
        if (a.Length == 1 && a[0] == "--remove") return Setup.Uninstall();
        if (a.Length == 1 && a[0] == "--remove-machine") return Setup.UninstallElevated();
        // This program was first called Cofre. These names are from then, so the installer can close that version.
        bool first;
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-mostrar"))
        using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-sair"))
        using (var single = new Mutex(true, @"Local\cofre-unico", out first))
        {
            if (a.Contains("--uninstall"))
            {
                // Locks and closes the running copy. Vaults and the list stay, because they belong to the user.
                if (!first) { quit.Set(); try { single.WaitOne(100000); } catch (AbandonedMutexException) { } }
                return 0;
            }
            // The store replaces the files without closing the program. If the running copy is another version, ask it to give way.
            string version = @"Local\rustysafe-" + Assembly.GetExecutingAssembly().GetName().Version; Mutex same; EventWaitHandle other;
            if (!first && Mutex.TryOpenExisting(version, out same)) same.Dispose();
            else if (!first && EventWaitHandle.TryOpenExisting(@"Local\rustysafe-replace", out other)) using (other) { other.Set(); try { first = single.WaitOne(4000); } catch (AbandonedMutexException) { first = true; } }
            if (!first) { show.Set(); return 0; }
            var mine = new Mutex(false, version); var replace = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\rustysafe-replace");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var j = new MainWindow();
            ThreadPool.RegisterWaitForSingleObject(show, (s, t) => j.Dispatcher.BeginInvoke((Action)j.BringUp), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (s, t) => j.Dispatcher.BeginInvoke((Action)j.Quit), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(replace, (s, t) => j.Dispatcher.BeginInvoke((Action)j.GiveWay), null, -1, false);
            j.Show(); app.Run();
            GC.KeepAlive(single); GC.KeepAlive(mine);
            return 0;
        }
#endif
    }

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
}
