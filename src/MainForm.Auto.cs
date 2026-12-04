using Microsoft.Web.WebView2.Core;

namespace BotBench;

/// Mode automatique (ligne de commande) : utile pour les scripts de test.
///   BotBench.exe --server localhost:25565 --profile "Fabric 26.1.2" --mc 26.1.2 --loader fabric
///                --mods "a.jar;b.jar" --launch Bot1,Bot2 --send "chat Bonjour|cmd list" --capture
///                --stop-after 30 --snap C:\captures --exit   (--prepare : préparer le profil sans lancer)
/// Démarre après le premier « app.ready » de l'interface.
public partial class MainForm
{
    int autoState;          // 0 rien, 1 lancés (attente), 2 terminé
    DateTime autoDeadline, autoStopAt = DateTime.MaxValue;
    List<BotRunner> autoRunners = new();
    bool autoBusy;

    async Task AutoRun()
    {
        var c = Program.Cli;
        if (c.Count == 0) return;
        if (c.ContainsKey("snap")) { WindowState = FormWindowState.Normal; Size = new Size(1280, 800); }
        var shown = c.Where(kv => kv.Key is not ("noactivate" or "devtools")).ToList();
        if (shown.Count == 0) return;
        Log("Mode automatique : " + string.Join(" ", shown.Select(kv => $"--{kv.Key} {kv.Value}")));
        if (c.TryGetValue("server", out var sv)) { SelectServer(sv); PostServers(); }
        if (c.TryGetValue("profile", out var pn))
        {
            var p = S.FindProfile(pn);
            if (p == null)
            {
                p = new Profile { Name = pn, Folder = Paths.UniqueFolder(Paths.Profiles, pn) };
                S.Profiles.Add(p);
            }
            if (c.TryGetValue("mc", out var mc)) p.McVersion = mc;
            if (c.TryGetValue("loader", out var ld)) p.Loader = ld;
            if (c.TryGetValue("loader-version", out var lv)) p.LoaderVersion = lv;
            SelectProfile(p.Name);
        }
        if (c.TryGetValue("mods", out var mods)) AddModFiles(CurProfile, mods.Split(';', StringSplitOptions.RemoveEmptyEntries));
        if (c.ContainsKey("ping")) await DoPing(currentServer);
        await Task.Delay(800); FlushLogs();
        if (c.ContainsKey("prepare")) { await PrepareNamedProfile(CurProfile?.Name); FlushLogs(); }
        if (!c.TryGetValue("launch", out var names))
        {
            await Task.Delay(1200); FlushLogs(); await Snap("interface");
            if (c.ContainsKey("exit")) Close();
            return;
        }

        var list = new List<Bot>();
        foreach (var n in names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var b = S.Bots.FirstOrDefault(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
            if (b == null) { if (!OfflineUuid.ValidName(n)) { Log($"Pseudo invalide : {n}"); continue; } b = CreateBot(n); }
            if (CurProfile != null) b.Profile = CurProfile.Name;
            list.Add(b);
        }
        S.Save(); PostBots();
        await Task.Delay(500);
        await Snap("1_avant_lancement");
        await LaunchBots(list);
        autoRunners = list.Select(b => runners.TryGetValue(b.Name, out var r) ? r : null).Where(r => r != null).ToList();
        FlushLogs();
        await Snap("2_bots_lances");
        autoState = autoRunners.Count > 0 ? 1 : 2;
        if (autoRunners.Count == 0 && c.ContainsKey("exit")) { Close(); return; }
        autoDeadline = DateTime.Now.AddSeconds(c.TryGetValue("timeout", out var to) && int.TryParse(to, out var t) ? t : 420);
    }

    async Task PendingAutoSteps()
    {
        if (autoBusy || autoState == 0) return;
        autoBusy = true;
        try
        {
            var c = Program.Cli;
            if (autoState == 1)
            {
                bool all = autoRunners.All(r => r.Joined || !r.Alive);
                if (!all && DateTime.Now < autoDeadline) return;
                autoState = 2;
                Log(all ? $"Mode automatique : {autoRunners.Count(r => r.Joined)} bot(s) en jeu." : "Mode automatique : délai dépassé, tous les bots ne sont pas en jeu.");
                await Task.Delay(3000);
                FlushLogs(); await Snap("3_bots_en_jeu");
                if (c.TryGetValue("send", out var send))
                    foreach (var cmd in send.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        await SendRaw(cmd, autoRunners.Where(r => r.Alive && r.Port > 0).ToList());
                        await Task.Delay(1500);
                    }
                if (c.ContainsKey("capture"))
                {
                    await SendRaw("screenshot", autoRunners.Where(r => r.Alive && r.Port > 0).ToList());
                    await Task.Delay(4000);
                }
                await Task.Delay(1000);
                FlushLogs(); await Snap("4_apres_commandes");
                if (c.TryGetValue("stop-after", out var sa) && int.TryParse(sa, out var secs)) autoStopAt = DateTime.Now.AddSeconds(secs);
            }
            if (autoState == 2 && DateTime.Now >= autoStopAt)
            {
                autoStopAt = DateTime.MaxValue;
                await StopBots(autoRunners.Select(r => r.Bot).ToList());
                await Task.Delay(1500);
                FlushLogs(); await Snap("5_bots_arretes");
                Log("Mode automatique terminé.");
                FlushLogs();
                if (c.ContainsKey("exit")) Close();
            }
        }
        finally { autoBusy = false; }
    }

    /// Capture de l'interface réelle (rendu WebView2), sans prendre le focus.
    async Task Snap(string name)
    {
        if (!Program.Cli.TryGetValue("snap", out var dir)) return;
        try
        {
            Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, $"botbench_{name}.png");
            await Task.Delay(400);
            using (var fs = File.Create(f))
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            Log("Capture de l'interface : " + f);
        }
        catch (Exception e) { Log("Capture impossible : " + e.Message); }
    }
}
