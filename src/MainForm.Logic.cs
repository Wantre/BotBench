using System.Reflection;
using System.Text.Json.Nodes;

namespace BotBench;

public partial class MainForm
{
    Profile CurProfile => S.FindProfile(currentProfileName) ?? S.Profiles.FirstOrDefault();

    void ApplyRuntimeSettings()
    {
        Installer.JavaOverride = S.JavaOverride; Installer.UseSystemJava = S.UseSystemJava; Net.ReuseLocal = S.ReuseLocalFiles;
    }

    // =====================================================================================  réglages

    static readonly Dictionary<string, (int min, int max)> SettingBounds = new()
    {
        ["RamMb"] = (512, 32768), ["Width"] = (320, 3840), ["Height"] = (240, 2160), ["CascadeStep"] = (0, 400),
        ["LaunchDelaySec"] = (0, 120), ["CompanionPortBase"] = (1025, 64000)
    };
    static readonly HashSet<string> Editable = new()
    {
        "RamMb", "Width", "Height", "Minimized", "Cascade", "CascadeStep", "LaunchDelaySec", "NoFocusSteal", "HiddenDesktop",
        "LightOptions", "UseSystemJava", "ReuseLocalFiles", "ShowSnapshots", "CompanionPortBase", "JavaOverride", "ExtraJvmArgs"
    };

    void SaveSettings(JsonObject o)
    {
        if (o == null) return;
        foreach (var (k, v) in o)
        {
            if (!Editable.Contains(k) || v == null) continue;
            var prop = typeof(Settings).GetProperty(k, BindingFlags.Public | BindingFlags.Instance);
            if (prop == null) continue;
            try
            {
                if (prop.PropertyType == typeof(bool)) prop.SetValue(S, v.GetValue<bool>());
                else if (prop.PropertyType == typeof(int))
                {
                    var n = (int)Math.Round(v is JsonValue jv && jv.TryGetValue<double>(out var d) ? d : double.Parse(v.ToString()));
                    if (SettingBounds.TryGetValue(k, out var b)) n = Math.Clamp(n, b.min, b.max);
                    prop.SetValue(S, n);
                }
                else if (prop.PropertyType == typeof(string)) prop.SetValue(S, v.ToString().Trim());
            }
            catch { }
        }
        ApplyRuntimeSettings();
        S.Save();
        Log("Réglages enregistrés dans " + Paths.SettingsFile);
        Post("settings", SettingsDto());
    }

    async Task RefreshVersionsAsync()
    {
        try
        {
            mcVersions = (await Installer.McVersions(S.ShowSnapshots)).Select(v => v.id).ToList();
            Post("versions.mc", new { versions = mcVersions, snapshots = S.ShowSnapshots });
        }
        catch (Exception e) { Log("Liste des versions indisponible (hors ligne ?) : " + e.Message); }
    }

    async Task RefreshLoaderVersions(string mc, string loader)
    {
        if (string.IsNullOrWhiteSpace(mc) || string.IsNullOrWhiteSpace(loader)) return;
        if (loader == "vanilla") { Post("versions.loader", new { mc, loader, versions = Array.Empty<string>() }); return; }
        try
        {
            var vs = await Installer.LoaderVersions(loader, mc);
            Post("versions.loader", new { mc, loader, versions = vs.Take(60).ToList() });
            if (vs.Count == 0) Log($"Aucune version de {loader} pour Minecraft {mc}.");
        }
        catch (Exception e) { Log($"Versions {loader} indisponibles : {e.Message}"); Post("versions.loader", new { mc, loader, versions = Array.Empty<string>() }); }
    }

    // =====================================================================================  serveurs

    void RememberServer(string addr)
    {
        S.RecentServers.Remove(addr); S.RecentServers.Insert(0, addr);
        if (S.RecentServers.Count > 10) S.RecentServers.RemoveAt(10);
    }

    void SelectServer(string addr)
    {
        addr = addr.Trim();
        if (addr == "") return;
        currentServer = addr; S.Server = addr;
        var se = S.Servers.FirstOrDefault(s => s.Address.Equals(addr, StringComparison.OrdinalIgnoreCase));
        if (se != null)
        {
            Log($"Serveur « {se.Name} » : {se.Address}" + (se.Profile != "" ? $", profil {se.Profile}" : ""));
            if (S.FindProfile(se.Profile) is Profile p && p.Name != currentProfileName) SelectProfile(p.Name);
        }
        S.Save();
        Post("server.status", new { address = addr, state = "idle" });
    }

