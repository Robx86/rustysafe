// The vault engine: a VHDX virtual disk plus BitLocker. Has to run as administrator.
// The disk is attached without PERMANENT_LIFETIME: if this process dies, Windows detaches it and the vault is locked.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class VaultException : Exception { public VaultException(string m) : base(m) { } }

class Engine : IDisposable
{
    const string FVE = @"root\CIMV2\Security\MicrosoftVolumeEncryption", STO = @"root\Microsoft\Windows\Storage";
    IntPtr disk = IntPtr.Zero;
    string volume;                 // \\?\Volume{guid}\
    public string Letter;           // "V:\"
    public bool IsOpen { get { return Letter != null; } }

    // Creates, encrypts and leaves the vault open. Returns the recovery key.
    public string Create(string path, int mb, string password, string taken, Action<string> progress)
    {
        Require(!IsOpen, "A vault is already open.");
        Validate(path);
        Require(!File.Exists(path), "A file with that name already exists.");
        Require(password.Length >= 8 && password.Length <= 256, "The password must have 8 to 256 characters.");
        Require(mb >= 128, "The minimum size is 128 MB.");
        bool created = false;
        try
        {
            progress("Creating the disk…");
            var type = Vhdx(); IntPtr h;
            var p = new CreateParams { Version = 1, Size = (ulong)mb << 20, SectorSize = 512 };
            Win(CreateVirtualDisk(ref type, path, 0x100000, IntPtr.Zero, 0, 0, ref p, IntPtr.Zero, out h));
            created = true;
            CloseHandle(h);
            uint n = Attach(path);

            progress("Preparing the space…");
            using (var d = One(STO, "SELECT * FROM MSFT_Disk WHERE Number=" + n))
            {
                Wmi(d, "Initialize", "PartitionStyle", (ushort)2);
                Wmi(d, "CreatePartition", "UseMaximumSize", true, "AssignDriveLetter", false);
            }
            volume = FindVolume(n);
            using (var v = WaitFor(() => Query(STO, "SELECT * FROM MSFT_Volume").FirstOrDefault(x => volume.Equals(x["Path"] as string, StringComparison.OrdinalIgnoreCase))))
                Wmi(v, "Format", "FileSystem", "NTFS", "FileSystemLabel", "Rusty Safe", "Full", false, "Force", true);

            progress("Encrypting…");
            string key;
            using (var b = BitLocker())
            {
                Wmi(b, "ProtectKeyWithPassphrase", "PassPhrase", password);
                string id = (string)Wmi(b, "ProtectKeyWithNumericalPassword")["VolumeKeyProtectorID"];
                key = (string)Wmi(b, "GetKeyProtectorNumericalPassword", "VolumeKeyProtectorID", id)["NumericalPassword"];
                Wmi(b, "Encrypt", "EncryptionMethod", 7u, "EncryptionFlags", 1u);   // XTS-AES 256. The disk is new, so there is only free space.
                var deadline = DateTime.UtcNow.AddMinutes(10);
                while ((uint)Wmi(b, "GetConversionStatus")["ConversionStatus"] != 1)
                {
                    Require(DateTime.UtcNow < deadline, "Encryption didn't finish within 10 minutes.");
                    Thread.Sleep(300);
                }
                // Never hand over a vault that is not actually protected.
                Require((uint)Wmi(b, "GetProtectionStatus")["ProtectionStatus"] == 1, "Windows didn't turn on protection.");
            }
            AssignLetter(taken);
            return key;
        }
        catch
        {
            Detach();
            if (created) try { File.Delete(path); } catch { }
            throw;
        }
    }

    public void Open(string path, string secret, bool isRecoveryKey, string taken)
    {
        Require(!IsOpen, "A vault is already open.");
        Validate(path);
        Require(File.Exists(path), "The vault file wasn't found.");
        try
        {
            volume = FindVolume(Attach(path));
            using (var b = BitLocker())
            {
                Require((uint)Wmi(b, "GetLockStatus")["LockStatus"] == 1, "This file isn't a protected vault.");
                uint r = isRecoveryKey ? ReturnCode(b, "UnlockWithNumericalPassword", "NumericalPassword", secret)
                                     : ReturnCode(b, "UnlockWithPassphrase", "Passphrase", secret);
                if (r != 0)
                {
                    if ((uint)Wmi(b, "GetLockStatus")["LockStatus"] == 1 && (r >> 16) == 0x8031)
                        throw new VaultException(isRecoveryKey ? "Incorrect recovery key." : "Incorrect password.");
                    throw new VaultException("BitLocker refused to open it (0x" + r.ToString("X8") + ").");
                }
            }
            AssignLetter(taken);
        }
        catch { Detach(); throw; }
    }

