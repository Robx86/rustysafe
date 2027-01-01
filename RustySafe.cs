// Rusty Safe: add-on do rustyfiles. Janela sem privilégios + ajudante elevado (o mesmo .exe) que só vive enquanto a janela existir.
// ponytail: um cofre aberto por vez; para vários, manter uma lista de Ajudante.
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
[assembly: AssemblyDescription(Instalacao.Marca)]
[assembly: AssemblyVersion("0.2.0.0")]

// ---------------- canal entre a janela e o ajudante: uma linha por mensagem, campos em base64 ----------------
static class Canal
{
    public static string Juntar(params string[] c) { return string.Join(" ", c.Select(x => "." + Convert.ToBase64String(Encoding.UTF8.GetBytes(x ?? "")))); }
    public static string[] Separar(string l) { return l.Split(' ').Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x.Substring(1)))).ToArray(); }
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h, out uint pid);
    public static string Exe { get { return Process.GetCurrentProcess().MainModule.FileName; } }

    // Lado elevado.
    public static int Servir(string nome, uint pai)
    {
        using (var p = new NamedPipeClientStream(".", nome, PipeDirection.InOut))
        {
            p.Connect(15000);
            uint pid;
            // Só obedece à janela que o iniciou, e só se ela for este mesmo programa.
            if (!GetNamedPipeServerProcessId(p.SafePipeHandle, out pid) || pid != pai) return 2;
            if (!string.Equals(Process.GetProcessById((int)pid).MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) return 3;
            var r = new StreamReader(p); var w = new StreamWriter(p) { AutoFlush = true };
            using (var m = new Motor())
            {
                try
                {
                    string l;
                    while ((l = r.ReadLine()) != null)
                    {
                        string resp;
                        try { resp = Atender(m, Separar(l), s => w.WriteLine(Juntar("passo", s))); }
                        catch (ErroCofre e) { resp = Juntar("erro", e.Message); }
                        catch (Exception e) { resp = Juntar("erro", "Erro inesperado: " + e.Message); }
                        w.WriteLine(resp);
                    }
                }
                catch (IOException) { }
                // A janela sumiu: tranca sem forçar e insiste, para não perder arquivos abertos.
                while (m.Aberto) { try { if (m.Trancar(false)) break; } catch { } Thread.Sleep(5000); }
            }
        }
        return 0;
    }

    static string Atender(Motor m, string[] c, Action<string> passo)
    {
        switch (c[0])
        {
            case "criar": { string k = m.Criar(c[1], int.Parse(c[2]), c[3], c[4], passo); return Juntar("ok", m.Letra, k); }
            case "abrir": m.Abrir(c[1], c[2], c[3] == "1", c[4]); return Juntar("ok", m.Letra);
            case "trancar": return m.Trancar(c[1] == "1", c.Length > 2 ? int.Parse(c[2]) : 15000) ? Juntar("ok") : Juntar("em uso");
            case "senha": m.TrocarSenha(c[1]); return Juntar("ok");
            case "chave": return Juntar("ok", m.Chave());
        }
        throw new ErroCofre("Pedido desconhecido.");
    }
}

// Lado da janela.
class Ajudante : IDisposable
{
    NamedPipeServerStream p; StreamReader r; StreamWriter w; Process proc;
    public bool Vivo { get { return proc != null && !proc.HasExited; } }

    public Ajudante()
    {
        string nome = "cofre-" + Guid.NewGuid().ToString("N");
        var sec = new PipeSecurity();
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        p = new NamedPipeServerStream(nome, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, sec);
        try
        {
            proc = Process.Start(new ProcessStartInfo(Canal.Exe, "--ajudante " + nome + " " + Process.GetCurrentProcess().Id) { UseShellExecute = true, Verb = "runas" });
            var ar = p.BeginWaitForConnection(null, null);
            if (!ar.AsyncWaitHandle.WaitOne(20000)) throw new ErroCofre(Idioma.T("O ajudante não respondeu."));
            p.EndWaitForConnection(ar);
            uint pid;
            if (!Canal.GetNamedPipeClientProcessId(p.SafePipeHandle, out pid) || pid != proc.Id) throw new ErroCofre(Idioma.T("Conexão inesperada recusada."));
            r = new StreamReader(p); w = new StreamWriter(p) { AutoFlush = true };
        }
        catch (Win32Exception e) { Dispose(); throw new ErroCofre(e.NativeErrorCode == 1223 ? Idioma.T("Sem a permissão do Windows o cofre não abre.") : e.Message); }
        catch { Dispose(); throw; }
    }

