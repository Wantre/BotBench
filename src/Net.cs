using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace BotBench;

public record DlItem(string Url, string Path, string Sha1 = null, long Size = -1);

/// Téléchargements (sources officielles uniquement : Mojang, Fabric meta, NeoForge/Forge maven).
public static class Net
{
    public static readonly HttpClient Http = Make();

    static HttpClient Make()
    {
        var h = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 16, AutomaticDecompression = System.Net.DecompressionMethods.All })
        { Timeout = TimeSpan.FromMinutes(5) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("BotBench/1.0");
        return h;
    }

    public static async Task<string> GetString(string url, CancellationToken ct = default)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return await Http.GetStringAsync(url, ct); }
            catch (Exception) when (attempt < 3 && !ct.IsCancellationRequested) { await Task.Delay(800 * attempt, ct); }
        }
    }

    public static async Task<JsonNode> GetJson(string url, CancellationToken ct = default)
        => JsonNode.Parse(await GetString(url, ct));

    /// Récupère un JSON et le garde en cache disque (repli hors ligne si le réseau échoue).
    public static async Task<JsonNode> GetJsonCached(string url, string cacheName, CancellationToken ct = default)
    {
        var file = System.IO.Path.Combine(Paths.Cache, cacheName);
        try
        {
            var s = await GetString(url, ct);
            try
            {
                Directory.CreateDirectory(Paths.Cache);
                var tmp = file + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
                await File.WriteAllTextAsync(tmp, s, ct);
                File.Move(tmp, file, true);
            }
            catch (IOException) { } // cache non écrit (autre écriture en cours) : sans gravité
            return JsonNode.Parse(s);
        }
        catch when (File.Exists(file))
        {
            return JsonNode.Parse(await File.ReadAllTextAsync(file, ct));
        }
    }

    public static string Sha1Of(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA1.HashData(fs)).ToLowerInvariant();
    }

    static bool UpToDate(DlItem d)
    {
        if (!File.Exists(d.Path)) return false;
        if (d.Size >= 0 && new FileInfo(d.Path).Length != d.Size) return false;
        if (d.Sha1 != null && d.Size < 0) return Sha1Of(d.Path) == d.Sha1.ToLowerInvariant();
        return true; // taille OK : on évite de re-hacher des milliers d'assets
    }

    // ---- réutilisation de fichiers déjà présents sur le PC (copie vérifiée, jamais de déplacement)
    public static readonly List<(string dest, string src)> Mirrors = new();
    public static bool ReuseLocal = true;
    public static int ReusedCount, DownloadedCount;
    public static string LastFile;
    public static long DownloadedBytes;

    public static void SetupMirrors()
    {
        Mirrors.Clear();
        var mc = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        var loom = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gradle", "caches", "fabric-loom");
        void add(string dest, string src) { if (Directory.Exists(src)) Mirrors.Add((dest, src)); }
        add(System.IO.Path.Combine(Paths.Assets, "objects"), System.IO.Path.Combine(mc, "assets", "objects"));
        add(System.IO.Path.Combine(Paths.Assets, "objects"), System.IO.Path.Combine(loom, "assets", "objects"));
        add(System.IO.Path.Combine(Paths.Assets, "indexes"), System.IO.Path.Combine(mc, "assets", "indexes"));
        add(System.IO.Path.Combine(Paths.Assets, "indexes"), System.IO.Path.Combine(loom, "assets", "indexes"));
        add(Paths.Libraries, System.IO.Path.Combine(mc, "libraries"));
    }

    static bool TryLocal(DlItem d, string tmp)
    {
        if (!ReuseLocal || (d.Sha1 == null && d.Size < 0)) return false;
        foreach (var (dest, src) in Mirrors)
        {
            if (!d.Path.StartsWith(dest, StringComparison.OrdinalIgnoreCase)) continue;
            var cand = System.IO.Path.Combine(src, d.Path[dest.Length..].TrimStart('\\', '/'));
            try
            {
                if (!File.Exists(cand)) continue;
                if (d.Size >= 0 && new FileInfo(cand).Length != d.Size) continue;
                if (d.Sha1 != null && Sha1Of(cand) != d.Sha1.ToLowerInvariant()) continue;
                File.Copy(cand, tmp, true);
                File.Move(tmp, d.Path, true);
                Interlocked.Increment(ref ReusedCount);
                return true;
            }
            catch { }
        }
        return false;
    }

    public static async Task Download(DlItem d, CancellationToken ct)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(d.Path)!);
        var tmp = d.Path + ".part";
        LastFile = System.IO.Path.GetFileName(d.Path);
        if (TryLocal(d, tmp)) return;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using (var resp = await Http.GetAsync(d.Url, HttpCompletionOption.ResponseHeadersRead, ct))
                {
                    resp.EnsureSuccessStatusCode();
                    await using var fs = File.Create(tmp);
                    await resp.Content.CopyToAsync(fs, ct);
                }
                if (d.Sha1 != null && Sha1Of(tmp) != d.Sha1.ToLowerInvariant())
                    throw new IOException("SHA1 incorrect : " + d.Url);
                File.Move(tmp, d.Path, true);
                Interlocked.Increment(ref DownloadedCount);
                Interlocked.Add(ref DownloadedBytes, new FileInfo(d.Path).Length);
                return;
            }
            catch (Exception) when (attempt < 4 && !ct.IsCancellationRequested)
            {
                await Task.Delay(1000 * attempt, ct);
            }
        }
    }

    /// Télécharge en parallèle ce qui manque. progress(fait, total).
    public static async Task DownloadAll(IEnumerable<DlItem> items, Action<string> log, Action<int, int> progress, CancellationToken ct)
    {
        var todo = items.GroupBy(i => i.Path.ToLowerInvariant()).Select(g => g.First()).Where(i => !UpToDate(i)).ToList();
        if (todo.Count == 0) return;
        long bytes = todo.Where(t => t.Size > 0).Sum(t => t.Size);
        log($"Téléchargement de {todo.Count} fichier(s)" + (bytes > 0 ? $" (~{bytes / 1048576.0:0.0} Mo)" : "") + "…");
        int done = 0;
        int r0 = ReusedCount, d0 = DownloadedCount; long b0 = DownloadedBytes;
        await Parallel.ForEachAsync(todo, new ParallelOptions { MaxDegreeOfParallelism = 12, CancellationToken = ct }, async (it, c) =>
        {
            await Download(it, c);
            var n = Interlocked.Increment(ref done);
            progress?.Invoke(n, todo.Count);
        });
        log($"  → {DownloadedCount - d0} téléchargé(s) ({(DownloadedBytes - b0) / 1048576.0:0.0} Mo), {ReusedCount - r0} copié(s) depuis les fichiers déjà présents sur le PC.");
    }
}
