/* BotBench — pont JS ⇄ C# (WebView2).
 *
 *   Sortant : window.botbench.send({ action: "bot.launch", names: ["Bot1"] })
 *   Entrant : window.botbench.on("bot.status", data => …)
 *
 * Dans WebView2, send() passe par window.chrome.webview.postMessage(objet) et l'hôte répond avec
 * CoreWebView2.PostWebMessageAsJson('{"event":"…","data":{…}}'). Sans WebView2 (fichier ouvert dans
 * un navigateur), le simulateur js/demo.js joue le rôle de l'hôte. Voir BRIDGE.md.
 */
(() => {
  const webview = window.chrome && window.chrome.webview;
  const handlers = new Map();
  let demoHost = null;

  /** Toutes les actions sortantes reconnues (clé = nom, valeur = champs du payload). */
  const ACTIONS = Object.freeze({
    "app.ready": "",
    "window.minimize": "", "window.maximize": "", "window.close": "", "window.dragStart": "",
    "server.select": "address", "server.ping": "address", "server.detect": "address, profile",
    "server.save": "address, name, profile", "server.remove": "address",
    "bot.add": "name", "bot.batch": "prefix, count", "bot.rename": "name, newName", "bot.delete": "names, deleteFolders",
    "bot.assignProfile": "names, profile", "bot.openFolder": "name",
    "bot.launch": "names, companion", "bot.launchAll": "companion", "bot.stop": "names", "bot.stopAll": "",
    "bot.setCompanion": "enabled",
    "profile.select": "name", "profile.new": "name", "profile.rename": "name, newName", "profile.delete": "name",
    "profile.update": "name, mcVersion, loader, loaderVersion", "profile.prepare": "name",
    "versions.refresh": "snapshots", "versions.loader": "mc, loader",
    "mods.browse": "profile", "mods.drop": "profile, files", "mods.toggle": "profile, file, enabled", "mods.remove": "profile, files",
    "mods.copyFromServer": "profile", "mods.openFolder": "profile", "mods.refresh": "profile",
    "settings.save": "settings", "settings.browseJava": "", "settings.openData": "",
    "control.chat": "target, text", "control.command": "target, command", "control.status": "target",
    "control.screenshot": "target", "control.forward": "target, ms", "control.jump": "target, ms",
    "control.closeScreen": "target", "control.disconnect": "target",
    "log.clear": "tab",
    "confirm.reply": "id, choice"
  });

  /** Événements entrants attendus (documentation + contrôle en démo). */
  const EVENTS = Object.freeze([
    "state", "servers", "server.status", "bots", "bot.status", "log", "profiles", "profile",
    "versions.mc", "versions.loader", "download.progress", "download.done", "mods", "settings",
    "settings.javaPicked", "preview", "status", "busy", "toast", "error", "confirm", "window.state"
  ]);

  function emit(event, data) {
    const list = handlers.get(event);
    if (!list) return;
    for (const fn of [...list]) {
      try { fn(data ?? {}); } catch (e) { console.warn("[botbench] gestionnaire en erreur pour", event, e); }
    }
  }

  function send(msg, files) {
    if (!msg || typeof msg.action !== "string") throw new TypeError("botbench.send attend { action, …payload }");
    if (!(msg.action in ACTIONS)) console.warn("[botbench] action inconnue :", msg.action);
    if (webview) {
      // Fichiers déposés : WebView2 transmet les File comme CoreWebView2File (chemin complet côté C#).
      if (files && files.length && webview.postMessageWithAdditionalObjects) webview.postMessageWithAdditionalObjects(msg, files);
      else webview.postMessage(msg);
    } else if (demoHost) {
      demoHost(structuredClone(msg), files);
    }
  }

  function on(event, fn) {
    if (!handlers.has(event)) handlers.set(event, new Set());
    handlers.get(event).add(fn);
    return () => handlers.get(event).delete(fn);
  }

  if (webview) {
    webview.addEventListener("message", (e) => {
      let m = e.data;
      if (typeof m === "string") { try { m = JSON.parse(m); } catch { return; } }
      if (m && typeof m.event === "string") emit(m.event, m.data);
    });
  }

  window.botbench = Object.freeze({
    send, on, emit,
    isHost: !!webview,
    ACTIONS, EVENTS,
    /** Réservé au simulateur de démo : enregistre l'hôte factice. */
    _setDemoHost(fn) { if (!webview) demoHost = fn; }
  });
})();
