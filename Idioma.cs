// Textos do programa. O português é a chave; o que não estiver na tabela aparece em português.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

static class Idioma
{
    public static readonly string[] Codigos = { "pt", "en", "es", "de", "ja" };
    static int atual = DoPc(); static readonly Dictionary<string, string[]> tab = Montar();
    public static string Codigo { get { return Codigos[atual]; } }

    static int DoPc() { int i = Array.IndexOf(Codigos, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); return i < 0 ? 1 : i; }
    public static void Usar(string cod) { int i = Array.IndexOf(Codigos, cod); atual = i < 0 ? DoPc() : i; }
    static Dictionary<string, string[]> Montar()
    {
        var d = new Dictionary<string, string[]>();
        foreach (string l in Tabela.Replace("\r", "").Split('\n').Where(x => x != "")) { var c = l.Replace("\\n", "\n").Split('|'); if (c.Length != 5) throw new FormatException(l); d.Add(c[0], c); }
        return d;
    }

    public static string T(string pt, params object[] a) { string[] c; string s = tab.TryGetValue(pt, out c) ? c[atual] : pt; return a.Length == 0 ? s : string.Format(s, a); }

    // Mensagem já pronta em português, vinda do ajudante: ele não sabe o idioma da janela.
    public static string Mensagem(string m)
    {
        if (tab.ContainsKey(m)) return T(m);
        foreach (string k in tab.Keys.Where(x => x.Contains("{0}")))
        {
            var r = Regex.Match(m, "^" + Regex.Replace(Regex.Escape(k), @"\\\{\d}", "(.+)") + "$", RegexOptions.Singleline);
            if (r.Success) return T(k, r.Groups.Cast<Group>().Skip(1).Select(g => (object)g.Value).ToArray());
        }
        return m;
    }

