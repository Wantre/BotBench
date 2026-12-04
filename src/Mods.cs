using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BotBench;

public class ModEntry
{
    public string Path = "";
    public bool Enabled;
    public string Title = "";
    public long Size;
    public string FileName => System.IO.Path.GetFileName(Path);
}

/// Mods : *.jar actifs, *.jar.disabled désactivés (convention des launchers).
public static class Mods
{
    public const string SharedList = ".botbench-partages.txt";
    public const string CompanionFile = "botbench-companion.jar";

    public static List<ModEntry> List(string dir)
    {
        Directory.CreateDirectory(dir);
        var res = new List<ModEntry>();
        foreach (var f in Directory.GetFiles(dir))
        {
            bool en = f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
            bool dis = f.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase);
            if (!en && !dis) continue;
            res.Add(new ModEntry { Path = f, Enabled = en, Size = new FileInfo(f).Length, Title = Describe(f) });
        }
        return res.OrderBy(m => m.FileName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static void SetEnabled(ModEntry m, bool on)
    {
        if (m.Enabled == on) return;
        var target = on ? m.Path[..^".disabled".Length] : m.Path + ".disabled";
        File.Move(m.Path, target, true);
        m.Path = target; m.Enabled = on;
    }

    public static int AddFiles(string dir, IEnumerable<string> files)
    {
        Directory.CreateDirectory(dir);
        int n = 0;
        foreach (var f in files)
        {
            if (Directory.Exists(f)) { n += AddFiles(dir, Directory.GetFiles(f, "*.jar")); continue; }
            if (!f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) continue;
            var dest = System.IO.Path.Combine(dir, System.IO.Path.GetFileName(f));
            if (string.Equals(System.IO.Path.GetFullPath(f), System.IO.Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(f, dest, true);
            if (File.Exists(dest + ".disabled")) File.Delete(dest + ".disabled");
            n++;
        }
        return n;
    }

    /// Nom, version et loader lus dans fabric.mod.json / neoforge.mods.toml / mods.toml / quilt.mod.json.
    public static (string name, string version, string loader) Info(string jar)
    {
        try
        {
            using var z = ZipFile.OpenRead(jar);
            var fm = z.GetEntry("fabric.mod.json");
            if (fm != null)
            {
                using var r = new StreamReader(fm.Open());
                var j = JsonNode.Parse(r.ReadToEnd(), documentOptions: new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
                return ((j?["name"] ?? j?["id"])?.ToString() ?? "", j?["version"]?.ToString() ?? "", "Fabric");
            }
            foreach (var (entry, tag) in new[] { ("META-INF/neoforge.mods.toml", "NeoForge"), ("META-INF/mods.toml", "Forge") })
            {
                var e = z.GetEntry(entry);
                if (e == null) continue;
                using var r = new StreamReader(e.Open());
                var t = r.ReadToEnd();
                var name = Regex.Match(t, "displayName\\s*=\\s*\"([^\"]*)\"").Groups[1].Value;
                if (name == "") name = Regex.Match(t, "modId\\s*=\\s*\"([^\"]*)\"").Groups[1].Value;
                var ver = Regex.Match(t, "\\bversion\\s*=\\s*\"([^\"]*)\"").Groups[1].Value;
                if (ver.StartsWith("${")) ver = "";
                return (name, ver, tag);
            }
            if (z.GetEntry("quilt.mod.json") != null) return ("", "", "Quilt");
        }
        catch { }
        return ("", "", "");
    }

    /// Nom lisible (« Nom version [Loader] »).
    public static string Describe(string jar)
    {
        var (n, v, l) = Info(jar);
        return l == "" ? "" : $"{n} {v} [{l}]".Replace("  ", " ");
    }

    /// Copie les mods actifs du profil (et le compagnon) dans le dossier mods du bot.
    /// Les copies précédentes (listées dans .botbench-partages.txt) sont retirées avant ; les mods propres au bot gagnent en cas de doublon.
    public static List<string> SyncToBot(Profile p, Bot b, bool companion)
    {
        var dir = Paths.BotMods(b);
        Directory.CreateDirectory(dir);
        var listFile = System.IO.Path.Combine(dir, SharedList);
        if (File.Exists(listFile))
            foreach (var name in File.ReadAllLines(listFile))
            {
                var f = System.IO.Path.Combine(dir, name);
                if (name.Length > 0 && File.Exists(f)) File.Delete(f);
            }
        var own = new HashSet<string>(Directory.GetFiles(dir).Select(f => System.IO.Path.GetFileName(f).Replace(".disabled", "")), StringComparer.OrdinalIgnoreCase);
        var copied = new List<string>();
        if (p != null)
            foreach (var m in List(Paths.ProfileMods(p)).Where(m => m.Enabled))
            {
                if (own.Contains(m.FileName)) continue;
                File.Copy(m.Path, System.IO.Path.Combine(dir, m.FileName), true);
                copied.Add(m.FileName);
            }
        if (companion && !own.Contains(CompanionFile) && PlaceCompanion(p, System.IO.Path.Combine(dir, CompanionFile)))
            copied.Add(CompanionFile);
        File.WriteAllLines(listFile, copied);
        return copied;
    }

    /// Compagnon pour ce profil : BotBench-data\companion\botbench-companion-<mc>.jar (fourni par l'utilisateur)
    /// ou celui intégré à l'exe (Fabric, Minecraft 26.1 et plus, non obfusqué). null = pas de compagnon.
    public static string CompanionFor(Profile p)
    {
        if (p == null) return null;
        var own = System.IO.Path.Combine(Paths.Data, "companion", $"botbench-companion-{p.McVersion}.jar");
        if (File.Exists(own)) return own;
        if (p.Loader == "fabric" && CompanionAvailable && IsUnobfuscatedEra(p.McVersion)) return "(intégré)";
        return null;
    }

    static bool IsUnobfuscatedEra(string mc)
    {
        var m = Regex.Match(mc ?? "", @"^(\d+)");
        return m.Success && int.Parse(m.Groups[1].Value) >= 26;
    }

    static bool PlaceCompanion(Profile p, string dest)
    {
        var src = CompanionFor(p);
        if (src == null) return false;
        if (src == "(intégré)") return ExtractCompanion(dest);
        File.Copy(src, dest, true);
        return true;
    }

    /// Mod marqué « environment: server » (fabric.mod.json) : inutile côté client.
    public static bool IsServerOnly(string jar)
    {
        try
        {
            using var z = ZipFile.OpenRead(jar);
            var fm = z.GetEntry("fabric.mod.json");
            if (fm == null) return false;
            using var r = new StreamReader(fm.Open());
            var j = JsonNode.Parse(r.ReadToEnd(), documentOptions: new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
            return j?["environment"]?.ToString() == "server";
        }
        catch { return false; }
    }

    public static bool CompanionAvailable => Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains(CompanionFile);

    public static bool ExtractCompanion(string dest)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(CompanionFile);
        if (s == null) return false;
        using var f = File.Create(dest);
        s.CopyTo(f);
        return true;
    }
}
