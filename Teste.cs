// Autoteste do motor. Roda como administrador, só dentro da pasta recebida, com senha aleatória e arquivos de exemplo.
// Uso: teste.exe <pasta vazia>        (o próprio teste chama "teste.exe --morrer <cofre>" para simular queda)
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

static class Teste
{
    static StreamWriter log; static int falhas;
    static void Ver(string nome, bool ok) { if (!ok) falhas++; log.WriteLine((ok ? "PASSOU  " : "FALHOU  ") + nome); log.Flush(); }
    static string Erro(Action a) { try { a(); return null; } catch (Exception e) { return e.Message; } }
    static string Sha(string f) { using (var s = File.OpenRead(f)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)); }
    static bool Contem(string arq, byte[] alvo)
    {
        var buf = new byte[1 << 20]; int resto = 0, n;
        using (var s = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            while ((n = s.Read(buf, resto, buf.Length - resto)) > 0)
            {
                int fim = resto + n;
                if (Encoding.GetEncoding(28591).GetString(buf, 0, fim).IndexOf(Encoding.GetEncoding(28591).GetString(alvo), StringComparison.Ordinal) >= 0) return true;
                resto = Math.Min(alvo.Length, fim); Buffer.BlockCopy(buf, fim - resto, buf, 0, resto);
            }
        return false;
    }

    static int Main(string[] a)
    {
        if (a[0] == "--morrer")
        {
            // Segundo processo: abre, grava e morre sem trancar.
            var x = new Motor(); x.Abrir(a[1], Console.ReadLine(), false, "");
            using (var f = new FileStream(x.Letra + "queda.txt", FileMode.Create)) { var b = Encoding.UTF8.GetBytes("gravado antes da queda"); f.Write(b, 0, b.Length); f.Flush(true); }
            File.WriteAllText(x.Letra + "semflush.txt", new string('a', 300000));
            var preso = File.Open(x.Letra + "queda.txt", FileMode.Open, FileAccess.Read, FileShare.None);
            bool negou = !x.Trancar(false); File.WriteAllText(x.Letra + "negou.txt", negou.ToString()); x.Trancar(false);
            Console.WriteLine(x.Letra); Console.Out.Flush(); Process.GetCurrentProcess().Kill();
        }
        string dir = a[0], cofre = Path.Combine(dir, "exemplo.vhdx");
        log = new StreamWriter(Path.Combine(dir, "resultado.txt"));
        try
        {
            var rnd = new byte[18]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(rnd);
            string senha = Convert.ToBase64String(rnd), nova = "nova-" + senha, chave, letra, sha;
            var marca = Encoding.ASCII.GetBytes("MARCA-SECRETA-DE-TESTE-0123456789");
            var t = Stopwatch.StartNew();
            using (var m = new Motor())
            {
                Ver("senha curta é recusada", Erro(() => m.Criar(cofre, 256, "1234567", "", s => { })) != null && !File.Exists(cofre));
                chave = m.Criar(cofre, 256, senha, "", s => log.WriteLine("        " + s));
                log.WriteLine("        criado em " + t.Elapsed.TotalSeconds.ToString("0.0") + " s em " + m.Letra);
                Ver("cria e abre", m.Aberto && Directory.Exists(m.Letra));
                Ver("chave de recuperação tem 48 dígitos", chave.Replace("-", "").Length == 48);
                letra = m.Letra;
                var big = new byte[20 << 20]; new Random(1).NextBytes(big);
                File.WriteAllBytes(letra + "foto.bin", big);
                using (var f = File.Create(letra + "marca.txt")) for (int i = 0; i < 2000; i++) f.Write(marca, 0, marca.Length);
                sha = Sha(letra + "foto.bin");
                using (var preso = File.Open(letra + "marca.txt", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Ver("não tranca com arquivo em uso", !m.Trancar(false) && m.Aberto && File.Exists(letra + "foto.bin"));
                Directory.CreateDirectory(letra + "sub");
                using (var olho = new FileSystemWatcher(letra + "sub") { EnableRaisingEvents = true })
                    Ver("tranca com uma pasta apenas exibida em outro programa", m.Trancar(false) && !Directory.Exists(letra));
            }
            Ver("a marca não aparece no arquivo do cofre", !Contem(cofre, marca));
            File.WriteAllBytes(Path.Combine(dir, "controle.bin"), marca);
            Ver("controle: a busca acha a marca quando existe", Contem(Path.Combine(dir, "controle.bin"), marca));
            using (var m = new Motor())
            {
                string e = Erro(() => m.Abrir(cofre, senha + "x", false, ""));
                Ver("senha errada: " + e, e == "Senha incorreta." && !m.Aberto);
                m.Abrir(cofre, senha, false, "");
                Ver("reabre e o arquivo está idêntico", Sha(m.Letra + "foto.bin") == sha);
                using (var m2 = new Motor()) { string d = Erro(() => m2.Abrir(cofre, senha, false, "")); Ver("abrir duas vezes: " + d, d != null && m.Aberto); }
                Ver("mostra a mesma chave", m.Chave() == chave);
                m.TrocarSenha(nova); Ver("tranca após trocar senha", m.Trancar(false));
                Ver("senha antiga não abre", Erro(() => m.Abrir(cofre, senha, false, "")) == "Senha incorreta.");
                m.Abrir(cofre, nova, false, ""); Ver("senha nova abre", m.Aberto); m.Trancar(false);
                Ver("chave errada é recusada", Erro(() => m.Abrir(cofre, "111111-111111-111111-111111-111111-111111-111111-111111", true, "")) != null && !m.Aberto);
                m.Abrir(cofre, chave, true, ""); Ver("chave de recuperação abre", Sha(m.Letra + "foto.bin") == sha);
                using (var preso = File.Open(m.Letra + "marca.txt", FileMode.Open, FileAccess.Read)) Ver("tranca à força com arquivo em uso", m.Trancar(true) && !m.Aberto);
            }
            var pi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--morrer \"" + cofre + "\"") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
            var pr = Process.Start(pi); pr.StandardInput.WriteLine(nova); string l = pr.StandardOutput.ReadLine(); pr.WaitForExit();
            Thread.Sleep(3000);
            Ver("processo morto: a unidade " + l + " some", !string.IsNullOrEmpty(l) && !Directory.Exists(l));
            using (var m = new Motor())
            {
                m.Abrir(cofre, nova, false, "");
                Ver("depois da queda pede senha e os dados estão lá", File.ReadAllText(m.Letra + "queda.txt") == "gravado antes da queda" && Sha(m.Letra + "foto.bin") == sha);
                Ver("queda com arquivo em uso: o que foi gravado não se perde", File.ReadAllText(m.Letra + "semflush.txt") == new string('a', 300000) && File.ReadAllText(m.Letra + "negou.txt") == "True");
                m.Trancar(false);
            }
            foreach (int mb in new[] { 128, 501 })
                using (var m = new Motor())
                {
                    string p = Path.Combine(dir, mb + ".vhdx"), dica = "x"; m.Criar(p, mb, senha, "", x => { });
                    var u = new DriveInfo(m.Letra); log.WriteLine("        " + mb + " MB: livres " + (u.AvailableFreeSpace >> 20) + " MB, arquivo " + (new FileInfo(p).Length >> 20) + " MB");
                    File.WriteAllText(m.Letra + "a.txt", dica); bool ok = u.TotalSize <= (long)mb << 20 && u.TotalSize > (long)(mb - 40) << 20 && m.Trancar(false);
                    m.Abrir(p, senha, false, ""); Ver("tamanho livre: " + mb + " MB cria, tranca e reabre", ok && File.ReadAllText(m.Letra + "a.txt") == dica); m.Trancar(false);
                }
            string falso = Path.Combine(dir, "falso.vhdx"); File.WriteAllText(falso, "isto não é um disco");
            using (var m = new Motor()) Ver("arquivo inválido é recusado: ", Erro(() => m.Abrir(falso, senha, false, "")) != null);
        }
        catch (Exception e) { falhas++; log.WriteLine("ERRO    " + e); }
        log.WriteLine("FIM     falhas: " + falhas); log.Close();
        return falhas;
    }
}
