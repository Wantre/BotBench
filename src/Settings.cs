using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BotBench;

/// Compte bot hors ligne : pseudo + UUID stable + dossier de jeu isolé.
public class Bot
{
    public string Name { get; set; } = "Bot1";
    public string Uuid { get; set; } = "";
    public string Folder { get; set; } = "";   // nom du dossier dans data\bots
    public string Profile { get; set; } = "";  // nom du profil (version + loader + mods partagés)
    public bool Companion { get; set; } = true;
}

/// Profil de jeu : version Minecraft + loader + mods partagés entre bots.
public class Profile
{
    public string Name { get; set; } = "Défaut";
    public string McVersion { get; set; } = "";
    public string Loader { get; set; } = "fabric"; // vanilla | fabric | neoforge | forge
    public string LoaderVersion { get; set; } = "";
    public string Folder { get; set; } = "";
    public override string ToString() => Name;
}

/// Profil de serveur : nom + adresse + profil de jeu conseillé.
public class ServerEntry
{
    public string Name { get; set; } = "Local";
    public string Address { get; set; } = "localhost:25565";
    public string Profile { get; set; } = "";
    public override string ToString() => $"{Name}  ({Address})";
}

/// Processus lancé par BotBench (pour le retrouver après un redémarrage de l'appli).
public class RunningBot
{
    public string Bot { get; set; } = "";
    public int Pid { get; set; }
    public long StartTicks { get; set; }
    public int Port { get; set; }
}

public class Settings
{
    public string Server { get; set; } = "localhost:25565";
    public List<string> RecentServers { get; set; } = new();
    public List<ServerEntry> Servers { get; set; } = new();
    public int RamMb { get; set; } = 2048;
    public int Width { get; set; } = 854;
    public int Height { get; set; } = 480;
    public bool Minimized { get; set; } = false;
    public bool Cascade { get; set; } = true;
    public int CascadeStep { get; set; } = 40;
    public int LaunchDelaySec { get; set; } = 3;
    public bool NoFocusSteal { get; set; } = true;
    public bool HiddenDesktop { get; set; } = true;     // fenêtres des bots sur un bureau Windows invisible
    public bool LightOptions { get; set; } = true;      // rendu 2 chunks, 30 FPS, son coupé, pas de pause hors focus
    public bool UseSystemJava { get; set; } = true;     // Java déjà installé s'il a la bonne version, sinon runtime Mojang
    public bool ReuseLocalFiles { get; set; } = true;   // copie assets/libs depuis .minecraft ou le cache Loom au lieu de retélécharger
    public bool ShowSnapshots { get; set; } = false;
    public int CompanionPortBase { get; set; } = 25800;
    public string JavaOverride { get; set; } = "";
    public string ExtraJvmArgs { get; set; } = "";
    public string LastProfile { get; set; } = "";
    public List<Bot> Bots { get; set; } = new();
    public List<Profile> Profiles { get; set; } = new();

    [JsonIgnore] public static string Root => Paths.Root;

    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static Settings Load()
    {
        Settings s = null;
        try
        {
            if (File.Exists(Paths.SettingsFile))
                s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.SettingsFile));
        }
        catch (Exception e)
        {
            File.Copy(Paths.SettingsFile, Paths.SettingsFile + ".bad", true);
            MessageBox.Show("Réglages illisibles (copie en .bad) : " + e.Message, "BotBench");
        }
        s ??= new Settings();
        if (s.Servers.Count == 0) s.Servers.Add(new ServerEntry { Name = "Local", Address = string.IsNullOrWhiteSpace(s.Server) ? "localhost:25565" : s.Server });
        foreach (var b in s.Bots) if (string.IsNullOrEmpty(b.Uuid)) b.Uuid = OfflineUuid.For(b.Name);
        return s;
    }

    readonly object saveLock = new();

    public void Save()
    {
        lock (saveLock)
        {
            var tmp = Paths.SettingsFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Opts));
            File.Move(tmp, Paths.SettingsFile, true);
        }
    }

    public Profile FindProfile(string name) => Profiles.FirstOrDefault(p => p.Name == name);

    // ------------------------------------------------ processus lancés (BotBench-data\running.json)
    public static List<RunningBot> LoadRunning()
    {
        try { if (File.Exists(Paths.RunningFile)) return JsonSerializer.Deserialize<List<RunningBot>>(File.ReadAllText(Paths.RunningFile)) ?? new(); }
        catch { }
        return new();
    }

    public static void SaveRunning(IEnumerable<RunningBot> list)
    {
        try
        {
            Directory.CreateDirectory(Paths.Data);
            File.WriteAllText(Paths.RunningFile, JsonSerializer.Serialize(list.ToList(), Opts));
        }
        catch { }
    }
}

public static class Paths
{
    public static string Root { get; } = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    public static string SettingsFile => Path.Combine(Root, "BotBench.json");
    public static string Data => Path.Combine(Root, "BotBench-data");
    public static string Versions => Path.Combine(Data, "versions");
    public static string Libraries => Path.Combine(Data, "libraries");
    public static string Assets => Path.Combine(Data, "assets");
    public static string Runtime => Path.Combine(Data, "runtime");
    public static string Bots => Path.Combine(Data, "bots");
    public static string Profiles => Path.Combine(Data, "profiles");
    public static string Natives => Path.Combine(Data, "natives");
    public static string Cache => Path.Combine(Data, "cache");
    public static string RunningFile => Path.Combine(Data, "running.json");

    public static string BotDir(Bot b) => Path.Combine(Bots, b.Folder);
    public static string BotMods(Bot b) => Path.Combine(BotDir(b), "mods");
    public static string ProfileMods(Profile p) => Path.Combine(Profiles, p.Folder, "mods");

    public static string SafeFolder(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
        return sb.Length == 0 ? "x" : sb.ToString();
    }

    public static string UniqueFolder(string parent, string name)
    {
        var baseName = SafeFolder(name);
        var n = baseName; int i = 2;
        while (Directory.Exists(Path.Combine(parent, n))) n = baseName + "_" + i++;
        return n;
    }
}

public static class OfflineUuid
{
    /// Même calcul que le serveur en mode hors ligne : UUID v3 de "OfflinePlayer:<pseudo>".
    public static string For(string name)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("OfflinePlayer:" + name));
        hash[6] = (byte)((hash[6] & 0x0f) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
        var hex = Convert.ToHexString(hash).ToLowerInvariant();
        return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
    }

    public static bool ValidName(string n) =>
        n.Length is >= 3 and <= 16 && n.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
