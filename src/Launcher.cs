using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BotBench;

/// Construit la ligne de commande Java d'un client Minecraft hors ligne (même logique que le launcher officiel).
public static class Launcher
{
    public record LaunchSpec(string Java, List<string> Args, string GameDir);

    public static LaunchSpec Build(string versionId, string java, Bot bot, Settings s, string server, int companionPort, int index)
    {
        var v = Installer.ResolveVersion(versionId);
        var gameDir = Paths.BotDir(bot);
        Directory.CreateDirectory(gameDir);
        var plan = Installer.PlanLibraries(v);
        var cp = new List<string>(plan.Classpath) { Installer.LaunchJarPath(v) };
        var nativesDir = Installer.NativesDir(v);
        Directory.CreateDirectory(nativesDir);
        var assetIndex = v["assetIndex"]?["id"]?.ToString() ?? v["assets"]?.ToString() ?? "legacy";
        var (host, port) = ServerPing.Parse(server);
        bool quickPlay = HasQuickPlay(v);

        var vars = new Dictionary<string, string>
        {
            ["auth_player_name"] = bot.Name,
            ["version_name"] = v["id"]!.ToString(),
            ["game_directory"] = gameDir,
            ["assets_root"] = Paths.Assets,
            ["game_assets"] = Path.Combine(Paths.Assets, "virtual", assetIndex),
            ["assets_index_name"] = assetIndex,
            ["auth_uuid"] = (bot.Uuid ?? OfflineUuid.For(bot.Name)).Replace("-", ""),
            ["auth_access_token"] = "0",
            ["auth_session"] = "0",
            ["clientid"] = "0",
            ["auth_xuid"] = "0",
            ["user_type"] = "legacy",
            ["user_properties"] = "{}",
            ["version_type"] = "BotBench",
            ["resolution_width"] = s.Width.ToString(),
            ["resolution_height"] = s.Height.ToString(),
            ["quickPlayMultiplayer"] = $"{host}:{port}",
            ["natives_directory"] = nativesDir,
            ["launcher_name"] = "BotBench",
            ["launcher_version"] = "1.0",
            ["classpath"] = string.Join(";", cp),
            ["classpath_separator"] = ";",
            ["library_directory"] = Paths.Libraries,
        };
        string sub(string a) => Regex.Replace(a, @"\$\{(\w+)\}", m => vars.TryGetValue(m.Groups[1].Value, out var r) ? r : m.Value);

        var args = new List<string> { $"-Xmx{s.RamMb}m", $"-Xms{Math.Min(512, s.RamMb)}m" };
        if (companionPort > 0) { args.Add($"-Dbotbench.port={companionPort}"); args.Add($"-Dbotbench.bot={bot.Name}"); }
        args.Add("-Dfml.ignoreInvalidMinecraftCertificates=true");
        args.Add("-Dstdout.encoding=UTF-8"); args.Add("-Dstderr.encoding=UTF-8"); args.Add("-Dfile.encoding=UTF-8");
        if (!string.IsNullOrWhiteSpace(s.ExtraJvmArgs)) args.AddRange(SplitArgs(s.ExtraJvmArgs));

        if (v["arguments"]?["jvm"] is JsonArray jvm) AddArgs(jvm, args, sub);
        else { args.Add(sub("-Djava.library.path=${natives_directory}")); args.Add("-cp"); args.Add(sub("${classpath}")); }
        if (!args.Contains("-cp") && !args.Contains("-classpath")) { args.Add("-cp"); args.Add(vars["classpath"]); }
        args.Add(v["mainClass"]!.ToString());

        var game = new List<string>();
        if (v["arguments"]?["game"] is JsonArray ga) AddArgs(ga, game, sub);
        else if (v["minecraftArguments"] != null) game.AddRange(SplitArgs(v["minecraftArguments"]!.ToString()).Select(sub));
        if (!game.Contains("--width")) { game.Add("--width"); game.Add(vars["resolution_width"]); game.Add("--height"); game.Add(vars["resolution_height"]); }
        if (!string.IsNullOrWhiteSpace(server))
        {
            if (quickPlay) { if (!game.Contains("--quickPlayMultiplayer")) { game.Add("--quickPlayMultiplayer"); game.Add(vars["quickPlayMultiplayer"]); } }
            else { game.Add("--server"); game.Add(host); game.Add("--port"); game.Add(port.ToString()); }
        }
        args.AddRange(game);
        return new LaunchSpec(java, args, gameDir);
    }

    /// Quick Play (--quickPlayMultiplayer) existe depuis 1.20 ; avant on utilise --server/--port.
    static bool HasQuickPlay(JsonObject v)
    {
        if (v["arguments"]?["game"] is not JsonArray ga) return false;
        return ga.ToJsonString().Contains("quickPlayMultiplayer");
    }

    static void AddArgs(JsonArray arr, List<string> outList, Func<string, string> sub)
    {
        foreach (var a in arr)
        {
            if (a is JsonValue) { outList.Add(sub(a.ToString())); continue; }
            if (a is not JsonObject o || !Installer.RulesAllow(o["rules"])) continue;
            var val = o["value"];
            if (val is JsonArray va) foreach (var x in va) outList.Add(sub(x!.ToString()));
            else if (val != null) outList.Add(sub(val.ToString()));
        }
    }

    public static List<string> SplitArgs(string s)
    {
        var res = new List<string>(); var cur = new StringBuilder(); bool q = false;
        foreach (var c in s)
        {
            if (c == '"') { q = !q; continue; }
            if (char.IsWhiteSpace(c) && !q) { if (cur.Length > 0) { res.Add(cur.ToString()); cur.Clear(); } continue; }
            cur.Append(c);
        }
        if (cur.Length > 0) res.Add(cur.ToString());
        return res;
    }

    /// Options légères pour les bots (fichier options.txt du dossier du bot, créé ou complété).
    public static void PrepareOptions(Bot bot, Settings s)
    {
        var file = Path.Combine(Paths.BotDir(bot), "options.txt");
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
        void set(string k, string val)
        {
            var i = lines.FindIndex(l => l.StartsWith(k + ":"));
            if (i >= 0) lines[i] = k + ":" + val; else lines.Add(k + ":" + val);
        }
        set("pauseOnLostFocus", "false");
        set("onboardAccessibility", "false");
        set("skipMultiplayerWarning", "true");
        set("joinedFirstServer", "true");
        set("tutorialStep", "none");
        set("narrator", "0");
        set("lang", "fr_fr");
        if (s.LightOptions)
        {
            set("renderDistance", "2");
            set("simulationDistance", "5");
            set("maxFps", "30");
            set("enableVsync", "false");
            set("graphicsMode", "0");
            set("particles", "2");
            set("soundCategory_master", "0.0");
            set("fullscreen", "false");
        }
        File.WriteAllLines(file, lines);
    }

    public static string Quote(string a) => a.Length == 0 ? "\"\"" : (a.Any(char.IsWhiteSpace) || a.Contains('"') ? "\"" + a.Replace("\"", "\\\"") + "\"" : a);
}
