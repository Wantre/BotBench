using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace BotBench;

/// Un client Minecraft lancé par BotBench, suivi par son PID (on n'agit jamais sur un autre processus).
public class BotRunner
{
    public Bot Bot;
    public Process Proc;
    public int Pid;
    public long StartTicks;
    public int Port;
    public string Status = "lancement…";
    public string LastState = "";
    public bool Joined;
    public readonly List<string> Log = new();
    public event Action<BotRunner, string> Line;
    public event Action<BotRunner> Exited;
    public int Index;

    public bool Alive
    {
        get
        {
            try { return Proc != null ? !Proc.HasExited : IsOurs(Pid, StartTicks); }
            catch { return false; }
        }
    }

    /// Vérifie qu'un PID est bien le processus que nous avons lancé (même heure de démarrage, java).
    public static bool IsOurs(int pid, long startTicks)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.HasExited) return false;
            if (!p.ProcessName.StartsWith("java", StringComparison.OrdinalIgnoreCase)) return false;
            return Math.Abs(p.StartTime.ToUniversalTime().Ticks - startTicks) < TimeSpan.TicksPerSecond * 2;
        }
        catch { return false; }
    }

    public void Emit(string line)
    {
        lock (Log) { Log.Add(line); if (Log.Count > 5000) Log.RemoveRange(0, 1000); }
        if (line.Contains("Setting user:")) Status = "démarrage du jeu…";
        else if (line.Contains("Connecting to")) Status = "connexion au serveur…";
        else if (line.Contains("joined the game") || line.Contains("a rejoint la partie") || (line.Contains("[CHAT]") && !Joined))
        { Joined = true; Status = "en jeu"; }
        else if (line.Contains("Disconnected from server") || line.Contains("Connection lost") || line.Contains("disconnect.") || line.Contains("Kicked"))
        { Joined = false; Status = "déconnecté"; }
        else if (line.Contains("Stopping!")) Status = "fermeture…";
        else if (line.Contains("#@!@# Game crashed!") || line.Contains("---- Minecraft Crash Report ----")) Status = "CRASH (voir console)";
        Line?.Invoke(this, line);
    }

    public static BotRunner Start(Launcher.LaunchSpec spec, Bot bot, int port, int javaMajor, bool hidden)
    {
        var r = new BotRunner { Bot = bot, Port = port, Hidden = hidden };
        string argFile = null;
        if (javaMajor >= 9)
        {
            // fichier d'arguments : évite la limite de 32 767 caractères de Windows (classpath long)
            argFile = Path.Combine(spec.GameDir, "botbench-args.txt");
            File.WriteAllLines(argFile, spec.Args.Select(a => "\"" + a.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""));
        }
        Process p;
        if (hidden)
        {
            var args = argFile != null ? Launcher.Quote("@" + argFile) : string.Join(" ", spec.Args.Select(Launcher.Quote));
            p = HiddenDesktop.Start(spec.Java, args, spec.GameDir, r.Emit);
        }
        else
        {
            var psi = new ProcessStartInfo(spec.Java)
            {
                WorkingDirectory = spec.GameDir, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            if (argFile != null) psi.ArgumentList.Add("@" + argFile);
            else foreach (var a in spec.Args) psi.ArgumentList.Add(a);
            psi.Environment.Remove("JAVA_TOOL_OPTIONS");
            psi.Environment.Remove("_JAVA_OPTIONS");
            p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) r.Emit(e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) r.Emit(e.Data); };
            p.Start();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
        }
        r.Proc = p; r.Pid = p.Id;
        try { r.StartTicks = p.StartTime.ToUniversalTime().Ticks; } catch { }
        p.EnableRaisingEvents = true;
        p.Exited += (_, _) => { r.Status = "arrêté (code " + SafeExit(p) + ")"; r.Exited?.Invoke(r); };
        if (p.HasExited) { r.Status = "arrêté (code " + SafeExit(p) + ")"; }
        return r;
    }

    public bool Hidden;
    public object Position;   // {x,y,z,dim,health} pour l'UI, null hors partie

    static string SafeExit(Process p) { try { return p.ExitCode.ToString(); } catch { return "?"; } }

    /// Arrêt propre via le compagnon (« quit »), puis arrêt forcé du seul arbre de ce PID si besoin.
    public async Task Stop(bool force = false)
    {
        if (!Alive) return;
        if (!force && Port > 0)
        {
            try { await Companion.Send(Port, "quit", 1500); } catch { }
            for (int i = 0; i < 20 && Alive; i++) await Task.Delay(250);
        }
        if (!Alive) return;
        try
        {
            if (Proc != null) Proc.Kill(true);
            else if (IsOurs(Pid, StartTicks)) { using var p = Process.GetProcessById(Pid); p.Kill(true); }
        }
        catch { }
        Status = "arrêté";
    }

    // ------------------------------------------------------------------ fenêtres

    /// Place la fenêtre du bot (cascade / réduite) sans l'activer, et rend le focus à la fenêtre qui l'avait.
    public async Task ManageWindow(Settings s, int index, IntPtr previousForeground, CancellationToken ct)
    {
        if (Hidden) return; // bureau invisible : rien à placer, aucun focus possible
        IntPtr h = IntPtr.Zero;
        for (int i = 0; i < 600 && !ct.IsCancellationRequested && Alive; i++) // jusqu'à 2 min
        {
            h = Win32.FindMainWindow(Pid);
            if (h != IntPtr.Zero) break;
            await Task.Delay(200, ct);
        }
        if (h == IntPtr.Zero) return;
        // la fenêtre GLFW peut prendre le focus à l'affichage : on surveille ~25 s
        for (int i = 0; i < 100 && !ct.IsCancellationRequested && Alive; i++)
        {
            if (s.Minimized) Win32.ShowWindowAsync(h, Win32.SW_SHOWMINNOACTIVE);
            else if (s.Cascade && i == 0)
                Win32.SetWindowPos(h, IntPtr.Zero, 40 + index * s.CascadeStep, 40 + index * s.CascadeStep, 0, 0,
                    Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            if (s.NoFocusSteal && previousForeground != IntPtr.Zero && Win32.GetForegroundWindow() == h)
            {
                Win32.SetWindowPos(h, Win32.HWND_BOTTOM, 0, 0, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOMOVE | Win32.SWP_NOACTIVATE);
                Win32.GiveFocus(previousForeground);
            }
            await Task.Delay(250, ct);
        }
    }
}