    public string[] Pedir(Action<string> passo, params string[] c)
    {
        lock (this)
        {
            try
            {
                w.WriteLine(Canal.Juntar(c));
                while (true)
                {
                    string l = r.ReadLine();
                    if (l == null) throw new IOException();
                    var x = Canal.Separar(l);
                    if (x[0] == "passo") { if (passo != null) passo(Idioma.Mensagem(x[1])); continue; }
                    if (x[0] == "erro") throw new ErroCofre(Idioma.Mensagem(x[1]));
                    return x;
                }
            }
            catch (IOException) { throw new ErroCofre(Idioma.T("O ajudante foi encerrado. O Windows trancou o cofre.")); }
        }
    }
    public void Dispose() { try { if (p != null) p.Dispose(); } catch { } }
}

static class Programa
{
    [STAThread]
    static int Main(string[] a)
    {
        if (a.Length == 3 && a[0] == "--ajudante") return Canal.Servir(a[1], uint.Parse(a[2]));
#if INSTALADOR
        if (a.Length == 2 && a[0] == "--instalar-maquina") return Instalacao.Instalar(a[1] == "1");
        var inst = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; new Janela().Show(); inst.Run(); return 0;
#else
        if (a.Length == 1 && a[0] == "--remover") return Instalacao.Remover();
        if (a.Length == 1 && a[0] == "--remover-maquina") return Instalacao.RemoverMaquina();
        // Estes nomes são os da época em que o programa se chamava Cofre: é por eles que o instalador fecha a versão antiga.
        bool novo;
        using (var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-mostrar"))
        using (var sair = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-sair"))
        using (var unico = new Mutex(true, @"Local\cofre-unico", out novo))
        {
            if (a.Contains("--uninstall"))
            {
                // Tranca e fecha a cópia aberta. Os cofres e a lista ficam: são do usuário.
                if (!novo) { sair.Set(); try { unico.WaitOne(100000); } catch (AbandonedMutexException) { } }
                return 0;
            }
            // A loja troca os arquivos sem fechar o programa: se a cópia aberta é de outra versão, pede o lugar dela.
            string versao = @"Local\rustysafe-" + Assembly.GetExecutingAssembly().GetName().Version; Mutex igual; EventWaitHandle troca;
            if (!novo && Mutex.TryOpenExisting(versao, out igual)) igual.Dispose();
            else if (!novo && EventWaitHandle.TryOpenExisting(@"Local\rustysafe-trocar", out troca)) using (troca) { troca.Set(); try { novo = unico.WaitOne(4000); } catch (AbandonedMutexException) { novo = true; } }
            if (!novo) { mostrar.Set(); return 0; }
            var minha = new Mutex(false, versao); var trocar = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\rustysafe-trocar");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var j = new Janela();
            ThreadPool.RegisterWaitForSingleObject(mostrar, (s, t) => j.Dispatcher.BeginInvoke((Action)j.Trazer), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(sair, (s, t) => j.Dispatcher.BeginInvoke((Action)j.Sair), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(trocar, (s, t) => j.Dispatcher.BeginInvoke((Action)j.Trocar), null, -1, false);
            j.Show(); app.Run();
            GC.KeepAlive(unico); GC.KeepAlive(minha);
            return 0;
        }
#endif
    }

    public static bool Aberto() { Mutex m; if (!Mutex.TryOpenExisting(@"Local\cofre-unico", out m)) return false; m.Dispose(); return true; }
    // Pede à cópia aberta que tranque e saia. Nunca encerra o processo à força.
    public static bool Fechar(int ms)
    {
        if (!Aberto()) return true;
        using (var sair = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\cofre-sair"))
        using (var unico = new Mutex(false, @"Local\cofre-unico"))
        {
            sair.Set(); bool livre; try { livre = unico.WaitOne(ms); } catch (AbandonedMutexException) { livre = true; }
            if (livre) unico.ReleaseMutex(); return livre;
        }
    }
}