    void SaveServer(string addr, string name, string profile)
    {
        addr = addr.Trim(); name = name.Trim();
        if (addr == "") { Error("Adresse du serveur vide.", "server.save"); return; }
        if (name == "") name = addr;
        var se = S.Servers.FirstOrDefault(s => s.Name == name) ?? S.Servers.FirstOrDefault(s => s.Address == addr) ?? new ServerEntry();
        se.Name = name; se.Address = addr; se.Profile = S.FindProfile(profile)?.Name ?? CurProfile?.Name ?? "";
        if (!S.Servers.Contains(se)) S.Servers.Add(se);
        currentServer = addr; S.Server = addr;
        S.Save();
        PostServers();
        Log($"Serveur « {name} » enregistré ({addr}, profil {se.Profile}).");
        Toast($"Serveur « {name} » enregistré.", "ok");
    }

    void DeleteServer(string addr)
    {
        var se = S.Servers.FirstOrDefault(s => s.Address == addr.Trim());
        if (se == null) { Error("Ce serveur n'est pas enregistré.", "server.remove"); return; }
        S.Servers.Remove(se);
        S.Save();
        PostServers();
        Log($"Serveur « {se.Name} » retiré.");
    }

    async Task DoPing(string addr, bool detect = false)
    {
        addr = (addr ?? "").Trim();
        if (addr == "") addr = currentServer;
        if (addr == "") return;
        currentServer = addr; S.Server = addr;
        Post("server.status", new { address = addr, state = "pinging" });
        try
        {
            var r = await ServerPing.Ping(addr);
            var motd = r.Motd.Replace('\n', ' ').Trim();
            Post("server.status", new
            {
                address = addr, state = "online", version = r.VersionName, protocol = r.Protocol, online = r.Online, max = r.Max,
                latencyMs = r.LatencyMs, motd, loader = r.GuessedLoader, mods = r.Mods
            });
            Log($"Ping {addr} : {r.VersionName} (protocole {r.Protocol}) · {r.Online}/{r.Max} joueurs · {r.LatencyMs} ms · « {motd} »" + (r.GuessedLoader != "" ? $" · {r.GuessedLoader}" : ""));
            if (r.Mods.Count > 0) Log($"  Mods annoncés ({r.Mods.Count}) : " + string.Join(", ", r.Mods.Take(40)));
            RememberServer(addr); S.Save();
            if (detect && CurProfile is Profile p)
            {
                var ids = (await Installer.McVersions(true)).Select(v => v.id);
                var mc = ServerPing.ExtractMcVersion(r.VersionName, ids);
                if (mc != "") { if (mc != p.McVersion) p.LoaderVersion = ""; p.McVersion = mc; Log($"Version détectée : Minecraft {mc}."); }
                else Log($"Version « {r.VersionName} » non reconnue : choisissez-la à la main.");
                if (r.GuessedLoader != "") p.Loader = r.GuessedLoader;
                else Log("Loader non annoncé par le serveur (Fabric, Paper et vanilla n'annoncent rien) : loader du profil conservé.");
                S.Save();
                Post("profile", ProfileDto(p));
                await RefreshLoaderVersions(p.McVersion, p.Loader);
            }
        }
        catch (Exception e)
        {
            Post("server.status", new { address = addr, state = "error", error = e.Message });
            Log($"Ping {addr} : échec ({e.Message})");
        }
    }

    // =====================================================================================  bots

    Bot CreateBot(string name)
    {
        var b = new Bot { Name = name, Uuid = OfflineUuid.For(name), Folder = Paths.UniqueFolder(Paths.Bots, name) };
        Directory.CreateDirectory(Paths.BotDir(b));
        S.Bots.Add(b);
        return b;
    }