    // português | inglês | espanhol | alemão | japonês
    const string Tabela = @"
Cofres|Vaults|Bóvedas|Tresore|保管庫
Uma unidade protegida por senha para os arquivos que ninguém mais deve ver.|A password-protected drive for the files no one else should see.|Una unidad protegida con contraseña para los archivos que nadie más debe ver.|Ein passwortgeschütztes Laufwerk für Dateien, die sonst niemand sehen soll.|他の人に見られたくないファイルを入れる、パスワード付きのドライブです。
Escolha um cofre para abrir.|Choose a vault to open.|Elige una bóveda para abrir.|Wählen Sie einen Tresor zum Öffnen aus.|開く保管庫を選んでください。
Abrir|Open|Abrir|Öffnen|開く
Tirar da lista|Remove from list|Quitar de la lista|Aus Liste entfernen|一覧から外す
Arquivo não encontrado|File not found|Archivo no encontrado|Datei nicht gefunden|ファイルが見つかりません
Adicionar um cofre existente|Add an existing vault|Añadir una existente|Vorhandenen hinzufügen|既存の保管庫を追加
Já tenho um cofre|I already have a vault|Ya tengo una bóveda|Ich habe schon einen Tresor|保管庫を持っています
Criar cofre|Create vault|Crear bóveda|Tresor erstellen|保管庫を作成
Cofre (*.vhdx)|Vault (*.vhdx)|Bóveda (*.vhdx)|Tresor (*.vhdx)|保管庫 (*.vhdx)
Texto (*.txt)|Text (*.txt)|Texto (*.txt)|Text (*.txt)|テキスト (*.txt)
Nome|Name|Nombre|Name|名前
Meu cofre|My vault|Mi bóveda|Mein Tresor|マイ保管庫
Tamanho máximo|Maximum size|Tamaño máximo|Maximale Größe|最大サイズ
Personalizado…|Custom…|Personalizado…|Benutzerdefiniert…|カスタム…
Tamanho personalizado, em números|Custom size, in numbers|Tamaño personalizado, en números|Eigene Größe als Zahl|カスタムサイズ（数字）
Unidade do tamanho|Size unit|Unidad del tamaño|Größeneinheit|サイズの単位
Quanto?|How much?|¿Cuánto?|Wie viel?|サイズ
Mínimo de 128 MB|At least 128 MB|Mínimo de 128 MB|Mindestens 128 MB|128 MB 以上
O arquivo cresce conforme o uso. Não dá para aumentar o máximo depois.|The file grows as you use it. The maximum can't be raised later.|El archivo crece con el uso. El máximo no se puede aumentar después.|Die Datei wächst mit der Nutzung. Das Maximum lässt sich später nicht erhöhen.|ファイルは使用量に応じて大きくなります。最大サイズは後から増やせません。
Senha (mínimo de 8 caracteres)|Password (at least 8 characters)|Contraseña (mínimo 8 caracteres)|Passwort (mindestens 8 Zeichen)|パスワード（8 文字以上）
Repita a senha|Repeat password|Repite la contraseña|Passwort wiederholen|パスワード（確認）
Senha|Password|Contraseña|Passwort|パスワード
Use pelo menos 8 caracteres.|Use at least 8 characters.|Usa al menos 8 caracteres.|Verwenden Sie mindestens 8 Zeichen.|8 文字以上にしてください。
Voltar|Back|Atrás|Zurück|戻る
Criar|Create|Crear|Erstellen|作成
Escolha um nome sem símbolos como / : * ?|Choose a name without symbols such as / : * ?|Elige un nombre sin símbolos como / : * ?|Wählen Sie einen Namen ohne Zeichen wie / : * ?|/ : * ? などの記号を含まない名前にしてください。
Digite o tamanho em números, como 500 MB ou 1,5 GB.|Enter the size in numbers, such as 500 MB or 1.5 GB.|Escribe el tamaño en números, como 500 MB o 1,5 GB.|Geben Sie die Größe als Zahl ein, z. B. 500 MB oder 1,5 GB.|サイズを数字で入力してください（例: 500 MB、1.5 GB）。
O tamanho mínimo é 128 MB.|The minimum size is 128 MB.|El tamaño mínimo es 128 MB.|Die Mindestgröße beträgt 128 MB.|最小サイズは 128 MB です。
A senha precisa ter pelo menos 8 caracteres.|The password must have at least 8 characters.|La contraseña debe tener al menos 8 caracteres.|Das Passwort muss mindestens 8 Zeichen haben.|パスワードは 8 文字以上にしてください。
As duas senhas estão diferentes.|The two passwords don't match.|Las dos contraseñas no coinciden.|Die beiden Passwörter stimmen nicht überein.|2 つのパスワードが一致しません。
Já existe um cofre com esse nome.|A vault with that name already exists.|Ya existe una bóveda con ese nombre.|Es gibt bereits einen Tresor mit diesem Namen.|同じ名前の保管庫がすでにあります。
O disco não tem espaço livre para esse tamanho.|The disk doesn't have enough free space for that size.|El disco no tiene espacio libre para ese tamaño.|Auf dem Datenträger ist nicht genug Platz für diese Größe.|ディスクの空き容量が足りません。
Não consegui usar a pasta {0}: {1}|Couldn't use the folder {0}: {1}|No se pudo usar la carpeta {0}: {1}|Der Ordner {0} konnte nicht verwendet werden: {1}|フォルダー {0} を使用できませんでした: {1}
Aguardando a permissão do Windows…|Waiting for Windows permission…|Esperando el permiso de Windows…|Warten auf die Windows-Berechtigung…|Windows の許可を待っています…
Digite os 48 números da chave de recuperação.|Enter the 48 digits of the recovery key.|Escribe los 48 números de la clave de recuperación.|Geben Sie die 48 Ziffern des Wiederherstellungsschlüssels ein.|回復キーの 48 桁の数字を入力してください。
Digite a senha para abrir.|Enter the password to open it.|Escribe la contraseña para abrirla.|Geben Sie das Passwort zum Öffnen ein.|パスワードを入力して開いてください。
Chave de recuperação|Recovery key|Clave de recuperación|Wiederherstellungsschlüssel|回復キー
Usar a senha|Use password|Usar la contraseña|Passwort verwenden|パスワードを使う
Esqueci a senha|Forgot password|Olvidé la contraseña|Passwort vergessen|パスワードを忘れた
A chave tem 48 números. Você digitou {0}.|The key has 48 digits. You entered {0}.|La clave tiene 48 números. Escribiste {0}.|Der Schlüssel hat 48 Ziffern. Sie haben {0} eingegeben.|キーは 48 桁です。入力されたのは {0} 桁です。
Digite a senha.|Enter the password.|Escribe la contraseña.|Geben Sie das Passwort ein.|パスワードを入力してください。
Abrindo… O Windows pode pedir permissão.|Opening… Windows may ask for permission.|Abriendo… Windows puede pedir permiso.|Wird geöffnet… Windows fragt eventuell nach einer Berechtigung.|開いています… Windows が許可を求める場合があります。
Agora crie uma senha nova, já que a antiga foi esquecida.|Now create a new password to replace the forgotten one.|Ahora crea una contraseña nueva para reemplazar la olvidada.|Erstellen Sie jetzt ein neues Passwort als Ersatz für das vergessene.|忘れたパスワードの代わりに、新しいパスワードを作成してください。
Aberto na unidade {0}. Tudo o que você guardar nela fica protegido.|Open on drive {0}. Everything you store there is protected.|Abierta en la unidad {0}. Todo lo que guardes en ella queda protegido.|Geöffnet als Laufwerk {0}. Alles, was Sie dort speichern, ist geschützt.|ドライブ {0} で開いています。ここに保存したものはすべて保護されます。
Trancar sem uso do PC após|Lock when PC is idle for|Bloquear tras inactividad del PC|Bei Inaktivität sperren nach|PC の無操作でロック
Também tranca ao bloquear a tela ou suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.|It also locks when the screen locks or the PC sleeps. If files are open, it waits for you to close them.|También se bloquea al bloquear la pantalla o suspender el PC. Si hay archivos abiertos, espera a que los cierres.|Sperrt auch bei Bildschirmsperre und Energiesparmodus. Sind Dateien geöffnet, wartet er, bis Sie sie schließen.|画面のロック時や PC のスリープ時にもロックします。開いているファイルがあれば、閉じるまで待ちます。
Também tranca ao suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.|It also locks when the PC sleeps. If files are open, it waits for you to close them.|También se bloquea al suspender el PC. Si hay archivos abiertos, espera a que los cierres.|Sperrt auch im Energiesparmodus. Sind Dateien geöffnet, wartet er, bis Sie sie schließen.|PC のスリープ時にもロックします。開いているファイルがあれば、閉じるまで待ちます。
Trocar|Change|Cambiar|Ändern|変更
Trocar a senha|Change password|Cambiar la contraseña|Passwort ändern|パスワードを変更
Ver|View|Ver|Anzeigen|表示
Ver a chave de recuperação|View recovery key|Ver la clave de recuperación|Wiederherstellungsschlüssel anzeigen|回復キーを表示
Lendo a chave…|Reading the key…|Leyendo la clave…|Schlüssel wird gelesen…|キーを読み取っています…
Abrir a pasta|Open folder|Abrir la carpeta|Ordner öffnen|フォルダーを開く
Trancar agora|Lock now|Bloquear ahora|Jetzt sperren|今すぐロック
Senha nova|New password|Contraseña nueva|Neues Passwort|新しいパスワード
Senha nova (mínimo de 8 caracteres)|New password (at least 8 characters)|Contraseña nueva (mínimo 8 caracteres)|Neues Passwort (mindestens 8 Zeichen)|新しいパスワード（8 文字以上）
Agora não|Not now|Ahora no|Nicht jetzt|後で
Salvar a senha|Save password|Guardar la contraseña|Passwort speichern|パスワードを保存
Salvando…|Saving…|Guardando…|Wird gespeichert…|保存しています…
Senha trocada.|Password changed.|Contraseña cambiada.|Passwort geändert.|パスワードを変更しました。
Se você esquecer a senha, só esta chave abre o cofre. Sem as duas, os arquivos se perdem para sempre.|If you forget the password, only this key opens the vault. Without both, the files are lost forever.|Si olvidas la contraseña, solo esta clave abre la bóveda. Sin ninguna de las dos, los archivos se pierden para siempre.|Wenn Sie das Passwort vergessen, öffnet nur dieser Schlüssel den Tresor. Ohne beides sind die Dateien für immer verloren.|パスワードを忘れた場合、保管庫を開けるのはこのキーだけです。両方をなくすと、ファイルは二度と取り出せません。
Salvar em um arquivo|Save to a file|Guardar en un archivo|In Datei speichern|ファイルに保存
Chave do cofre {0}|Vault key {0}|Clave de la bóveda {0}|Tresorschlüssel {0}|保管庫のキー {0}
Arquivo do cofre|Vault file|Archivo de la bóveda|Tresordatei|保管庫のファイル
Guarde a chave fora do cofre, senão ela fica trancada junto.|Keep the key outside the vault, or it will be locked in too.|Guarda la clave fuera de la bóveda o quedará encerrada dentro.|Bewahren Sie den Schlüssel außerhalb des Tresors auf, sonst wird er mit eingesperrt.|キーは保管庫の外に保存してください。中に入れると一緒にロックされます。
Chave salva. De preferência, mova o arquivo para um pendrive.|Key saved. Ideally, move the file to a USB drive.|Clave guardada. Es mejor mover el archivo a una memoria USB.|Schlüssel gespeichert. Verschieben Sie die Datei am besten auf einen USB-Stick.|キーを保存しました。できれば USB メモリに移してください。
Copiar|Copy|Copiar|Kopieren|コピー
Chave copiada. Cole em um lugar seguro.|Key copied. Paste it somewhere safe.|Clave copiada. Pégala en un lugar seguro.|Schlüssel kopiert. Fügen Sie ihn an einem sicheren Ort ein.|キーをコピーしました。安全な場所に貼り付けてください。
Não consegui copiar. Tente de novo.|Couldn't copy. Try again.|No se pudo copiar. Inténtalo de nuevo.|Kopieren fehlgeschlagen. Versuchen Sie es erneut.|コピーできませんでした。もう一度お試しください。
Continuar|Continue|Continuar|Weiter|続行
Guardei a chave fora do cofre|I saved the key outside the vault|Guardé la clave fuera de la bóveda|Schlüssel ist außerhalb gesichert|キーを保管庫の外に保存しました
Configurações|Settings|Configuración|Einstellungen|設定
Aparência|Appearance|Apariencia|Darstellung|外観
Idioma|Language|Idioma|Sprache|言語
Estilo da janela|Window style|Estilo de la ventana|Fensterstil|ウィンドウのスタイル
Estilo|Style|Estilo|Stil|スタイル
Tema|Theme|Tema|Design|テーマ
Igual ao do PC|Same as PC|Igual que el PC|Wie der PC|PC と同じ
Igual ao do rustyfiles|Same as rustyfiles|Igual que en rustyfiles|Wie in rustyfiles|rustyfiles と同じ
Claro|Light|Claro|Hell|ライト
Escuro|Dark|Oscuro|Dunkel|ダーク
Transparência|Transparency|Transparencia|Transparenz|透明効果
Desligada no Windows ou no rustyfiles|Turned off in Windows or rustyfiles|Desactivada en Windows o en rustyfiles|In Windows oder rustyfiles deaktiviert|Windows または rustyfiles でオフ
Segurança|Security|Seguridad|Sicherheit|セキュリティ
Trancar ao bloquear a tela|Lock when the screen locks|Bloquear al bloquear la pantalla|Bei Bildschirmsperre sperren|画面のロック時にロック
Ao fechar com o cofre aberto|When closing with the vault open|Al cerrar con la bóveda abierta|Beim Schließen mit offenem Tresor|開いたままウィンドウを閉じたとき
Manter aberto|Keep it open|Mantener abierta|Offen lassen|開いたままにする
Trancar e sair|Lock and quit|Bloquear y salir|Sperren und beenden|ロックして終了
Uso|Usage|Uso|Nutzung|使い方
Mostrar a pasta ao abrir o cofre|Show the folder when opening the vault|Mostrar la carpeta al abrir la bóveda|Ordner beim Öffnen anzeigen|開いたときにフォルダーを表示
Pasta dos cofres novos|Folder for new vaults|Carpeta para bóvedas nuevas|Ordner für neue Tresore|新しい保管庫の保存先
Mudar|Change|Cambiar|Ändern|変更
Mudar a pasta dos cofres novos|Change the folder for new vaults|Cambiar la carpeta para bóvedas nuevas|Ordner für neue Tresore ändern|新しい保管庫の保存先を変更
Concluído|Done|Listo|Fertig|完了
Restaurar padrão|Restore defaults|Restaurar valores|Zurücksetzen|既定に戻す
Onde guardar os cofres novos. Os que já existem não mudam de lugar.|Where to keep new vaults. Existing ones stay where they are.|Dónde guardar las bóvedas nuevas. Las existentes no se mueven.|Speicherort für neue Tresore. Vorhandene bleiben, wo sie sind.|新しい保管庫の保存先です。既存の保管庫は移動しません。
Escolha uma pasta em um disco deste PC.|Choose a folder on a disk in this PC.|Elige una carpeta en un disco de este PC.|Wählen Sie einen Ordner auf einem Datenträger dieses PCs.|この PC のディスク上のフォルダーを選んでください。
Escolha uma pasta fora do cofre.|Choose a folder outside the vault.|Elige una carpeta fuera de la bóveda.|Wählen Sie einen Ordner außerhalb des Tresors.|保管庫の外のフォルダーを選んでください。
Escolha uma pasta em um disco NTFS deste PC.|Choose a folder on an NTFS disk in this PC.|Elige una carpeta en un disco NTFS de este PC.|Wählen Sie einen Ordner auf einem NTFS-Datenträger dieses PCs.|この PC の NTFS ディスク上のフォルダーを選んでください。
Trancando…|Locking…|Bloqueando…|Wird gesperrt…|ロックしています…
Cofre trancado.|Vault locked.|Bóveda bloqueada.|Tresor gesperrt.|保管庫をロックしました。
Há arquivos do cofre abertos em outro programa. Feche-os e tranque de novo.|Files from the vault are open in another program. Close them and lock again.|Hay archivos de la bóveda abiertos en otro programa. Ciérralos y bloquea de nuevo.|Dateien aus dem Tresor sind in einem anderen Programm geöffnet. Schließen Sie sie und sperren Sie erneut.|保管庫のファイルが他のプログラムで開かれています。閉じてからもう一度ロックしてください。
Trancar mesmo assim|Lock anyway|Bloquear igualmente|Trotzdem sperren|強制的にロック
O que não foi salvo nesses arquivos se perde.|Unsaved changes in those files will be lost.|Lo que no se haya guardado en esos archivos se perderá.|Nicht gespeicherte Änderungen in diesen Dateien gehen verloren.|それらのファイルの保存していない内容は失われます。
Trancar mesmo assim perde o que não foi salvo nesses arquivos.|Locking anyway loses unsaved changes in those files.|Si bloqueas igualmente, se pierde lo que no se haya guardado en esos archivos.|Trotzdem sperren verwirft nicht gespeicherte Änderungen in diesen Dateien.|強制的にロックすると、それらのファイルの保存していない内容は失われます。
O cofre ainda está aberto|The vault is still open|La bóveda sigue abierta|Der Tresor ist noch geöffnet|保管庫はまだ開いています
Feche os arquivos dele para poder trancar.|Close its files so it can lock.|Cierra sus archivos para poder bloquearla.|Schließen Sie die Dateien darin, damit er gesperrt werden kann.|ロックするには、中のファイルを閉じてください。
O cofre continua aberto|The vault stays open|La bóveda sigue abierta|Der Tresor bleibt geöffnet|保管庫は開いたままです
Use o ícone ao lado do relógio para trancar.|Use the icon next to the clock to lock it.|Usa el icono junto al reloj para bloquearla.|Sperren Sie ihn über das Symbol neben der Uhr.|時計の横のアイコンからロックできます。
O cofre foi trancado porque o ajudante parou.|The vault was locked because its helper stopped.|La bóveda se bloqueó porque su proceso auxiliar se detuvo.|Der Tresor wurde gesperrt, weil der Hilfsprozess beendet wurde.|補助プロセスが停止したため、保管庫をロックしました。
Cofre aberto|Vault open|Bóveda abierta|Tresor geöffnet|保管庫が開いています
Mostrar|Show|Mostrar|Anzeigen|表示
Minimizar|Minimize|Minimizar|Minimieren|最小化
Fechar|Close|Cerrar|Schließen|閉じる
Ampliar|Zoom|Ampliar|Zoomen|拡大
Tempo para trancar sozinho|Time until it locks by itself|Tiempo hasta que se bloquea sola|Zeit bis zur automatischen Sperre|自動ロックまでの時間
Nunca|Never|Nunca|Nie|しない
1 minuto|1 minute|1 minuto|1 Minute|1 分
{0} minutos|{0} minutes|{0} minutos|{0} Minuten|{0} 分
Não consegui salvar os ajustes: {0}|Couldn't save the settings: {0}|No se pudo guardar la configuración: {0}|Einstellungen konnten nicht gespeichert werden: {0}|設定を保存できませんでした: {0}
O ajudante não respondeu.|The helper didn't respond.|El proceso auxiliar no respondió.|Der Hilfsprozess hat nicht geantwortet.|補助プロセスが応答しませんでした。
Conexão inesperada recusada.|Unexpected connection refused.|Se rechazó una conexión inesperada.|Unerwartete Verbindung abgelehnt.|予期しない接続を拒否しました。
Sem a permissão do Windows o cofre não abre.|The vault can't open without Windows permission.|Sin el permiso de Windows la bóveda no se abre.|Ohne die Windows-Berechtigung lässt sich der Tresor nicht öffnen.|Windows の許可がないと保管庫を開けません。
O ajudante foi encerrado. O Windows trancou o cofre.|The helper was closed. Windows locked the vault.|El proceso auxiliar se cerró. Windows bloqueó la bóveda.|Der Hilfsprozess wurde beendet. Windows hat den Tresor gesperrt.|補助プロセスが終了し、Windows が保管庫をロックしました。
Instalar o Rusty Safe|Install Rusty Safe|Instalar Rusty Safe|Rusty Safe installieren|Rusty Safe のインストール
Atualizar o Rusty Safe|Update Rusty Safe|Actualizar Rusty Safe|Rusty Safe aktualisieren|Rusty Safe の更新
Escolha o visual. Dá para mudar depois nas configurações.|Choose the look. You can change it later in Settings.|Elige el aspecto. Puedes cambiarlo después en Configuración.|Wählen Sie das Aussehen. Sie können es später in den Einstellungen ändern.|見た目を選んでください。後から設定で変更できます。
Criar atalho na área de trabalho|Create a desktop shortcut|Crear un acceso directo en el escritorio|Desktopverknüpfung erstellen|デスクトップにショートカットを作成
Vai para {0}, onde só um administrador pode trocar o programa. O Windows vai pedir permissão. Seus cofres não são alterados.|It goes to {0}, where only an administrator can replace the program. Windows will ask for permission. Your vaults aren't changed.|Se instala en {0}, donde solo un administrador puede reemplazar el programa. Windows pedirá permiso. Tus bóvedas no se modifican.|Installation in {0}, wo nur ein Administrator das Programm ersetzen kann. Windows fragt nach einer Berechtigung. Ihre Tresore werden nicht verändert.|インストール先は {0} です。プログラムを置き換えられるのは管理者だけです。Windows が許可を求めます。保管庫は変更されません。
O Rusty Safe está aberto. Ele será trancado e fechado antes de continuar.|Rusty Safe is open. It will be locked and closed first.|Rusty Safe está abierto. Se bloqueará y cerrará antes de continuar.|Rusty Safe ist geöffnet. Es wird vorher gesperrt und geschlossen.|Rusty Safe が開いています。続行する前にロックして閉じます。
Este Windows é Home. Criar cofres exige a edição Pro, Enterprise ou Education.|This is Windows Home. Creating vaults requires Pro, Enterprise or Education.|Este es Windows Home. Crear bóvedas requiere la edición Pro, Enterprise o Education.|Dies ist Windows Home. Zum Erstellen von Tresoren ist Pro, Enterprise oder Education nötig.|この Windows は Home です。保管庫の作成には Pro、Enterprise、Education のいずれかが必要です。
Instalar|Install|Instalar|Installieren|インストール
Atualizar|Update|Actualizar|Aktualisieren|更新
Cancelar|Cancel|Cancelar|Abbrechen|キャンセル
Rusty Safe instalado|Rusty Safe is installed|Rusty Safe instalado|Rusty Safe ist installiert|インストールが完了しました
Ele está no menu Iniciar. Para remover, use Aplicativos instalados, nas Configurações do Windows.|It's in the Start menu. To remove it, use Installed apps in Windows Settings.|Está en el menú Inicio. Para quitarlo, usa Aplicaciones instaladas en la Configuración de Windows.|Sie finden es im Startmenü. Zum Entfernen öffnen Sie Installierte Apps in den Windows-Einstellungen.|スタート メニューにあります。削除するには、Windows の設定の「インストールされているアプリ」を使ってください。
Abrir o Rusty Safe|Open Rusty Safe|Abrir Rusty Safe|Rusty Safe öffnen|Rusty Safe を開く
Unidade protegida por senha|Password-protected drive|Unidad protegida con contraseña|Passwortgeschütztes Laufwerk|パスワード付きドライブ
Remover o Rusty Safe deste PC?\n\nSeus cofres e a lista deles não são apagados. Para abri-los sem o programa, dê dois cliques no arquivo .vhdx e digite a senha.|Remove Rusty Safe from this PC?\n\nYour vaults and their list are not deleted. To open them without the program, double-click the .vhdx file and enter the password.|¿Quitar Rusty Safe de este PC?\n\nTus bóvedas y su lista no se borran. Para abrirlas sin el programa, haz doble clic en el archivo .vhdx y escribe la contraseña.|Rusty Safe von diesem PC entfernen?\n\nIhre Tresore und deren Liste werden nicht gelöscht. Um sie ohne das Programm zu öffnen, doppelklicken Sie auf die .vhdx-Datei und geben Sie das Passwort ein.|この PC から Rusty Safe を削除しますか?\n\n保管庫とその一覧は削除されません。プログラムなしで開くには、.vhdx ファイルをダブルクリックしてパスワードを入力してください。
O Rusty Safe está em uso e não deu para trancá-lo. Feche os arquivos dele e tente de novo.|Rusty Safe is in use and couldn't be locked. Close its files and try again.|Rusty Safe está en uso y no se pudo bloquear. Cierra sus archivos e inténtalo de nuevo.|Rusty Safe wird verwendet und konnte nicht gesperrt werden. Schließen Sie die Dateien darin und versuchen Sie es erneut.|Rusty Safe は使用中のためロックできませんでした。中のファイルを閉じて、もう一度お試しください。
Sem a permissão do Windows nada foi alterado.|Without Windows permission, nothing was changed.|Sin el permiso de Windows no se cambió nada.|Ohne die Windows-Berechtigung wurde nichts geändert.|Windows の許可がなかったため、何も変更していません。
O programa ainda está em uso. Feche o Rusty Safe e tente de novo.|The program is still in use. Close Rusty Safe and try again.|El programa sigue en uso. Cierra Rusty Safe e inténtalo de nuevo.|Das Programm wird noch verwendet. Schließen Sie Rusty Safe und versuchen Sie es erneut.|プログラムがまだ使用中です。Rusty Safe を閉じて、もう一度お試しください。
Já existe outro programa chamado Rusty Safe em {0}. Nada foi alterado.|Another program called Rusty Safe already exists in {0}. Nothing was changed.|Ya existe otro programa llamado Rusty Safe en {0}. No se cambió nada.|In {0} gibt es bereits ein anderes Programm namens Rusty Safe. Es wurde nichts geändert.|{0} には Rusty Safe という名前の別のプログラムがすでにあります。何も変更していません。
Não deu certo (código {0}).|It didn't work (code {0}).|No funcionó (código {0}).|Das hat nicht geklappt (Code {0}).|完了できませんでした（コード {0}）。
Erro inesperado: {0}|Unexpected error: {0}|Error inesperado: {0}|Unerwarteter Fehler: {0}|予期しないエラー: {0}
Já existe um cofre aberto.|A vault is already open.|Ya hay una bóveda abierta.|Es ist bereits ein Tresor geöffnet.|すでに開いている保管庫があります。
Já existe um arquivo com esse nome.|A file with that name already exists.|Ya existe un archivo con ese nombre.|Es gibt bereits eine Datei mit diesem Namen.|同じ名前のファイルがすでにあります。
A senha precisa ter de 8 a 256 caracteres.|The password must have 8 to 256 characters.|La contraseña debe tener de 8 a 256 caracteres.|Das Passwort muss 8 bis 256 Zeichen haben.|パスワードは 8～256 文字にしてください。
Criando o disco…|Creating the disk…|Creando el disco…|Datenträger wird erstellt…|ディスクを作成しています…
Preparando o espaço…|Preparing the space…|Preparando el espacio…|Speicherplatz wird vorbereitet…|領域を準備しています…
Criptografando…|Encrypting…|Cifrando…|Wird verschlüsselt…|暗号化しています…
A criptografia não terminou em 10 minutos.|Encryption didn't finish within 10 minutes.|El cifrado no terminó en 10 minutos.|Die Verschlüsselung wurde nicht innerhalb von 10 Minuten fertig.|暗号化が 10 分以内に完了しませんでした。
O Windows não ativou a proteção.|Windows didn't turn on protection.|Windows no activó la protección.|Windows hat den Schutz nicht aktiviert.|Windows が保護を有効にしませんでした。
O arquivo do cofre não foi encontrado.|The vault file wasn't found.|No se encontró el archivo de la bóveda.|Die Tresordatei wurde nicht gefunden.|保管庫のファイルが見つかりませんでした。
Este arquivo não é um cofre protegido.|This file isn't a protected vault.|Este archivo no es una bóveda protegida.|Diese Datei ist kein geschützter Tresor.|このファイルは保護された保管庫ではありません。
Chave de recuperação incorreta.|Incorrect recovery key.|Clave de recuperación incorrecta.|Falscher Wiederherstellungsschlüssel.|回復キーが正しくありません。
Senha incorreta.|Incorrect password.|Contraseña incorrecta.|Falsches Passwort.|パスワードが正しくありません。
O BitLocker recusou a abertura (0x{0}).|BitLocker refused to open it (0x{0}).|BitLocker rechazó la apertura (0x{0}).|BitLocker hat das Öffnen abgelehnt (0x{0}).|BitLocker が開くことを拒否しました (0x{0})。
Não foi possível trancar (0x{0}).|Couldn't lock it (0x{0}).|No se pudo bloquear (0x{0}).|Sperren nicht möglich (0x{0}).|ロックできませんでした (0x{0})。
Abra o cofre primeiro.|Open the vault first.|Abre la bóveda primero.|Öffnen Sie zuerst den Tresor.|先に保管庫を開いてください。
Este cofre já está em uso.|This vault is already in use.|Esta bóveda ya está en uso.|Dieser Tresor wird bereits verwendet.|この保管庫はすでに使用中です。
Não há letra de unidade livre.|No drive letter is available.|No hay ninguna letra de unidad libre.|Es ist kein Laufwerkbuchstabe frei.|空いているドライブ文字がありません。
O cofre precisa ser um arquivo .vhdx em um disco deste PC.|The vault must be a .vhdx file on a disk in this PC.|La bóveda debe ser un archivo .vhdx en un disco de este PC.|Der Tresor muss eine .vhdx-Datei auf einem Datenträger dieses PCs sein.|保管庫は、この PC のディスク上の .vhdx ファイルである必要があります。
O cofre não tem esse tipo de proteção.|The vault doesn't have that type of protection.|La bóveda no tiene ese tipo de protección.|Der Tresor hat diese Art von Schutz nicht.|保管庫にはその種類の保護がありません。
O Windows recusou a etapa {0} (0x{1}).|Windows refused the step {0} (0x{1}).|Windows rechazó el paso {0} (0x{1}).|Windows hat den Schritt {0} abgelehnt (0x{1}).|Windows が手順 {0} を拒否しました (0x{1})。
O Windows não respondeu a tempo.|Windows didn't respond in time.|Windows no respondió a tiempo.|Windows hat nicht rechtzeitig geantwortet.|Windows が時間内に応答しませんでした。
";
}
