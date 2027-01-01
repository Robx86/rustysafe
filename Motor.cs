// Motor do cofre: disco virtual VHDX + BitLocker. Precisa rodar como administrador.
// O disco é anexado sem PERMANENT_LIFETIME: se este processo morrer, o Windows o solta e o cofre fica trancado.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class ErroCofre : Exception { public ErroCofre(string m) : base(m) { } }

class Motor : IDisposable
{
    const string FVE = @"root\CIMV2\Security\MicrosoftVolumeEncryption", STO = @"root\Microsoft\Windows\Storage";
    IntPtr disco = IntPtr.Zero;
    string volume;                 // \\?\Volume{guid}\
    public string Letra;           // "V:\"
    public bool Aberto { get { return Letra != null; } }

    // Cria, criptografa e deixa aberto. Devolve a chave de recuperação.
    public string Criar(string caminho, int mb, string senha, string ocupadas, Action<string> passo)
    {
        Exigir(!Aberto, "Já existe um cofre aberto.");
        Validar(caminho);
        Exigir(!File.Exists(caminho), "Já existe um arquivo com esse nome.");
        Exigir(senha.Length >= 8 && senha.Length <= 256, "A senha precisa ter de 8 a 256 caracteres.");
        Exigir(mb >= 128, "O tamanho mínimo é 128 MB.");
        bool criei = false;
        try
        {
            passo("Criando o disco…");
            var tipo = Vhdx(); IntPtr h;
            var p = new CriarParams { Version = 1, Tamanho = (ulong)mb << 20, Setor = 512 };
            Win(CreateVirtualDisk(ref tipo, caminho, 0x100000, IntPtr.Zero, 0, 0, ref p, IntPtr.Zero, out h));
            criei = true;
            CloseHandle(h);
            uint n = Anexar(caminho);

            passo("Preparando o espaço…");
            using (var d = Um(STO, "SELECT * FROM MSFT_Disk WHERE Number=" + n))
            {
                Wmi(d, "Initialize", "PartitionStyle", (ushort)2);
                Wmi(d, "CreatePartition", "UseMaximumSize", true, "AssignDriveLetter", false);
            }
            volume = AcharVolume(n);
            using (var v = Esperar(() => Consultar(STO, "SELECT * FROM MSFT_Volume").FirstOrDefault(x => volume.Equals(x["Path"] as string, StringComparison.OrdinalIgnoreCase))))
                Wmi(v, "Format", "FileSystem", "NTFS", "FileSystemLabel", "Rusty Safe", "Full", false, "Force", true);

            passo("Criptografando…");
            string chave;
            using (var b = Bit())
            {
                Wmi(b, "ProtectKeyWithPassphrase", "PassPhrase", senha);
                string id = (string)Wmi(b, "ProtectKeyWithNumericalPassword")["VolumeKeyProtectorID"];
                chave = (string)Wmi(b, "GetKeyProtectorNumericalPassword", "VolumeKeyProtectorID", id)["NumericalPassword"];
                Wmi(b, "Encrypt", "EncryptionMethod", 7u, "EncryptionFlags", 1u);   // XTS-AES 256; o disco é novo, só há espaço vazio
                var fim = DateTime.UtcNow.AddMinutes(10);
                while ((uint)Wmi(b, "GetConversionStatus")["ConversionStatus"] != 1)
                {
                    Exigir(DateTime.UtcNow < fim, "A criptografia não terminou em 10 minutos.");
                    Thread.Sleep(300);
                }
                // Nunca entregar um cofre que não esteja de fato protegido.
                Exigir((uint)Wmi(b, "GetProtectionStatus")["ProtectionStatus"] == 1, "O Windows não ativou a proteção.");
            }
            DarLetra(ocupadas);
            return chave;
        }
        catch
        {
            Soltar();
            if (criei) try { File.Delete(caminho); } catch { }
            throw;
        }
    }

    public void Abrir(string caminho, string segredo, bool recuperacao, string ocupadas)
    {
        Exigir(!Aberto, "Já existe um cofre aberto.");
        Validar(caminho);
        Exigir(File.Exists(caminho), "O arquivo do cofre não foi encontrado.");
        try
        {
            volume = AcharVolume(Anexar(caminho));
            using (var b = Bit())
            {
                Exigir((uint)Wmi(b, "GetLockStatus")["LockStatus"] == 1, "Este arquivo não é um cofre protegido.");
                uint r = recuperacao ? Codigo(b, "UnlockWithNumericalPassword", "NumericalPassword", segredo)
                                     : Codigo(b, "UnlockWithPassphrase", "Passphrase", segredo);
                if (r != 0)
                {
                    if ((uint)Wmi(b, "GetLockStatus")["LockStatus"] == 1 && (r >> 16) == 0x8031)
                        throw new ErroCofre(recuperacao ? "Chave de recuperação incorreta." : "Senha incorreta.");
                    throw new ErroCofre("O BitLocker recusou a abertura (0x" + r.ToString("X8") + ").");
                }
            }
            DarLetra(ocupadas);
        }
        catch { Soltar(); throw; }
    }

