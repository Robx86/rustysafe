// Janela do Rusty Safe, em dois estilos: Mac (Ajustes do macOS) e Windows (Configurações do Windows 11). São aproximações, não material oficial.
// Raios no Mac: controles 7, grupos 10, ícone 15. No Windows: tudo 4. Um só destaque por vez.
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

partial class Janela : Window
{
    const string Cadeado = "\uE72E", CadeadoAberto = "\uE785", ChaveIc = "\uE8D7", Engrenagem = "\uE713";
    readonly string arqConfig, arqLook; string temaVisto, lingua; static bool win;
    int minutos = 15; List<string> cofres = new List<string>(); readonly Dictionary<string, string> op = new Dictionary<string, string>();
    Ajudante aj; string aberto, letra; bool ocupado, sair, trancarJa, avisou, lembrou, escuro = true, vidro, podeVidro, instalado;   // instalado: só então os ajustes vão para o disco
    readonly Border corpo = new Border(), rodape = new Border { Margin = new Thickness(0, 18, 0, 0) };
    readonly StackPanel tudo = new StackPanel(); readonly DockPanel fora = new DockPanel(); Button engrenagem;
    readonly WindowChrome moldura = new WindowChrome { GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false };
    readonly TextBlock aviso = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    readonly Control roda = new Control { Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    readonly DockPanel linhaAviso = new DockPanel { Margin = new Thickness(2, 14, 2, 0), Visibility = Visibility.Collapsed };
    readonly WF.NotifyIcon bandeja = new WF.NotifyIcon();
    readonly DispatcherTimer relogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
    readonly DispatcherTimer tema = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

    public static string Config(string pasta = "rustysafe") { return Path.Combine(Environment.GetEnvironmentVariable("RUSTYFILES_CONFIG_DIR") ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), pasta, "config.txt"); }
    public Janela()
    {
        arqConfig = Config();
        arqLook = Environment.GetEnvironmentVariable("RUSTYFILES_LOOK");
        if (string.IsNullOrEmpty(arqLook)) { var d = Directory.GetParent(Canal.Exe).Parent; if (d != null && d.Parent != null) arqLook = Path.Combine(d.Parent.FullName, "look.json"); }
        if (arqLook == null || !File.Exists(arqLook)) arqLook = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"rustyfiles-addons\look.json");
        Carregar();

#if !INSTALADOR
        instalado = true;
#endif
        SizeToContent = SizeToContent.Height; MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Fundo"); SetResourceReference(ForegroundProperty, "Texto");
        WindowChrome.SetWindowChrome(this, moldura);

        roda.SetResourceReference(Control.TemplateProperty, "roda");
        AutomationProperties.SetAutomationId(aviso, "aviso"); AutomationProperties.SetLiveSetting(aviso, AutomationLiveSetting.Assertive);
        DockPanel.SetDock(roda, Dock.Left); linhaAviso.Children.Add(roda); linhaAviso.Children.Add(aviso);
        tudo.Children.Add(corpo); tudo.Children.Add(linhaAviso); tudo.Children.Add(rodape);
        fora.Children.Add(new ScrollViewer { Content = tudo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        Content = fora;
        Aparencia();
        tema.Tick += (s, e) => LerTema();
        IsVisibleChanged += (s, e) => { if (IsVisible) { LerTema(); tema.Start(); } else tema.Stop(); };
        SourceInitialized += (s, e) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, -16, GetWindowLong(h, -16) & ~0x80000);   // sem os botões do Windows por baixo do vidro
            int r = 2; DwmSetWindowAttribute(h, 33, ref r, 4);          // cantos arredondados
            Vidro(); InvalidateMeasure();
        };

        bandeja.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Canal.Exe);
        bandeja.DoubleClick += (s, e) => Trazer();

        relogio.Tick += (s, e) => Vigiar();
        SystemEvents.SessionSwitch += (s, e) => Dispatcher.BeginInvoke((Action)(() =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock) { if (Sim("bloqueio")) { trancarJa = true; Vigiar(); } }
            else if (e.Reason == SessionSwitchReason.SessionUnlock) trancarJa = false;
        }));
        // Aqui não dá para ser assíncrono: o Windows só espera enquanto o aviso não retorna (cerca de 2 s na suspensão, 5 s ao desligar).
        SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) TrancarJa(1800); };
        Application.Current.SessionEnding += (s, e) => TrancarJa(4000);   // o de SystemEvents chega depois de o WPF já ter fechado a janela
        Closing += (s, e) =>
        {
            if (sair) return;
            if (ocupado) { e.Cancel = true; return; }
            if (letra != null && Op("fechar", "manter") == "trancar") { e.Cancel = true; Dispatcher.BeginInvoke((Action)Sair); return; }
            if (letra != null) { e.Cancel = true; Hide(); if (lembrou) return; lembrou = true; bandeja.ShowBalloonTip(4000, T("O cofre continua aberto"), T("Use o ícone ao lado do relógio para trancar."), WF.ToolTipIcon.Info); }
        };
        Closed += (s, e) => { bandeja.Dispose(); if (aj != null) aj.Dispose(); Application.Current.Shutdown(); };
#if INSTALADOR
        TelaInstalar(null);
#else
        TelaLista();
