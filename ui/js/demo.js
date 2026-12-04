/* BotBench — simulateur d'hôte (mode démo, actif seulement hors WebView2).
 * Reproduit le comportement de MainForm*.cs avec des données factices. */
(() => {
  const bb = window.botbench;
  if (bb.isHost) return;

  const ROOT = "C:\\BotBench";
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const now = () => new Date().toTimeString().slice(0, 8);
  const emit = (e, d) => bb.emit(e, d);
  const log = (text, level = "info", tab = "") => emit("log", { tab, time: now(), level, text });
  const status = (text) => emit("status", { text });
  const validName = (n) => /^[A-Za-z0-9_]{3,16}$/.test(n);

  // UUID v3 « OfflinePlayer:<pseudo> » simplifié (affichage démo uniquement)
  const fakeUuid = (name) => {
    let h = 2166136261; const hex = [];
    for (let k = 0; k < 16; k++) { for (const c of "OfflinePlayer:" + name + k) h = Math.imul(h ^ c.charCodeAt(0), 16777619) >>> 0; hex.push((h & 255).toString(16).padStart(2, "0")); }
    hex[6] = "3" + hex[6][1]; hex[8] = "8" + hex[8][1];
    const s = hex.join("");
    return `${s.slice(0, 8)}-${s.slice(8, 12)}-${s.slice(12, 16)}-${s.slice(16, 20)}-${s.slice(20, 32)}`;
  };

  const S = {
    settings: { RamMb: 2048, Width: 854, Height: 480, Minimized: false, Cascade: true, CascadeStep: 40, LaunchDelaySec: 3, NoFocusSteal: true,
      HiddenDesktop: true, LightOptions: true, UseSystemJava: true, ReuseLocalFiles: true, ShowSnapshots: false, CompanionPortBase: 25800, JavaOverride: "", ExtraJvmArgs: "" },
    servers: [
      { name: "Local", address: "localhost:25565", profile: "Fabric 26.1.2" },
      { name: "Pack NeoForge", address: "192.168.1.40:25570", profile: "NeoForge 21.11" },
      { name: "Ancien test", address: "test.lan:25599", profile: "" }
    ],
    current: "localhost:25565",
    companion: true,
    profiles: [
      { name: "Fabric 26.1.2", mcVersion: "26.1.2", loader: "fabric", loaderVersion: "0.19.5" },
      { name: "NeoForge 21.11", mcVersion: "1.21.11", loader: "neoforge", loaderVersion: "21.11.38" },
      { name: "Défaut", mcVersion: "26.1.2", loader: "vanilla", loaderVersion: "" }
    ],
    currentProfile: "Fabric 26.1.2",
    bots: [], run: {},
    mods: {
      "Fabric 26.1.2": [
        { file: "fabric-api-0.155.3+26.1.2.jar", name: "Fabric API", version: "0.155.3+26.1.2", loader: "Fabric", sizeKb: 2462, enabled: true },
        { file: "examplemod-1.0.0.jar", name: "Example Mod", version: "1.0.0", loader: "Fabric", sizeKb: 27558, enabled: true },
        { file: "modmenu-17.0.1.jar", name: "Mod Menu", version: "17.0.1", loader: "Fabric", sizeKb: 1118, enabled: false }
      ],
      "NeoForge 21.11": [{ file: "examplemod-neoforge-1.0.0.jar", name: "Example Mod", version: "1.0.0", loader: "NeoForge", sizeKb: 27830, enabled: true }],
      "Défaut": []
    },
    nextPid: 18452
  };
  for (const [n, p] of [["Bot1", "Fabric 26.1.2"], ["Bot2", "Fabric 26.1.2"], ["Bot3", "Fabric 26.1.2"], ["Scout_7", "NeoForge 21.11"], ["Bot4", "Fabric 26.1.2"]])
    S.bots.push({ name: n, uuid: fakeUuid(n), profile: p, folder: n });

  const MC = ["26.1.2", "26.1.1", "26.1", "1.21.11", "1.21.10", "1.21.8", "1.21.4", "1.20.6", "1.20.1"];
  const SNAP = ["26w49a", "26w47b", "26.2-pre1"];
  const LOADERS = { fabric: ["0.19.5", "0.19.4", "0.19.2", "0.18.1"], neoforge: ["21.11.38", "21.11.20-beta", "21.10.64"], forge: ["61.0.4", "61.0.2", "60.1.12"], vanilla: [] };

  const accounts = () => S.bots.map((b) => ({ ...b }));
  const profileOf = (n) => S.profiles.find((p) => p.name === n);
  const runOf = (n) => S.run[n] || (S.run[n] = { status: "—", kind: "off", pid: 0, port: 0, position: null });
  const pushBot = (n) => emit("bot.status", { name: n, ...runOf(n) });
  const pushMods = (p = S.currentProfile) => emit("mods", { profile: p, mods: (S.mods[p] || []).map((m) => ({ ...m })) });

  function setRun(n, patch) { Object.assign(runOf(n), patch); pushBot(n); }

  function snapshot() {
    emit("state", {
      root: ROOT, settings: { ...S.settings }, servers: S.servers.map((s) => ({ ...s })), currentServer: S.current, companion: S.companion,
      bots: accounts(), profiles: S.profiles.map((p) => ({ ...p })), currentProfile: S.currentProfile,
      versions: { mc: S.settings.ShowSnapshots ? [...SNAP, ...MC] : MC }
    });
    emit("versions.loader", { mc: profileOf(S.currentProfile).mcVersion, loader: profileOf(S.currentProfile).loader, versions: LOADERS[profileOf(S.currentProfile).loader] });
    for (const b of S.bots) pushBot(b.name);
    pushMods();
  }

  // --------------------------------------------------------------- serveur
  async function ping(address, detect) {
    emit("server.status", { address, state: "pinging" });
    await wait(650);
    if (!/^[\w.-]+:\d{2,5}$/.test(address) || address.startsWith("test.lan")) {
      const err = address.includes(":") ? "Connexion refusée (aucun serveur n’écoute sur ce port)" : "Adresse invalide : attendu hôte:port";
      emit("server.status", { address, state: "error", error: err });
      log(`Ping ${address} : échec (${err})`, "error");
      return;
    }
    const neo = address.startsWith("192.168");
    const r = neo
      ? { version: "NeoForge 1.21.11", protocol: 774, online: 1, max: 12, latencyMs: 4, motd: "Pack NeoForge — tests nocturnes", loader: "neoforge", mods: ["neoforge", "examplemod", "jei", "jade"] }
      : { version: "26.1.2", protocol: 776, online: 2, max: 20, latencyMs: 1, motd: "Serveur de test\nmode hors ligne", loader: "", mods: [] };
    emit("server.status", { address, state: "online", ...r });
    log(`Ping ${address} : ${r.version} (protocole ${r.protocol}), ${r.online}/${r.max} joueurs, ${r.latencyMs} ms, « ${r.motd.replace("\n", " ")} »`, "ok");
    if (r.mods.length) log(`  Mods annoncés (${r.mods.length}) : ${r.mods.join(", ")}`);
    if (detect) {
      const p = profileOf(S.currentProfile);
      p.mcVersion = neo ? "1.21.11" : "26.1.2";
      log(`Version détectée : Minecraft ${p.mcVersion}.`, "ok");
      if (r.loader) p.loader = r.loader;
      else log("Loader non annoncé par le serveur (Fabric, Paper et vanilla n’annoncent rien) : loader du profil conservé.", "warn");
      emit("profile", { ...p });
      emit("versions.loader", { mc: p.mcVersion, loader: p.loader, versions: LOADERS[p.loader] });
    }
  }

  // --------------------------------------------------------------- bots
  const sampleLines = (n) => [
    ["info", `[main/INFO]: Loading Minecraft 26.1.2 with Fabric Loader 0.19.5`],
    ["info", `[main/INFO]: Loading 4 mods: fabric-api, examplemod, botbench-companion, java`],
    ["warn", `[main/WARN]: Mod examplemod uses a deprecated mixin target, still loading`],
    ["info", `[Render thread/INFO]: Setting user: ${n}`],
    ["ok", `[BotBench Companion]: listening on 127.0.0.1:${runOf(n).port}`],
    ["info", `[Render thread/INFO]: Connecting to localhost, 25565`],
    ["info", `[Render thread/INFO]: [CHAT] ${n} joined the game`]
  ];

  async function launch(names) {
    names = names.filter((n) => runOf(n).kind === "off" || runOf(n).kind === "crash");
    if (!names.length) { log("Aucun bot à lancer (cochez des bots, ou ils tournent déjà).", "warn"); return; }
    emit("busy", { busy: true });
    for (const [i, n] of names.entries()) {
      const b = S.bots.find((x) => x.name === n); if (!b) continue;
      const pid = S.nextPid += 37 + i * 11, port = S.companion ? S.settings.CompanionPortBase + S.bots.indexOf(b) + 1 : 0;
      setRun(n, { status: "lancement…", kind: "starting", pid, port, position: null });
      log(`${n} : ${(S.mods[b.profile] || []).filter((m) => m.enabled).length + (S.companion ? 1 : 0)} mod(s) actif(s) (${(S.mods[b.profile] || []).length} copiés depuis le profil).`);
      log(`▶ ${n} lancé : PID ${pid}${port ? `, compagnon 127.0.0.1:${port}` : ""}, ${S.settings.HiddenDesktop ? "bureau invisible" : `fenêtre ${S.settings.Width}×${S.settings.Height}`}.`, "ok");
      const lines = sampleLines(n);
      lines.forEach(([lv, t], k) => setTimeout(() => log(t, lv, n), 400 + k * 380));
      setTimeout(() => setRun(n, { status: "menu (title_screen)", kind: "menu" }), 1400);
      setTimeout(() => {
        if (runOf(n).kind !== "menu") return;
        setRun(n, { status: "en jeu", kind: "ingame", position: { x: 120 + i * 6, y: 64, z: -40 - i * 3, dim: "overworld", health: 20 } });
        log(`✔ ${n} est en jeu sur localhost:25565.`, "ok");
      }, 3200 + i * 500);
      if (i < names.length - 1) await wait(Math.min(900, S.settings.LaunchDelaySec * 250));
    }
    emit("busy", { busy: false });
  }

  async function stop(names) {
    const list = names.filter((n) => runOf(n).kind !== "off");
    if (!list.length) { log("Aucun bot en cours parmi la sélection.", "warn"); return; }
    log(`Arrêt de ${list.length} bot(s) (uniquement les processus lancés par BotBench)…`);
    await wait(500);
    for (const n of list) { const pid = runOf(n).pid; setRun(n, { status: "arrêté", kind: "off", pid: 0, port: 0, position: null }); log(`■ ${n} (PID ${pid}) : arrêté.`); log("Processus terminé (code 0).", "info", n); }
  }

  // --------------------------------------------------------------- captures (scène voxel originale dessinée en canvas)
  function fakeCapture(name, seed) {
    const c = document.createElement("canvas"); c.width = 854; c.height = 480; const g = c.getContext("2d");
    const sky = g.createLinearGradient(0, 0, 0, 480); sky.addColorStop(0, "#2A3A66"); sky.addColorStop(.55, "#E98A55"); sky.addColorStop(1, "#3B2B22");
    g.fillStyle = sky; g.fillRect(0, 0, 854, 480);
    g.fillStyle = "#FFF2DF"; g.fillRect(620 - seed * 40, 70, 34, 34);
    let r = seed * 9301 + 49297;
    const rnd = () => ((r = (r * 9301 + 49297) % 233280) / 233280);
    for (let layer = 0; layer < 3; layer++) {
      const base = 300 + layer * 55, tone = ["#4A3A30", "#33261E", "#1E150F"][layer], top = ["#6E9E68", "#5C8A57", "#7ABD76"][layer];
      let h = base;
      for (let x = 0; x < 854; x += 22) {
        h = Math.max(220, Math.min(430, h + Math.round((rnd() - .5) * 3) * 11));
        g.fillStyle = tone; g.fillRect(x, h, 22, 480 - h);
        g.fillStyle = top; g.fillRect(x, h, 22, 7);
        if (rnd() > .93 && layer === 2) { g.fillStyle = "#FF7A33"; g.fillRect(x + 7, h + 30, 8, 8); }
      }
    }
    g.fillStyle = "rgba(255,255,255,.9)"; g.fillRect(425, 238, 4, 14); g.fillRect(420, 243, 14, 4);
    g.fillStyle = "rgba(11,7,5,.55)"; g.fillRect(12, 12, 210, 22);
    g.fillStyle = "#FFF2DF"; g.font = "13px JetBrains Mono, monospace"; g.fillText(`${name}  XYZ 128 64 -42`, 20, 28);
    return c.toDataURL("image/png");
  }

  // --------------------------------------------------------------- préparation (téléchargement)
  let preparing = false;
  async function prepare(name) {
    if (preparing) { log("Une opération est déjà en cours.", "warn"); return; }
    preparing = true; emit("busy", { busy: true });
    const p = profileOf(name);
    log(`Préparation du profil « ${p.name} » : Minecraft ${p.mcVersion}, ${p.loader} ${p.loaderVersion || "(dernière stable)"}. Fichiers dans ${ROOT}\\BotBench-data.`);
    const total = 1268, files = ["libraries/org/lwjgl/lwjgl/3.3.6/lwjgl-3.3.6.jar", "assets/objects/3f/3fa1c2…", "versions/26.1.2/26.1.2.jar", "libraries/net/fabricmc/fabric-loader/0.19.5/fabric-loader-0.19.5.jar", "runtime/java-runtime-delta/bin/javaw.exe"];
    for (let done = 0; done <= total; done += 47 + Math.floor(Math.random() * 40)) {
      emit("download.progress", { done: Math.min(done, total), total, file: files[Math.floor(done / 260) % files.length], label: "Téléchargement / vérification" });
      await wait(120);
      // Point d'arrêt pour les captures de QA (fige la progression) : sans effet en usage normal.
      if (window.__demoHoldDownload) await new Promise((res) => (window.__demoReleaseDownload = res));
    }
    emit("download.progress", { done: total, total, file: "", label: "Téléchargement / vérification" });
    const flagged = [
      { level: "warn", text: "412 fichiers copiés depuis .minecraft au lieu d’être téléchargés (réglage « Réutiliser les fichiers locaux »)." },
      { level: "warn", text: "Miroir de secours utilisé pour 3 bibliothèques (délai dépassé sur le serveur principal)." }
    ];
    emit("download.done", { ok: true, message: `Profil prêt : version ${p.mcVersion}-${p.loader}, Java 25 (système).`, flagged });
    log(`Profil prêt : version ${p.mcVersion}, Java 25 (C:\\Program Files\\Java\\jdk-25\\bin\\javaw.exe).`, "ok");
    for (const f of flagged) log(f.text, "warn");
    preparing = false; emit("busy", { busy: false });
  }

  // --------------------------------------------------------------- pilotage
  function targets(t) {
    const alive = S.bots.filter((b) => runOf(b.name).kind === "ingame" || runOf(b.name).kind === "menu");
    return (t === "*" ? alive : alive.filter((b) => b.name === t)).filter(() => S.companion);
  }
  function control(a, m) {
    const list = targets(m.target);
    if (!list.length) { log("Aucun bot piloté en cours (le compagnon est-il actif ?).", "warn"); return; }
    for (const b of list) {
      const n = b.name, r = runOf(n);
      switch (a) {
        case "control.chat": log(`<${n}> ${m.text}`, "cmd", n); log(`${n} → chat : ${m.text}`, "cmd"); break;
        case "control.command": log(`/${m.command}`, "cmd", n); log(`[Server] Commande exécutée par ${n} : /${m.command}`, "info", n); break;
        case "control.status":
          log(r.position ? `${n} : en jeu, ${r.position.x} ${r.position.y} ${r.position.z} ${r.position.dim} ♥${r.position.health}` : `${n} : ${r.status}`, "info"); break;
        case "control.screenshot": {
          const seed = S.bots.indexOf(b) + 1, path = `${ROOT}\\BotBench-data\\bots\\${n}\\screenshots\\${new Date().toISOString().slice(0, 19).replace(/[-:T]/g, "")}.png`;
          setTimeout(() => { emit("preview", { bot: n, image: fakeCapture(n, seed), path, time: now() }); log(`Capture de ${n} : ${path}`, "ok"); }, 450); break;
        }
        case "control.forward": if (r.position) { r.position.x += 4; pushBot(n); } log(`key forward ${m.ms}`, "cmd", n); break;
        case "control.jump": log(`key jump ${m.ms}`, "cmd", n); break;
        case "control.closeScreen": log("closescreen", "cmd", n); break;
        case "control.disconnect": setRun(n, { status: "hors partie", kind: "menu", position: null }); log(`${n} déconnecté du serveur.`, "warn"); break;
      }
    }
  }

  // --------------------------------------------------------------- routeur
  const pendingConfirm = new Map();
  function confirm(title, message, buttons) {
    const id = "c" + Math.random().toString(36).slice(2, 8);
    emit("confirm", { id, title, message, buttons });
    return new Promise((res) => pendingConfirm.set(id, res));
  }

  async function handle(m, files) {
    const a = m.action;
    switch (a) {
      case "app.ready":
        snapshot();
        for (const [lv, t] of [
          ["info", `BotBench prêt. Dossier portable : ${ROOT}`],
          ["info", "Mod compagnon intégré : Fabric, Minecraft 26.1+ (autres versions : déposez botbench-companion-<version>.jar dans BotBench-data\\companion)."],
          ["info", `Mode automatique : --server localhost:25565 --profile Fabric 26.1.2 --snap ${ROOT}\\test_captures --exit 1`]
        ]) log(t, lv);
        await ping(S.current, false);
        await launch(["Bot1", "Bot2", "Bot3"]);
        setTimeout(() => { setRun("Scout_7", { status: "CRASH (code 1)", kind: "crash", pid: 0, port: 0 }); log("Scout_7 : processus terminé (CRASH (code 1)).", "error"); log("[main/ERROR]: Incompatible mod set! examplemod requires neoforge >= 21.11.40", "error", "Scout_7"); }, 2600);
        break;
      case "window.minimize": case "window.maximize": case "window.close":
        if (a === "window.maximize") { S.max = !S.max; emit("window.state", { maximized: S.max }); }
        else if (a === "window.close") {
          const alive = S.bots.filter((b) => runOf(b.name).kind !== "off");
          if (alive.length) {
            const c = await confirm("Fermer BotBench", `${alive.length} bot(s) tournent encore.`, [{ id: "stop", label: "Les arrêter et fermer", kind: "danger" }, { id: "keep", label: "Les laisser tourner" }, { id: "cancel", label: "Annuler" }]);
            if (c === "stop") { await stop(alive.map((b) => b.name)); emit("toast", { level: "info", text: "Démo : la fenêtre se fermerait ici." }); }
            else if (c === "keep") emit("toast", { level: "info", text: "Démo : BotBench se fermerait, les bots continuent." });
          } else emit("toast", { level: "info", text: "Démo : la fenêtre se fermerait ici." });
        } else emit("toast", { level: "info", text: "Démo : la fenêtre serait réduite." });
        break;
      case "server.select": {
        S.current = m.address; const se = S.servers.find((s) => s.address === m.address);
        if (se) { log(`Serveur « ${se.name} » : ${se.address}` + (se.profile ? `, profil ${se.profile}` : "")); if (se.profile && profileOf(se.profile)) { S.currentProfile = se.profile; emit("profiles", { profiles: S.profiles, current: S.currentProfile }); pushMods(); } }
        emit("server.status", { address: m.address, state: "idle" }); break;
      }
      case "server.ping": return ping(m.address, false);
      case "server.detect": return ping(m.address, true);
      case "server.save": {
        const ex = S.servers.find((s) => s.address === m.address);
        if (ex) Object.assign(ex, { name: m.name, profile: m.profile }); else S.servers.push({ name: m.name, address: m.address, profile: m.profile });
        emit("servers", { servers: S.servers, current: m.address }); log(`Serveur « ${m.name} » enregistré (${m.address}, profil ${m.profile}).`, "ok"); break;
      }
      case "server.remove": S.servers = S.servers.filter((s) => s.address !== m.address); emit("servers", { servers: S.servers, current: S.current }); log(`Serveur ${m.address} retiré de la liste.`); break;

      case "bot.add":
        if (!validName(m.name)) return emit("error", { context: "bot.add", message: "Pseudo invalide : 3 à 16 caractères, lettres, chiffres ou _." });
        if (S.bots.some((b) => b.name.toLowerCase() === m.name.toLowerCase())) return emit("error", { context: "bot.add", message: "Ce pseudo existe déjà." });
        S.bots.push({ name: m.name, uuid: fakeUuid(m.name), profile: S.currentProfile, folder: m.name }); emit("bots", { bots: accounts() }); pushBot(m.name); log(`Bot ${m.name} créé (UUID ${fakeUuid(m.name)}).`, "ok"); break;
      case "bot.batch": {
        let made = 0;
        for (let k = 1; k <= m.count; k++) { const n = m.prefix + k; if (S.bots.some((b) => b.name.toLowerCase() === n.toLowerCase())) continue; S.bots.push({ name: n, uuid: fakeUuid(n), profile: S.currentProfile, folder: n }); pushBot(n); made++; }
        emit("bots", { bots: accounts() }); log(`${made} bot(s) créé(s).`, "ok"); break;
      }
      case "bot.rename": {
        const b = S.bots.find((x) => x.name === m.name);
        if (runOf(m.name).kind !== "off") return emit("error", { context: "bot.rename", message: "Arrêtez ce bot avant de le renommer." });
        if (!validName(m.newName)) return emit("error", { context: "bot.rename", message: "Pseudo invalide : 3 à 16 caractères, lettres, chiffres ou _." });
        S.run[m.newName] = S.run[m.name]; delete S.run[m.name]; b.name = m.newName; b.uuid = fakeUuid(m.newName);
        emit("bots", { bots: accounts() }); pushBot(m.newName); log(`${m.name} renommé en ${m.newName}.`); break;
      }
      case "bot.delete":
        if (m.names.some((n) => runOf(n).kind !== "off")) return emit("error", { context: "bot.delete", message: "Arrêtez d’abord les bots en cours." });
        S.bots = S.bots.filter((b) => !m.names.includes(b.name)); emit("bots", { bots: accounts() });
        log(`${m.names.length} bot(s) supprimé(s)${m.deleteFolders ? " avec leur dossier de jeu" : " (dossiers conservés)"}.`); break;
      case "bot.assignProfile":
        for (const b of S.bots) if (m.names.includes(b.name)) b.profile = m.profile;
        emit("bots", { bots: accounts() }); log(`Profil « ${m.profile} » appliqué à ${m.names.join(", ")}.`); break;
      case "bot.openFolder": emit("toast", { level: "info", text: `Explorateur : ${ROOT}\\BotBench-data\\bots\\${m.name}` }); break;
      case "bot.launch": return launch(m.names);
      case "bot.launchAll": return launch(S.bots.map((b) => b.name));
      case "bot.stop": return stop(m.names);
      case "bot.stopAll": return stop(S.bots.map((b) => b.name));
      case "bot.setCompanion": S.companion = !!m.enabled; log(`Mod compagnon ${S.companion ? "activé" : "désactivé"} pour les prochains lancements.`); break;

      case "profile.select": S.currentProfile = m.name; emit("profiles", { profiles: S.profiles, current: m.name }); { const p = profileOf(m.name); emit("versions.loader", { mc: p.mcVersion, loader: p.loader, versions: LOADERS[p.loader] }); } pushMods(); break;
      case "profile.new": S.profiles.push({ name: m.name, mcVersion: "26.1.2", loader: "fabric", loaderVersion: "" }); S.mods[m.name] = []; S.currentProfile = m.name; emit("profiles", { profiles: S.profiles, current: m.name }); pushMods(); log(`Profil « ${m.name} » créé.`, "ok"); break;
      case "profile.rename": { const p = profileOf(m.name); p.name = m.newName; S.mods[m.newName] = S.mods[m.name]; delete S.mods[m.name]; S.currentProfile = m.newName; for (const b of S.bots) if (b.profile === m.name) b.profile = m.newName; emit("profiles", { profiles: S.profiles, current: m.newName }); emit("bots", { bots: accounts() }); break; }
      case "profile.delete": S.profiles = S.profiles.filter((p) => p.name !== m.name); S.currentProfile = S.profiles[0]?.name || ""; emit("profiles", { profiles: S.profiles, current: S.currentProfile }); pushMods(); log(`Profil « ${m.name} » supprimé (ses mods restent dans BotBench-data\\profiles).`); break;
      case "profile.update": { const p = profileOf(m.name); if (!p) break; const changed = p.mcVersion !== m.mcVersion || p.loader !== m.loader; Object.assign(p, { mcVersion: m.mcVersion, loader: m.loader, loaderVersion: m.loaderVersion }); if (changed) emit("versions.loader", { mc: p.mcVersion, loader: p.loader, versions: LOADERS[p.loader] }); break; }
      case "profile.prepare": return prepare(m.name);
      case "versions.refresh": S.settings.ShowSnapshots = !!m.snapshots; emit("versions.mc", { versions: m.snapshots ? [...SNAP, ...MC] : MC, snapshots: !!m.snapshots }); break;
      case "versions.loader": emit("versions.loader", { mc: m.mc, loader: m.loader, versions: LOADERS[m.loader] || [] }); if (!(LOADERS[m.loader] || []).length && m.loader !== "vanilla") log(`Aucune version de ${m.loader} pour Minecraft ${m.mc}.`, "warn"); break;

      case "mods.browse": emit("toast", { level: "info", text: "Démo : la boîte « Ajouter des .jar » de Windows s’ouvrirait ici." }); break;
      case "mods.drop": {
        const list = S.mods[m.profile] || (S.mods[m.profile] = []); let n = 0;
        for (const f of m.files) {
          if (!/\.jar$/i.test(f.name)) { log(`Mod : ${f.name} ignoré (ce n’est pas un .jar).`, "warn"); continue; }
          const ex = list.find((x) => x.file === f.name); const base = f.name.replace(/\.jar$/i, "");
          const entry = { file: f.name, name: base.replace(/[-_]\d.*$/, "").replace(/[-_]/g, " ").replace(/\b\w/g, (c) => c.toUpperCase()), version: (base.match(/[-_](\d[\w.+-]*)$/) || [, "?"])[1], loader: "Fabric", sizeKb: Math.max(1, Math.round((f.size || 120000) / 1024)), enabled: true, isNew: true };
          if (ex) Object.assign(ex, entry); else list.push(entry); n++;
        }
        pushMods(m.profile); list.forEach((x) => delete x.isNew); if (n) log(`${n} mod(s) ajouté(s) au profil « ${m.profile} ».`, "ok"); break;
      }
      case "mods.toggle": { const x = (S.mods[m.profile] || []).find((y) => y.file === m.file); if (x) x.enabled = m.enabled; pushMods(m.profile); break; }
      case "mods.remove": S.mods[m.profile] = (S.mods[m.profile] || []).filter((x) => !m.files.includes(x.file)); pushMods(m.profile); log(`${m.files.length} mod(s) retiré(s) du profil « ${m.profile} ».`); break;
      case "mods.copyFromServer": {
        await wait(400);
        const list = S.mods[m.profile] || (S.mods[m.profile] = []);
        if (!list.some((x) => x.file === "lithium-fabric-0.17.2+mc26.1.2.jar")) list.push({ file: "lithium-fabric-0.17.2+mc26.1.2.jar", name: "Lithium", version: "0.17.2", loader: "Fabric", sizeKb: 812, enabled: true, isNew: true });
        pushMods(m.profile); list.forEach((x) => delete x.isNew);
        log(`Mods du serveur : 1 copié(s), 2 ignoré(s) (serveur uniquement) depuis D:\\Serveurs\\test\\mods.`, "ok");
        emit("toast", { level: "warn", text: "2 mods ignorés : serveur uniquement (spark, luckperms)." }); break;
      }
      case "mods.openFolder": emit("toast", { level: "info", text: `Explorateur : ${ROOT}\\BotBench-data\\profiles\\${m.profile}\\mods` }); break;
      case "mods.refresh": pushMods(m.profile); status("Liste des mods actualisée."); break;

      case "settings.save": Object.assign(S.settings, m.settings); emit("settings", { ...S.settings }); log(`Réglages enregistrés dans ${ROOT}\\BotBench.json`, "ok"); break;
      case "settings.browseJava": emit("settings.javaPicked", { path: "C:\\Program Files\\Java\\jdk-25\\bin\\javaw.exe" }); break;
      case "settings.openData": emit("toast", { level: "info", text: `Explorateur : ${ROOT}\\BotBench-data` }); break;

      case "log.clear": case "window.dragStart": break;
      case "confirm.reply": pendingConfirm.get(m.id)?.(m.choice); pendingConfirm.delete(m.id); break;
      default:
        if (a.startsWith("control.")) return control(a, m);
    }
  }

  bb._setDemoHost((m, files) => { handle(m, files).catch((e) => emit("error", { context: m.action, message: String(e) })); });
  window.__demo = { S, ping, launch, prepare, fakeCapture };
})();
