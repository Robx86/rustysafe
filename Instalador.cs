// Instalação e remoção. A janela roda sem privilégios; só a cópia para Arquivos de Programas roda elevada, e ela não aceita caminhos de fora.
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

static class Instalacao
{
    const string App = "Rusty Safe", Antigo = "Cofre", Chave = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + App + "-rustyfiles";
    public const string Marca = "BitLocker vault, community add-on for rustyfiles";   // reconhece um rustysafe.exe nosso; há outros programas com esse nome
    static string T(string pt, params object[] a) { return Idioma.T(pt, a); }
    static string Pasta(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    // Arquivos de Programas: só administrador grava. Importa porque o Rusty Safe pede permissão de administrador ao abrir.
    public static readonly string Dir = Path.Combine(Pasta(Environment.SpecialFolder.ProgramFiles), App), Destino = Path.Combine(Dir, "rustysafe.exe");
    static readonly string Iniciar = Path.Combine(Pasta(Environment.SpecialFolder.CommonPrograms), App + ".lnk"), Mesa = Path.Combine(Pasta(Environment.SpecialFolder.CommonDesktopDirectory), App + ".lnk");

    // Lado sem privilégios: fecha o Rusty Safe (trancando) e pede a permissão.
    public static void Pedir(string args)
    {
        if (!Programa.Fechar(25000)) throw new ErroCofre(T("O Rusty Safe está em uso e não deu para trancá-lo. Feche os arquivos dele e tente de novo."));
        int r;
        try { using (var p = Process.Start(new ProcessStartInfo(Canal.Exe, args) { UseShellExecute = true, Verb = "runas" })) { p.WaitForExit(); r = p.ExitCode; } }
        catch (Win32Exception e) { throw new ErroCofre(e.NativeErrorCode == 1223 ? T("Sem a permissão do Windows nada foi alterado.") : e.Message); }
        if (r == 2) throw new ErroCofre(T("O programa ainda está em uso. Feche o Rusty Safe e tente de novo."));
        if (r == 5) throw new ErroCofre(T("Já existe outro programa chamado Rusty Safe em {0}. Nada foi alterado.", Dir));
        if (r != 0) throw new ErroCofre(T("Não deu certo (código {0}).", r));
    }

    // Lado elevado.
    public static int Instalar(bool mesa)
    {
        byte[] dados;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("rustysafe.exe")) { if (s == null) return 3; using (var m = new MemoryStream()) { s.CopyTo(m); dados = m.ToArray(); } }
        if (File.Exists(Destino) && FileVersionInfo.GetVersionInfo(Destino).Comments != Marca) return 5;
        Directory.CreateDirectory(Dir);
        string novo = Destino + ".novo"; File.WriteAllBytes(novo, dados);
        using (var h = SHA256.Create()) if (!h.ComputeHash(dados).SequenceEqual(h.ComputeHash(File.ReadAllBytes(novo)))) { File.Delete(novo); return 4; }
        for (int i = 0; ; i++)   // o ajudante da versão anterior pode levar um instante para sair
        {
            try { File.Delete(Destino); File.Move(novo, Destino); break; }
            catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i == 20) { File.Delete(novo); return 2; } Thread.Sleep(500); }
        }
        mesa |= LimparCofre(); Atalho(Iniciar); if (mesa) Atalho(Mesa);
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = b.CreateSubKey(Chave))
        {
            k.SetValue("DisplayName", App); k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); k.SetValue("DisplayIcon", Destino);
            k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + Destino + "\" --remover");
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", dados.Length / 1024);
        }
        return 0;
    }
    // Tira a 0.2.0 instalada quando o programa ainda se chamava Cofre. Devolve se ela tinha atalho na área de trabalho.
    static bool LimparCofre()
    {
        string d = Path.Combine(Pasta(Environment.SpecialFolder.ProgramFiles), Antigo), x = Path.Combine(d, "cofre.exe"), m = Path.Combine(Pasta(Environment.SpecialFolder.CommonDesktopDirectory), Antigo + ".lnk");
        if (!File.Exists(x) || FileVersionInfo.GetVersionInfo(x).ProductName != "Cofre") return false;
        for (int i = 0; ; i++) try { File.Delete(x); break; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i == 20) return false; Thread.Sleep(500); }
        try { Directory.Delete(d); } catch (IOException) { }   // tem algo que não é nosso: fica
        bool tinha = File.Exists(m); File.Delete(m); File.Delete(Path.Combine(Pasta(Environment.SpecialFolder.CommonPrograms), Antigo + ".lnk"));
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) b.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Antigo, false);
        return tinha;
    }
    static void Atalho(string lnk)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
        object a = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        Action<string, object> por = (n, v) => a.GetType().InvokeMember(n, BindingFlags.SetProperty, null, a, new[] { v });
        por("TargetPath", Destino); por("WorkingDirectory", Dir); por("Description", T("Unidade protegida por senha"));
        a.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
    }

    // Chamado pelo Windows em "Aplicativos instalados". Cofres e ajustes são do usuário: ficam.
    public static int Remover()
    {
        try { Idioma.Usar(File.ReadAllLines(Janela.Config()).Where(x => x.StartsWith("idioma=")).Select(x => x.Substring(7)).FirstOrDefault()); } catch (IOException) { }
        if (MessageBox.Show(T("Remover o Rusty Safe deste PC?\n\nSeus cofres e a lista deles não são apagados. Para abri-los sem o programa, dê dois cliques no arquivo .vhdx e digite a senha."), App, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return 1;
        try { Pedir("--remover-maquina"); return 0; }
        catch (ErroCofre e) { MessageBox.Show(e.Message, App, MessageBoxButton.OK, MessageBoxImage.Warning); return 1; }
    }
    public static int RemoverMaquina()
    {
        if (!string.Equals(Canal.Exe, Destino, StringComparison.OrdinalIgnoreCase)) return 3;
        File.Delete(Iniciar); File.Delete(Mesa);
        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) b.DeleteSubKeyTree(Chave, false);
        // Um programa não apaga a si mesmo: o cmd do sistema espera ele sair. Só caminhos fixos entram no comando.
        string sis = Environment.SystemDirectory;
        Process.Start(new ProcessStartInfo(Path.Combine(sis, "cmd.exe"), "/d /s /c \"for /l %i in (1,1,20) do @if exist \"" + Destino + "\" (del /f /q \"" + Destino + "\" & \"" + Path.Combine(sis, "ping.exe") + "\" -n 2 127.0.0.1 >nul)& rmdir \"" + Dir + "\"\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = sis });
        return 0;
    }

    // A primeira versão se chamava Cofre e ficava na pasta do usuário, sem instalador.
    public static void LimparAntiga()
    {
        string d = Path.Combine(Pasta(Environment.SpecialFolder.LocalApplicationData), "Programs", Antigo), x = Path.Combine(d, "cofre.exe"); if (!File.Exists(x)) return;
        for (int i = 0; i < 10; i++) try { File.Delete(x); File.Delete(Path.Combine(Pasta(Environment.SpecialFolder.Programs), Antigo + ".lnk")); Directory.Delete(d); return; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(300); }
    }
}

#if INSTALADOR
partial class Janela
{
    bool mesa;
    void TelaInstalar(string foco)
    {
        bool ja = File.Exists(Instalacao.Destino), aberta = Programa.Aberto();
        var t = Tela(Cadeado, false, ja ? T("Atualizar o Rusty Safe") : T("Instalar o Rusty Safe"), T("Escolha o visual. Dá para mudar depois nas configurações."));
        Action<string> refazer = f => Dispatcher.BeginInvoke((Action)(() => { Aparencia(); TelaInstalar(f); }));
        var estilo = Escolha(T("Estilo da janela"), "estilo", new[] { "mac", "windows" }, new[] { "Mac", "Windows" }, () => refazer("estilo")); var idioma = Idiomas(() => refazer("idioma"));
        t.Children.Add(Grupo(Linha(T("Idioma"), null, idioma), Linha(T("Estilo"), null, estilo), Linha(T("Tema"), null, Escolha(T("Tema"), "tema", new[] { "pc", "claro", "escuro" }, new[] { Auto, T("Claro"), T("Escuro") }, () => LerTema(true)))));
        var c = new CheckBox { Content = T("Criar atalho na área de trabalho"), IsChecked = mesa, Margin = new Thickness(win ? 0 : 10, 10, 0, 0) }; c.Checked += (s, e) => mesa = true; c.Unchecked += (s, e) => mesa = false; t.Children.Add(c);
        t.Children.Add(Nota(T("Vai para {0}, onde só um administrador pode trocar o programa. O Windows vai pedir permissão. Seus cofres não são alterados.", Instalacao.Dir)));
        if (aberta) t.Children.Add(Nota(T("O Rusty Safe está aberto. Ele será trancado e fechado antes de continuar.")));
        if (((Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "") as string) ?? "").StartsWith("Core")) t.Children.Add(Nota(T("Este Windows é Home. Criar cofres exige a edição Pro, Enterprise ou Education.")));
        var ok = Padrao(Botao(ja ? T("Atualizar") : T("Instalar"), true, () => Rodar(T("Aguardando a permissão do Windows…"), p => { Instalacao.Pedir("--instalar-maquina " + (mesa ? "1" : "0")); Instalacao.LimparAntiga(); return new string[0]; }, r =>
        {
            // O Rusty Safe pode ter mudado a lista depois que esta janela abriu: relê e grava só o visual por cima.
            var visual = new[] { "idioma", "estilo", "tema" }.Where(op.ContainsKey).ToDictionary(k => k, k => op[k]);
            op.Clear(); cofres.Clear(); Carregar(); foreach (var v in visual) op[v.Key] = v.Value;
            instalado = true; Salvar(); TelaInstalado();
        })));
        Rodape(null, Voltar(T("Cancelar"), Close), ok);
        if (foco != null) (foco == "idioma" ? idioma : estilo).Focus(); else ok.Focus();
    }
    void TelaInstalado()
    {
        Tela(CadeadoAberto, true, T("Rusty Safe instalado"), T("Ele está no menu Iniciar. Para remover, use Aplicativos instalados, nas Configurações do Windows."));
        var a = Padrao(Botao(T("Abrir o Rusty Safe"), true, () => { Process.Start(new ProcessStartInfo(Instalacao.Destino) { UseShellExecute = true }); Close(); }));
        Rodape(null, Voltar(T("Fechar"), Close), a); a.Focus();
    }
}
#endif
