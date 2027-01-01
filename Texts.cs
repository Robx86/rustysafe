// The program's texts. English is the key; anything missing from the table shows in English.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

static class Texts
{
    public static readonly string[] Codes = { "en", "pt", "es", "de", "ja" };
    static int current = FromPc(); static readonly Dictionary<string, string[]> table = Build();
    public static string Code { get { return Codes[current]; } }

    static int FromPc() { int i = Array.IndexOf(Codes, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); return i < 0 ? 0 : i; }
    public static void Use(string code) { int i = Array.IndexOf(Codes, code); current = i < 0 ? FromPc() : i; }
    static Dictionary<string, string[]> Build()
    {
        var d = new Dictionary<string, string[]>();
        foreach (string l in Table.Replace("\r", "").Split('\n').Where(x => x != "")) { var c = l.Replace("\\n", "\n").Split('|'); if (c.Length != 5) throw new FormatException(l); d.Add(c[0], c); }
        return d;
    }

    public static string T(string text, params object[] a) { string[] c; string s = table.TryGetValue(text, out c) ? c[current] : text; return a.Length == 0 ? s : string.Format(s, a); }

    // A finished English message from the helper, which doesn't know the window's language.
    public static string Translate(string m)
    {
        if (table.ContainsKey(m)) return T(m);
        foreach (string k in table.Keys.Where(x => x.Contains("{0}")))
        {
            var r = Regex.Match(m, "^" + Regex.Replace(Regex.Escape(k), @"\\\{\d}", "(.+)") + "$", RegexOptions.Singleline);
            if (r.Success) return T(k, r.Groups.Cast<Group>().Skip(1).Select(g => (object)g.Value).ToArray());
        }
        return m;
    }