    // false = files are in use and nothing was changed.
    // A folder that is only shown does not count as use (rustyfiles keeps its folder open): there is nothing to lose.
    public bool Lock(bool force, int searchMs = 15000)
    {
        if (!IsOpen) return true;
        using (var b = BitLocker())
        {
            uint r = ReturnCode(b, "Lock", "ForceDismount", force);
            if (r != 0 && (uint)Wmi(b, "GetLockStatus")["LockStatus"] != 1)
            {
                FlushVolume();
                if (!force) return !FileInUse(searchMs) && Lock(true);
                throw new VaultException("Couldn't lock it (0x" + r.ToString("X8") + ").");
            }
        }
        Detach();
        return true;
    }

    // Tries to open each file exclusively. When in doubt (no time to look at everything), it answers that files are in use.
    // Limit: walks the whole vault. With hundreds of thousands of files it can run out of time and lock only once the folder is closed.
    bool FileInUse(int ms)
    {
        var t = System.Diagnostics.Stopwatch.StartNew(); var stack = new Stack<DirectoryInfo>(); stack.Push(new DirectoryInfo(Letter));
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            try
            {
                foreach (var x in d.EnumerateFileSystemInfos())
                {
                    if (t.ElapsedMilliseconds > ms) return true;
                    if (x is DirectoryInfo)
                    {
                        if (x.Name != "System Volume Information" && (x.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push((DirectoryInfo)x);
                        continue;
                    }
                    uint access = (x.Attributes & FileAttributes.ReadOnly) != 0 ? 0x80000000 : 0xC0000000;   // asking for write access also reveals a running program
                    using (var h = CreateFile(@"\\?\" + x.FullName, access, 0, IntPtr.Zero, 3, 0x200000, IntPtr.Zero))
                        if (h.IsInvalid) { int e = Marshal.GetLastWin32Error(); if (e != 2 && e != 3) return true; }
                }
            }
            catch (UnauthorizedAccessException) { return true; }
            catch (IOException) { return true; }
        }
        return false;
    }

    // Writes what Windows still holds in memory to the disk, so less is lost if the PC turns off with the vault in use.
    void FlushVolume()
    {
        using (var h = CreateFile(volume.TrimEnd('\\'), 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) if (!h.IsInvalid) FlushFileBuffers(h);
    }

    public void ChangePassword(string newPassword)
    {
        Require(IsOpen, "Open the vault first.");
        Require(newPassword.Length >= 8 && newPassword.Length <= 256, "The password must have 8 to 256 characters.");
        using (var b = BitLocker()) Wmi(b, "ChangePassphrase", "VolumeKeyProtectorID", Protector(b, 8), "NewPassphrase", newPassword);
    }

    public string RecoveryKey()
    {
        Require(IsOpen, "Open the vault first.");
        using (var b = BitLocker()) return (string)Wmi(b, "GetKeyProtectorNumericalPassword", "VolumeKeyProtectorID", Protector(b, 3))["NumericalPassword"];
    }

    public void Dispose() { Detach(); }

    // ---- virtual disk ----
    uint Attach(string path)
    {
        var type = Vhdx(); var p = new OpenParams { Version = 1, RWDepth = 1 };
        int e = OpenVirtualDisk(ref type, path, 0xE0000, 0, ref p, out disk);
        if (e == 32) throw new VaultException("This vault is already in use.");
        Win(e);
        Win(AttachVirtualDisk(disk, IntPtr.Zero, 2 /* no letter: avoids the Windows message */, 0, IntPtr.Zero, IntPtr.Zero));
        var sb = new StringBuilder(260); int t = 520;
        Win(GetVirtualDiskPhysicalPath(disk, ref t, sb));
        return uint.Parse(sb.ToString().ToUpperInvariant().Replace(@"\\.\PHYSICALDRIVE", ""));
    }

    string FindVolume(uint n)
    {
        return WaitFor(() =>
        {
            foreach (var p in Query(STO, "SELECT * FROM MSFT_Partition WHERE DiskNumber=" + n))
                foreach (var a in (p["AccessPaths"] as string[]) ?? new string[0])
                    if (a.StartsWith(@"\\?\Volume{")) return a;
            return null;
        });
    }

    void AssignLetter(string taken)
    {
        string used = (taken + string.Concat(DriveInfo.GetDrives().Select(d => d.Name[0]))).ToUpperInvariant();
        foreach (char c in "VWXYZUTSRQPONMLKJIHGFE")
            if (used.IndexOf(c) < 0 && SetVolumeMountPoint(c + @":\", volume)) { Letter = c + @":\"; return; }
        throw new VaultException("No drive letter is available.");
    }

    void Detach()
    {
        if (Letter != null) DeleteVolumeMountPoint(Letter);
        Letter = null; volume = null;
        if (disk != IntPtr.Zero) { DetachVirtualDisk(disk, 0, 0); CloseHandle(disk); disk = IntPtr.Zero; }
    }

    static void Validate(string c)
    {
        Require(Path.IsPathRooted(c) && c.Length > 3 && c[1] == ':' && Path.GetFullPath(c) == c
            && c.EndsWith(".vhdx", StringComparison.OrdinalIgnoreCase), "The vault must be a .vhdx file on a disk in this PC.");
    }

    // ---- WMI ----
    ManagementObject BitLocker()
    {
        return WaitFor(() => Query(FVE, "SELECT * FROM Win32_EncryptableVolume")
            .FirstOrDefault(x => volume.Equals(x["DeviceID"] as string, StringComparison.OrdinalIgnoreCase)));
    }

    static string Protector(ManagementObject b, uint type)
    {
        var ids = Wmi(b, "GetKeyProtectors", "KeyProtectorType", type)["VolumeKeyProtectorID"] as string[];
        Require(ids != null && ids.Length > 0, "The vault doesn't have that type of protection.");
        return ids[0];
    }

    static List<ManagementObject> Query(string ns, string q)
    {
        using (var s = new ManagementObjectSearcher(ns, q)) return s.Get().Cast<ManagementObject>().ToList();
    }
    static ManagementObject One(string ns, string q) { return WaitFor(() => Query(ns, q).FirstOrDefault()); }

    static ManagementBaseObject Call(ManagementObject o, string m, object[] kv)
    {
        var p = o.GetMethodParameters(m);
        for (int i = 0; i < kv.Length; i += 2) p[(string)kv[i]] = kv[i + 1];
        return o.InvokeMethod(m, p, null);
    }
    static uint ReturnCode(ManagementObject o, string m, params object[] kv) { return Convert.ToUInt32(Call(o, m, kv)["ReturnValue"]); }
    static ManagementBaseObject Wmi(ManagementObject o, string m, params object[] kv)
    {
        var r = Call(o, m, kv); uint c = Convert.ToUInt32(r["ReturnValue"]);
        if (c != 0) throw new VaultException("Windows refused the step " + m + " (0x" + c.ToString("X8") + ").");
        return r;
    }

    static T WaitFor<T>(Func<T> f) where T : class
    {
        for (int i = 0; i < 60; i++) { var r = f(); if (r != null) return r; Thread.Sleep(250); }
        throw new VaultException("Windows didn't respond in time.");
    }
    static void Require(bool ok, string msg) { if (!ok) throw new VaultException(msg); }
    static void Win(int e) { if (e != 0) throw new VaultException(new Win32Exception(e).Message + " (" + e + ")"); }

    // ---- Win32 ----
    [StructLayout(LayoutKind.Sequential)] struct StorageType { public uint Dev; public Guid Vendor; }
    [StructLayout(LayoutKind.Sequential)] struct OpenParams { public int Version; public uint RWDepth; public long r1, r2; }
    [StructLayout(LayoutKind.Sequential)] struct CreateParams { public int Version; public Guid Id; public ulong Size; public uint BlockSize, SectorSize; public IntPtr ParentPath, SourcePath; public long r1, r2, r3, r4, r5, r6, r7, r8; }
    static StorageType Vhdx() { return new StorageType { Dev = 3, Vendor = new Guid("EC984AEC-A0F9-47e9-901F-71415A66345B") }; }
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int CreateVirtualDisk(ref StorageType t, string c, uint access, IntPtr sd, uint flags, uint provider, ref CreateParams p, IntPtr ov, out IntPtr h);
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int OpenVirtualDisk(ref StorageType t, string c, uint access, uint flags, ref OpenParams p, out IntPtr h);
    [DllImport("virtdisk.dll")] static extern int AttachVirtualDisk(IntPtr h, IntPtr sd, uint flags, uint provider, IntPtr p, IntPtr ov);
    [DllImport("virtdisk.dll")] static extern int DetachVirtualDisk(IntPtr h, uint flags, uint provider);
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int GetVirtualDiskPhysicalPath(IntPtr h, ref int bytes, StringBuilder s);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sd, uint mode, uint flags, IntPtr m);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool FlushFileBuffers(Microsoft.Win32.SafeHandles.SafeFileHandle h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetVolumeMountPoint(string p, string v);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteVolumeMountPoint(string p);
}
