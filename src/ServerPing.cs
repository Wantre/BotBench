using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BotBench;

public class PingResult
{
    public string VersionName = "";
    public int Protocol;
    public int Online, Max;
    public string Motd = "";
    public string GuessedLoader = "";          // "" = inconnu (Fabric/Paper/vanilla n'annoncent rien)
    public List<string> Mods = new();
    public long LatencyMs;
    public string Raw = "";
}

/// Server List Ping (protocole Java moderne, 1.7+).
public static class ServerPing
{
    public static (string host, int port) Parse(string address)
    {
        address = address.Trim();
        int port = 25565;
        var host = address;
        var i = address.LastIndexOf(':');
        if (i > 0 && !address.EndsWith("]") && int.TryParse(address[(i + 1)..], out var p)) { host = address[..i]; port = p; }
        return (host.Trim('[', ']'), port);
    }

    static void WriteVarInt(Stream s, int v)
    {
        uint u = (uint)v;
        do { byte b = (byte)(u & 0x7F); u >>= 7; if (u != 0) b |= 0x80; s.WriteByte(b); } while (u != 0);
    }

    static int ReadVarInt(Stream s)
    {
        int result = 0, shift = 0;
        while (true)
        {
            int b = s.ReadByte();
            if (b < 0) throw new EndOfStreamException();
            result |= (b & 0x7F) << shift;
            if ((b & 0x80) == 0) return result;
            shift += 7;
            if (shift > 35) throw new IOException("VarInt trop long");
        }
    }

    static void ReadExactly(Stream s, byte[] buf)
    {
        int off = 0;
        while (off < buf.Length) { int n = s.Read(buf, off, buf.Length - off); if (n <= 0) throw new EndOfStreamException(); off += n; }
    }

    public static async Task<PingResult> Ping(string address, CancellationToken ct = default)
    {
        var (host, port) = Parse(address);
        using var tcp = new TcpClient();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            cts.CancelAfter(5000);
            await tcp.ConnectAsync(host, port, cts.Token);
        }
        tcp.ReceiveTimeout = 5000; tcp.SendTimeout = 5000;
        var ns = tcp.GetStream();

        var hs = new MemoryStream();
        WriteVarInt(hs, 0x00);
        WriteVarInt(hs, -1);
        var hb = Encoding.UTF8.GetBytes(host);
        WriteVarInt(hs, hb.Length); hs.Write(hb);
        hs.WriteByte((byte)(port >> 8)); hs.WriteByte((byte)port);
        WriteVarInt(hs, 1);
        var pkt = new MemoryStream();
        WriteVarInt(pkt, (int)hs.Length); hs.WriteTo(pkt);
        WriteVarInt(pkt, 1); pkt.WriteByte(0x00); // status request
        pkt.WriteTo(ns);
        ns.Flush();

        var json = await Task.Run(() =>
        {
            ReadVarInt(ns);               // longueur paquet
            if (ReadVarInt(ns) != 0) throw new IOException("Réponse inattendue");
            int len = ReadVarInt(ns);
            var buf = new byte[len];
            ReadExactly(ns, buf);
            return Encoding.UTF8.GetString(buf);
        }, ct);
        sw.Stop();

        var r = new PingResult { Raw = json, LatencyMs = sw.ElapsedMilliseconds };
        var n = JsonNode.Parse(json)!;
        r.VersionName = n["version"]?["name"]?.ToString() ?? "";
        r.Protocol = (int?)n["version"]?["protocol"] ?? 0;
        r.Online = (int?)n["players"]?["online"] ?? 0;
        r.Max = (int?)n["players"]?["max"] ?? 0;
        r.Motd = FlattenText(n["description"]);

        // Forge/NeoForge annoncent leurs mods (forgeData, ou modinfo pour les anciens Forge).
        var fd = n["forgeData"];
        if (fd != null)
        {
            var channels = fd["channels"]?.AsArray().Select(c => c?["res"]?.ToString() ?? "").ToList() ?? new();
            r.GuessedLoader = channels.Any(c => c.StartsWith("neoforge:")) || json.Contains("\"neoforge\"") ? "neoforge" : "forge";
            foreach (var m in fd["mods"]?.AsArray() ?? new JsonArray())
                r.Mods.Add((m?["modId"] ?? m?["modid"])?.ToString() + " " + (m?["modmarker"] ?? m?["version"])?.ToString());
            if (fd["d"] != null && r.Mods.Count == 0) r.Mods.Add("(liste compressée, non décodée)");
        }
        else if (n["modinfo"] != null)
        {
            r.GuessedLoader = "forge";
            foreach (var m in n["modinfo"]?["modList"]?.AsArray() ?? new JsonArray())
                r.Mods.Add(m?["modid"] + " " + m?["version"]);
        }
        else if (n["isModded"]?.GetValue<bool>() == true) r.GuessedLoader = "neoforge";
        return r;
    }

    static string FlattenText(JsonNode d)
    {
        if (d == null) return "";
        if (d is JsonValue) return Regex.Replace(d.ToString(), "§.", "");
        var sb = new StringBuilder(d["text"]?.ToString() ?? "");
        foreach (var e in d["extra"]?.AsArray() ?? new JsonArray()) sb.Append(FlattenText(e));
        return Regex.Replace(sb.ToString(), "§.", "");
    }

    /// Extrait un id de version Minecraft du nom annoncé ("Paper 1.21.4" -> "1.21.4").
    public static string ExtractMcVersion(string name, IEnumerable<string> knownIds)
    {
        var known = new HashSet<string>(knownIds);
        if (known.Contains(name)) return name;
        foreach (Match m in Regex.Matches(name, @"\d+\.\d+(\.\d+)?(-[a-z]+-?\d+|[a-z]\d*)?"))
            if (known.Contains(m.Value)) return m.Value;
        foreach (Match m in Regex.Matches(name, @"\d+\.\d+(\.\d+)?"))
            if (known.Contains(m.Value)) return m.Value;
        return "";
    }
}