public static class Win32
{
    public const int SW_SHOWMINNOACTIVE = 7, SW_SHOWNOACTIVATE = 4, SW_RESTORE = 9;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
    public static readonly IntPtr HWND_BOTTOM = new(1);

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    delegate bool EnumProc(IntPtr h, IntPtr l);

    public static IntPtr FindMainWindow(int pid)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var p);
            if (p == pid && IsWindowVisible(h) && GetWindowTextLength(h) > 0) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static string Title(IntPtr h)
    {
        var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString();
    }

    public static int WindowPid(IntPtr h) { GetWindowThreadProcessId(h, out var p); return (int)p; }

    /// Redonne le focus à la fenêtre d'origine (astuce AttachThreadInput, sans clic simulé).
    public static void GiveFocus(IntPtr target)
    {
        var fg = GetForegroundWindow();
        var t1 = GetWindowThreadProcessId(fg, out _);
        var t2 = GetCurrentThreadId();
        AttachThreadInput(t2, t1, true);
        SetForegroundWindow(target);
        AttachThreadInput(t2, t1, false);
    }

    /// Fenêtres Minecraft/jeu visibles qui n'appartiennent pas à BotBench (pour prévenir avant de lancer).
    public static List<string> ForeignGameWindows(HashSet<int> ourPids)
    {
        var res = new List<string>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0) return true;
            GetWindowThreadProcessId(h, out var p);
            if (ourPids.Contains((int)p)) return true;
            var t = Title(h);
            if (t.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase)) res.Add(t);
            return true;
        }, IntPtr.Zero);
        return res;
    }
}

/// Client du mod compagnon : une ligne de texte vers 127.0.0.1:port, une ligne de réponse.
public static class Companion
{
    public static async Task<string> Send(int port, string line, int timeoutMs = 3000)
    {
        using var tcp = new TcpClient();
        using var cts = new CancellationTokenSource(timeoutMs);
        await tcp.ConnectAsync(System.Net.IPAddress.Loopback, port, cts.Token);
        var ns = tcp.GetStream();
        var data = Encoding.UTF8.GetBytes(line.Replace("\r", " ").Replace("\n", " ") + "\n");
        await ns.WriteAsync(data, cts.Token);
        using var rd = new StreamReader(ns, Encoding.UTF8);
        var resp = await rd.ReadLineAsync(cts.Token);
        return resp ?? "";
    }
}
