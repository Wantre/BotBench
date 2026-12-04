using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BotBench;

public partial class MainForm
{
    // =====================================================================================  lancement

    Profile ProfileOf(Bot b) => S.FindProfile(b.Profile) ?? CurProfile ?? S.Profiles[0];

    HashSet<int> OurPids() => runners.Values.Where(r => r.Alive).Select(r => r.Pid).ToHashSet();

    int FreePort(int start)
    {
        var used = runners.Values.Where(r => r.Alive).Select(r => r.Port).ToHashSet();
        for (int p = start; p < start + 500; p++)
        {
            if (used.Contains(p)) continue;
            try { var l = new TcpListener(IPAddress.Loopback, p); l.Start(); l.Stop(); return p; } catch { }
        }
        return 0;
    }

    /// Bot à lancer quand rien n'est désigné : s'il n'existe aucun bot, Bot1 est créé.
    List<Bot> BotsToLaunch()
    {
        if (S.Bots.Count > 0) return new List<Bot>();
        var b = CreateBot("Bot1"); S.Save(); PostBots();
        Log("Aucun bot : Bot1 créé automatiquement.");
        return new List<Bot> { b };
    }

    async Task LaunchBots(List<Bot> bots)
    {
        if (Busy) { Toast("Une opération est déjà en cours.", "warn"); return; }
        bots = bots.Where(b => !(runners.TryGetValue(b.Name, out var r) && r.Alive)).ToList();
        if (bots.Count == 0) { Log("Aucun bot à lancer (cochez des bots, ou ils tournent déjà)."); Toast("Aucun bot à lancer.", "warn"); return; }
        var server = currentServer?.Trim() ?? "";
        if (server == "") { Error("Indiquez l'adresse du serveur (hôte:port).", "bot.launch"); return; }
        if (!S.HiddenDesktop)
        {
            var foreign = Win32.ForeignGameWindows(OurPids());
            if (foreign.Count > 0)
            {
                var c = await Confirm("Minecraft déjà ouvert",
                    "Une fenêtre Minecraft qui n'est pas un bot est ouverte :\n" + string.Join("\n", foreign) + "\n\nLancer quand même ? (conseil : activez « Bureau invisible » dans Réglages)",
                    "launch", ("launch", "Lancer quand même", "primary"), ("cancel", "Annuler", "ghost"));
                if (c != "launch") return;
            }
        }
        RememberServer(server); S.Save();
        Busy = true;
        flagged = new List<object>();
        int index = runners.Values.Count(r => r.Alive);
        int launched = 0;
        try
        {
            var groups = bots.GroupBy(ProfileOf).ToList();
            foreach (var group in groups)
            {
                var p = group.Key;
                var (id, java, major) = await PrepareProfile(p);
                bool companion = companionOn && Mods.CompanionFor(p) != null;
                if (companionOn && !companion) Log($"Compagnon non disponible pour {p.Loader} {p.McVersion} : bots lancés sans pilotage (chat/état).");
                var list = group.ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    var copied = Mods.SyncToBot(p, b, companion);
                    Log($"{b.Name} : {Mods.List(Paths.BotMods(b)).Count(m => m.Enabled)} mod(s) actif(s) ({copied.Count} copiés depuis le profil).");
                    Launcher.PrepareOptions(b, S);
                    int port = companion ? FreePort(S.CompanionPortBase + index) : 0;
                    var spec = Launcher.Build(id, java, b, S, server, port, index);
                    var prevFg = Win32.GetForegroundWindow();
                    var r = BotRunner.Start(spec, b, port, major, S.HiddenDesktop);
                    r.Index = index;
                    r.Line += (rr, line) => OnBotLine(rr, line);
                    r.Exited += rr => { Log($"{rr.Bot.Name} : processus terminé ({rr.Status})."); SaveRunningList(); };
                    runners[b.Name] = r;
                    SaveRunningList();
                    _ = r.ManageWindow(S, index, prevFg, cts.Token);
                    Log($"▶ {b.Name} lancé : PID {r.Pid}{(port > 0 ? $", compagnon 127.0.0.1:{port}" : "")}, {(S.HiddenDesktop ? "bureau invisible" : "fenêtre " + S.Width + "×" + S.Height)}, serveur {server}.");
                    index++; launched++;
                    PushBotStatus();
                    if (i < list.Count - 1 || group.Key != groups.Last().Key)
                        await Task.Delay(Math.Max(0, S.LaunchDelaySec) * 1000);
                }
            }
            if (flagged.Count > 0) Post("download.done", new { ok = true, message = $"{launched} bot(s) lancé(s).", flagged = flagged.ToArray() });
            Toast($"{launched} bot(s) lancé(s) vers {server}.", "ok");
        }
        catch (Exception e)
        {
            Log("ERREUR au lancement : " + e.Message, toPage: false);
            Post("download.done", new { ok = false, message = "Lancement impossible : " + e.Message, flagged = flagged.ToArray() });
            Error(e.Message, "bot.launch");
        }
        finally { flagged = null; Busy = false; Status("Prêt."); PushBotStatus(); }
    }

    void OnBotLine(BotRunner r, string line)
    {
        var t = DateTime.Now.ToString("HH:mm:ss");
        pending.Enqueue((r.Bot.Name, t, line, true));
        if (line.Contains("joined the game") || line.Contains("Connecting to") || line.Contains("[BotBench]") || line.Contains("Crash Report")
            || line.Contains("Disconnected") || line.Contains("Connection lost") || line.Contains("Incompatible") || line.Contains("Mod resolution failed"))
            pending.Enqueue(("", t, $"[{r.Bot.Name}] {line.Trim()}", true));
    }

    async Task StopBots(List<Bot> bots)
    {
        var list = bots.Select(b => runners.TryGetValue(b.Name, out var r) ? r : null).Where(r => r != null && r.Alive).ToList();
        if (list.Count == 0) { Log("Aucun bot en cours parmi la sélection."); return; }
        Log($"Arrêt de {list.Count} bot(s) (uniquement les processus lancés par BotBench)…");
        foreach (var r in list) { r.Status = "fermeture…"; }
        PushBotStatus();
        await Task.WhenAll(list.Select(r => r.Stop()));
        foreach (var r in list) Log($"■ {r.Bot.Name} (PID {r.Pid}) : {(r.Alive ? "toujours actif !" : "arrêté")}.");
        SaveRunningList();
        PushBotStatus();
    }

    void SaveRunningList() => Settings.SaveRunning(runners.Values.Where(r => r.Alive).Select(r => new RunningBot { Bot = r.Bot.Name, Pid = r.Pid, StartTicks = r.StartTicks, Port = r.Port }));

    /// Retrouve les bots encore actifs d'une session précédente (vérifiés par PID + heure de démarrage).
    void AdoptRunning()
    {
        foreach (var rb in Settings.LoadRunning())
        {
            var b = S.Bots.FirstOrDefault(x => x.Name == rb.Bot);
            if (b == null || !BotRunner.IsOurs(rb.Pid, rb.StartTicks)) continue;
            runners[b.Name] = new BotRunner { Bot = b, Pid = rb.Pid, StartTicks = rb.StartTicks, Port = rb.Port, Status = "repris (console indisponible)" };
            Log($"{b.Name} : toujours actif depuis la session précédente (PID {rb.Pid}), repris.");
        }
        SaveRunningList();
        PushBotStatus();
    }

    // =====================================================================================  journaux → page

    static string Level(string line)
    {
        if (line.Contains("ERREUR") || line.Contains("CRASH") || line.Contains("/ERROR]") || line.Contains("Exception in") || line.Contains("Crash Report")) return "error";
        if (line.Contains("/WARN]") || line.Contains("non disponible") || line.Contains("indisponible") || line.Contains("toujours actif !")) return "warn";
        if (line.Contains("← « chat ") || line.Contains("← « cmd ")) return "cmd";
        if (line.Contains("✔") || line.Contains("▶") || line.Contains("prêt") || line.Contains("joined the game")) return "ok";
        return "info";
    }

    const int HistoryMax = 2000;

    void FlushLogs()
    {
        var file = new System.Text.StringBuilder();
        int n = 0;
        while (n++ < 3000 && pending.TryDequeue(out var e))
        {
            var o = new { tab = e.tab, time = e.time, level = Level(e.line), text = e.line };
            lock (history)
            {
                if (!history.TryGetValue(e.tab, out var h)) history[e.tab] = h = new List<object>();
                h.Add(o);
                if (h.Count > HistoryMax + 200) h.RemoveRange(0, h.Count - HistoryMax);
            }
            if (e.post) Post("log", o);
            if (e.tab == "") file.Append('[').Append(e.time).Append("] ").Append(e.line).Append("\r\n");
        }
        if (file.Length > 0) try { File.AppendAllText(Path.Combine(Paths.Data, "botbench.log"), file.ToString()); } catch { }
        PushBotStatus();
    }

    static string Kind(BotRunner r)
    {
        if (r == null) return "off";
        var s = r.Status ?? "";
        if (s.StartsWith("CRASH")) return "crash";
        if (!r.Alive) return "off";
        if (s == "en jeu" || r.Joined) return "ingame";
        if (s.StartsWith("menu") || s == "hors partie" || s.StartsWith("déconnecté")) return "menu";
        return "starting";
    }

    /// Envoie bot.status pour chaque bot dont l'état a changé.
    void PushBotStatus()
    {
        if (!pageReady) return;
        foreach (var b in S.Bots)
        {
            runners.TryGetValue(b.Name, out var r);
            var kind = Kind(r);
            var status = r == null ? "—" : (!r.Alive && !kind.Equals("crash") && !(r.Status ?? "").StartsWith("arrêté") ? "arrêté" : r.Status);
            var pos = kind == "ingame" ? r?.Position : null;
            var key = $"{status}|{kind}|{r?.Pid}|{r?.Port}|{System.Text.Json.JsonSerializer.Serialize(pos)}";
            if (lastBotStatus.TryGetValue(b.Name, out var k) && k == key) continue;
            lastBotStatus[b.Name] = key;
            Post("bot.status", new { name = b.Name, status, kind, pid = r != null && r.Alive ? r.Pid : 0, port = r != null && r.Alive ? r.Port : 0, position = pos });
        }
    }

    // =====================================================================================  compagnon

    static string Snake(string s) => Regex.Replace(s ?? "", "(?<=[a-z0-9])([A-Z])", "_$1").ToLowerInvariant();

    bool polling;
    async Task PollStatus()
    {
        if (polling) return;
        polling = true;
        try
        {
            foreach (var r in runners.Values.ToList())
            {
                if (!r.Alive)
                {
                    if (r.Proc == null && !r.Status.StartsWith("arrêté")) r.Status = "arrêté";
                    r.Position = null;
                    continue;
                }
                if (r.Port <= 0) continue;
                try
                {
                    var resp = await Companion.Send(r.Port, "status", 900);
                    if (!resp.StartsWith("OK ")) continue;
                    var j = JsonNode.Parse(resp[3..])!;
                    if ((bool?)j["inGame"] == true)
                    {
                        if (!r.Joined) { r.Joined = true; Log($"✔ {r.Bot.Name} est en jeu sur {j["server"]}."); }
                        r.Status = "en jeu";
                        var dim = j["dim"]?.ToString()?.Replace("minecraft:", "") ?? "";
                        r.LastState = $"{(double?)j["x"]:0} {(double?)j["y"]:0} {(double?)j["z"]:0} {dim} ♥{(double?)j["health"]:0}";
                        r.Position = new { x = Math.Round((double?)j["x"] ?? 0, 1), y = Math.Round((double?)j["y"] ?? 0, 1), z = Math.Round((double?)j["z"] ?? 0, 1), dim, health = Math.Round((double?)j["health"] ?? 0, 1) };
                    }
                    else
                    {
                        r.Position = null;
                        var screen = Snake(j["screen"]?.ToString());
                        if (r.Joined) { r.Joined = false; r.Status = "hors partie"; }
                        else if (r.Status.StartsWith("lancement") || r.Status.StartsWith("démarrage") || r.Status.StartsWith("menu") || r.Status.StartsWith("connexion") || r.Status.StartsWith("repris"))
                            r.Status = "menu (" + (screen == "" ? "…" : screen) + ")";
                        r.LastState = "";
                    }
                }
                catch { }
            }
        }
        finally { polling = false; }
        PushBotStatus();
        await PendingAutoSteps();
    }

    /// « * » = tous les bots pilotables, sinon le bot nommé.
    List<BotRunner> Targets(string target = "*")
    {
        if (string.IsNullOrWhiteSpace(target) || target == "Tous") target = "*";
        return runners.Values.Where(r => r.Alive && r.Port > 0 && (target == "*" || r.Bot.Name == target)).ToList();
    }

    async Task<List<string>> SendRaw(string line, List<BotRunner> targets = null)
    {
        targets ??= Targets();
        var res = new List<string>();
        if (targets.Count == 0) { Log("Aucun bot piloté en cours (le compagnon est-il actif ?)."); Toast("Aucun bot piloté en cours.", "warn"); return res; }
        await Task.WhenAll(targets.Select(async r =>
        {
            string resp;
            try { resp = await Companion.Send(r.Port, line, 5000); }
            catch (Exception e) { resp = "ERR " + e.Message; }
            lock (res) res.Add($"{r.Bot.Name} ← « {line} » : {resp}");
            if (line == "screenshot" && resp.StartsWith("OK")) _ = ShowNewestScreenshot(r);
        }));
        foreach (var s in res) Log(s);
        return res;
    }

    async Task ShowNewestScreenshot(BotRunner r)
    {
        var dir = Path.Combine(Paths.BotDir(r.Bot), "screenshots");
        var since = DateTime.Now.AddSeconds(-2);
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(300);
            var f = Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles("*.png").Where(x => x.LastWriteTime >= since).OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
            if (f == null) continue;
            await Task.Delay(300);
            try
            {
                var b64 = Convert.ToBase64String(await File.ReadAllBytesAsync(f.FullName));
                Post("preview", new { bot = r.Bot.Name, image = "data:image/png;base64," + b64, path = f.FullName, time = DateTime.Now.ToString("HH:mm:ss") });
                Log($"Capture de {r.Bot.Name} : {f.FullName}");
            }
            catch { }
            return;
        }
    }

    // =====================================================================================  fermeture

    async void OnClosing(object sender, FormClosingEventArgs e)
    {
        try { S.Save(); } catch { }
        var alive = runners.Values.Where(r => r.Alive).ToList();
        if (alive.Count > 0 && Program.Cli.Count == 0 && !closingConfirmed && pageReady)
        {
            e.Cancel = true;
            var c = await Confirm("Fermer BotBench",
                $"{alive.Count} bot(s) tournent encore. Les arrêter, ou les laisser tourner (BotBench les retrouvera au prochain lancement) ?",
                "cancel", ("stop", "Arrêter les bots", "danger"), ("keep", "Laisser tourner", "primary"), ("cancel", "Annuler", "ghost"));
            if (c == "cancel") return;
            if (c == "stop") await Task.WhenAll(alive.Select(r => r.Stop(force: true)));
            closingConfirmed = true;
            SaveRunningList();
            Close();
            return;
        }
        SaveRunningList();
        FlushLogs();
    }
}
