using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BotBench;

/// Prépare une version jouable : Minecraft (Mojang), loader (Fabric meta / NeoForge / Forge), bibliothèques, assets, Java.
public class Installer
{
    const string ManifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
    const string JavaAllUrl = "https://launchermeta.mojang.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json";
    const string FabricMeta = "https://meta.fabricmc.net/v2";
    const string NeoMaven = "https://maven.neoforged.net/releases/net/neoforged/neoforge";
    const string ForgeMaven = "https://maven.minecraftforge.net/net/minecraftforge/forge";

    static readonly SemaphoreSlim Lock = new(1, 1);

    readonly Action<string> log;
    readonly Action<int, int> progress;
    readonly CancellationToken ct;

    public Installer(Action<string> log, Action<int, int> progress, CancellationToken ct)
    { this.log = log; this.progress = progress; this.ct = ct; }

    // ---------------------------------------------------------------- catalogues

    public static async Task<JsonNode> Manifest(CancellationToken ct = default)
        => await Net.GetJsonCached(ManifestUrl, "version_manifest_v2.json", ct);

    public static async Task<List<(string id, string type)>> McVersions(bool snapshots, CancellationToken ct = default)
    {
        var m = await Manifest(ct);
        return m["versions"]!.AsArray()
            .Select(v => (v!["id"]!.ToString(), v["type"]!.ToString()))
            .Where(v => snapshots || v.Item2 == "release").ToList();
    }

    public static async Task<List<string>> LoaderVersions(string loader, string mc, CancellationToken ct = default)
    {
        switch (loader)
        {
            case "fabric":
                {
                    var arr = (await Net.GetJsonCached($"{FabricMeta}/versions/loader/{mc}", $"fabric-{mc}.json", ct)).AsArray();
                    return arr.OrderByDescending(e => (bool?)e!["loader"]!["stable"] ?? false ? 1 : 0)
                              .Select(e => e!["loader"]!["version"]!.ToString()).ToList();
                }
            case "neoforge":
                {
                    var xml = await Net.GetString($"{NeoMaven}/maven-metadata.xml", ct);
                    var all = XDocument.Parse(xml).Descendants("version").Select(e => e.Value).ToList();
                    var parts = mc.Split('.');
                    var prefixes = new List<string>();
                    if (parts[0] == "1" && parts.Length >= 2) prefixes.Add($"{parts[1]}.{(parts.Length > 2 ? parts[2] : "0")}.");
                    else { prefixes.Add(mc + "."); if (parts.Length == 2) prefixes.Add(mc + ".0."); }
                    var list = all.Where(v => prefixes.Any(p => v.StartsWith(p) && Regex.IsMatch(v[p.Length..], @"^\d+(-[\w.]+)?$"))).ToList();
                    list.Reverse();
                    return list.OrderBy(v => v.Contains('-') ? 1 : 0).ToList(); // stables d'abord, ordre récent conservé
                }
            case "forge":
                {
                    var promos = await Net.GetJsonCached("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json", "forge-promos.json", ct);
                    var res = new List<string>();
                    foreach (var k in new[] { "-recommended", "-latest" })
                    {
                        var v = promos["promos"]?[mc + k]?.ToString();
                        if (v != null && !res.Contains(v)) res.Add(v);
                    }
                    return res;
                }
            default: return new List<string>();
        }
    }

    // ---------------------------------------------------------------- installation

    /// Installe tout ce qu'il faut pour un profil et renvoie l'id de version à lancer.
    public async Task<string> EnsureProfile(Profile p)
    {
        if (string.IsNullOrWhiteSpace(p.McVersion)) throw new Exception("Profil sans version Minecraft : faites « Détecter » ou choisissez une version.");
        await Lock.WaitAsync(ct);
        try
        {
            await EnsureVanilla(p.McVersion);
            string id = p.McVersion;
            if (p.Loader != "vanilla")
            {
                if (string.IsNullOrWhiteSpace(p.LoaderVersion))
                {
                    var vs = await LoaderVersions(p.Loader, p.McVersion, ct);
                    if (vs.Count == 0) throw new Exception($"Aucune version de {p.Loader} pour Minecraft {p.McVersion}.");
                    p.LoaderVersion = vs[0];
                    log($"{p.Loader} : version {p.LoaderVersion} choisie.");
                }
                id = p.Loader switch
                {
                    "fabric" => await EnsureFabric(p.McVersion, p.LoaderVersion),
                    "neoforge" => await EnsureInstallerLoader("neoforge", p.McVersion, p.LoaderVersion),
                    "forge" => await EnsureInstallerLoader("forge", p.McVersion, p.LoaderVersion),
                    _ => throw new Exception("Loader inconnu : " + p.Loader)
                };
            }
            var v = ResolveVersion(id);
            await EnsureClientJar(v);
            await EnsureLibraries(v);
            await EnsureAssets(v);
            return id;
        }
        finally { Lock.Release(); }
    }