#endif
    }

    // ---------- telas ----------
    void TelaLista()
    {
        var t = Tela(Cadeado, false, T("Cofres"), cofres.Count == 0 ? T("Uma unidade protegida por senha para os arquivos que ninguém mais deve ver.") : T("Escolha um cofre para abrir."));
        if (cofres.Count > 0) t.Children.Add(Grupo(cofres.ToList().Select(cam =>
        {
            bool existe = File.Exists(cam);
            var b = Botao(existe ? T("Abrir") : T("Tirar da lista"), false, () => { if (existe) TelaAbrir(cam, false); else { cofres.Remove(cam); Salvar(); TelaLista(); } });
            return Linha(Nome(cam), existe ? Path.GetDirectoryName(cam) : T("Arquivo não encontrado"), b);
        }).ToArray()));
        Rodape(cofres.Count > 0 ? Existente(T("Adicionar um cofre existente")) : null, Botao(T("Criar cofre"), true, TelaCriar));
        engrenagem.Visibility = Visibility.Visible;
    }

    // Sem cofre na lista, esta opção só aparece na tela de criação: serve a quem trouxe o arquivo de outro PC.
    Button Existente(string texto)
    {
        return Botao(texto, false, () =>
        {
            var d = new OpenFileDialog { Filter = T("Cofre (*.vhdx)") + "|*.vhdx" };
            if (d.ShowDialog(this) == true) { Lembrar(d.FileName); TelaLista(); }
        });
    }

    void TelaCriar()
    {
        var t = Tela(Cadeado, false, T("Criar cofre"), null);
        var nome = Campo(T("Nome"), "nome"); nome.Text = T("Meu cofre");
        string pasta = Pasta();
        var tam = Lista(T("Tamanho máximo"), "tamanho", new[] { 1, 2, 5, 10, 25, 50, 100, 250, 0 }, g => g == 0 ? T("Personalizado…") : g + " GB", 5);
        var quanto = Campo(T("Tamanho personalizado, em números"), "tamanhoValor"); quanto.Text = "500"; quanto.Width = 90;
        var un = Lista(T("Unidade do tamanho"), "unidade", new[] { 1, 1024 }, u => u == 1 ? "MB" : "GB", 1); un.MinWidth = 78; un.Margin = new Thickness(8, 0, 0, 0);
        var par = new StackPanel { Orientation = Orientation.Horizontal }; par.Children.Add(quanto); par.Children.Add(un);
        var extra = Grupo(Linha(T("Quanto?"), T("Mínimo de 128 MB"), par)); extra.Visibility = Visibility.Collapsed;
        tam.SelectionChanged += (s, e) => { bool p = Valor(tam) == 0; extra.Visibility = p ? Visibility.Visible : Visibility.Collapsed; if (p) Dispatcher.BeginInvoke((Action)(() => { quanto.Focus(); quanto.SelectAll(); }), DispatcherPriority.Input); };
        t.Children.Add(Grupo(Linha(T("Nome"), null, nome), Linha(T("Tamanho máximo"), null, tam)));
        t.Children.Add(extra);
        t.Children.Add(Nota(T("O arquivo cresce conforme o uso. Não dá para aumentar o máximo depois.")));
        var s1 = Senha(T("Senha (mínimo de 8 caracteres)"), "senha"); var s2 = Senha(T("Repita a senha"), "senha2");
        t.Children.Add(Grupo(Linha(T("Senha"), null, s1), Linha(T("Repita a senha"), null, s2)));
        t.Children.Add(Nota(T("Use pelo menos 8 caracteres.")));
        Rodape(cofres.Count == 0 ? Existente(T("Já tenho um cofre")) : null, Voltar(T("Voltar"), TelaLista), Padrao(Botao(T("Criar"), true, () =>
        {
            string n = nome.Text.Trim(); int mb = Valor(tam) == 0 ? Megas(quanto.Text, Valor(un)) : Valor(tam) * 1024;
            if (n == "" || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || n.EndsWith(".")) { Avisar(T("Escolha um nome sem símbolos como / : * ?"), true); return; }
            if (mb == 0) { Avisar(T("Digite o tamanho em números, como 500 MB ou 1,5 GB."), true); quanto.Focus(); return; }
            if (mb < 128) { Avisar(T("O tamanho mínimo é 128 MB."), true); quanto.Focus(); return; }
            if (s1.Password.Length < 8) { Avisar(T("A senha precisa ter pelo menos 8 caracteres."), true); return; }
            if (s1.Password != s2.Password) { Avisar(T("As duas senhas estão diferentes."), true); return; }
            string cam = Path.Combine(pasta, n + ".vhdx"), senha = s1.Password;
            if (File.Exists(cam)) { Avisar(T("Já existe um cofre com esse nome."), true); return; }
            try
            {
                if (new DriveInfo(pasta.Substring(0, 1)).AvailableFreeSpace < ((long)mb << 20)) { Avisar(T("O disco não tem espaço livre para esse tamanho."), true); return; }
                Directory.CreateDirectory(pasta);
            }
            catch (Exception e) { Avisar(T("Não consegui usar a pasta {0}: {1}", pasta, e.Message), true); return; }
            Rodar(T("Aguardando a permissão do Windows…"), passo => { Garantir(); return aj.Pedir(passo, "criar", cam, mb.ToString(), senha, Letras()); },
                r => { Lembrar(cam); Abriu(cam, r[1]); TelaChave(r[2], true); });
        })));
        s1.Focus();
    }

    void TelaAbrir(string cam, bool rec)
    {
        var t = Tela(rec ? ChaveIc : Cadeado, false, Nome(cam), rec ? T("Digite os 48 números da chave de recuperação.") : T("Digite a senha para abrir."));
        PasswordBox s = null; TextBox k = null; Control campo;
        if (rec) campo = k = Campo(T("Chave de recuperação"), "chave"); else campo = s = Senha(T("Senha"), "senha");
        campo.Width = rec || win ? double.NaN : 260; campo.Margin = new Thickness(0, 14, 0, 0); t.Children.Add(campo);
        Rodape(Botao(rec ? T("Usar a senha") : T("Esqueci a senha"), false, () => TelaAbrir(cam, !rec)), Voltar(T("Voltar"), TelaLista), Padrao(Botao(T("Abrir"), true, () =>
        {
            string seg = rec ? k.Text : s.Password;
            if (rec)
            {
                string d = Regex.Replace(seg, @"\D", "");
                if (d.Length != 48) { Avisar(T("A chave tem 48 números. Você digitou {0}.", d.Length), true); return; }
                seg = string.Join("-", Enumerable.Range(0, 8).Select(i => d.Substring(i * 6, 6)));
            }
            if (seg == "") { Avisar(T("Digite a senha."), true); return; }
            Rodar(T("Abrindo… O Windows pode pedir permissão."), passo => { Garantir(); return aj.Pedir(passo, "abrir", cam, seg, rec ? "1" : "0", Letras()); },
                r => { Abriu(cam, r[1]); if (rec) TelaSenha(T("Agora crie uma senha nova, já que a antiga foi esquecida.")); else { TelaAberto(); if (Sim("explorar")) Explorar(); } },
                () => { Tremer(campo); campo.Focus(); if (s != null) s.SelectAll(); });
        })));
        campo.Focus();
    }

    void TelaAberto()
    {
        var t = Tela(CadeadoAberto, true, Nome(aberto), T("Aberto na unidade {0}. Tudo o que você guardar nela fica protegido.", letra.Substring(0, 1)));
        t.Children.Add(Grupo(Linha(T("Trancar sem uso do PC após"), null, Tempo())));
        t.Children.Add(Nota(Sim("bloqueio") ? T("Também tranca ao bloquear a tela ou suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.") : T("Também tranca ao suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.")));
        t.Children.Add(Grupo(
            Linha(T("Senha"), null, Botao(T("Trocar"), false, () => TelaSenha(null), T("Trocar a senha"))),
            Linha(T("Chave de recuperação"), null, Botao(T("Ver"), false, () => Rodar(T("Lendo a chave…"), p => aj.Pedir(p, "chave"), r => TelaChave(r[1], false)), T("Ver a chave de recuperação")))));
        Rodape(null, Botao(T("Abrir a pasta"), false, Explorar), Botao(T("Trancar agora"), true, () => Trancar(false, null)));
        engrenagem.Visibility = Visibility.Visible;
    }

    void TelaSenha(string porque)
    {
        var t = Tela(ChaveIc, false, T("Senha nova"), porque);
        var s1 = Senha(T("Senha nova (mínimo de 8 caracteres)"), "senha"); var s2 = Senha(T("Repita a senha"), "senha2");
        t.Children.Add(Grupo(Linha(T("Senha nova"), null, s1), Linha(T("Repita a senha"), null, s2)));
        t.Children.Add(Nota(T("Use pelo menos 8 caracteres.")));
        Rodape(null, Voltar(T("Agora não"), TelaAberto), Padrao(Botao(T("Salvar a senha"), true, () =>
        {
            if (s1.Password.Length < 8) { Avisar(T("A senha precisa ter pelo menos 8 caracteres."), true); return; }
            if (s1.Password != s2.Password) { Avisar(T("As duas senhas estão diferentes."), true); return; }
            string n = s1.Password;
            Rodar(T("Salvando…"), p => aj.Pedir(p, "senha", n), r => { TelaAberto(); Avisar(T("Senha trocada."), false); });
        })));
        s1.Focus();
    }

    void TelaChave(string chave, bool nova)
    {
        var t = Tela(ChaveIc, false, T("Chave de recuperação"), T("Se você esquecer a senha, só esta chave abre o cofre. Sem as duas, os arquivos se perdem para sempre."));
        var k = Campo(T("Chave de recuperação"), "chave"); k.Text = chave.Substring(0, 27) + "\n" + chave.Substring(28);
        k.IsReadOnly = true; k.AcceptsReturn = true; k.FontFamily = new FontFamily("Consolas"); k.FontSize = 17; k.TextAlignment = TextAlignment.Center;
        k.Width = double.NaN; k.Padding = new Thickness(8, 12, 8, 12); k.Margin = new Thickness(0, 14, 0, 10); t.Children.Add(k);
        var acoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = win ? HorizontalAlignment.Left : HorizontalAlignment.Center };
        acoes.Children.Add(Botao(T("Salvar em um arquivo"), false, () =>
        {
            var d = new SaveFileDialog { Filter = T("Texto (*.txt)") + "|*.txt", FileName = T("Chave do cofre {0}", Nome(aberto)) + ".txt" };
            if (d.ShowDialog(this) != true) return;
            if (letra != null && d.FileName.StartsWith(letra, StringComparison.OrdinalIgnoreCase)) { Avisar(T("Guarde a chave fora do cofre, senão ela fica trancada junto."), true); return; }
            try { File.WriteAllText(d.FileName, T("Arquivo do cofre") + ": " + aberto + "\r\n" + T("Chave de recuperação") + ": " + chave + "\r\n"); Avisar(T("Chave salva. De preferência, mova o arquivo para um pendrive."), false); }
            catch (Exception e) { Avisar(e.Message, true); }
        }));
        var cp = Botao(T("Copiar"), false, () => { try { Clipboard.SetText(chave); Avisar(T("Chave copiada. Cole em um lugar seguro."), false); } catch { Avisar(T("Não consegui copiar. Tente de novo."), true); } });
        cp.Margin = new Thickness(8, 0, 0, 0); acoes.Children.Add(cp); t.Children.Add(acoes);
        var seguir = Padrao(Botao(T("Continuar"), true, () => { if (letra == null) TelaLista(); else { TelaAberto(); if (nova && Sim("explorar")) Explorar(); } }));
        CheckBox ok = null;
        if (nova)
        {
            ok = new CheckBox { Content = T("Guardei a chave fora do cofre") }; seguir.IsEnabled = false;
            ok.Checked += (s, e) => seguir.IsEnabled = true; ok.Unchecked += (s, e) => seguir.IsEnabled = false;
        }
        Rodape(ok, seguir);
    }

    void TelaConfig() { TelaConfig(null); }
    void TelaConfig(string foco)
    {
        var t = Tela(Engrenagem, false, T("Configurações"), null);
        Action<string> refazer = f => Dispatcher.BeginInvoke((Action)(() => { Aparencia(); TelaConfig(f); }));
        var estilo = Escolha(T("Estilo da janela"), "estilo", new[] { "mac", "windows" }, new[] { "Mac", "Windows" }, () => refazer("estilo")); var idioma = Idiomas(() => refazer("idioma"));
        t.Children.Add(Secao(T("Aparência")));
        var tr = Interruptor(T("Transparência"), "vidro", () => LerTema(true)); if (!podeVidro) { tr.IsEnabled = false; tr.IsChecked = false; }
        t.Children.Add(Grupo(
            Linha(T("Idioma"), null, idioma),
            Linha(T("Estilo"), null, estilo),
            Linha(T("Tema"), null, Escolha(T("Tema"), "tema", new[] { "pc", "claro", "escuro" }, new[] { Auto, T("Claro"), T("Escuro") }, () => LerTema(true))),
            Linha(T("Transparência"), podeVidro ? null : T("Desligada no Windows ou no rustyfiles"), tr)));
        t.Children.Add(Secao(T("Segurança")));
        t.Children.Add(Grupo(
            Linha(T("Trancar sem uso do PC após"), null, Tempo()),
            Linha(T("Trancar ao bloquear a tela"), null, Interruptor(T("Trancar ao bloquear a tela"), "bloqueio", null)),
            Linha(T("Ao fechar com o cofre aberto"), null, Escolha(T("Ao fechar com o cofre aberto"), "fechar", new[] { "manter", "trancar" }, new[] { T("Manter aberto"), T("Trancar e sair") }, null))));
        t.Children.Add(Secao(T("Uso")));
        t.Children.Add(Grupo(
            Linha(T("Mostrar a pasta ao abrir o cofre"), null, Interruptor(T("Mostrar a pasta ao abrir o cofre"), "explorar", null)),
            Linha(T("Pasta dos cofres novos"), Pasta(), Botao(T("Mudar"), false, MudarPasta, T("Mudar a pasta dos cofres novos")))));
        var ok = Padrao(Botao(T("Concluído"), true, () => { if (letra != null) TelaAberto(); else TelaLista(); })); ok.IsCancel = true;
        Rodape(Botao(T("Restaurar padrão"), false, () => { op.Clear(); minutos = 15; Salvar(); refazer("estilo"); }), ok);
        if (foco != null) (foco == "idioma" ? idioma : estilo).Focus(); else ok.Focus();
    }
    void MudarPasta()
    {
        using (var d = new WF.FolderBrowserDialog { Description = T("Onde guardar os cofres novos. Os que já existem não mudam de lugar."), SelectedPath = Pasta() })
        {
            if (d.ShowDialog() != WF.DialogResult.OK) return;
            string erro = PastaRuim(d.SelectedPath);
            if (erro != null) { Avisar(erro, true); return; }
            Mudar("pasta", d.SelectedPath); TelaConfig();
        }
    }
    string PastaRuim(string p)
    {
        if (!Regex.IsMatch(p, @"^[A-Za-z]:\\")) return T("Escolha uma pasta em um disco deste PC.");
        if (letra != null && p.StartsWith(letra, StringComparison.OrdinalIgnoreCase)) return T("Escolha uma pasta fora do cofre.");
        try { var u = new DriveInfo(p.Substring(0, 1)); if (u.DriveType == DriveType.Network || u.DriveFormat != "NTFS" && u.DriveFormat != "ReFS") return T("Escolha uma pasta em um disco NTFS deste PC."); }
        catch (Exception e) { return e.Message; }
        return null;
    }

    // ---------- ações ----------
    void Garantir() { if (aj == null || !aj.Vivo) aj = new Ajudante(); }
    static string Letras() { return string.Concat(DriveInfo.GetDrives().Select(d => d.Name[0])); }
    static string Nome(string c) { return Path.GetFileNameWithoutExtension(c ?? ""); }
    void Explorar() { try { if (letra != null) Process.Start("explorer.exe", letra); } catch { } }
    void Abriu(string cam, string l) { aberto = cam; letra = l; trancarJa = avisou = lembrou = false; bandeja.Visible = true; relogio.Start(); }
    // O ajudante continua vivo enquanto a janela existir, para o Windows pedir permissão uma vez só. Janela escondida sem cofre aberto: encerra tudo.
    void Fechou(string msg)
    {
        letra = null; bandeja.Visible = false; relogio.Stop();
        if (!IsVisible) { sair = true; Close(); return; }
        TelaLista(); if (msg != null) Avisar(msg, false);
    }

    void Trancar(bool forcar, Action depois)
    {
        if (letra == null || ocupado) return;
        Rodar(T("Trancando…"), p => aj.Pedir(p, "trancar", forcar ? "1" : "0"), r =>
        {
            if (r[0] == "ok") { Fechou(T("Cofre trancado.")); if (depois != null) depois(); return; }
            TelaAberto(); Avisar(T("Há arquivos do cofre abertos em outro programa. Feche-os e tranque de novo."), true);
            Rodape(Botao(T("Trancar mesmo assim"), false, () => Trancar(true, depois), null, T("O que não foi salvo nesses arquivos se perde.")),
                Botao(T("Abrir a pasta"), false, Explorar), Botao(T("Trancar agora"), true, () => Trancar(false, depois)));
            ((StackPanel)corpo.Child).Children.Add(Nota(T("Trancar mesmo assim perde o que não foi salvo nesses arquivos.")));
            if (!avisou) { avisou = true; if (!IsActive) bandeja.ShowBalloonTip(6000, T("O cofre ainda está aberto"), T("Feche os arquivos dele para poder trancar."), WF.ToolTipIcon.Warning); }
        });
    }

    // Tranca sem forçar e segura o Windows até terminar ou estourar o prazo.
    // Com arquivo em uso, o motor grava tudo no disco e o cofre continua aberto.
    void TrancarJa(int prazo)
    {
        var a = aj; if (letra == null || a == null) return;
        bool ok = false;
        var t = Task.Factory.StartNew(() => { try { ok = a.Pedir(null, "trancar", "0", (prazo * 2 / 3).ToString())[0] == "ok"; } catch { } });
        t.Wait(prazo);
        t.ContinueWith(x => Dispatcher.BeginInvoke((Action)(() => { if (ok && letra != null) Fechou(T("Cofre trancado.")); })));
    }

    void Vigiar()
    {
        if (letra == null || ocupado) return;
        if (!aj.Vivo) { Fechou(T("O cofre foi trancado porque o ajudante parou.")); return; }
        var u = new Entrada { tam = 8 }; GetLastInputInfo(ref u);
        if (trancarJa || minutos > 0 && unchecked((uint)Environment.TickCount - u.quando) >= (uint)minutos * 60000) Trancar(false, null); else avisou = false;
    }

    public void Sair() { if (letra == null) { sair = true; Close(); } else { Trazer(); Trancar(false, () => { sair = true; Close(); }); } }
    // Uma versão mais nova foi aberta: sem cofre aberto, dá lugar a ela.
    public void Trocar() { if (letra == null && !ocupado) { sair = true; Close(); } else Trazer(); }
    public void Trazer() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

    void Rodar(string msg, Func<Action<string>, string[]> f, Action<string[]> ok, Action falhou = null)
    {
        if (ocupado) return;
        Ocupar(true); Avisar(msg, false);
        Action<string> passo = s => Dispatcher.BeginInvoke((Action)(() => { if (ocupado) Avisar(s, false); }));
        Task.Factory.StartNew(() => f(passo)).ContinueWith(t =>
        {
            Ocupar(false); Avisar("", false);
            if (t.Exception == null) { ok(t.Result); return; }
            string m = t.Exception.GetBaseException().Message;
            if (letra != null && !aj.Vivo) { Fechou(m); return; }
            Avisar(m, true); if (falhou != null) falhou();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    void Ocupar(bool v) { ocupado = v; corpo.IsEnabled = rodape.IsEnabled = engrenagem.IsEnabled = !v; roda.Visibility = v ? Visibility.Visible : Visibility.Collapsed; }
    void Avisar(string m, bool erro)
    {
        aviso.Text = m; linhaAviso.Visibility = m == "" ? Visibility.Collapsed : Visibility.Visible;
        aviso.SetResourceReference(TextBlock.ForegroundProperty, erro ? "Perigo" : "Texto2");
    }

    // ---------- movimento: só para mostrar troca de tela e senha recusada; respeita o ajuste do Windows ----------
    static void Tremer(UIElement x)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var tr = new TranslateTransform(); x.RenderTransform = tr; var a = new DoubleAnimationUsingKeyFrames();
        int i = 0; foreach (double d in new[] { 0.0, -9, 8, -6, 5, -2, 0 }) a.KeyFrames.Add(new EasingDoubleKeyFrame(d, TimeSpan.FromMilliseconds(60 * i++)));
        tr.BeginAnimation(TranslateTransform.XProperty, a);
    }
    void Entrar()
    {
        if (!SystemParameters.ClientAreaAnimation || !IsVisible) return;
        corpo.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
    }

    // ---------- peças ----------
    static string T(string pt, params object[] a) { return Idioma.T(pt, a); }
    string Auto { get { return File.Exists(arqLook) ? T("Igual ao do rustyfiles") : T("Igual ao do PC"); } }
    // O idioma escolhido aqui; sem escolha, o do rustyfiles (inglês se não temos o dele); sem rustyfiles, o do PC.
    string Lingua(string look)
    {
        string l = Op("idioma", "pc"); if (l != "pc") return l;
        l = Achar(look, "language").Split('-')[0].ToLowerInvariant(); return l == "" ? "pc" : Idioma.Codigos.Contains(l) ? l : "en";
    }
    // Remonta tudo o que depende do idioma e do estilo escolhidos.
    void Aparencia()
    {
        string look = ""; try { if (File.Exists(arqLook)) look = File.ReadAllText(arqLook); } catch (IOException) { }
        Idioma.Usar(lingua = Lingua(look)); Language = System.Windows.Markup.XmlLanguage.GetLanguage(Idioma.Codigo);   // a língua também escolhe a forma dos ideogramas
#if INSTALADOR
        Title = T("Instalar o Rusty Safe");
#else
        Title = "Rusty Safe";
#endif
        bandeja.Text = T("Cofre aberto");
        bandeja.ContextMenu = new WF.ContextMenu(new[] { new WF.MenuItem(T("Mostrar"), (s, e) => Trazer()), new WF.MenuItem(T("Trancar agora"), (s, e) => Trancar(false, null)), new WF.MenuItem(T("Trancar e sair"), (s, e) => Sair()) });
        win = Op("estilo", "mac") == "windows";
        Resources = (ResourceDictionary)XamlReader.Parse(Montar());
        moldura.CaptionHeight = win ? 32 : 44; tudo.Margin = win ? new Thickness(24, 10, 24, 24) : new Thickness(20, 4, 20, 20);
        if (engrenagem != null) fora.Children.RemoveAt(0);
        var barra = BarraDeTitulo(); DockPanel.SetDock(barra, Dock.Top); fora.Children.Insert(0, barra);
        LerTema(true);
    }
    UIElement BarraDeTitulo()
    {
        var g = new Grid { Height = win ? 32 : 44 }; var nome = Texto(Title, win ? 12 : 13, "Texto", !win); nome.VerticalAlignment = VerticalAlignment.Center;
        engrenagem = Barra(T("Configurações"), Engrenagem, "ajustes", "Barra", TelaConfig); engrenagem.FontSize = win ? 14 : 15; engrenagem.Focusable = true;
        var dir = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, win ? 0 : 10, 0) }; dir.Children.Add(engrenagem); g.Children.Add(dir);
        if (win)
        {
            using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(Canal.Exe))
                g.Children.Add(new Image { Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), Source = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, null) });
            nome.Margin = new Thickness(40, 0, 0, 0); g.Children.Add(nome);
            dir.Children.Add(Barra(T("Minimizar"), "\uE921", "luz-Minimizar", "Barra", () => WindowState = WindowState.Minimized)); dir.Children.Add(Barra(T("Fechar"), "\uE8BB", "luz-Fechar", "BarraFechar", Close));
            return g;
        }
        nome.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(nome);
        var luzes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Background = Brushes.Transparent };
        WindowChrome.SetIsHitTestVisibleInChrome(luzes, true);
        luzes.Children.Add(Luz("Fechar", "#FF5F57", "\uE8BB", Close)); luzes.Children.Add(Luz("Minimizar", "#FEBC2E", "\uE921", () => WindowState = WindowState.Minimized));
        var z = Luz("Ampliar", "#28C840", "", () => { }); z.IsEnabled = false; luzes.Children.Add(z);
        g.Children.Add(luzes); return g;
    }
    static Button Barra(string nome, string g, string id, string estilo, Action a)
    {
        var b = new Button { Content = g, ToolTip = nome, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(StyleProperty, estilo); WindowChrome.SetIsHitTestVisibleInChrome(b, true); Marcar(b, nome, id); b.Click += (s, e) => a(); return b;
    }
    static Button Luz(string nome, string cor, string g, Action a)
    {
        var b = new Button { Content = g, Background = (Brush)new BrushConverter().ConvertFromString(cor), ToolTip = T(nome), Focusable = false };
        b.SetResourceReference(StyleProperty, "Luz"); Marcar(b, T(nome), "luz-" + nome); b.Click += (s, e) => a(); return b;
    }
    StackPanel Tela(string icone, bool ativo, string titulo, string sub)
    {
        var s = new StackPanel(); Avisar("", false); engrenagem.Visibility = Visibility.Collapsed;
        if (win)
        {
            var topo = new DockPanel(); var g = Texto(icone, 22, ativo ? "Destaque" : "Texto"); g.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0, 2, 12, 0);
            AutomationProperties.SetName(g, " "); topo.Children.Add(g); var n = Texto(titulo, 22, "Texto", true); n.VerticalAlignment = VerticalAlignment.Center; topo.Children.Add(n); s.Children.Add(topo);
            if (sub != null) { var x = Texto(sub, 13, "Texto2"); x.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(x); }
            corpo.Child = s; Entrar(); return s;
        }
        var ic = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(15), HorizontalAlignment = HorizontalAlignment.Center, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 12) };
        ic.SetResourceReference(Border.BackgroundProperty, ativo ? "Destaque" : "Metal"); ic.SetResourceReference(Border.BorderBrushProperty, "Brilho");
        var gl = Texto(icone, 26, ativo ? "SobreDestaque" : "SobreMetal"); gl.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); gl.HorizontalAlignment = HorizontalAlignment.Center; gl.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(gl, " "); ic.Child = gl; s.Children.Add(ic);
        var h = Texto(titulo, 20, "Texto", true); h.TextAlignment = TextAlignment.Center; s.Children.Add(h);
        if (sub != null) { var x = Texto(sub, 13, "Texto2"); x.TextAlignment = TextAlignment.Center; x.Margin = new Thickness(12, 4, 12, 0); s.Children.Add(x); }
        corpo.Child = s; Entrar(); return s;
    }
    void Rodape(FrameworkElement esquerda, params Button[] direita)
    {
        var d = new DockPanel { LastChildFill = false };
        if (esquerda != null) { esquerda.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(esquerda, Dock.Left); d.Children.Add(esquerda); }
        if (win) Array.Reverse(direita);   // no Windows a ação principal vem antes de cancelar
        foreach (var b in direita.Reverse()) { b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
        // A ordem visual vem da direita; a do Tab precisa ser a da leitura.
        int i = 0; if (esquerda is Control) ((Control)esquerda).TabIndex = i++; foreach (var b in direita) b.TabIndex = i++;
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(d, System.Windows.Input.KeyboardNavigationMode.Local); rodape.Child = d;
    }
    static FrameworkElement Grupo(params UIElement[] linhas)
    {
        var s = new StackPanel();
        if (win)   // cada linha é um cartão, como nas Configurações do Windows 11
        {
            foreach (var l in linhas) { var c = new Border { Child = l, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, s.Children.Count == 0 ? 0 : 3, 0, 0), BorderThickness = new Thickness(1) }; c.SetResourceReference(Border.BackgroundProperty, "Cartao"); c.SetResourceReference(Border.BorderBrushProperty, "Borda"); s.Children.Add(c); }
            s.Margin = new Thickness(0, 14, 0, 0); return s;
        }
        for (int i = 0; i < linhas.Length; i++)
        {
            if (i > 0) { var f = new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0) }; f.SetResourceReference(Border.BackgroundProperty, "Borda"); s.Children.Add(f); }
            s.Children.Add(linhas[i]);
        }
        var b = new Border { Child = s, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 14, 0, 0), BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "Cartao"); b.SetResourceReference(Border.BorderBrushProperty, "Borda"); return b;
    }
    static UIElement Linha(string rotulo, string det, FrameworkElement controle)
    {
        var d = new DockPanel { Margin = new Thickness(12, 7, 8, 7), MinHeight = 30 };
        controle.VerticalAlignment = VerticalAlignment.Center; controle.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(controle, Dock.Right); d.Children.Add(controle);
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Texto(rotulo, 13, "Texto"));
        if (det != null) { var x = Texto(det, 12, "Texto2"); x.TextWrapping = TextWrapping.NoWrap; x.TextTrimming = TextTrimming.CharacterEllipsis; x.ToolTip = det; s.Children.Add(x); }
        d.Children.Add(s); return d;
    }
    static TextBlock Texto(string t, double tam, string cor, bool forte = false)
    {
        var x = new TextBlock { Text = t, FontSize = win && tam == 13 ? 14 : tam, TextWrapping = TextWrapping.Wrap, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal };
        x.SetResourceReference(TextBlock.ForegroundProperty, cor); return x;
    }
    static TextBlock Secao(string t) { var x = Texto(t, 13, "Texto", true); x.Margin = new Thickness(2, 18, 0, -8); return x; }
    static TextBlock Nota(string t) { var x = Texto(t, 12, "Texto2"); x.Margin = new Thickness(13, 6, 13, 0); return x; }
    static Button Botao(string t, bool principal, Action a, string nome = null, string dica = null)
    {
        var b = new Button { Content = t, ToolTip = dica }; if (nome != null) AutomationProperties.SetName(b, nome);
        b.SetResourceReference(StyleProperty, principal ? (object)"Principal" : typeof(Button)); b.Click += (s, e) => a(); return b;
    }
    static Button Padrao(Button b) { b.IsDefault = true; return b; }
    static Button Voltar(string t, Action a) { var b = Botao(t, false, a); b.IsCancel = true; return b; }
    static TextBox Campo(string r, string id) { var x = new TextBox { Width = 210 }; Marcar(x, r, id); return x; }
    static PasswordBox Senha(string r, string id) { var x = new PasswordBox { MaxLength = 256, Width = 210 }; Marcar(x, r, id); return x; }
    static ComboBox Lista(string r, string id, int[] vals, Func<int, string> f, int atual)
    {
        var c = new ComboBox { MinWidth = 120 }; Marcar(c, r, id);
        foreach (int v in vals) { c.Items.Add(new ComboBoxItem { Content = f(v), Tag = v }); if (v == atual) c.SelectedIndex = c.Items.Count - 1; }
        return c;
    }
    ComboBox Tempo()
    {
        var c = Lista(T("Tempo para trancar sozinho"), "minutos", Minutos, m => m == 0 ? T("Nunca") : m == 1 ? T("1 minuto") : T("{0} minutos", m), minutos);
        c.SelectionChanged += (s, e) => { minutos = Valor(c); Salvar(); }; return c;
    }
    // Ajuste com nome: o primeiro valor é o padrão.
    ComboBox Escolha(string r, string k, string[] vals, string[] nomes, Action depois)
    {
        var c = Lista(r, k, Enumerable.Range(0, vals.Length).ToArray(), i => nomes[i], Math.Max(0, Array.IndexOf(vals, Op(k, vals[0])))); c.MinWidth = 140;
        c.SelectionChanged += (s, e) => { Mudar(k, vals[Valor(c)]); if (depois != null) depois(); }; return c;
    }
    ComboBox Idiomas(Action depois) { return Escolha(T("Idioma"), "idioma", new[] { "pc" }.Concat(Idioma.Codigos).ToArray(), new[] { Auto, "Português", "English", "Español", "Deutsch", "日本語" }, depois); }
    CheckBox Interruptor(string r, string k, Action depois)
    {
        var c = new CheckBox { IsChecked = Sim(k) }; c.SetResourceReference(StyleProperty, "Interruptor"); Marcar(c, r, k);
        RoutedEventHandler h = (s, e) => { Mudar(k, c.IsChecked == true ? "1" : "0"); if (depois != null) depois(); }; c.Checked += h; c.Unchecked += h; return c;
    }
    // "500", "501 MB", "1,5 GB", "1.500": devolve MB; 0 se não for um tamanho. A unidade escrita vale mais que a da lista.
    static int Megas(string t, int unidade)
    {
        var m = Regex.Match(Regex.Replace(t.Trim(), @"(?<=^\d{1,3}(\.\d{3})*)\.(?=\d{3}(\D|$))", ""), @"^(\d+(?:[.,]\d+)?)\s*(MB|GB)?$", RegexOptions.IgnoreCase); if (!m.Success) return 0;
        if (m.Groups[2].Success) unidade = m.Groups[2].Value.ToUpperInvariant() == "GB" ? 1024 : 1;
        double v = double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * unidade; return v >= int.MaxValue ? int.MaxValue : (int)v;
    }
    static int Valor(ComboBox c) { return (int)((ComboBoxItem)c.SelectedItem).Tag; }
    static void Marcar(DependencyObject x, string r, string id) { AutomationProperties.SetName(x, r); AutomationProperties.SetAutomationId(x, id); }

    // ---------- configuração: 1ª linha minutos; depois, ajustes "nome=valor" e caminhos dos cofres ----------
    static readonly int[] Minutos = { 1, 5, 15, 30, 60, 0 };
    string Op(string k, string padrao) { string v; return op.TryGetValue(k, out v) ? v : padrao; }
    bool Sim(string k) { return Op(k, "1") != "0"; }
    void Mudar(string k, string v) { op[k] = v; Salvar(); }
    // Quem já tem a pasta com o nome antigo continua nela.
    string Pasta() { string u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), a = Path.Combine(u, "Cofres"); return Op("pasta", Directory.Exists(a) ? a : Path.Combine(u, "Vaults")); }
    void Carregar()
    {
        try
        {
            var l = File.ReadAllLines(File.Exists(arqConfig) ? arqConfig : Config("cofre")); int m;   // a primeira versão se chamava Cofre
            if (l.Length > 0 && int.TryParse(l[0], out m) && Minutos.Contains(m)) minutos = m;
            foreach (string x in l.Skip(1).Where(x => x.Trim() != ""))
            {
                var a = Regex.Match(x, "^(idioma|estilo|tema|vidro|bloqueio|fechar|explorar|pasta)=(.+)$");
                if (a.Success) op[a.Groups[1].Value] = a.Groups[2].Value; else if (!cofres.Contains(x, StringComparer.OrdinalIgnoreCase)) cofres.Add(x);
            }
        }
        catch (IOException) { }
    }
    void Salvar()
    {
        if (!instalado) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(arqConfig)); File.WriteAllLines(arqConfig, new[] { minutos.ToString() }.Concat(op.Select(x => x.Key + "=" + x.Value)).Concat(cofres)); }
        catch (Exception e) { Avisar(T("Não consegui salvar os ajustes: {0}", e.Message), true); }
    }
    void Lembrar(string c) { if (!cofres.Contains(c, StringComparer.OrdinalIgnoreCase)) { cofres.Add(c); Salvar(); } }

    // ---------- aparência: claro/escuro do Windows (ou o escolhido); cores do rustyfiles quando o tema é o mesmo, senão as do Windows ----------
    void LerTema(bool forcar = false)
    {
        const string pers = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        object tr = Registry.GetValue(pers, "EnableTransparency", 1), lt = Registry.GetValue(pers, "AppsUseLightTheme", 1);
        string visto = File.GetLastWriteTimeUtc(arqLook).Ticks + "|" + tr + "|" + lt + "|" + SystemParameters.HighContrast, j = "";
        if (!forcar && visto == temaVisto) return;
        if (File.Exists(arqLook)) try { j = File.ReadAllText(arqLook); } catch (IOException) { if (temaVisto != null && !forcar) return; }
        temaVisto = visto;
        if (!forcar && Lingua(j) != lingua)
        {
            // A engrenagem só aparece nas telas sem nada digitado: só elas são remontadas na hora. Nas outras, tenta de novo depois.
            if (engrenagem.Visibility == Visibility.Visible && !ocupado) { Aparencia(); if (letra != null) TelaAberto(); else TelaLista(); return; }
            temaVisto = null;
        }
        // Tema fixado no rustyfiles vale como padrão; se lá está "igual ao do sistema", lê o Windows, porque o arquivo só muda com o rustyfiles aberto.
        string tm = Achar(j, "theme"), querer = Op("tema", "pc"); bool fixo = tm != "" && Achar(j, "theme_setting") != "system";
        bool claro = querer == "claro" || querer == "pc" && (fixo ? tm == "light" : !(lt is int && (int)lt == 0)); escuro = !claro;
        bool preto = tm == "black" && escuro; string cores = tm != "" && claro == (tm == "light") ? j : CoresDoWindows(claro);
        // Vidro do próprio Windows. Sólido se o rustyfiles, o Windows, o alto contraste ou o usuário pedirem.
        podeVidro = !preto && Achar(j, "material") != "solid" && !SystemParameters.HighContrast && !(tr is int && (int)tr == 0) && Compilacao() >= 22621;
        vidro = podeVidro && Sim("vidro");
        Color fundo = claro ? (win ? Color.FromRgb(0xF3, 0xF3, 0xF3) : Color.FromRgb(0xEC, 0xEC, 0xEE)) : preto ? Colors.Black : win ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0x24, 0x24, 0x26);
        fundo = Cor(cores, "window", "#00000000", fundo);   // uma pasta de tema do rustyfiles pode ter outra cor de janela
        Color destaque = Cor(cores, "accent", claro ? "#005FB8" : "#60CDFF", fundo);
        Por("Fundo", Alfa(fundo, !vidro ? 1 : win ? .35 : .72)); Por("Menu", claro ? Color.FromRgb(0xF6, 0xF6, 0xF7) : Color.FromRgb(0x33, 0x33, 0x36));
        Por("Texto", Cor(cores, "text", claro ? "#000000E4" : "#FFFFFFF0", fundo));
        Por("Texto2", Cor(cores, "text_secondary", claro ? "#000000A6" : "#FFFFFFB3", fundo));
        Por("Destaque", destaque); Por("SobreDestaque", Cor(cores, "accent_text", claro ? "#FFFFFF" : "#000000E6", destaque));
        Por("Perigo", Cor(cores, "danger", claro ? "#C42B1C" : "#FF99A4", fundo));
        Color luz = Colors.White, tinta = Colors.Black;
        Por("Cartao", claro ? Alfa(luz, .62) : Alfa(luz, .055)); Por("Borda", claro ? Alfa(tinta, .09) : Alfa(luz, .09));
        Por("Botao", claro ? luz : Alfa(luz, .15)); Por("Contorno", claro ? Alfa(tinta, .2) : Alfa(luz, .14));
        Por("Caixa", claro ? luz : Alfa(tinta, .28)); Por("CaixaBorda", claro ? Alfa(tinta, .48) : Alfa(luz, .42));
        Por("Apagada", claro ? Alfa(tinta, .16) : Alfa(luz, .2)); Por("Brilho", claro ? Alfa(tinta, .12) : Alfa(luz, .22));
        Por("Realce", claro ? Alfa(tinta, .07) : Alfa(luz, .1));
        Por("SobreMetal", Color.FromRgb(0xF4, 0xF4, 0xF6));
        var metal = new LinearGradientBrush(Color.FromRgb(0x7A, 0x7A, 0x82), Color.FromRgb(0x46, 0x46, 0x4D), 90); metal.Freeze(); Resources["Metal"] = metal;
        string f = Achar(j, "font"); FontFamily = new FontFamily((string.IsNullOrEmpty(f) ? "" : f + ", ") + "Segoe UI Variable Text, Segoe UI, Yu Gothic UI");
        double pc; double esc = double.TryParse(Achar(j, "text_percent"), out pc) ? Math.Max(80, Math.Min(150, pc)) / 100 : 1;
        FontSize = win ? 14 : 13; Width = (win ? 480 : 440) * esc; tudo.LayoutTransform = new ScaleTransform(esc, esc);
        Vidro();
    }
    void Vidro()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
        int v = escuro ? 1 : 0; DwmSetWindowAttribute(h, 20, ref v, 4);
        HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = vidro ? Colors.Transparent : Colors.Black;
        int m = !vidro ? 1 : win ? 2 : 3;   // Mica no Windows, acrílico no Mac
        DwmSetWindowAttribute(h, 38, ref m, 4);
    }
    // Paleta de destaque do Windows: 8 cores RGBA, da mais clara à mais escura.
    static string CoresDoWindows(bool claro)
    {
        var p = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) as byte[]; int i = claro ? 16 : 4; if (p == null || p.Length < 32) return "";
        return string.Format("\"accent\":\"#{0:X2}{1:X2}{2:X2}\",\"accent_text\":\"{3}\"", p[i], p[i + 1], p[i + 2], p[i] * .299 + p[i + 1] * .587 + p[i + 2] * .114 > 150 ? "#000000E6" : "#FFFFFF");
    }
    static int Compilacao() { int n; return int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out n) ? n : 0; }
    void Por(string k, Color c) { var b = new SolidColorBrush(c); b.Freeze(); Resources[k] = b; }
    static Color Alfa(Color c, double a) { return Color.FromArgb((byte)(255 * a), c.R, c.G, c.B); }
    static string Achar(string j, string k) { var m = Regex.Match(j, "\"" + k + "\"\\s*:\\s*\"?([^\",}]*)"); return m.Success ? m.Groups[1].Value.Trim() : ""; }
    static Color Cor(string j, string k, string padrao, Color sobre)
    {
        string h = Achar(j, k); if (!Regex.IsMatch(h, "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")) h = padrao;
        Func<int, double> b = i => Convert.ToInt32(h.Substring(i, 2), 16); double a = h.Length == 9 ? b(7) / 255 : 1;
        return Color.FromRgb((byte)(b(1) * a + sobre.R * (1 - a)), (byte)(b(3) * a + sobre.G * (1 - a)), (byte)(b(5) * a + sobre.B * (1 - a)));
    }

    [StructLayout(LayoutKind.Sequential)] struct Entrada { public uint tam, quando; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Entrada e);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);

    // O que muda entre os estilos: marcador, Mac, Windows. O resto do XAML é o mesmo.
    static readonly string[] Partes =
    {
        "AR", "10", "6", "AT", "3", "2", "AC", "Destaque", "Texto", "AO", ".6", "1", "R", "7", "4", "H", "30", "32", "P", "14,0", "16,0",
        "IH", "22", "20", "IK", "16", "12", "IM", "3", "4", "IF", "CaixaBorda", "Caixa", "IB", "White", "{DynamicResource Texto2}",
        "BW", "32", "46", "BH", "28", "32", "BR", "6", "0", "REALCE", "Destaque", "Realce", "SOBRE", "SobreDestaque", "Texto",
        "CAIXA", @"<ControlTemplate x:Key='caixa' TargetType='Control'><Grid><Border x:Name='anel' Style='{StaticResource anel}'/><Border Background='{DynamicResource Caixa}' BorderBrush='{DynamicResource CaixaBorda}' BorderThickness='1' CornerRadius='7' MinHeight='30' Padding='{TemplateBinding Padding}'><ScrollViewer x:Name='PART_ContentHost' Focusable='False' VerticalAlignment='Center'/></Border></Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='anel' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate>",
            @"<ControlTemplate x:Key='caixa' TargetType='Control'><Border Background='{DynamicResource Caixa}' BorderBrush='{DynamicResource Contorno}' BorderThickness='1' CornerRadius='4' MinHeight='32'><Grid><Border x:Name='l' Height='1' VerticalAlignment='Bottom' CornerRadius='0,0,3,3' Background='{DynamicResource CaixaBorda}'/><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' Focusable='False' VerticalAlignment='Center'/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='l' Property='Height' Value='2'/><Setter TargetName='l' Property='Background' Value='{DynamicResource Destaque}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>",
        "MARCA", @"<TextBlock x:Name='g' Text='&#xE73E;' Width='18' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' VerticalAlignment='Center' Visibility='Hidden'/>", @"<Border x:Name='g' Width='3' Height='16' Margin='0,0,9,0' CornerRadius='1.5' Background='{DynamicResource Destaque}' Visibility='Hidden'/>",
        "SETA", @"<Border HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,5,0' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource Destaque}'><TextBlock Text='&#xEC8F;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' Foreground='{DynamicResource SobreDestaque}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>", @"<TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' Foreground='{DynamicResource Texto2}' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>"
    };
    static string Montar()
    {
        string x = Estilo; for (int i = 0; i < Partes.Length; i += 3) x = x.Replace("%" + Partes[i] + "%", Partes[i + (win ? 2 : 1)]); return x;
    }

    const string Estilo = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style x:Key='anel' TargetType='Border'><Setter Property='Margin' Value='-3'/><Setter Property='CornerRadius' Value='%AR%'/><Setter Property='BorderThickness' Value='%AT%'/><Setter Property='BorderBrush' Value='{DynamicResource %AC%}'/><Setter Property='Opacity' Value='%AO%'/><Setter Property='IsHitTestVisible' Value='False'/><Setter Property='Visibility' Value='Hidden'/></Style>