    string NameProblem(string n, Bot except = null)
    {
        if (!OfflineUuid.ValidName(n)) return $"Pseudo « {n} » invalide : 3 à 16 caractères, lettres, chiffres ou _.";
        if (S.Bots.Any(b => b != except && b.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return $"Le pseudo « {n} » existe déjà.";
        return null;
    }

    void AddBot(string n)
    {
        if (NameProblem(n) is string pb) { Error(pb, "bot.add"); return; }
        CreateBot(n); S.Save(); PostBots();
        Log($"Bot {n} créé (UUID hors ligne {OfflineUuid.For(n)}).");
    }

    void AddBatch(string prefix, int n)
    {
        if (prefix == "") prefix = "Bot";
        n = Math.Clamp(n, 1, 64);
        int made = 0;
        for (int i = 1; i <= n; i++)
        {
            var name = prefix + i;
            if (!OfflineUuid.ValidName(name)) { Error($"« {name} » n'est pas un pseudo valide.", "bot.batch"); break; }
            if (S.Bots.Any(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            CreateBot(name); made++;
        }
        S.Save(); PostBots();
        Log($"{made} bot(s) créé(s).");
        Toast($"{made} bot(s) créé(s).", made > 0 ? "ok" : "info");
    }

    void RenameBot(string old, string n)
    {
        var b = S.Bots.FirstOrDefault(x => x.Name == old);
        if (b == null || n == "" || n == old) return;
        if (runners.TryGetValue(b.Name, out var r) && r.Alive) { Error("Arrêtez ce bot avant de le renommer.", "bot.rename"); return; }
        if (NameProblem(n, b) is string pb) { Error(pb, "bot.rename"); return; }
        runners.Remove(b.Name);
        b.Name = n; b.Uuid = OfflineUuid.For(n);   // l'UUID hors ligne dépend du pseudo
        S.Save(); PostBots();
        Log($"Bot {old} renommé en {n}.");
    }

    void DeleteBots(List<Bot> list, bool deleteFolders)
    {
        if (list.Count == 0) return;
        if (list.Any(b => runners.TryGetValue(b.Name, out var r) && r.Alive)) { Error("Arrêtez d'abord les bots en cours.", "bot.delete"); return; }
        foreach (var b in list)
        {
            S.Bots.Remove(b); runners.Remove(b.Name); lastBotStatus.Remove(b.Name);
            if (deleteFolders) try { Directory.Delete(Paths.BotDir(b), true); } catch (Exception e) { Log($"Dossier de {b.Name} non supprimé : {e.Message}"); }
        }
        S.Save(); PostBots();
        Log($"{list.Count} bot(s) supprimé(s){(deleteFolders ? " avec leur dossier" : "")}.");
    }

    void AssignProfile(List<Bot> list, string profile)
    {
        var p = S.FindProfile(profile);
        if (p == null) return;
        foreach (var b in list) b.Profile = p.Name;
        S.Save(); PostBots();
        Log($"Profil « {p.Name} » appliqué à {list.Count} bot(s).");
    }

    // =====================================================================================  profils

    void SelectProfile(string name)
    {
        var p = S.FindProfile(name);
        if (p == null) return;
        currentProfileName = p.Name; S.LastProfile = p.Name;
        S.Save();
        PostProfiles();
        PostMods(p);
        _ = RefreshLoaderVersions(p.McVersion, p.Loader);
    }

    void NewProfile(string n)
    {
        if (n == "" || S.FindProfile(n) != null) { Error($"Le profil « {n} » existe déjà ou le nom est vide.", "profile.new"); return; }
        var src = CurProfile;
        var p = new Profile { Name = n, McVersion = src?.McVersion ?? "", Loader = src?.Loader ?? "fabric", LoaderVersion = src?.LoaderVersion ?? "", Folder = Paths.UniqueFolder(Paths.Profiles, n) };
        Directory.CreateDirectory(Paths.ProfileMods(p));
        S.Profiles.Add(p);
        SelectProfile(p.Name);
        Log($"Profil « {n} » créé.");
    }

    void RenameProfile(string old, string n)
    {
        var p = S.FindProfile(old);
        if (p == null || n == "" || n == old) return;
        if (S.FindProfile(n) != null) { Error($"Le profil « {n} » existe déjà.", "profile.rename"); return; }
        foreach (var b in S.Bots.Where(b => b.Profile == p.Name)) b.Profile = n;
        foreach (var se in S.Servers.Where(s => s.Profile == p.Name)) se.Profile = n;
        if (currentProfileName == p.Name) currentProfileName = n;
        p.Name = n; S.LastProfile = currentProfileName;
        S.Save(); PostProfiles(); PostBots(); PostServers();
    }

    void DeleteProfile(string name)
    {
        var p = S.FindProfile(name);
        if (p == null) return;
        if (S.Profiles.Count <= 1) { Error("Gardez au moins un profil.", "profile.delete"); return; }
        S.Profiles.Remove(p);
        foreach (var b in S.Bots.Where(b => b.Profile == p.Name)) b.Profile = "";
        if (currentProfileName == p.Name) currentProfileName = S.Profiles[0].Name;
        S.Save();
        SelectProfile(currentProfileName);
        PostBots();
        Log($"Profil « {name} » supprimé (ses mods restent dans BotBench-data\\profiles).");
    }

    void UpdateProfile(JsonNode m)
    {
        var p = S.FindProfile(Str(m, "name")) ?? CurProfile;
        if (p == null) return;
        if (m?["mcVersion"] != null) p.McVersion = Str(m, "mcVersion").Trim();
        if (m?["loader"] != null && Str(m, "loader") is "fabric" or "neoforge" or "forge" or "vanilla") p.Loader = Str(m, "loader");
        if (m?["loaderVersion"] != null) p.LoaderVersion = Str(m, "loaderVersion").Trim();
        S.Save();
    }

    async Task PrepareNamedProfile(string name)
    {
        var p = S.FindProfile(name) ?? CurProfile;
        if (p == null) return;
        if (Busy) { Toast("Une opération est déjà en cours.", "warn"); return; }
        Busy = true;
        flagged = new List<object>();
        try
        {
            await PrepareProfile(p);
            Post("download.done", new { ok = true, message = $"Profil « {p.Name} » prêt.", flagged = flagged.ToArray() });
        }
        catch (Exception e)
        {
            flagged.Add(new { level = "error", text = e.Message });
            Log("ERREUR : " + e.Message);
            Post("download.done", new { ok = false, message = "Préparation impossible : " + e.Message, flagged = flagged.ToArray() });
        }
        finally { flagged = null; Busy = false; Status("Prêt."); }
    }

    List<object> flagged;   // téléchargements signalés pendant une préparation

    async Task<(string id, string java, int major)> PrepareProfile(Profile p)
    {
        Log($"Préparation du profil « {p.Name} » : Minecraft {p.McVersion}, {p.Loader} {(p.LoaderVersion == "" ? "(dernière stable)" : p.LoaderVersion)}. Fichiers dans {Paths.Data}");
        var inst = new Installer(PrepLog, Progress, cts.Token);
        var oldLv = p.LoaderVersion;
        var id = await inst.EnsureProfile(p);
        if (p.LoaderVersion != oldLv) Post("profile", ProfileDto(p));
        var v = Installer.ResolveVersion(id);
        var java = await inst.EnsureJava(v);
        S.Save();
        Log($"✔ Profil prêt : version {id}, Java {Installer.JavaMajor(v)} ({java}).");
        return (id, java, Installer.JavaMajor(v));
    }

    /// Journal de préparation : les lignes de téléchargement sont aussi « signalées » dans le compte rendu.
    void PrepLog(string msg)
    {
        Log(msg);
        var f = flagged;
        if (f == null) return;
        if (System.Text.RegularExpressions.Regex.Match(msg, @"→ (\d+) téléchargé") is { Success: true } mm && mm.Groups[1].Value != "0")
            lock (f) f.Add(new { level = "warn", text = msg.Trim() });
        else if (msg.Contains("⬇") || msg.Contains("installeur") || msg.Contains("ERREUR") || msg.StartsWith("  !"))
            lock (f) f.Add(new { level = msg.Contains("ERREUR") || msg.StartsWith("  !") ? "error" : "warn", text = msg.Trim() });
    }

    long lastProgressTicks;
    void Progress(int done, int total)
    {
        var now = DateTime.UtcNow.Ticks;
        if (done < total && now - Interlocked.Read(ref lastProgressTicks) < TimeSpan.TicksPerMillisecond * 120) return;
        Interlocked.Exchange(ref lastProgressTicks, now);
        Post("download.progress", new { done, total, label = "Téléchargement / vérification", file = Net.LastFile ?? "" });
    }

    // =====================================================================================  mods

    void PostMods(Profile p, IEnumerable<string> newFiles = null)
    {
        if (p == null) return;
        var fresh = new HashSet<string>(newFiles ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var list = Mods.List(Paths.ProfileMods(p)).Select(m =>
        {
            var file = m.FileName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ? m.FileName[..^".disabled".Length] : m.FileName;
            var (name, version, loader) = Mods.Info(m.Path);
            string flag = null;
            if (Mods.IsServerOnly(m.Path)) flag = "serveur uniquement";
            else if (loader != "" && p.Loader != "vanilla" && !loader.Equals(p.Loader, StringComparison.OrdinalIgnoreCase) && !(loader == "Quilt" && p.Loader == "fabric"))
                flag = $"{loader} ≠ profil {p.Loader}";
            return new { file, name = name == "" ? Path.GetFileNameWithoutExtension(file) : name, version, loader, sizeKb = (int)Math.Round(m.Size / 1024.0), enabled = m.Enabled, flag, isNew = fresh.Contains(file) };
        }).ToArray();
        Post("mods", new { profile = p.Name, mods = list });
    }

    void AddModFiles(Profile p, IEnumerable<string> files)
    {
        if (p == null) return;
        var arr = files.ToArray();
        var jars = arr.Where(f => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) || Directory.Exists(f)).ToArray();
        int n = Mods.AddFiles(Paths.ProfileMods(p), jars);
        if (arr.Length > jars.Length) Log($"{arr.Length - jars.Length} fichier(s) ignoré(s) : seuls les .jar sont acceptés.");
        Log($"{n} mod(s) ajouté(s) au profil « {p.Name} ».");
        PostMods(p, jars.Select(Path.GetFileName));
        if (n > 0) Toast($"{n} mod(s) ajouté(s).", "ok");
    }

    void BrowseMods(Profile p)
    {
        if (p == null) return;
        using var d = new OpenFileDialog { Filter = "Mods (*.jar)|*.jar", Multiselect = true, Title = "Ajouter des mods au profil " + p.Name };
        if (d.ShowDialog(this) == DialogResult.OK) AddModFiles(p, d.FileNames);
    }

    ModEntry FindMod(Profile p, string file) =>
        Mods.List(Paths.ProfileMods(p)).FirstOrDefault(m => m.FileName.Equals(file, StringComparison.OrdinalIgnoreCase) || m.FileName.Equals(file + ".disabled", StringComparison.OrdinalIgnoreCase));

    void ToggleMod(Profile p, string file, bool enabled)
    {
        if (p == null) return;
        var m = FindMod(p, file);
        if (m == null) { Error($"Mod introuvable : {file}", "mods.toggle"); PostMods(p); return; }
        Mods.SetEnabled(m, enabled);
        Log($"{file} : {(enabled ? "activé" : "désactivé (.jar.disabled)")}.");
        PostMods(p);
    }

    void RemoveMods(Profile p, List<string> files)
    {
        if (p == null) return;
        int n = 0;
        foreach (var f in files)
        {
            var m = FindMod(p, f);
            if (m == null) continue;
            try { File.Delete(m.Path); n++; } catch (Exception e) { Log(e.Message); }
        }
        Log($"{n} mod(s) retiré(s) du profil « {p.Name} ».");
        PostMods(p);
    }

    /// Copie les mods du dossier mods d'un serveur (sauf ceux marqués « server » dans fabric.mod.json).
    void CopyServerMods(Profile p)
    {
        if (p == null) return;
        using var d = new FolderBrowserDialog { Description = "Dossier « mods » du serveur (ou dossier du serveur)", UseDescriptionForTitle = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var dir = Directory.Exists(Path.Combine(d.SelectedPath, "mods")) ? Path.Combine(d.SelectedPath, "mods") : d.SelectedPath;
        int copied = 0, skipped = 0;
        var dest = Paths.ProfileMods(p);
        Directory.CreateDirectory(dest);
        var added = new List<string>();
        foreach (var jar in Directory.GetFiles(dir, "*.jar"))
        {
            if (Mods.IsServerOnly(jar)) { skipped++; continue; }
            File.Copy(jar, Path.Combine(dest, Path.GetFileName(jar)), true); copied++; added.Add(Path.GetFileName(jar));
        }
        Log($"Mods du serveur : {copied} copié(s), {skipped} ignoré(s) (serveur uniquement) depuis {dir}.");
        PostMods(p, added);
    }

    // =====================================================================================  divers

    static void OpenFolder(string dir)
    {
        Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
    }

    public void Log(string msg, bool toPage = true) => pending.Enqueue(("", DateTime.Now.ToString("HH:mm:ss"), msg, toPage));
}