    string VersionJson(string id) => Path.Combine(Paths.Versions, id, id + ".json");

    async Task EnsureVanilla(string mc)
    {
        var file = VersionJson(mc);
        if (File.Exists(file)) return;
        var m = await Manifest(ct);
        var entry = m["versions"]!.AsArray().FirstOrDefault(v => v!["id"]!.ToString() == mc)
                    ?? throw new Exception("Version Minecraft inconnue de Mojang : " + mc);
        log($"Minecraft {mc} : téléchargement de la description (Mojang)…");
        await Net.Download(new DlItem(entry["url"]!.ToString(), file, entry["sha1"]?.ToString()), ct);
    }

    async Task<string> EnsureFabric(string mc, string loader)
    {
        var id = $"fabric-loader-{loader}-{mc}";
        var file = VersionJson(id);
        if (!File.Exists(file))
        {
            log($"Fabric {loader} : profil depuis meta.fabricmc.net…");
            var json = await Net.GetString($"{FabricMeta}/versions/loader/{mc}/{loader}/profile/json", ct);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, json, ct);
        }
        return id;
    }

    async Task<string> EnsureInstallerLoader(string kind, string mc, string ver)
    {
        string id = kind == "neoforge" ? $"neoforge-{ver}" : $"{mc}-forge-{ver}";
        if (File.Exists(VersionJson(id))) return id;

        string full = kind == "neoforge" ? ver : $"{mc}-{ver}";
        string url = kind == "neoforge"
            ? $"{NeoMaven}/{ver}/neoforge-{ver}-installer.jar"
            : $"{ForgeMaven}/{full}/forge-{full}-installer.jar";
        var inst = Path.Combine(Paths.Cache, "installers", Path.GetFileName(url));
        log($"{kind} {ver} : téléchargement de l'installeur officiel…");
        await Net.Download(new DlItem(url, inst), ct);

        var lp = Path.Combine(Paths.Data, "launcher_profiles.json");
        if (!File.Exists(lp)) await File.WriteAllTextAsync(lp, "{\"profiles\":{}}", ct);

        // l'installeur a besoin de Java : on prend celui de la version vanilla
        var java = await EnsureJava(ResolveVersion(mc));
        var before = Directory.GetDirectories(Paths.Versions).Select(Path.GetFileName).ToHashSet();
        string[] flags = kind == "neoforge" ? new[] { "--install-client", "--installClient" } : new[] { "--installClient", "--install-client" };
        int code = -1;
        foreach (var flag in flags)
        {
            log($"{kind} : exécution de l'installeur ({flag})… (1 à 3 min)");
            code = await RunProcess(java, $"-jar \"{inst}\" {flag} \"{Paths.Data}\"", Paths.Cache);
            if (code == 0) break;
        }
        if (code != 0) throw new Exception($"L'installeur {kind} a échoué (code {code}). Voir le journal.");

        if (File.Exists(VersionJson(id))) return id;
        var created = Directory.GetDirectories(Paths.Versions).Select(Path.GetFileName).Where(d => !before.Contains(d)).ToList();
        var guess = created.FirstOrDefault(d => d.Contains(ver)) ?? Directory.GetDirectories(Paths.Versions).Select(Path.GetFileName).FirstOrDefault(d => d.Contains(ver) && d.Contains(kind));
        return guess ?? throw new Exception("Version installée introuvable après l'installeur.");
    }

    async Task<int> RunProcess(string exe, string args, string cwd)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        Directory.CreateDirectory(cwd);
        using var p = Process.Start(psi)!;
        p.OutputDataReceived += (_, e) => { if (e.Data != null && (e.Data.Contains("rror") || e.Data.StartsWith("  ") == false)) log("  " + e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) log("  ! " + e.Data); };
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        await p.WaitForExitAsync(ct);
        return p.ExitCode;
    }

    // ---------------------------------------------------------------- versions

    /// Lit un json de version et fusionne ses parents (inheritsFrom).
    public static JsonObject ResolveVersion(string id)
    {
        var file = Path.Combine(Paths.Versions, id, id + ".json");
        if (!File.Exists(file)) throw new Exception("Version non installée : " + id);
        var v = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        var parentId = v["inheritsFrom"]?.ToString();
        if (parentId == null) { v["_baseId"] = id; return v; }

        var parent = ResolveVersion(parentId);
        var merged = (JsonObject)parent.DeepClone();
        foreach (var kv in v)
        {
            switch (kv.Key)
            {
                case "libraries":
                    var libs = new JsonArray();
                    foreach (var l in kv.Value!.AsArray()) libs.Add(l!.DeepClone());
                    foreach (var l in parent["libraries"]?.AsArray() ?? new JsonArray()) libs.Add(l!.DeepClone());
                    merged["libraries"] = libs;
                    break;
                case "arguments":
                    var args = (merged["arguments"] as JsonObject)?.DeepClone().AsObject() ?? new JsonObject();
                    foreach (var part in new[] { "game", "jvm" })
                    {
                        var arr = args[part] as JsonArray ?? new JsonArray();
                        foreach (var a in kv.Value![part]?.AsArray() ?? new JsonArray()) arr.Add(a!.DeepClone());
                        args[part] = arr;
                    }
                    merged["arguments"] = args;
                    break;
                case "inheritsFrom": break;
                default: merged[kv.Key] = kv.Value?.DeepClone(); break;
            }
        }
        merged["_baseId"] = parent["_baseId"]!.ToString();
        return merged;
    }

    public static string ClientJarPath(JsonObject v)
    {
        var jarId = v["jar"]?.ToString() ?? v["_baseId"]!.ToString();
        return Path.Combine(Paths.Versions, jarId, jarId + ".jar");
    }

    /// Jar à mettre dans le classpath. Forge/NeoForge attendent versions\<id>\<id>.jar (leur ignoreList cite ${version_name}.jar).
    public static string LaunchJarPath(JsonObject v)
    {
        var baseJar = ClientJarPath(v);
        var id = v["id"]!.ToString();
        bool forgeLike = id.Contains("forge", StringComparison.OrdinalIgnoreCase);
        if (!forgeLike || id == v["_baseId"]!.ToString()) return baseJar;
        var own = Path.Combine(Paths.Versions, id, id + ".jar");
        if (!File.Exists(own) && File.Exists(baseJar)) File.Copy(baseJar, own);
        return own;
    }

    async Task EnsureClientJar(JsonObject v)
    {
        var c = v["downloads"]?["client"];
        if (c == null) return;
        await Net.DownloadAll(new[] { new DlItem(c["url"]!.ToString(), ClientJarPath(v), c["sha1"]?.ToString(), (long?)c["size"] ?? -1) }, log, progress, ct);
    }

    // ---------------------------------------------------------------- règles / bibliothèques

    public static readonly Dictionary<string, bool> Features = new()
    {
        ["is_demo_user"] = false, ["has_custom_resolution"] = true,
        ["has_quick_plays_support"] = false, ["is_quick_play_singleplayer"] = false,
        ["is_quick_play_multiplayer"] = true, ["is_quick_play_realms"] = false
    };

    public static bool RulesAllow(JsonNode rules)
    {
        if (rules is not JsonArray arr) return true;
        bool allow = false;
        foreach (var r in arr)
        {
            bool match = true;
            var os = r!["os"];
            if (os != null)
            {
                var name = os["name"]?.ToString();
                if (name != null && name != "windows") match = false;
                var arch = os["arch"]?.ToString();
                if (arch != null && arch != "x64" && arch != "x86_64" && arch != "amd64") match = false;
            }
            if (r["features"] is JsonObject f)
                foreach (var kv in f)
                    if ((Features.TryGetValue(kv.Key, out var fv) ? fv : false) != ((bool?)kv.Value ?? false)) match = false;
            if (match) allow = r["action"]?.ToString() == "allow";
        }
        return allow;
    }

    public static string MavenPath(string name)
    {
        var ext = "jar";
        var at = name.IndexOf('@');
        if (at >= 0) { ext = name[(at + 1)..]; name = name[..at]; }
        var p = name.Split(':');
        var file = $"{p[1]}-{p[2]}" + (p.Length > 3 ? "-" + p[3] : "") + "." + ext;
        return $"{p[0].Replace('.', '/')}/{p[1]}/{p[2]}/{file}";
    }

    static string LibKey(string name)
    {
        var p = name.Split('@')[0].Split(':');
        return p.Length > 3 ? $"{p[0]}:{p[1]}:{p[3]}" : $"{p[0]}:{p[1]}";
    }

    public record LibPlan(List<string> Classpath, List<DlItem> Downloads, List<string> NativeJars);

    public static LibPlan PlanLibraries(JsonObject v)
    {
        var cp = new List<string>(); var dl = new List<DlItem>(); var natives = new List<string>();
        var seen = new HashSet<string>();
        foreach (var lib in v["libraries"]?.AsArray() ?? new JsonArray())
        {
            if (lib == null || !RulesAllow(lib["rules"])) continue;
            var name = lib["name"]?.ToString() ?? "";
            var art = lib["downloads"]?["artifact"];
            string path = null, url = null, sha = null; long size = -1;
            if (art != null)
            {
                path = art["path"]?.ToString() ?? MavenPath(name);
                url = art["url"]?.ToString(); sha = art["sha1"]?.ToString(); size = (long?)art["size"] ?? -1;
            }
            else if (lib["downloads"] == null && name != "")
            {
                path = MavenPath(name);
                var baseUrl = lib["url"]?.ToString() ?? "https://libraries.minecraft.net/";
                if (!baseUrl.EndsWith('/')) baseUrl += "/";
                url = baseUrl + path; sha = lib["sha1"]?.ToString(); size = (long?)lib["size"] ?? -1;
            }
            if (path != null)
            {
                var full = Path.Combine(Paths.Libraries, path.Replace('/', '\\'));
                if (seen.Add(LibKey(name == "" ? path : name)))
                {
                    cp.Add(full);
                    if (!string.IsNullOrEmpty(url)) dl.Add(new DlItem(url, full, sha, size));
                }
            }
            // anciens natives (classifiers)
            var nat = lib["natives"]?["windows"]?.ToString();
            if (nat != null)
            {
                var cls = lib["downloads"]?["classifiers"]?[nat.Replace("${arch}", "64")];
                if (cls != null)
                {
                    var full = Path.Combine(Paths.Libraries, cls["path"]!.ToString().Replace('/', '\\'));
                    dl.Add(new DlItem(cls["url"]!.ToString(), full, cls["sha1"]?.ToString(), (long?)cls["size"] ?? -1));
                    natives.Add(full);
                }
            }
        }
        return new LibPlan(cp, dl, natives);
    }

    async Task EnsureLibraries(JsonObject v)
    {
        var plan = PlanLibraries(v);
        await Net.DownloadAll(plan.Downloads, log, progress, ct);
        var missing = plan.Classpath.Where(p => !File.Exists(p)).ToList();
        if (missing.Count > 0) throw new Exception("Bibliothèques manquantes :\n" + string.Join("\n", missing.Take(5)));
        var nd = NativesDir(v);
        if (plan.NativeJars.Count > 0 && !Directory.Exists(nd))
        {
            Directory.CreateDirectory(nd);
            foreach (var jar in plan.NativeJars)
            {
                using var z = ZipFile.OpenRead(jar);
                foreach (var e in z.Entries)
                {
                    if (e.FullName.StartsWith("META-INF") || e.FullName.EndsWith("/")) continue;
                    var dest = Path.Combine(nd, e.Name);
                    if (!File.Exists(dest)) e.ExtractToFile(dest);
                }
            }
        }
    }

    public static string NativesDir(JsonObject v) => Path.Combine(Paths.Natives, v["id"]!.ToString());

    // ---------------------------------------------------------------- assets

    async Task EnsureAssets(JsonObject v)
    {
        var ai = v["assetIndex"];
        if (ai == null) return;
        var id = ai["id"]!.ToString();
        var idx = Path.Combine(Paths.Assets, "indexes", id + ".json");
        await Net.DownloadAll(new[] { new DlItem(ai["url"]!.ToString(), idx, ai["sha1"]?.ToString(), (long?)ai["size"] ?? -1) }, log, progress, ct);
        var index = JsonNode.Parse(await File.ReadAllTextAsync(idx, ct))!;
        var items = new List<DlItem>();
        foreach (var kv in index["objects"]!.AsObject())
        {
            var h = kv.Value!["hash"]!.ToString();
            items.Add(new DlItem($"https://resources.download.minecraft.net/{h[..2]}/{h}",
                Path.Combine(Paths.Assets, "objects", h[..2], h), h, (long?)kv.Value["size"] ?? -1));
        }
        await Net.DownloadAll(items, log, progress, ct);
        if ((bool?)index["virtual"] == true || (bool?)index["map_to_resources"] == true)
        {
            var vdir = Path.Combine(Paths.Assets, "virtual", id);
            foreach (var kv in index["objects"]!.AsObject())
            {
                var h = kv.Value!["hash"]!.ToString();
                var dest = Path.Combine(vdir, kv.Key.Replace('/', '\\'));
                if (File.Exists(dest)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(Path.Combine(Paths.Assets, "objects", h[..2], h), dest);
            }
        }
    }

    // ---------------------------------------------------------------- Java

    public static string JavaOverride = "";
    public static bool UseSystemJava = true;

    /// Java pour une version : chemin imposé > Java installé de même version > runtime officiel Mojang (téléchargé dans BotBench-data\runtime).
    public async Task<string> EnsureJava(JsonObject v)
    {
        var comp = v["javaVersion"]?["component"]?.ToString() ?? "jre-legacy";
        var major = (int?)v["javaVersion"]?["majorVersion"] ?? 8;
        if (!string.IsNullOrWhiteSpace(JavaOverride) && File.Exists(JavaOverride)) return JavaOverride;
        var dir = Path.Combine(Paths.Runtime, comp);
        var exe = Path.Combine(dir, "bin", "java.exe");
        var marker = Path.Combine(dir, ".botbench-ok");
        if (File.Exists(exe) && File.Exists(marker)) return exe;
        if (UseSystemJava)
        {
            var sys = FindSystemJava(major);
            if (sys != null) { log($"Java {major} : utilisation de {sys} (déjà installé)."); return sys; }
        }

        var all = await Net.GetJsonCached(JavaAllUrl, "java-runtime-all.json", ct);
        var entry = all["windows-x64"]?[comp]?.AsArray().FirstOrDefault();
        if (entry == null) throw new Exception($"Mojang ne fournit pas « {comp} » (Java {major}) pour Windows x64. Indiquez un java.exe dans Réglages.");
        log($"⬇ Java {major} ({comp}) absent : téléchargement du runtime officiel Mojang dans BotBench-data\\runtime…");
        var man = await Net.GetJson(entry["manifest"]!["url"]!.ToString(), ct);
        var items = new List<DlItem>();
        foreach (var kv in man["files"]!.AsObject())
        {
            var target = Path.Combine(dir, kv.Key.Replace('/', '\\'));
            var type = kv.Value!["type"]!.ToString();
            if (type == "directory") { Directory.CreateDirectory(target); continue; }
            if (type != "file") continue;
            var raw = kv.Value["downloads"]!["raw"]!;
            items.Add(new DlItem(raw["url"]!.ToString(), target, raw["sha1"]?.ToString(), (long?)raw["size"] ?? -1));
        }
        await Net.DownloadAll(items, log, progress, ct);
        await File.WriteAllTextAsync(marker, entry["version"]?["name"]?.ToString() ?? "ok", ct);
        return exe;
    }

    /// Cherche un JDK/JRE installé dont la version majeure convient (lecture du fichier « release », sans rien lancer).
    public static string FindSystemJava(int major)
    {
        var homes = new List<string>();
        var jh = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(jh)) homes.Add(jh);
        foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"C:\Program Files" }.Distinct())
            foreach (var vendor in new[] { "Java", "Microsoft", "Eclipse Adoptium", "Zulu", "BellSoft", "Amazon Corretto", "Semeru" })
            {
                var d = Path.Combine(pf, vendor);
                if (Directory.Exists(d)) homes.AddRange(Directory.GetDirectories(d));
            }
        string best = null; int bestMajor = int.MaxValue;
        foreach (var h in homes)
        {
            try
            {
                var exe = Path.Combine(h, "bin", "java.exe");
                var rel = Path.Combine(h, "release");
                if (!File.Exists(exe) || !File.Exists(rel)) continue;
                var m = Regex.Match(File.ReadAllText(rel), "JAVA_VERSION=\"(\\d+)(?:\\.(\\d+))?");
                if (!m.Success) continue;
                int mj = int.Parse(m.Groups[1].Value);
                if (mj == 1 && m.Groups[2].Success) mj = int.Parse(m.Groups[2].Value); // 1.8 -> 8
                bool ok = mj == major || (major >= 17 && mj > major);
                if (ok && mj < bestMajor) { best = exe; bestMajor = mj; }
            }
            catch { }
        }
        return best;
    }

    public static int JavaMajor(JsonObject v) => (int?)v["javaVersion"]?["majorVersion"] ?? 8;
}