    // English | Portuguese | Spanish | German | Japanese
    const string Table = @"
Vaults|Cofres|Bóvedas|Tresore|保管庫
A password-protected drive for the files no one else should see.|Uma unidade protegida por senha para os arquivos que ninguém mais deve ver.|Una unidad protegida con contraseña para los archivos que nadie más debe ver.|Ein passwortgeschütztes Laufwerk für Dateien, die sonst niemand sehen soll.|他の人に見られたくないファイルを入れる、パスワード付きのドライブです。
Choose a vault to open.|Escolha um cofre para abrir.|Elige una bóveda para abrir.|Wählen Sie einen Tresor zum Öffnen aus.|開く保管庫を選んでください。
Open|Abrir|Abrir|Öffnen|開く
Remove from list|Tirar da lista|Quitar de la lista|Aus Liste entfernen|一覧から外す
File not found|Arquivo não encontrado|Archivo no encontrado|Datei nicht gefunden|ファイルが見つかりません
Add an existing vault|Adicionar um cofre existente|Añadir una existente|Vorhandenen hinzufügen|既存の保管庫を追加
I already have a vault|Já tenho um cofre|Ya tengo una bóveda|Ich habe schon einen Tresor|保管庫を持っています
Create vault|Criar cofre|Crear bóveda|Tresor erstellen|保管庫を作成
Vault (*.vhdx)|Cofre (*.vhdx)|Bóveda (*.vhdx)|Tresor (*.vhdx)|保管庫 (*.vhdx)
Text (*.txt)|Texto (*.txt)|Texto (*.txt)|Text (*.txt)|テキスト (*.txt)
Name|Nome|Nombre|Name|名前
My vault|Meu cofre|Mi bóveda|Mein Tresor|マイ保管庫
Maximum size|Tamanho máximo|Tamaño máximo|Maximale Größe|最大サイズ
Custom…|Personalizado…|Personalizado…|Benutzerdefiniert…|カスタム…
Custom size, in numbers|Tamanho personalizado, em números|Tamaño personalizado, en números|Eigene Größe als Zahl|カスタムサイズ（数字）
Size unit|Unidade do tamanho|Unidad del tamaño|Größeneinheit|サイズの単位
How much?|Quanto?|¿Cuánto?|Wie viel?|サイズ
At least 128 MB|Mínimo de 128 MB|Mínimo de 128 MB|Mindestens 128 MB|128 MB 以上
The file grows as you use it. The maximum can't be raised later.|O arquivo cresce conforme o uso. Não dá para aumentar o máximo depois.|El archivo crece con el uso. El máximo no se puede aumentar después.|Die Datei wächst mit der Nutzung. Das Maximum lässt sich später nicht erhöhen.|ファイルは使用量に応じて大きくなります。最大サイズは後から増やせません。
Password (at least 8 characters)|Senha (mínimo de 8 caracteres)|Contraseña (mínimo 8 caracteres)|Passwort (mindestens 8 Zeichen)|パスワード（8 文字以上）
Repeat password|Repita a senha|Repite la contraseña|Passwort wiederholen|パスワード（確認）
Password|Senha|Contraseña|Passwort|パスワード
Use at least 8 characters.|Use pelo menos 8 caracteres.|Usa al menos 8 caracteres.|Verwenden Sie mindestens 8 Zeichen.|8 文字以上にしてください。
Back|Voltar|Atrás|Zurück|戻る
Create|Criar|Crear|Erstellen|作成
Choose a name without symbols such as / : * ?|Escolha um nome sem símbolos como / : * ?|Elige un nombre sin símbolos como / : * ?|Wählen Sie einen Namen ohne Zeichen wie / : * ?|/ : * ? などの記号を含まない名前にしてください。
Enter the size in numbers, such as 500 MB or 1.5 GB.|Digite o tamanho em números, como 500 MB ou 1,5 GB.|Escribe el tamaño en números, como 500 MB o 1,5 GB.|Geben Sie die Größe als Zahl ein, z. B. 500 MB oder 1,5 GB.|サイズを数字で入力してください（例: 500 MB、1.5 GB）。
The minimum size is 128 MB.|O tamanho mínimo é 128 MB.|El tamaño mínimo es 128 MB.|Die Mindestgröße beträgt 128 MB.|最小サイズは 128 MB です。
The password must have at least 8 characters.|A senha precisa ter pelo menos 8 caracteres.|La contraseña debe tener al menos 8 caracteres.|Das Passwort muss mindestens 8 Zeichen haben.|パスワードは 8 文字以上にしてください。
The two passwords don't match.|As duas senhas estão diferentes.|Las dos contraseñas no coinciden.|Die beiden Passwörter stimmen nicht überein.|2 つのパスワードが一致しません。
A vault with that name already exists.|Já existe um cofre com esse nome.|Ya existe una bóveda con ese nombre.|Es gibt bereits einen Tresor mit diesem Namen.|同じ名前の保管庫がすでにあります。
The disk doesn't have enough free space for that size.|O disco não tem espaço livre para esse tamanho.|El disco no tiene espacio libre para ese tamaño.|Auf dem Datenträger ist nicht genug Platz für diese Größe.|ディスクの空き容量が足りません。
Couldn't use the folder {0}: {1}|Não consegui usar a pasta {0}: {1}|No se pudo usar la carpeta {0}: {1}|Der Ordner {0} konnte nicht verwendet werden: {1}|フォルダー {0} を使用できませんでした: {1}
Waiting for Windows permission…|Aguardando a permissão do Windows…|Esperando el permiso de Windows…|Warten auf die Windows-Berechtigung…|Windows の許可を待っています…
Enter the 48 digits of the recovery key.|Digite os 48 números da chave de recuperação.|Escribe los 48 números de la clave de recuperación.|Geben Sie die 48 Ziffern des Wiederherstellungsschlüssels ein.|回復キーの 48 桁の数字を入力してください。
Enter the password to open it.|Digite a senha para abrir.|Escribe la contraseña para abrirla.|Geben Sie das Passwort zum Öffnen ein.|パスワードを入力して開いてください。
Recovery key|Chave de recuperação|Clave de recuperación|Wiederherstellungsschlüssel|回復キー
Use password|Usar a senha|Usar la contraseña|Passwort verwenden|パスワードを使う
Forgot password|Esqueci a senha|Olvidé la contraseña|Passwort vergessen|パスワードを忘れた
The key has 48 digits. You entered {0}.|A chave tem 48 números. Você digitou {0}.|La clave tiene 48 números. Escribiste {0}.|Der Schlüssel hat 48 Ziffern. Sie haben {0} eingegeben.|キーは 48 桁です。入力されたのは {0} 桁です。
Enter the password.|Digite a senha.|Escribe la contraseña.|Geben Sie das Passwort ein.|パスワードを入力してください。
Opening… Windows may ask for permission.|Abrindo… O Windows pode pedir permissão.|Abriendo… Windows puede pedir permiso.|Wird geöffnet… Windows fragt eventuell nach einer Berechtigung.|開いています… Windows が許可を求める場合があります。
Now create a new password to replace the forgotten one.|Agora crie uma senha nova, já que a antiga foi esquecida.|Ahora crea una contraseña nueva para reemplazar la olvidada.|Erstellen Sie jetzt ein neues Passwort als Ersatz für das vergessene.|忘れたパスワードの代わりに、新しいパスワードを作成してください。
Open on drive {0}. Everything you store there is protected.|Aberto na unidade {0}. Tudo o que você guardar nela fica protegido.|Abierta en la unidad {0}. Todo lo que guardes en ella queda protegido.|Geöffnet als Laufwerk {0}. Alles, was Sie dort speichern, ist geschützt.|ドライブ {0} で開いています。ここに保存したものはすべて保護されます。
Lock when PC is idle for|Trancar sem uso do PC após|Bloquear tras inactividad del PC|Bei Inaktivität sperren nach|PC の無操作でロック
It also locks when the screen locks or the PC sleeps. If files are open, it waits for you to close them.|Também tranca ao bloquear a tela ou suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.|También se bloquea al bloquear la pantalla o suspender el PC. Si hay archivos abiertos, espera a que los cierres.|Sperrt auch bei Bildschirmsperre und Energiesparmodus. Sind Dateien geöffnet, wartet er, bis Sie sie schließen.|画面のロック時や PC のスリープ時にもロックします。開いているファイルがあれば、閉じるまで待ちます。
It also locks when the PC sleeps. If files are open, it waits for you to close them.|Também tranca ao suspender o PC. Se houver arquivos abertos, ele espera você fechá-los.|También se bloquea al suspender el PC. Si hay archivos abiertos, espera a que los cierres.|Sperrt auch im Energiesparmodus. Sind Dateien geöffnet, wartet er, bis Sie sie schließen.|PC のスリープ時にもロックします。開いているファイルがあれば、閉じるまで待ちます。
Change|Trocar|Cambiar|Ändern|変更
Change password|Trocar a senha|Cambiar la contraseña|Passwort ändern|パスワードを変更
View|Ver|Ver|Anzeigen|表示
View recovery key|Ver a chave de recuperação|Ver la clave de recuperación|Wiederherstellungsschlüssel anzeigen|回復キーを表示
Reading the key…|Lendo a chave…|Leyendo la clave…|Schlüssel wird gelesen…|キーを読み取っています…
Open folder|Abrir a pasta|Abrir la carpeta|Ordner öffnen|フォルダーを開く
Lock now|Trancar agora|Bloquear ahora|Jetzt sperren|今すぐロック
New password|Senha nova|Contraseña nueva|Neues Passwort|新しいパスワード
New password (at least 8 characters)|Senha nova (mínimo de 8 caracteres)|Contraseña nueva (mínimo 8 caracteres)|Neues Passwort (mindestens 8 Zeichen)|新しいパスワード（8 文字以上）
Not now|Agora não|Ahora no|Nicht jetzt|後で
Save password|Salvar a senha|Guardar la contraseña|Passwort speichern|パスワードを保存
Saving…|Salvando…|Guardando…|Wird gespeichert…|保存しています…
Password changed.|Senha trocada.|Contraseña cambiada.|Passwort geändert.|パスワードを変更しました。
If you forget the password, only this key opens the vault. Without both, the files are lost forever.|Se você esquecer a senha, só esta chave abre o cofre. Sem as duas, os arquivos se perdem para sempre.|Si olvidas la contraseña, solo esta clave abre la bóveda. Sin ninguna de las dos, los archivos se pierden para siempre.|Wenn Sie das Passwort vergessen, öffnet nur dieser Schlüssel den Tresor. Ohne beides sind die Dateien für immer verloren.|パスワードを忘れた場合、保管庫を開けるのはこのキーだけです。両方をなくすと、ファイルは二度と取り出せません。
Save to a file|Salvar em um arquivo|Guardar en un archivo|In Datei speichern|ファイルに保存
Vault key {0}|Chave do cofre {0}|Clave de la bóveda {0}|Tresorschlüssel {0}|保管庫のキー {0}
Vault file|Arquivo do cofre|Archivo de la bóveda|Tresordatei|保管庫のファイル
Keep the key outside the vault, or it will be locked in too.|Guarde a chave fora do cofre, senão ela fica trancada junto.|Guarda la clave fuera de la bóveda o quedará encerrada dentro.|Bewahren Sie den Schlüssel außerhalb des Tresors auf, sonst wird er mit eingesperrt.|キーは保管庫の外に保存してください。中に入れると一緒にロックされます。
Key saved. Ideally, move the file to a USB drive.|Chave salva. De preferência, mova o arquivo para um pendrive.|Clave guardada. Es mejor mover el archivo a una memoria USB.|Schlüssel gespeichert. Verschieben Sie die Datei am besten auf einen USB-Stick.|キーを保存しました。できれば USB メモリに移してください。
Copy|Copiar|Copiar|Kopieren|コピー
Key copied. Paste it somewhere safe.|Chave copiada. Cole em um lugar seguro.|Clave copiada. Pégala en un lugar seguro.|Schlüssel kopiert. Fügen Sie ihn an einem sicheren Ort ein.|キーをコピーしました。安全な場所に貼り付けてください。
Couldn't copy. Try again.|Não consegui copiar. Tente de novo.|No se pudo copiar. Inténtalo de nuevo.|Kopieren fehlgeschlagen. Versuchen Sie es erneut.|コピーできませんでした。もう一度お試しください。
Continue|Continuar|Continuar|Weiter|続行
I saved the key outside the vault|Guardei a chave fora do cofre|Guardé la clave fuera de la bóveda|Schlüssel ist außerhalb gesichert|キーを保管庫の外に保存しました
Settings|Configurações|Configuración|Einstellungen|設定
Appearance|Aparência|Apariencia|Darstellung|外観
Language|Idioma|Idioma|Sprache|言語
Window style|Estilo da janela|Estilo de la ventana|Fensterstil|ウィンドウのスタイル
Style|Estilo|Estilo|Stil|スタイル
Theme|Tema|Tema|Design|テーマ
Same as PC|Igual ao do PC|Igual que el PC|Wie der PC|PC と同じ
Same as rustyfiles|Igual ao do rustyfiles|Igual que en rustyfiles|Wie in rustyfiles|rustyfiles と同じ
Light|Claro|Claro|Hell|ライト
Dark|Escuro|Oscuro|Dunkel|ダーク
Transparency|Transparência|Transparencia|Transparenz|透明効果
Turned off in Windows or rustyfiles|Desligada no Windows ou no rustyfiles|Desactivada en Windows o en rustyfiles|In Windows oder rustyfiles deaktiviert|Windows または rustyfiles でオフ
Security|Segurança|Seguridad|Sicherheit|セキュリティ
Lock when the screen locks|Trancar ao bloquear a tela|Bloquear al bloquear la pantalla|Bei Bildschirmsperre sperren|画面のロック時にロック
When closing with the vault open|Ao fechar com o cofre aberto|Al cerrar con la bóveda abierta|Beim Schließen mit offenem Tresor|開いたままウィンドウを閉じたとき
Keep it open|Manter aberto|Mantener abierta|Offen lassen|開いたままにする
Lock and quit|Trancar e sair|Bloquear y salir|Sperren und beenden|ロックして終了
Usage|Uso|Uso|Nutzung|使い方
Show the folder when opening the vault|Mostrar a pasta ao abrir o cofre|Mostrar la carpeta al abrir la bóveda|Ordner beim Öffnen anzeigen|開いたときにフォルダーを表示
Folder for new vaults|Pasta dos cofres novos|Carpeta para bóvedas nuevas|Ordner für neue Tresore|新しい保管庫の保存先
Change the folder for new vaults|Mudar a pasta dos cofres novos|Cambiar la carpeta para bóvedas nuevas|Ordner für neue Tresore ändern|新しい保管庫の保存先を変更
Done|Concluído|Listo|Fertig|完了
Restore defaults|Restaurar padrão|Restaurar valores|Zurücksetzen|既定に戻す
Where to keep new vaults. Existing ones stay where they are.|Onde guardar os cofres novos. Os que já existem não mudam de lugar.|Dónde guardar las bóvedas nuevas. Las existentes no se mueven.|Speicherort für neue Tresore. Vorhandene bleiben, wo sie sind.|新しい保管庫の保存先です。既存の保管庫は移動しません。
Choose a folder on a disk in this PC.|Escolha uma pasta em um disco deste PC.|Elige una carpeta en un disco de este PC.|Wählen Sie einen Ordner auf einem Datenträger dieses PCs.|この PC のディスク上のフォルダーを選んでください。
Choose a folder outside the vault.|Escolha uma pasta fora do cofre.|Elige una carpeta fuera de la bóveda.|Wählen Sie einen Ordner außerhalb des Tresors.|保管庫の外のフォルダーを選んでください。
Choose a folder on an NTFS disk in this PC.|Escolha uma pasta em um disco NTFS deste PC.|Elige una carpeta en un disco NTFS de este PC.|Wählen Sie einen Ordner auf einem NTFS-Datenträger dieses PCs.|この PC の NTFS ディスク上のフォルダーを選んでください。
Locking…|Trancando…|Bloqueando…|Wird gesperrt…|ロックしています…
Vault locked.|Cofre trancado.|Bóveda bloqueada.|Tresor gesperrt.|保管庫をロックしました。
Files from the vault are open in another program. Close them and lock again.|Há arquivos do cofre abertos em outro programa. Feche-os e tranque de novo.|Hay archivos de la bóveda abiertos en otro programa. Ciérralos y bloquea de nuevo.|Dateien aus dem Tresor sind in einem anderen Programm geöffnet. Schließen Sie sie und sperren Sie erneut.|保管庫のファイルが他のプログラムで開かれています。閉じてからもう一度ロックしてください。
Lock anyway|Trancar mesmo assim|Bloquear igualmente|Trotzdem sperren|強制的にロック
Unsaved changes in those files will be lost.|O que não foi salvo nesses arquivos se perde.|Lo que no se haya guardado en esos archivos se perderá.|Nicht gespeicherte Änderungen in diesen Dateien gehen verloren.|それらのファイルの保存していない内容は失われます。
Locking anyway loses unsaved changes in those files.|Trancar mesmo assim perde o que não foi salvo nesses arquivos.|Si bloqueas igualmente, se pierde lo que no se haya guardado en esos archivos.|Trotzdem sperren verwirft nicht gespeicherte Änderungen in diesen Dateien.|強制的にロックすると、それらのファイルの保存していない内容は失われます。
The vault is still open|O cofre ainda está aberto|La bóveda sigue abierta|Der Tresor ist noch geöffnet|保管庫はまだ開いています
Close its files so it can lock.|Feche os arquivos dele para poder trancar.|Cierra sus archivos para poder bloquearla.|Schließen Sie die Dateien darin, damit er gesperrt werden kann.|ロックするには、中のファイルを閉じてください。
The vault stays open|O cofre continua aberto|La bóveda sigue abierta|Der Tresor bleibt geöffnet|保管庫は開いたままです
Use the icon next to the clock to lock it.|Use o ícone ao lado do relógio para trancar.|Usa el icono junto al reloj para bloquearla.|Sperren Sie ihn über das Symbol neben der Uhr.|時計の横のアイコンからロックできます。
The vault was locked because its helper stopped.|O cofre foi trancado porque o ajudante parou.|La bóveda se bloqueó porque su proceso auxiliar se detuvo.|Der Tresor wurde gesperrt, weil der Hilfsprozess beendet wurde.|補助プロセスが停止したため、保管庫をロックしました。
Vault open|Cofre aberto|Bóveda abierta|Tresor geöffnet|保管庫が開いています
Show|Mostrar|Mostrar|Anzeigen|表示
Minimize|Minimizar|Minimizar|Minimieren|最小化
Close|Fechar|Cerrar|Schließen|閉じる
Zoom|Ampliar|Ampliar|Zoomen|拡大
Time until it locks by itself|Tempo para trancar sozinho|Tiempo hasta que se bloquea sola|Zeit bis zur automatischen Sperre|自動ロックまでの時間
Never|Nunca|Nunca|Nie|しない
1 minute|1 minuto|1 minuto|1 Minute|1 分
{0} minutes|{0} minutos|{0} minutos|{0} Minuten|{0} 分
Couldn't save the settings: {0}|Não consegui salvar os ajustes: {0}|No se pudo guardar la configuración: {0}|Einstellungen konnten nicht gespeichert werden: {0}|設定を保存できませんでした: {0}
The helper didn't respond.|O ajudante não respondeu.|El proceso auxiliar no respondió.|Der Hilfsprozess hat nicht geantwortet.|補助プロセスが応答しませんでした。
Unexpected connection refused.|Conexão inesperada recusada.|Se rechazó una conexión inesperada.|Unerwartete Verbindung abgelehnt.|予期しない接続を拒否しました。
The vault can't open without Windows permission.|Sem a permissão do Windows o cofre não abre.|Sin el permiso de Windows la bóveda no se abre.|Ohne die Windows-Berechtigung lässt sich der Tresor nicht öffnen.|Windows の許可がないと保管庫を開けません。
The helper was closed. Windows locked the vault.|O ajudante foi encerrado. O Windows trancou o cofre.|El proceso auxiliar se cerró. Windows bloqueó la bóveda.|Der Hilfsprozess wurde beendet. Windows hat den Tresor gesperrt.|補助プロセスが終了し、Windows が保管庫をロックしました。
Install Rusty Safe|Instalar o Rusty Safe|Instalar Rusty Safe|Rusty Safe installieren|Rusty Safe のインストール
Update Rusty Safe|Atualizar o Rusty Safe|Actualizar Rusty Safe|Rusty Safe aktualisieren|Rusty Safe の更新
Choose the look. You can change it later in Settings.|Escolha o visual. Dá para mudar depois nas configurações.|Elige el aspecto. Puedes cambiarlo después en Configuración.|Wählen Sie das Aussehen. Sie können es später in den Einstellungen ändern.|見た目を選んでください。後から設定で変更できます。
Create a desktop shortcut|Criar atalho na área de trabalho|Crear un acceso directo en el escritorio|Desktopverknüpfung erstellen|デスクトップにショートカットを作成
It goes to {0}, where only an administrator can replace the program. Windows will ask for permission. Your vaults aren't changed.|Vai para {0}, onde só um administrador pode trocar o programa. O Windows vai pedir permissão. Seus cofres não são alterados.|Se instala en {0}, donde solo un administrador puede reemplazar el programa. Windows pedirá permiso. Tus bóvedas no se modifican.|Installation in {0}, wo nur ein Administrator das Programm ersetzen kann. Windows fragt nach einer Berechtigung. Ihre Tresore werden nicht verändert.|インストール先は {0} です。プログラムを置き換えられるのは管理者だけです。Windows が許可を求めます。保管庫は変更されません。
Rusty Safe is open. It will be locked and closed first.|O Rusty Safe está aberto. Ele será trancado e fechado antes de continuar.|Rusty Safe está abierto. Se bloqueará y cerrará antes de continuar.|Rusty Safe ist geöffnet. Es wird vorher gesperrt und geschlossen.|Rusty Safe が開いています。続行する前にロックして閉じます。
This is Windows Home. Creating vaults requires Pro, Enterprise or Education.|Este Windows é Home. Criar cofres exige a edição Pro, Enterprise ou Education.|Este es Windows Home. Crear bóvedas requiere la edición Pro, Enterprise o Education.|Dies ist Windows Home. Zum Erstellen von Tresoren ist Pro, Enterprise oder Education nötig.|この Windows は Home です。保管庫の作成には Pro、Enterprise、Education のいずれかが必要です。
Install|Instalar|Instalar|Installieren|インストール
Update|Atualizar|Actualizar|Aktualisieren|更新
Cancel|Cancelar|Cancelar|Abbrechen|キャンセル
Rusty Safe is installed|Rusty Safe instalado|Rusty Safe instalado|Rusty Safe ist installiert|インストールが完了しました
It's in the Start menu. To remove it, use Installed apps in Windows Settings.|Ele está no menu Iniciar. Para remover, use Aplicativos instalados, nas Configurações do Windows.|Está en el menú Inicio. Para quitarlo, usa Aplicaciones instaladas en la Configuración de Windows.|Sie finden es im Startmenü. Zum Entfernen öffnen Sie Installierte Apps in den Windows-Einstellungen.|スタート メニューにあります。削除するには、Windows の設定の「インストールされているアプリ」を使ってください。
Open Rusty Safe|Abrir o Rusty Safe|Abrir Rusty Safe|Rusty Safe öffnen|Rusty Safe を開く
Password-protected drive|Unidade protegida por senha|Unidad protegida con contraseña|Passwortgeschütztes Laufwerk|パスワード付きドライブ
Remove Rusty Safe from this PC?\n\nYour vaults and their list are not deleted. To open them without the program, double-click the .vhdx file and enter the password.|Remover o Rusty Safe deste PC?\n\nSeus cofres e a lista deles não são apagados. Para abri-los sem o programa, dê dois cliques no arquivo .vhdx e digite a senha.|¿Quitar Rusty Safe de este PC?\n\nTus bóvedas y su lista no se borran. Para abrirlas sin el programa, haz doble clic en el archivo .vhdx y escribe la contraseña.|Rusty Safe von diesem PC entfernen?\n\nIhre Tresore und deren Liste werden nicht gelöscht. Um sie ohne das Programm zu öffnen, doppelklicken Sie auf die .vhdx-Datei und geben Sie das Passwort ein.|この PC から Rusty Safe を削除しますか?\n\n保管庫とその一覧は削除されません。プログラムなしで開くには、.vhdx ファイルをダブルクリックしてパスワードを入力してください。
Rusty Safe is in use and couldn't be locked. Close its files and try again.|O Rusty Safe está em uso e não deu para trancá-lo. Feche os arquivos dele e tente de novo.|Rusty Safe está en uso y no se pudo bloquear. Cierra sus archivos e inténtalo de nuevo.|Rusty Safe wird verwendet und konnte nicht gesperrt werden. Schließen Sie die Dateien darin und versuchen Sie es erneut.|Rusty Safe は使用中のためロックできませんでした。中のファイルを閉じて、もう一度お試しください。
Without Windows permission, nothing was changed.|Sem a permissão do Windows nada foi alterado.|Sin el permiso de Windows no se cambió nada.|Ohne die Windows-Berechtigung wurde nichts geändert.|Windows の許可がなかったため、何も変更していません。
The program is still in use. Close Rusty Safe and try again.|O programa ainda está em uso. Feche o Rusty Safe e tente de novo.|El programa sigue en uso. Cierra Rusty Safe e inténtalo de nuevo.|Das Programm wird noch verwendet. Schließen Sie Rusty Safe und versuchen Sie es erneut.|プログラムがまだ使用中です。Rusty Safe を閉じて、もう一度お試しください。
Another program called Rusty Safe already exists in {0}. Nothing was changed.|Já existe outro programa chamado Rusty Safe em {0}. Nada foi alterado.|Ya existe otro programa llamado Rusty Safe en {0}. No se cambió nada.|In {0} gibt es bereits ein anderes Programm namens Rusty Safe. Es wurde nichts geändert.|{0} には Rusty Safe という名前の別のプログラムがすでにあります。何も変更していません。
It didn't work (code {0}).|Não deu certo (código {0}).|No funcionó (código {0}).|Das hat nicht geklappt (Code {0}).|完了できませんでした（コード {0}）。
Unexpected error: {0}|Erro inesperado: {0}|Error inesperado: {0}|Unerwarteter Fehler: {0}|予期しないエラー: {0}
A vault is already open.|Já existe um cofre aberto.|Ya hay una bóveda abierta.|Es ist bereits ein Tresor geöffnet.|すでに開いている保管庫があります。
A file with that name already exists.|Já existe um arquivo com esse nome.|Ya existe un archivo con ese nombre.|Es gibt bereits eine Datei mit diesem Namen.|同じ名前のファイルがすでにあります。
The password must have 8 to 256 characters.|A senha precisa ter de 8 a 256 caracteres.|La contraseña debe tener de 8 a 256 caracteres.|Das Passwort muss 8 bis 256 Zeichen haben.|パスワードは 8～256 文字にしてください。
Creating the disk…|Criando o disco…|Creando el disco…|Datenträger wird erstellt…|ディスクを作成しています…
Preparing the space…|Preparando o espaço…|Preparando el espacio…|Speicherplatz wird vorbereitet…|領域を準備しています…
Encrypting…|Criptografando…|Cifrando…|Wird verschlüsselt…|暗号化しています…
Encryption didn't finish within 10 minutes.|A criptografia não terminou em 10 minutos.|El cifrado no terminó en 10 minutos.|Die Verschlüsselung wurde nicht innerhalb von 10 Minuten fertig.|暗号化が 10 分以内に完了しませんでした。
Windows didn't turn on protection.|O Windows não ativou a proteção.|Windows no activó la protección.|Windows hat den Schutz nicht aktiviert.|Windows が保護を有効にしませんでした。
The vault file wasn't found.|O arquivo do cofre não foi encontrado.|No se encontró el archivo de la bóveda.|Die Tresordatei wurde nicht gefunden.|保管庫のファイルが見つかりませんでした。
This file isn't a protected vault.|Este arquivo não é um cofre protegido.|Este archivo no es una bóveda protegida.|Diese Datei ist kein geschützter Tresor.|このファイルは保護された保管庫ではありません。
Incorrect recovery key.|Chave de recuperação incorreta.|Clave de recuperación incorrecta.|Falscher Wiederherstellungsschlüssel.|回復キーが正しくありません。
Incorrect password.|Senha incorreta.|Contraseña incorrecta.|Falsches Passwort.|パスワードが正しくありません。
BitLocker refused to open it (0x{0}).|O BitLocker recusou a abertura (0x{0}).|BitLocker rechazó la apertura (0x{0}).|BitLocker hat das Öffnen abgelehnt (0x{0}).|BitLocker が開くことを拒否しました (0x{0})。
Couldn't lock it (0x{0}).|Não foi possível trancar (0x{0}).|No se pudo bloquear (0x{0}).|Sperren nicht möglich (0x{0}).|ロックできませんでした (0x{0})。
Open the vault first.|Abra o cofre primeiro.|Abre la bóveda primero.|Öffnen Sie zuerst den Tresor.|先に保管庫を開いてください。
This vault is already in use.|Este cofre já está em uso.|Esta bóveda ya está en uso.|Dieser Tresor wird bereits verwendet.|この保管庫はすでに使用中です。
No drive letter is available.|Não há letra de unidade livre.|No hay ninguna letra de unidad libre.|Es ist kein Laufwerkbuchstabe frei.|空いているドライブ文字がありません。
The vault must be a .vhdx file on a disk in this PC.|O cofre precisa ser um arquivo .vhdx em um disco deste PC.|La bóveda debe ser un archivo .vhdx en un disco de este PC.|Der Tresor muss eine .vhdx-Datei auf einem Datenträger dieses PCs sein.|保管庫は、この PC のディスク上の .vhdx ファイルである必要があります。
The vault doesn't have that type of protection.|O cofre não tem esse tipo de proteção.|La bóveda no tiene ese tipo de protección.|Der Tresor hat diese Art von Schutz nicht.|保管庫にはその種類の保護がありません。
Windows refused the step {0} (0x{1}).|O Windows recusou a etapa {0} (0x{1}).|Windows rechazó el paso {0} (0x{1}).|Windows hat den Schritt {0} abgelehnt (0x{1}).|Windows が手順 {0} を拒否しました (0x{1})。
Windows didn't respond in time.|O Windows não respondeu a tempo.|Windows no respondió a tiempo.|Windows hat nicht rechtzeitig geantwortet.|Windows が時間内に応答しませんでした。
";
}
