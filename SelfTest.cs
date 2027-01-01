// Self-test for the engine. Runs as administrator, only inside the folder it is given, with a random password and sample files.
// Usage: selftest.exe <empty folder>        (the test itself runs "selftest.exe --die <vault>" to simulate a crash)
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

static class SelfTest
{
    static StreamWriter log; static int failures;
    static void Check(string name, bool ok) { if (!ok) failures++; log.WriteLine((ok ? "PASSED  " : "FAILED  ") + name); log.Flush(); }
    static string ErrorOf(Action a) { try { a(); return null; } catch (Exception e) { return e.Message; } }
    static string Sha(string f) { using (var s = File.OpenRead(f)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)); }
    static bool FileContains(string file, byte[] target)
    {
        var buf = new byte[1 << 20]; int rest = 0, n;
        using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            while ((n = s.Read(buf, rest, buf.Length - rest)) > 0)
            {
                int end = rest + n;
                if (Encoding.GetEncoding(28591).GetString(buf, 0, end).IndexOf(Encoding.GetEncoding(28591).GetString(target), StringComparison.Ordinal) >= 0) return true;
                rest = Math.Min(target.Length, end); Buffer.BlockCopy(buf, end - rest, buf, 0, rest);
            }
        return false;
    }

    static int Main(string[] a)
    {
        if (a[0] == "--die")
        {
            // Second process: opens, writes and dies without locking.
            var x = new Engine(); x.Open(a[1], Console.ReadLine(), false, "");
            using (var f = new FileStream(x.Letter + "crash.txt", FileMode.Create)) { var b = Encoding.UTF8.GetBytes("written before the crash"); f.Write(b, 0, b.Length); f.Flush(true); }
            File.WriteAllText(x.Letter + "noflush.txt", new string('a', 300000));
            var held = File.Open(x.Letter + "crash.txt", FileMode.Open, FileAccess.Read, FileShare.None);
            bool refused = !x.Lock(false); File.WriteAllText(x.Letter + "refused.txt", refused.ToString()); x.Lock(false);
            Console.WriteLine(x.Letter); Console.Out.Flush(); Process.GetCurrentProcess().Kill();
        }
        string dir = a[0], vault = Path.Combine(dir, "sample.vhdx");
        log = new StreamWriter(Path.Combine(dir, "result.txt"));
        try
        {
            var rnd = new byte[18]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(rnd);
            string password = Convert.ToBase64String(rnd), newPassword = "new-" + password, key, letter, sha;
            var marker = Encoding.ASCII.GetBytes("SECRET-TEST-MARKER-0123456789");
            var t = Stopwatch.StartNew();
            using (var m = new Engine())
            {
                Check("refuses a short password", ErrorOf(() => m.Create(vault, 256, "1234567", "", s => { })) != null && !File.Exists(vault));
                key = m.Create(vault, 256, password, "", s => log.WriteLine("        " + s));
                log.WriteLine("        created in " + t.Elapsed.TotalSeconds.ToString("0.0") + " s on " + m.Letter);
                Check("creates and opens", m.IsOpen && Directory.Exists(m.Letter));
                Check("recovery key has 48 digits", key.Replace("-", "").Length == 48);
                letter = m.Letter;
                var big = new byte[20 << 20]; new Random(1).NextBytes(big);
                File.WriteAllBytes(letter + "photo.bin", big);
                using (var f = File.Create(letter + "marker.txt")) for (int i = 0; i < 2000; i++) f.Write(marker, 0, marker.Length);
                sha = Sha(letter + "photo.bin");
                using (var held = File.Open(letter + "marker.txt", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Check("does not lock while a file is in use", !m.Lock(false) && m.IsOpen && File.Exists(letter + "photo.bin"));
                Directory.CreateDirectory(letter + "sub");
                using (var watcher = new FileSystemWatcher(letter + "sub") { EnableRaisingEvents = true })
                    Check("locks while another program only shows a folder", m.Lock(false) && !Directory.Exists(letter));
            }
            Check("the marker cannot be found in the vault file", !FileContains(vault, marker));
            File.WriteAllBytes(Path.Combine(dir, "control.bin"), marker);
            Check("control: the search finds the marker when it is there", FileContains(Path.Combine(dir, "control.bin"), marker));
            using (var m = new Engine())
            {
                string e = ErrorOf(() => m.Open(vault, password + "x", false, ""));
                Check("wrong password: " + e, e == "Incorrect password." && !m.IsOpen);
                m.Open(vault, password, false, "");
                Check("opens again and the file is identical", Sha(m.Letter + "photo.bin") == sha);
                using (var m2 = new Engine()) { string d = ErrorOf(() => m2.Open(vault, password, false, "")); Check("opening twice: " + d, d != null && m.IsOpen); }
                Check("shows the same key", m.RecoveryKey() == key);
                m.ChangePassword(newPassword); Check("locks after a password change", m.Lock(false));
                Check("the old password does not open it", ErrorOf(() => m.Open(vault, password, false, "")) == "Incorrect password.");
                m.Open(vault, newPassword, false, ""); Check("the new password opens it", m.IsOpen); m.Lock(false);
                Check("refuses a wrong key", ErrorOf(() => m.Open(vault, "111111-111111-111111-111111-111111-111111-111111-111111", true, "")) != null && !m.IsOpen);
                m.Open(vault, key, true, ""); Check("the recovery key opens it", Sha(m.Letter + "photo.bin") == sha);
                using (var held = File.Open(m.Letter + "marker.txt", FileMode.Open, FileAccess.Read)) Check("forces the lock with a file in use", m.Lock(true) && !m.IsOpen);
            }
            var pi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--die \"" + vault + "\"") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
            var pr = Process.Start(pi); pr.StandardInput.WriteLine(newPassword); string l = pr.StandardOutput.ReadLine(); pr.WaitForExit();
            Thread.Sleep(3000);
            Check("killed process: drive " + l + " goes away", !string.IsNullOrEmpty(l) && !Directory.Exists(l));
            using (var m = new Engine())
            {
                m.Open(vault, newPassword, false, "");
                Check("asks for the password after a crash and the data is there", File.ReadAllText(m.Letter + "crash.txt") == "written before the crash" && Sha(m.Letter + "photo.bin") == sha);
                Check("a crash with a file in use loses nothing already written", File.ReadAllText(m.Letter + "noflush.txt") == new string('a', 300000) && File.ReadAllText(m.Letter + "refused.txt") == "True");
                m.Lock(false);
            }
            foreach (int mb in new[] { 128, 501 })
                using (var m = new Engine())
                {
                    string p = Path.Combine(dir, mb + ".vhdx"), hint = "x"; m.Create(p, mb, password, "", x => { });
                    var u = new DriveInfo(m.Letter); log.WriteLine("        " + mb + " MB: free " + (u.AvailableFreeSpace >> 20) + " MB, file " + (new FileInfo(p).Length >> 20) + " MB");
                    File.WriteAllText(m.Letter + "a.txt", hint); bool ok = u.TotalSize <= (long)mb << 20 && u.TotalSize > (long)(mb - 40) << 20 && m.Lock(false);
                    m.Open(p, password, false, ""); Check("custom size: " + mb + " MB creates, locks and opens again", ok && File.ReadAllText(m.Letter + "a.txt") == hint); m.Lock(false);
                }
            string fake = Path.Combine(dir, "fake.vhdx"); File.WriteAllText(fake, "this is not a disk");
            using (var m = new Engine()) Check("refuses an invalid file", ErrorOf(() => m.Open(fake, password, false, "")) != null);
        }
        catch (Exception e) { failures++; log.WriteLine("ERROR   " + e); }
        log.WriteLine("END     failures: " + failures); log.Close();
        return failures;
    }
}
