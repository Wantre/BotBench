using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace BotBench;

/// Hôte de l'interface HTML (ui\index.html) : fenêtre sans bordure + WebView2 + pont JS ⇄ C# (voir ui\BRIDGE.md).
public partial class MainForm : Form
{
    readonly Settings S = Settings.Load();
    readonly Dictionary<string, BotRunner> runners = new();          // clé : nom du bot
    readonly ConcurrentQueue<(string tab, string time, string line, bool post)> pending = new();
    readonly Dictionary<string, List<object>> history = new();       // lignes déjà envoyées, rejouées si la page se recharge
    readonly Dictionary<string, string> lastBotStatus = new();
    readonly Dictionary<string, TaskCompletionSource<string>> confirms = new();
    readonly CancellationTokenSource cts = new();
    readonly WebView2 web;
    readonly System.Windows.Forms.Timer flushTimer, pollTimer;
    bool pageReady, everReady, nonClient, closingConfirmed;
    string currentServer, currentProfileName;
    bool companionOn = true;
    List<string> mcVersions = new();

    bool busy;
    bool Busy { get => busy; set { busy = value; Post("busy", new { busy = value }); } }

    static readonly JsonSerializerOptions JsonOpts = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public MainForm()
    {
        Text = "BotBench — bots de test Minecraft (hors ligne)";
        FormBorderStyle = FormBorderStyle.None;
        Size = new Size(1280, 800); MinimumSize = new Size(1000, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0x2D, 0x22, 0x1B);
        Padding = new Padding(Edge);
        try
        {
            // icône multi-tailles intégrée (barre de titre, barre des tâches, Alt+Tab)
            using var ico = typeof(MainForm).Assembly.GetManifestResourceStream("botbench.ico");
            Icon = ico != null ? new Icon(ico) : Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        }
        catch { }
        Net.SetupMirrors();
        if (S.Profiles.Count == 0)
            S.Profiles.Add(new Profile { Name = "Défaut", Loader = "fabric", Folder = Paths.UniqueFolder(Paths.Profiles, "Defaut") });
        foreach (var p in S.Profiles) if (string.IsNullOrEmpty(p.Folder)) p.Folder = Paths.UniqueFolder(Paths.Profiles, p.Name);
        currentServer = string.IsNullOrWhiteSpace(S.Server) ? "localhost:25565" : S.Server;
        currentProfileName = (S.FindProfile(S.LastProfile) ?? S.Profiles[0]).Name;
        ApplyRuntimeSettings();

        web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
        Controls.Add(web);
        flushTimer = new System.Windows.Forms.Timer { Interval = 150 };
        flushTimer.Tick += (_, _) => FlushLogs();
        flushTimer.Start();
        pollTimer = new System.Windows.Forms.Timer { Interval = 2500 };
        pollTimer.Tick += async (_, _) => await PollStatus();
        pollTimer.Start();
        Load += async (_, _) => await InitWeb();
        FormClosing += OnClosing;
        Resize += (_, _) => { Padding = new Padding(WindowState == FormWindowState.Maximized ? 0 : Edge); };
        Log($"BotBench prêt. Dossier portable : {Paths.Root}");
        Log(Mods.CompanionAvailable ? "Mod compagnon intégré : Fabric, Minecraft 26.1+ (autres versions : déposez botbench-companion-<version>.jar dans BotBench-data\\companion)."
                                    : "Mod compagnon absent de cet exe (lancez Build.bat pour l'intégrer).");
    }

    /// Lancement sans activer la fenêtre (tests : --noactivate).
    protected override bool ShowWithoutActivation => Program.Cli.ContainsKey("noactivate");

    // =====================================================================================  WebView2