    // false = há arquivos em uso e nada foi alterado.
    // Pasta apenas exibida (o rustyfiles mantém a dele aberta) não conta como uso: não há o que perder.
    public bool Trancar(bool forcar, int msProcura = 15000)
    {
        if (!Aberto) return true;
        using (var b = Bit())
        {
            uint r = Codigo(b, "Lock", "ForceDismount", forcar);
            if (r != 0 && (uint)Wmi(b, "GetLockStatus")["LockStatus"] != 1)
            {
                Gravar();
                if (!forcar) return !ArquivoEmUso(msProcura) && Trancar(true);
                throw new ErroCofre("Não foi possível trancar (0x" + r.ToString("X8") + ").");
            }
        }
        Soltar();
        return true;
    }

    // Tenta abrir cada arquivo com exclusividade. Na dúvida (sem tempo para olhar tudo), responde que há uso.
    // ponytail: percorre o cofre inteiro; com centenas de milhares de arquivos pode estourar o prazo e só trancar com a pasta fechada.
    bool ArquivoEmUso(int ms)
    {
        var t = System.Diagnostics.Stopwatch.StartNew(); var pilha = new Stack<DirectoryInfo>(); pilha.Push(new DirectoryInfo(Letra));
        while (pilha.Count > 0)
        {
            var d = pilha.Pop();
            try
            {
                foreach (var x in d.EnumerateFileSystemInfos())
                {
                    if (t.ElapsedMilliseconds > ms) return true;
                    if (x is DirectoryInfo)
                    {
                        if (x.Name != "System Volume Information" && (x.Attributes & FileAttributes.ReparsePoint) == 0) pilha.Push((DirectoryInfo)x);
                        continue;
                    }
                    uint acesso = (x.Attributes & FileAttributes.ReadOnly) != 0 ? 0x80000000 : 0xC0000000;   // escrita também denuncia programa em execução
                    using (var h = CreateFile(@"\\?\" + x.FullName, acesso, 0, IntPtr.Zero, 3, 0x200000, IntPtr.Zero))
                        if (h.IsInvalid) { int e = Marshal.GetLastWin32Error(); if (e != 2 && e != 3) return true; }
                }
            }
            catch (UnauthorizedAccessException) { return true; }
            catch (IOException) { return true; }
        }
        return false;
    }

    // Passa para o disco o que o Windows ainda guarda em memória: reduz a perda se o PC desligar com o cofre em uso.
    void Gravar()
    {
        using (var h = CreateFile(volume.TrimEnd('\\'), 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) if (!h.IsInvalid) FlushFileBuffers(h);
    }

    public void TrocarSenha(string nova)
    {
        Exigir(Aberto, "Abra o cofre primeiro.");
        Exigir(nova.Length >= 8 && nova.Length <= 256, "A senha precisa ter de 8 a 256 caracteres.");
        using (var b = Bit()) Wmi(b, "ChangePassphrase", "VolumeKeyProtectorID", Protetor(b, 8), "NewPassphrase", nova);
    }

    public string Chave()
    {
        Exigir(Aberto, "Abra o cofre primeiro.");
        using (var b = Bit()) return (string)Wmi(b, "GetKeyProtectorNumericalPassword", "VolumeKeyProtectorID", Protetor(b, 3))["NumericalPassword"];
    }

    public void Dispose() { Soltar(); }

    // ---- disco virtual ----
    uint Anexar(string caminho)
    {
        var tipo = Vhdx(); var p = new AbrirParams { Version = 1, RWDepth = 1 };
        int e = OpenVirtualDisk(ref tipo, caminho, 0xE0000, 0, ref p, out disco);
        if (e == 32) throw new ErroCofre("Este cofre já está em uso.");
        Win(e);
        Win(AttachVirtualDisk(disco, IntPtr.Zero, 2 /* sem letra: evita o aviso do Windows */, 0, IntPtr.Zero, IntPtr.Zero));
        var sb = new StringBuilder(260); int t = 520;
        Win(GetVirtualDiskPhysicalPath(disco, ref t, sb));
        return uint.Parse(sb.ToString().ToUpperInvariant().Replace(@"\\.\PHYSICALDRIVE", ""));
    }

    string AcharVolume(uint n)
    {
        return Esperar(() =>
        {
            foreach (var p in Consultar(STO, "SELECT * FROM MSFT_Partition WHERE DiskNumber=" + n))
                foreach (var a in (p["AccessPaths"] as string[]) ?? new string[0])
                    if (a.StartsWith(@"\\?\Volume{")) return a;
            return null;
        });
    }

    void DarLetra(string ocupadas)
    {
        string usadas = (ocupadas + string.Concat(DriveInfo.GetDrives().Select(d => d.Name[0]))).ToUpperInvariant();
        foreach (char c in "VWXYZUTSRQPONMLKJIHGFE")
            if (usadas.IndexOf(c) < 0 && SetVolumeMountPoint(c + @":\", volume)) { Letra = c + @":\"; return; }
        throw new ErroCofre("Não há letra de unidade livre.");
    }

    void Soltar()
    {
        if (Letra != null) DeleteVolumeMountPoint(Letra);
        Letra = null; volume = null;
        if (disco != IntPtr.Zero) { DetachVirtualDisk(disco, 0, 0); CloseHandle(disco); disco = IntPtr.Zero; }
    }

    static void Validar(string c)
    {
        Exigir(Path.IsPathRooted(c) && c.Length > 3 && c[1] == ':' && Path.GetFullPath(c) == c
            && c.EndsWith(".vhdx", StringComparison.OrdinalIgnoreCase), "O cofre precisa ser um arquivo .vhdx em um disco deste PC.");
    }

    // ---- WMI ----
    ManagementObject Bit()
    {
        return Esperar(() => Consultar(FVE, "SELECT * FROM Win32_EncryptableVolume")
            .FirstOrDefault(x => volume.Equals(x["DeviceID"] as string, StringComparison.OrdinalIgnoreCase)));
    }

    static string Protetor(ManagementObject b, uint tipo)
    {
        var ids = Wmi(b, "GetKeyProtectors", "KeyProtectorType", tipo)["VolumeKeyProtectorID"] as string[];
        Exigir(ids != null && ids.Length > 0, "O cofre não tem esse tipo de proteção.");
        return ids[0];
    }

    static List<ManagementObject> Consultar(string ns, string q)
    {
        using (var s = new ManagementObjectSearcher(ns, q)) return s.Get().Cast<ManagementObject>().ToList();
    }
    static ManagementObject Um(string ns, string q) { return Esperar(() => Consultar(ns, q).FirstOrDefault()); }

    static ManagementBaseObject Chamar(ManagementObject o, string m, object[] kv)
    {
        var p = o.GetMethodParameters(m);
        for (int i = 0; i < kv.Length; i += 2) p[(string)kv[i]] = kv[i + 1];
        return o.InvokeMethod(m, p, null);
    }
    static uint Codigo(ManagementObject o, string m, params object[] kv) { return Convert.ToUInt32(Chamar(o, m, kv)["ReturnValue"]); }
    static ManagementBaseObject Wmi(ManagementObject o, string m, params object[] kv)
    {
        var r = Chamar(o, m, kv); uint c = Convert.ToUInt32(r["ReturnValue"]);
        if (c != 0) throw new ErroCofre("O Windows recusou a etapa " + m + " (0x" + c.ToString("X8") + ").");
        return r;
    }

    static T Esperar<T>(Func<T> f) where T : class
    {
        for (int i = 0; i < 60; i++) { var r = f(); if (r != null) return r; Thread.Sleep(250); }
        throw new ErroCofre("O Windows não respondeu a tempo.");
    }
    static void Exigir(bool ok, string msg) { if (!ok) throw new ErroCofre(msg); }
    static void Win(int e) { if (e != 0) throw new ErroCofre(new Win32Exception(e).Message + " (" + e + ")"); }

    // ---- Win32 ----
    [StructLayout(LayoutKind.Sequential)] struct Tipo { public uint Dev; public Guid Vendor; }
    [StructLayout(LayoutKind.Sequential)] struct AbrirParams { public int Version; public uint RWDepth; public long r1, r2; }
    [StructLayout(LayoutKind.Sequential)] struct CriarParams { public int Version; public Guid Id; public ulong Tamanho; public uint Bloco, Setor; public IntPtr Pai, Origem; public long r1, r2, r3, r4, r5, r6, r7, r8; }
    static Tipo Vhdx() { return new Tipo { Dev = 3, Vendor = new Guid("EC984AEC-A0F9-47e9-901F-71415A66345B") }; }
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int CreateVirtualDisk(ref Tipo t, string c, uint acesso, IntPtr sd, uint flags, uint prov, ref CriarParams p, IntPtr ov, out IntPtr h);
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int OpenVirtualDisk(ref Tipo t, string c, uint acesso, uint flags, ref AbrirParams p, out IntPtr h);
    [DllImport("virtdisk.dll")] static extern int AttachVirtualDisk(IntPtr h, IntPtr sd, uint flags, uint prov, IntPtr p, IntPtr ov);
    [DllImport("virtdisk.dll")] static extern int DetachVirtualDisk(IntPtr h, uint flags, uint prov);
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int GetVirtualDiskPhysicalPath(IntPtr h, ref int bytes, StringBuilder s);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint acesso, uint comp, IntPtr sd, uint modo, uint flags, IntPtr m);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool FlushFileBuffers(Microsoft.Win32.SafeHandles.SafeFileHandle h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetVolumeMountPoint(string p, string v);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteVolumeMountPoint(string p);
}
