using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BotBench;

/// Bureau Windows invisible « BotBench » : les fenêtres des bots y sont créées, elles ne s'affichent jamais
/// sur le bureau de l'utilisateur et ne peuvent pas lui voler le focus.
public static class HiddenDesktop
{
    public const string Name = "BotBench";
    static IntPtr handle = IntPtr.Zero;

    const uint GENERIC_ALL = 0x10000000;
    const int STARTF_USESTDHANDLES = 0x100, STARTF_USESHOWWINDOW = 0x1;
    const uint CREATE_NO_WINDOW = 0x08000000, CREATE_UNICODE_ENVIRONMENT = 0x400;
    const int HANDLE_FLAG_INHERIT = 1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [StructLayout(LayoutKind.Sequential)]
    struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr devmode, int flags, uint access, IntPtr sa);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool EnumDesktopWindows(IntPtr desk, EnumProc cb, IntPtr l);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr env, string cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SECURITY_ATTRIBUTES sa, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetHandleInformation(IntPtr h, int mask, int flags);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);

    static IntPtr Desk()
    {
        if (handle == IntPtr.Zero)
        {
            handle = CreateDesktop(Name, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
            if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Bureau invisible impossible à créer");
        }
        return handle;
    }

    /// Lance exe+args sur le bureau invisible, stdout/stderr renvoyés vers onLine. Renvoie le Process (suivi par PID).
    public static Process Start(string exe, string args, string cwd, Action<string> onLine)
    {
        Desk();
        var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = true };
        if (!CreatePipe(out var outR, out var outW, ref sa, 0)) throw new Win32Exception();
        if (!CreatePipe(out var inR, out var inW, ref sa, 0)) throw new Win32Exception();
        SetHandleInformation(outR, HANDLE_FLAG_INHERIT, 0);
        SetHandleInformation(inW, HANDLE_FLAG_INHERIT, 0);
        var si = new STARTUPINFO
        {
            cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = "WinSta0\\" + Name,
            dwFlags = STARTF_USESTDHANDLES, hStdInput = inR, hStdOutput = outW, hStdError = outW
        };
        var cmd = new StringBuilder(Launcher.Quote(exe) + " " + args);
        bool ok = CreateProcess(null, cmd, IntPtr.Zero, IntPtr.Zero, true, CREATE_NO_WINDOW, IntPtr.Zero, cwd, ref si, out var pi);
        var err = Marshal.GetLastWin32Error();
        CloseHandle(outW); CloseHandle(inR);
        if (!ok) { CloseHandle(outR); CloseHandle(inW); throw new Win32Exception(err, "CreateProcess"); }
        CloseHandle(pi.hThread);
        Process p;
        try { p = Process.GetProcessById(pi.dwProcessId); }
        finally { CloseHandle(pi.hProcess); }
        var reader = new StreamReader(new FileStream(new SafeFileHandle(outR, true), FileAccess.Read, 4096, false), Encoding.UTF8);
        var t = new Thread(() =>
        {
            try { string l; while ((l = reader.ReadLine()) != null) onLine(l); } catch { }
            reader.Dispose();
            CloseHandle(inW);
        }) { IsBackground = true, Name = "bot-out-" + pi.dwProcessId };
        t.Start();
        return p;
    }

    public static IntPtr FindWindow(int pid)
    {
        if (handle == IntPtr.Zero) return IntPtr.Zero;
        IntPtr found = IntPtr.Zero;
        EnumDesktopWindows(handle, (h, _) =>
        {
            GetWindowThreadProcessId(h, out var p);
            if (p == pid && GetWindowTextLength(h) > 0) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