    /// Dossier de l'UI : « ui » à côté de l'exe s'il existe, sinon copie extraite de l'exe dans BotBench-data\ui.
    static string UiFolder()
    {
        var local = Path.Combine(Paths.Root, "ui");
        if (File.Exists(Path.Combine(local, "index.html"))) return local;
        var dest = Path.Combine(Paths.Data, "ui");
        var asm = typeof(MainForm).Assembly;
        var stamp = asm.ManifestModule.ModuleVersionId.ToString();
        var stampFile = Path.Combine(dest, ".botbench-ui");
        if (File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp) return dest;
        foreach (var res in asm.GetManifestResourceNames().Where(r => r.StartsWith("ui/")))
        {
            var f = Path.Combine(dest, res[3..].Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            using var s = asm.GetManifestResourceStream(res)!;
            using var o = File.Create(f);
            s.CopyTo(o);
        }
        File.WriteAllText(stampFile, stamp);
        return dest;
    }

    async Task InitWeb()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Paths.Data, "webview2"));
            await web.EnsureCoreWebView2Async(env);
        }
        catch (Exception e)
        {
            MessageBox.Show("WebView2 n'a pas pu démarrer : " + e.Message, "BotBench");
            Close();
            return;
        }
        var core = web.CoreWebView2;
        try { core.Settings.IsNonClientRegionSupportEnabled = true; nonClient = true; } catch { nonClient = false; }
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = Program.Cli.ContainsKey("devtools");
        core.Settings.AreDevToolsEnabled = Program.Cli.ContainsKey("devtools");
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.SetVirtualHostNameToFolderMapping("botbench.local", UiFolder(), CoreWebView2HostResourceAccessKind.Allow);
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith("https://botbench.local/")) e.Cancel = true; };
        core.WebMessageReceived += OnWebMessage;
        core.Navigate("https://botbench.local/index.html");
    }

    void Post(string evt, object data)
    {
        if (!pageReady) return;
        var json = JsonSerializer.Serialize(new { @event = evt, data }, JsonOpts);
        void send() { try { web.CoreWebView2?.PostWebMessageAsJson(json); } catch { } }
        if (InvokeRequired) { try { BeginInvoke(send); } catch { } } else send();
    }

    void Error(string message, string context = null)
    {
        Log("ERREUR" + (context != null ? $" ({context})" : "") + " : " + message, toPage: false);
        Post("error", new { message, context });
    }

    void Toast(string text, string level = "info") => Post("toast", new { level, text });

    /// Question posée à la page (remplace MessageBox). Sans page ou en mode automatique : choix par défaut.
    async Task<string> Confirm(string title, string message, string defaultChoice, params (string id, string label, string kind)[] buttons)
    {
        if (!pageReady || Program.Cli.Count > 0) return defaultChoice;
        var id = "c" + Guid.NewGuid().ToString("N")[..8];
        var tcs = new TaskCompletionSource<string>();
        confirms[id] = tcs;
        Post("confirm", new { id, title, message, buttons = buttons.Select(b => new { b.id, b.label, kind = b.kind }).ToArray() });
        var r = await tcs.Task;
        confirms.Remove(id);
        return r;
    }

    // =====================================================================================  fenêtre sans bordure

    const int Edge = 5;
    const int WM_NCHITTEST = 0x84, WM_NCLBUTTONDOWN = 0xA1, HTCLIENT = 1, HTCAPTION = 2;
    const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00020000 | 0x00010000; // WS_MINIMIZEBOX | WS_MAXIMIZEBOX : réduire depuis la barre des tâches
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
        {
            base.WndProc(ref m);
            if ((int)m.Result != HTCLIENT) return;
            long lp = m.LParam.ToInt64();
            var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            int g = Edge + 1;
            bool l = p.X < g, r = p.X >= ClientSize.Width - g, t = p.Y < g, b = p.Y >= ClientSize.Height - g;
            int hit = t && l ? HTTOPLEFT : t && r ? HTTOPRIGHT : b && l ? HTBOTTOMLEFT : b && r ? HTBOTTOMRIGHT : l ? HTLEFT : r ? HTRIGHT : t ? HTTOP : b ? HTBOTTOM : HTCLIENT;
            m.Result = (IntPtr)hit;
            return;
        }
        base.WndProc(ref m);
    }

    void ToggleMaximize()
    {
        MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; // ne pas couvrir la barre des tâches
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        Post("window.state", new { maximized = WindowState == FormWindowState.Maximized });
    }

    // =====================================================================================  actions de la page

    static string Str(JsonNode m, string k) => m?[k]?.ToString() ?? "";
    static bool Bool(JsonNode m, string k, bool def = false) { try { return m?[k] is JsonValue v ? v.GetValue<bool>() : def; } catch { return def; } }
    static int Int(JsonNode m, string k, int def = 0) { try { return m?[k] is JsonValue v ? (int)v.GetValue<double>() : def; } catch { return int.TryParse(Str(m, k), out var i) ? i : def; } }
    static List<string> Names(JsonNode m, string k = "names") => m?[k] is JsonArray a ? a.Select(x => x?.ToString() ?? "").Where(x => x != "").ToList() : new();
    List<Bot> BotsNamed(IEnumerable<string> names) => names.Select(n => S.Bots.FirstOrDefault(b => b.Name == n)).Where(b => b != null).ToList();

    async void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        JsonNode m;
        try { m = JsonNode.Parse(e.WebMessageAsJson); } catch { return; }
        var action = m?["action"]?.ToString();
        if (action == null) return;
        string[] dropped = null;
        if (action == "mods.drop")
            try { dropped = e.AdditionalObjects?.OfType<CoreWebView2File>().Select(f => f.Path).ToArray(); } catch { }
        try { await Dispatch(action, m, dropped); }
        catch (Exception ex) { Error(ex.Message, action); }
    }

    async Task Dispatch(string action, JsonNode m, string[] dropped)
    {
        switch (action)
        {
            case "app.ready": await OnAppReady(); break;
            case "window.minimize": WindowState = FormWindowState.Minimized; break;
            case "window.maximize": ToggleMaximize(); break;
            case "window.close": Close(); break;
            case "window.dragStart":
                if (!nonClient && WindowState == FormWindowState.Normal) { ReleaseCapture(); SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero); }
                break;

            case "server.select": SelectServer(Str(m, "address")); break;
            case "server.ping": await DoPing(Str(m, "address")); break;
            case "server.detect":
                if (S.FindProfile(Str(m, "profile")) is Profile dp) SelectProfile(dp.Name);
                await DoPing(Str(m, "address"), detect: true); break;
            case "server.save": SaveServer(Str(m, "address"), Str(m, "name"), Str(m, "profile")); break;
            case "server.remove": DeleteServer(Str(m, "address")); break;

            case "bot.add": AddBot(Str(m, "name").Trim()); break;
            case "bot.batch": AddBatch(Str(m, "prefix").Trim(), Int(m, "count", 4)); break;
            case "bot.rename": RenameBot(Str(m, "name"), Str(m, "newName").Trim()); break;
            case "bot.delete": DeleteBots(BotsNamed(Names(m)), Bool(m, "deleteFolders")); break;
            case "bot.assignProfile": AssignProfile(BotsNamed(Names(m)), Str(m, "profile")); break;
            case "bot.openFolder": if (S.Bots.FirstOrDefault(b => b.Name == Str(m, "name")) is Bot ob) OpenFolder(Paths.BotDir(ob)); break;
            case "bot.launch":
                if (m?["companion"] != null) companionOn = Bool(m, "companion", true);
                await LaunchBots(BotsNamed(Names(m))); break;
            case "bot.launchAll":
                if (m?["companion"] != null) companionOn = Bool(m, "companion", true);
                await LaunchBots(S.Bots.Count > 0 ? S.Bots.ToList() : BotsToLaunch()); break;
            case "bot.stop": await StopBots(BotsNamed(Names(m))); break;
            case "bot.stopAll": await StopBots(S.Bots.ToList()); break;
            case "bot.setCompanion": companionOn = Bool(m, "enabled", true); Log($"Mod compagnon {(companionOn ? "activé" : "désactivé")} pour les prochains lancements."); break;

            case "profile.select": SelectProfile(Str(m, "name")); break;
            case "profile.new": NewProfile(Str(m, "name").Trim()); break;
            case "profile.rename": RenameProfile(Str(m, "name"), Str(m, "newName").Trim()); break;
            case "profile.delete": DeleteProfile(Str(m, "name")); break;
            case "profile.update": UpdateProfile(m); break;
            case "profile.prepare": await PrepareNamedProfile(Str(m, "name")); break;
            case "versions.refresh": S.ShowSnapshots = Bool(m, "snapshots"); S.Save(); await RefreshVersionsAsync(); break;
            case "versions.loader": await RefreshLoaderVersions(Str(m, "mc"), Str(m, "loader")); break;

            case "mods.browse": BrowseMods(ProfileArg(m)); break;
            case "mods.drop":
                if (dropped == null || dropped.Length == 0) { Error("Fichiers déposés illisibles (chemins non transmis par WebView2).", action); break; }
                AddModFiles(ProfileArg(m), dropped); break;
            case "mods.toggle": ToggleMod(ProfileArg(m), Str(m, "file"), Bool(m, "enabled", true)); break;
            case "mods.remove": RemoveMods(ProfileArg(m), Names(m, "files")); break;
            case "mods.copyFromServer": CopyServerMods(ProfileArg(m)); break;
            case "mods.openFolder": if (ProfileArg(m) is Profile mp) OpenFolder(Paths.ProfileMods(mp)); break;
            case "mods.refresh": PostMods(ProfileArg(m)); break;

            case "settings.save": SaveSettings(m?["settings"] as JsonObject); break;
            case "settings.browseJava":
                {
                    using var d = new OpenFileDialog { Filter = "java.exe|java.exe;javaw.exe", Title = "Choisir java.exe" };
                    if (d.ShowDialog(this) == DialogResult.OK) Post("settings.javaPicked", new { path = d.FileName });
                    break;
                }
            case "settings.openData": OpenFolder(Paths.Data); break;

            case "control.chat": await SendRaw("chat " + Str(m, "text"), Targets(Str(m, "target"))); break;
            case "control.command": await SendRaw("cmd " + Str(m, "command").TrimStart('/'), Targets(Str(m, "target"))); break;
            case "control.status": await SendRaw("status", Targets(Str(m, "target"))); break;
            case "control.screenshot": await SendRaw("screenshot", Targets(Str(m, "target"))); break;
            case "control.forward": await SendRaw($"key forward {Int(m, "ms", 1000)}", Targets(Str(m, "target"))); break;
            case "control.jump": await SendRaw($"key jump {Int(m, "ms", 300)}", Targets(Str(m, "target"))); break;
            case "control.closeScreen": await SendRaw("closescreen", Targets(Str(m, "target"))); break;
            case "control.disconnect": await SendRaw("disconnect", Targets(Str(m, "target"))); break;

            case "log.clear": lock (history) history.Remove(Str(m, "tab")); break;
            case "confirm.reply":
                if (confirms.TryGetValue(Str(m, "id"), out var tcs)) tcs.TrySetResult(Str(m, "choice") is var c && c != "" ? c : "cancel");
                break;
            default: Log("Action inconnue de l'interface : " + action); break;
        }
    }

    Profile ProfileArg(JsonNode m) => S.FindProfile(Str(m, "profile")) ?? CurProfile;

    async Task OnAppReady()
    {
        pageReady = true;
        lastBotStatus.Clear();
        Post("state", BuildState());
        List<(string tab, List<object> lines)> hist;
        lock (history) hist = history.Select(kv => (kv.Key, kv.Value.ToList())).OrderBy(x => x.Key != "").ToList();
        foreach (var (_, lines) in hist) foreach (var l in lines) Post("log", l);
        PushBotStatus();
        PostMods(CurProfile);
        Post("server.status", new { address = currentServer, state = "idle" });
        if (!everReady)
        {
            everReady = true;
            AdoptRunning();
            await RefreshVersionsAsync();
            await RefreshLoaderVersions(CurProfile?.McVersion, CurProfile?.Loader);
            await AutoRun();
        }
        else await RefreshLoaderVersions(CurProfile?.McVersion, CurProfile?.Loader);
    }

    // =====================================================================================  instantanés envoyés à la page

    object BuildState() => new
    {
        root = Paths.Root,
        settings = SettingsDto(),
        servers = ServersDto(),
        currentServer,
        companion = companionOn,
        bots = BotsDto(),
        profiles = ProfilesDto(),
        currentProfile = currentProfileName,
        versions = new { mc = mcVersions }
    };

    JsonObject SettingsDto()
    {
        var n = JsonSerializer.SerializeToNode(S)!.AsObject();
        foreach (var k in new[] { "Bots", "Profiles", "Servers", "RecentServers", "LastProfile", "Server" }) n.Remove(k);
        return n;
    }

    object[] ServersDto() => S.Servers.Select(s => (object)new { name = s.Name, address = s.Address, profile = s.Profile }).ToArray();
    object[] BotsDto() => S.Bots.Select(b => (object)new { name = b.Name, uuid = b.Uuid, profile = b.Profile, folder = b.Folder }).ToArray();
    object[] ProfilesDto() => S.Profiles.Select(p => ProfileDto(p)).ToArray();
    static object ProfileDto(Profile p) => new { name = p.Name, mcVersion = p.McVersion, loader = p.Loader, loaderVersion = p.LoaderVersion };

    void PostBots() => Post("bots", new { bots = BotsDto() });
    void PostProfiles() => Post("profiles", new { profiles = ProfilesDto(), current = currentProfileName });
    void PostServers() => Post("servers", new { servers = ServersDto(), current = currentServer });
    void Status(string text) => Post("status", new { text });
}