<Style TargetType='Button'><Setter Property='Background' Value='{DynamicResource Botao}'/><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='BorderBrush' Value='{DynamicResource Contorno}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid><Border x:Name='anel' Style='{StaticResource anel}'/><Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='%R%' Padding='%P%' Height='%H%'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></Grid>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.9'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.65'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='anel' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Principal' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='{DynamicResource Destaque}'/><Setter Property='Foreground' Value='{DynamicResource SobreDestaque}'/><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='FontWeight' Value='SemiBold'/></Style>
<Style x:Key='Luz' TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid Width='20' Height='24' Background='Transparent'><Ellipse x:Name='e' Width='12' Height='12' Fill='{TemplateBinding Background}'/><TextBlock x:Name='g' Text='{TemplateBinding Content}' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='7' FontWeight='Bold' Foreground='#99000000' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/></Grid>
<ControlTemplate.Triggers><DataTrigger Binding='{Binding IsActive,RelativeSource={RelativeSource AncestorType=Window}}' Value='False'><Setter TargetName='e' Property='Fill' Value='{DynamicResource Apagada}'/></DataTrigger><DataTrigger Binding='{Binding IsMouseOver,RelativeSource={RelativeSource AncestorType=StackPanel}}' Value='True'><Setter TargetName='g' Property='Visibility' Value='Visible'/><Setter TargetName='e' Property='Fill' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/></DataTrigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='e' Property='Opacity' Value='.7'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='e' Property='Fill' Value='{DynamicResource Apagada}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
%CAIXA%
<Style TargetType='TextBox'><Setter Property='Template' Value='{StaticResource caixa}'/><Setter Property='Padding' Value='6,3'/><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='CaretBrush' Value='{DynamicResource Texto}'/><Setter Property='SelectionBrush' Value='{DynamicResource Destaque}'/></Style>
<Style TargetType='PasswordBox'><Setter Property='Template' Value='{StaticResource caixa}'/><Setter Property='Padding' Value='6,3'/><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='CaretBrush' Value='{DynamicResource Texto}'/><Setter Property='SelectionBrush' Value='{DynamicResource Destaque}'/></Style>
<Style TargetType='CheckBox'><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Grid Width='16' Height='16' Margin='3,6,8,6'><Border x:Name='anel' Style='{StaticResource anel}' CornerRadius='7'/><Border x:Name='b' CornerRadius='4' BorderThickness='1' Background='{DynamicResource Caixa}' BorderBrush='{DynamicResource CaixaBorda}'/><TextBlock x:Name='g' Text='&#xE73E;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' FontWeight='Bold' Foreground='{DynamicResource SobreDestaque}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/></Grid><ContentPresenter VerticalAlignment='Center'/></StackPanel>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Destaque}'/><Setter TargetName='b' Property='BorderBrush' Value='Transparent'/><Setter TargetName='g' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='anel' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Interruptor' TargetType='CheckBox'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid Width='40' Height='%IH%' Background='Transparent'><Border x:Name='anel' Style='{StaticResource anel}' CornerRadius='14'/><Border x:Name='b' CornerRadius='11' BorderThickness='1' Background='{DynamicResource %IF%}' BorderBrush='{DynamicResource CaixaBorda}'/><Ellipse x:Name='k' Width='%IK%' Height='%IK%' Margin='%IM%,0' HorizontalAlignment='Left' VerticalAlignment='Center' Fill='%IB%'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Destaque}'/><Setter TargetName='b' Property='BorderBrush' Value='Transparent'/><Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='k' Property='Fill' Value='{DynamicResource SobreDestaque}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='anel' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Barra' TargetType='Button'><Setter Property='FontFamily' Value='Segoe Fluent Icons, Segoe MDL2 Assets'/><Setter Property='FontSize' Value='10'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='BorderBrush' Value='{DynamicResource Realce}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='b' Width='%BW%' Height='%BH%' CornerRadius='%BR%' Background='Transparent' BorderThickness='2' BorderBrush='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{Binding BorderBrush,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.7'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource %AC%}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='BarraFechar' TargetType='Button' BasedOn='{StaticResource Barra}'><Setter Property='BorderBrush' Value='#C42B1C'/><Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='White'/></Trigger></Style.Triggers></Style>
<Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='b' Padding='6,5,16,5' CornerRadius='5' Background='Transparent'><DockPanel>%MARCA%<ContentPresenter/></DockPanel></Border><ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='g' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource %REALCE%}'/><Setter Property='Foreground' Value='{DynamicResource %SOBRE%}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBox'><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><Border x:Name='anel' Style='{StaticResource anel}'/>
<ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='{DynamicResource Botao}' BorderBrush='{DynamicResource Contorno}' BorderThickness='1' CornerRadius='%R%' Height='%H%'>%SETA%</Border></ControlTemplate></ToggleButton.Template></ToggleButton>
<ContentPresenter IsHitTestVisible='False' Margin='11,0,32,0' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}'/>
<Popup IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' VerticalOffset='4'><Border Background='{DynamicResource Menu}' BorderBrush='{DynamicResource Contorno}' BorderThickness='1' CornerRadius='8' Padding='5' MinWidth='{TemplateBinding ActualWidth}'><ItemsPresenter/></Border></Popup></Grid>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='anel' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<ControlTemplate x:Key='roda' TargetType='Control'><Grid RenderTransformOrigin='.5,.5'><Grid.RenderTransform><RotateTransform x:Name='r'/></Grid.RenderTransform><Ellipse Stroke='{DynamicResource Texto2}' StrokeThickness='2' StrokeDashArray='11 8'/></Grid><ControlTemplate.Triggers><MultiDataTrigger><MultiDataTrigger.Conditions><Condition Binding='{Binding IsVisible,RelativeSource={RelativeSource Self}}' Value='True'/><Condition Binding='{Binding Source={x:Static SystemParameters.ClientAreaAnimation}}' Value='True'/></MultiDataTrigger.Conditions><MultiDataTrigger.EnterActions><BeginStoryboard x:Name='gira'><Storyboard><DoubleAnimation Storyboard.TargetName='r' Storyboard.TargetProperty='Angle' From='0' To='360' Duration='0:0:0.9' RepeatBehavior='Forever'/></Storyboard></BeginStoryboard></MultiDataTrigger.EnterActions><MultiDataTrigger.ExitActions><StopStoryboard BeginStoryboardName='gira'/></MultiDataTrigger.ExitActions></MultiDataTrigger></ControlTemplate.Triggers></ControlTemplate>
</ResourceDictionary>";
}
