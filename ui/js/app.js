/* BotBench — application : état, rendu, commandes, raccourcis. Toute action passe par window.botbench.send. */
(() => {
  const { $, $$, esc, icon } = UI;
  const bb = window.botbench;
  const send = (action, payload = {}, files) => bb.send({ action, ...payload }, files);

  const st = {
    root: "", settings: {}, servers: [], currentServer: "", server: { state: "idle" },
    bots: [], run: {}, checked: new Set(), selected: new Set(), cursor: null, anchor: null,
    profiles: [], currentProfile: "", mcVersions: [], loaderVersions: [],
    mods: [], modSel: new Set(), modCursor: null,
    logs: { "": [] }, tab: "", level: "all", filter: "", follow: true, unread: {},
    previews: [], previewSel: -1, busy: false, companion: true, dirty: false
  };
  const MAX_LINES = 4000;
  const LOADERS = [["fabric", "Fabric"], ["neoforge", "NeoForge"], ["forge", "Forge"], ["vanilla", "Vanilla"]];
  const KIND_LABEL = { off: "Arrêté", starting: "Lancement", menu: "Menu", ingame: "En jeu", crash: "Crash" };

  // ============================================================ utilitaires
  const curProfile = () => st.profiles.find((p) => p.name === st.currentProfile);
  const runOf = (n) => st.run[n] || { status: "—", kind: "off", pid: 0, port: 0, position: null };
  const alive = (n) => runOf(n).kind !== "off" && runOf(n).kind !== "crash";
  const piloted = (n) => ["menu", "ingame"].includes(runOf(n).kind) && runOf(n).port > 0;
  const selectedBots = () => st.bots.filter((b) => st.selected.has(b.name)).map((b) => b.name);
  const checkedBots = () => st.bots.filter((b) => st.checked.has(b.name)).map((b) => b.name);
  const toLaunch = () => (st.checked.size ? checkedBots() : selectedBots());
  const selOrChecked = () => [...new Set([...selectedBots(), ...checkedBots()])];
  const hash = (s) => [...s].reduce((h, c) => Math.imul(h ^ c.charCodeAt(0), 16777619) >>> 0, 2166136261);
  const validName = (n) => /^[A-Za-z0-9_]{3,16}$/.test(n);
  const nextFree = (prefix) => { let i = 1; while (st.bots.some((b) => b.name.toLowerCase() === (prefix + i).toLowerCase())) i++; return prefix + i; };
  const fmtKb = (kb) => kb >= 1024 ? `${(kb / 1024).toFixed(1).replace(".", ",")} Mo` : `${kb} Ko`;

  /** Petit visage de bot pixel, unique par pseudo (SVG original). */
  function avatar(name) {
    const h = hash(name), shells = ["#FFF2DF", "#8FD18A", "#9CBEFF", "#F3B53F", "#FF9A5C", "#D9BE97"], eyes = ["#FF7A33", "#8FD18A", "#9CBEFF", "#FFF2DF"];
    const shell = shells[h % shells.length], eye = eyes[(h >> 4) % eyes.length], wide = (h >> 8) & 1, ant = (h >> 9) & 1;
    return `<svg class="avatar" viewBox="0 0 10 10" aria-hidden="true" shape-rendering="crispEdges"><rect width="10" height="10" fill="#2D221B"/>${ant ? `<rect x="5" y="0.5" width="1" height="1.5" fill="${shell}"/>` : ""}<rect x="1.5" y="2" width="7" height="6" fill="${shell}"/><rect x="2.5" y="3.5" width="5" height="2.5" fill="#0B0705"/><rect x="${wide ? 2.9 : 3.3}" y="4.2" width="1" height="1" fill="${eye}"/><rect x="${wide ? 6.1 : 5.7}" y="4.2" width="1" height="1" fill="${eye}"/><rect x="3" y="8" width="4" height="1" fill="#B99A75"/></svg>`;
  }

  function statusLabel(r) {
    if (r.kind === "off" && (!r.status || r.status === "—")) return "Arrêté";
    const t = r.status.replace(/^menu \((.*)\)$/, (_, x) => `menu ${x === "title_screen" ? "titre" : x.replace(/_screen$/, "")}`);
    return t.charAt(0).toUpperCase() + t.slice(1);
  }

  // ============================================================ serveur
  const serverInput = $("#server-input");
  UI.combo(serverInput, {
    getOptions: () => st.servers.map((s) => ({ value: s.address, label: s.name, sub: s.address, meta: s.profile || "" })),
    onCommit: (v) => { if (v && v !== st.currentServer) { st.currentServer = v; send("server.select", { address: v }); } }
  });
  function renderServerStatus() {
    const s = st.server, el = $("#server-status"), t = $("#server-status-text");
    el.dataset.state = s.state;
    serverInput.setAttribute("aria-invalid", s.state === "error" ? "true" : "false");
    t.textContent = {
      idle: "Pas encore pingé", pinging: "Ping en cours…",
      online: `${s.version} · ${s.online}/${s.max} · ${s.latencyMs} ms`,
      error: `Injoignable : ${s.error || "erreur inconnue"}`
    }[s.state] || "—";
    el.setAttribute("aria-label", `État du serveur : ${s.state === "online" ? `${s.version}, ${s.online} joueurs sur ${s.max}, ${s.latencyMs} ms` : t.textContent}. Afficher les détails`);
    el.dataset.tip = s.state === "online" ? `${s.version}, ${s.online} sur ${s.max} joueurs, ${s.latencyMs} ms. Cliquez pour le MOTD et les mods.` : "";
    if (!$("#server-pop").hidden) renderServerPop();
    $$("[data-cmd='server.ping'], [data-cmd='server.detect']").forEach((b) => b.classList.toggle("is-busy", s.state === "pinging"));
  }
  function renderServerPop() {
    const s = st.server, se = st.servers.find((x) => x.address === st.currentServer), pop = $("#server-pop");
    if (s.state === "online") {
      pop.innerHTML = `<h3>${esc(se?.name || st.currentServer)}</h3><p class="pop-sub">${esc(st.currentServer)}</p>
        <dl class="kv"><dt>Version</dt><dd>${esc(s.version)} <span class="muted">(protocole ${s.protocol})</span></dd><dt>Joueurs</dt><dd>${s.online} sur ${s.max}</dd>
        <dt>Latence</dt><dd>${s.latencyMs} ms</dd><dt>Loader</dt><dd>${s.loader ? esc(s.loader) : '<span class="muted">non annoncé (Fabric, Paper et vanilla n’annoncent rien)</span>'}</dd>
        ${se?.profile ? `<dt>Profil conseillé</dt><dd>${esc(se.profile)}</dd>` : ""}</dl>
        <div class="motd">${esc(s.motd)}</div>
        ${s.mods?.length ? `<p class="f-lbl" style="margin-top:12px">Mods annoncés (${s.mods.length})</p><div class="chips">${s.mods.map((m) => `<span class="chip">${esc(m)}</span>`).join("")}</div>` : ""}`;
    } else if (s.state === "error") {
      pop.innerHTML = `<h3>Serveur injoignable</h3><p class="pop-sub">${esc(st.currentServer)}</p><p class="dlg-desc">${esc(s.error)}</p>
        <p class="dlg-help" style="margin-top:8px">Vérifiez que le serveur tourne et que l’adresse est au format hôte:port, puis relancez Ping.</p>
        <div class="dlg-foot"><button class="btn sm primary" data-cmd="server.ping">Réessayer</button></div>`;
    } else {
      pop.innerHTML = `<h3>${esc(se?.name || "Serveur")}</h3><p class="pop-sub">${esc(st.currentServer || "aucune adresse")}</p><p class="dlg-desc">Lancez un ping pour lire la version, le MOTD et les joueurs.</p><div class="dlg-foot"><button class="btn sm primary" data-cmd="server.ping">Ping</button></div>`;
    }
  }
  function togglePop(force) {
    const pop = $("#server-pop"), btn = $("#server-status"), show = force ?? pop.hidden;
    if (show) { renderServerPop(); pop.hidden = false; const r = btn.getBoundingClientRect(), pr = $(".tb-server").getBoundingClientRect(); pop.style.left = Math.min(r.left - pr.left, innerWidth - 400 - pr.left) + "px"; }
    else pop.hidden = true;
    btn.setAttribute("aria-expanded", String(show));
  }
  $("#server-status").addEventListener("click", () => togglePop());
  document.addEventListener("pointerdown", (e) => { if (!$("#server-pop").hidden && !e.target.closest("#server-pop, #server-status")) togglePop(false); });
  $("#server-pop").addEventListener("keydown", (e) => { if (e.key === "Escape") { togglePop(false); $("#server-status").focus(); } });

  // ============================================================ bots
  const botsBody = $("#bots-body"), botsGrid = $("#bots-grid");
  function renderBots() {
    const names = new Set(st.bots.map((b) => b.name));
    for (const set of [st.checked, st.selected]) for (const n of set) if (!names.has(n)) set.delete(n);
    if (st.cursor && !names.has(st.cursor)) st.cursor = st.bots[0]?.name ?? null;
    $("#bots-empty").hidden = st.bots.length > 0; botsGrid.hidden = !st.bots.length;
    botsBody.innerHTML = st.bots.map((b, i) => {
      const r = runOf(b.name), pos = r.position;
      const pill = `<span class="pill k-${r.kind}" title="${esc(r.status)}"><span class="dot"></span><span>${esc(statusLabel(r))}</span></span>`;
      return `<tr id="bot-row-${i}" data-name="${esc(b.name)}" aria-selected="${st.selected.has(b.name)}" class="${st.cursor === b.name ? "cursor" : ""}">
        <td class="c-check"><button type="button" class="cbx" role="checkbox" tabindex="-1" aria-checked="${st.checked.has(b.name)}" aria-label="Cocher ${esc(b.name)}"></button></td>
        <td><div class="botcell" title="UUID ${esc(b.uuid)}">${avatar(b.name)}<span class="bn"><b>${esc(b.name)}</b><small>${esc(b.profile || "Défaut")}</small></span></div></td>
        <td>${pill}</td>
        <td>${r.pid ? `<span class="two"><span>${r.pid}</span><span>${r.port ? ":" + r.port : "sans compagnon"}</span></span>` : '<span class="muted">—</span>'}</td>
        <td>${pos ? `<span class="two"><span>${pos.x} ${pos.y} ${pos.z}</span><span>${esc(pos.dim)} ♥${pos.health}</span></span>` : '<span class="muted">—</span>'}</td></tr>`;
    }).join("");
    paintBots();
    renderTargets(); renderConsoleTabs();
  }
  /** Met à jour sélection, coches et compteurs sans reconstruire les lignes (garde clic et double-clic intacts). */
  function paintBots() {
    for (const tr of botsBody.rows) {
      const n = tr.dataset.name;
      tr.setAttribute("aria-selected", st.selected.has(n)); tr.classList.toggle("cursor", st.cursor === n);
      tr.querySelector(".cbx").setAttribute("aria-checked", st.checked.has(n));
    }
    const ci = st.bots.findIndex((b) => b.name === st.cursor);
    if (ci >= 0) botsGrid.setAttribute("aria-activedescendant", `bot-row-${ci}`); else botsGrid.removeAttribute("aria-activedescendant");
    const nAll = st.bots.length, nIn = st.bots.filter((b) => runOf(b.name).kind === "ingame").length, nAlive = st.bots.filter((b) => alive(b.name)).length;
    $("#st-bots").innerHTML = `<span class="dot ${nIn ? "k-ingame" : "k-off"}"></span>${nIn} en jeu, ${nAlive} actifs sur ${nAll}`;
    const nOn = st.bots.filter((b) => st.checked.has(b.name)).length, allOn = nAll > 0 && nOn === nAll;
    $("#checkall-box").setAttribute("aria-checked", allOn ? "true" : nOn > 0 ? "mixed" : "false");
    $("#checkall-lbl").textContent = allOn ? "Tout décocher" : "Tout cocher";
    const ns = st.selected.size, nc = st.checked.size;
    $("#sel-info").textContent = [nc ? `${nc} coché${nc > 1 ? "s" : ""}` : "", ns ? `${ns} sélectionné${ns > 1 ? "s" : ""}` : ""].filter(Boolean).join(", ");
    updateEnabled();
  }
  function selectRow(name, e = {}) {
    const order = st.bots.map((b) => b.name);
    if (e.shiftKey && st.anchor) {
      const [a, b] = [order.indexOf(st.anchor), order.indexOf(name)].sort((x, y) => x - y);
      if (!e.ctrlKey) st.selected.clear();
      order.slice(a, b + 1).forEach((n) => st.selected.add(n));
    } else if (e.ctrlKey || e.metaKey) { st.selected.has(name) ? st.selected.delete(name) : st.selected.add(name); st.anchor = name; }
    else { st.selected = new Set([name]); st.anchor = name; }
    st.cursor = name; paintBots();
  }
  const toggleCheck = (names) => { const all = names.every((n) => st.checked.has(n)); names.forEach((n) => (all ? st.checked.delete(n) : st.checked.add(n))); paintBots(); };
  botsBody.addEventListener("click", (e) => {
    const tr = e.target.closest("tr"); if (!tr) return;
    if (e.target.closest(".cbx")) { toggleCheck([tr.dataset.name]); st.cursor = tr.dataset.name; paintBots(); }
    else selectRow(tr.dataset.name, e);
    botsGrid.focus({ preventScroll: true });
  });
  botsBody.addEventListener("dblclick", (e) => { const tr = e.target.closest("tr"); if (tr && !e.target.closest(".cbx")) openConsole(tr.dataset.name); });
  botsBody.addEventListener("contextmenu", (e) => {
    const tr = e.target.closest("tr"); if (!tr) return; e.preventDefault();
    if (!st.selected.has(tr.dataset.name)) selectRow(tr.dataset.name);
    botMenu({ x: e.clientX, y: e.clientY });
  });
  function botMenu(pos) {
    const one = st.selected.size === 1 ? selectedBots()[0] : null;
    UI.menu.open(pos, [
      { label: "Lancer", icon: "play", run: () => run("bot.launchSelected"), disabled: !selectedBots().some((n) => !alive(n)) },
      { label: "Arrêter", icon: "stop", run: () => run("bot.stopSelected"), disabled: !selectedBots().some(alive) },
      { label: "Ouvrir la console", icon: "terminal", run: () => one && openConsole(one), disabled: !one, kbd: "Entrée" },
      { label: "Capture", icon: "camera", run: () => { st.target = one; renderTargets(); run("control.screenshot"); }, disabled: !one || !piloted(one) },
      { sep: true },
      { label: "Renommer…", icon: "edit", kbd: "F2", run: () => run("bot.rename"), disabled: !one },
      { label: "Ouvrir le dossier", icon: "folder", run: () => run("bot.openFolder"), disabled: !one },
      { label: "Copier l’UUID", icon: "copy", run: () => { const b = st.bots.find((x) => x.name === one); copyText(b.uuid, "UUID copié."); }, disabled: !one },
      { sep: true },
      { label: "Supprimer…", icon: "trash", kbd: "Suppr", danger: true, run: () => run("bot.delete") }
    ], { label: "Actions du bot", returnFocus: botsGrid });
  }
  botsGrid.addEventListener("keydown", (e) => {
    const order = st.bots.map((b) => b.name); if (!order.length) return;
    let i = Math.max(0, order.indexOf(st.cursor));
    const go = (n) => { e.preventDefault(); const name = order[Math.max(0, Math.min(order.length - 1, n))]; if (e.ctrlKey) { st.cursor = name; paintBots(); } else selectRow(name, { shiftKey: e.shiftKey }); $(`#bots-body tr.cursor`)?.scrollIntoView({ block: "nearest" }); };
    switch (e.key) {
      case "ArrowDown": return go(i + 1);
      case "ArrowUp": return go(i - 1);
      case "Home": return go(0);
      case "End": return go(order.length - 1);
      case " ": e.preventDefault(); return toggleCheck(st.selected.size ? selectedBots() : [order[i]]);
      case "Enter": e.preventDefault(); return openConsole(order[i]);
      case "Delete": e.preventDefault(); return run("bot.delete");
      case "ContextMenu": { e.preventDefault(); const r = $("#bots-body tr.cursor")?.getBoundingClientRect(); return botMenu({ x: (r?.left ?? 0) + 60, y: r?.bottom ?? 0 }); }
    }
    if (e.key === "F10" && e.shiftKey) { e.preventDefault(); const r = $("#bots-body tr.cursor")?.getBoundingClientRect(); botMenu({ x: (r?.left ?? 0) + 60, y: r?.bottom ?? 0 }); }
  });
  botsGrid.addEventListener("focus", () => { if (!st.cursor && st.bots[0]) { st.cursor = st.bots[0].name; paintBots(); } });

  const assignSel = UI.select($("#assign-select"), { up: true });

  // ============================================================ profil, versions, mods
  const profileSel = UI.select($("#profile-select"), { onChange: (v) => send("profile.select", { name: v }) });
  const mcInput = $("#mc-input"), lvInput = $("#lv-input");
  const pushProfile = () => {
    const p = curProfile(); if (!p) return;
    const loader = $("#loader-seg [aria-checked='true']")?.dataset.v || p.loader;
    const next = { name: p.name, mcVersion: mcInput.value.trim(), loader, loaderVersion: lvInput.value.trim() };
    const changed = next.mcVersion !== p.mcVersion || next.loader !== p.loader;
    Object.assign(p, next); send("profile.update", next);
    if (changed) send("versions.loader", { mc: next.mcVersion, loader: next.loader });
  };
  UI.combo(mcInput, { getOptions: () => st.mcVersions.map((v) => ({ value: v, label: v, meta: /w|pre|rc/.test(v) ? "snapshot" : "" })), onCommit: pushProfile });
  UI.combo(lvInput, { getOptions: () => st.loaderVersions.map((v, i) => ({ value: v, label: v, meta: i === 0 ? "dernière" : "" })), onCommit: pushProfile });
  $("#snapshots").addEventListener("change", (e) => send("versions.refresh", { snapshots: e.target.checked }));
  const loaderSeg = $("#loader-seg");
  loaderSeg.innerHTML = LOADERS.map(([v, l]) => `<button type="button" role="radio" aria-checked="false" tabindex="-1" data-v="${v}" title="${l}">${icon(v)}<span class="lname">${l}</span></button>`).join("");
  function setLoader(v, push) {
    $$("button", loaderSeg).forEach((b) => { const on = b.dataset.v === v; b.setAttribute("aria-checked", on); b.tabIndex = on ? 0 : -1; });
    lvInput.disabled = v === "vanilla"; lvInput.placeholder = v === "vanilla" ? "aucun loader" : "dernière stable";
    if (push) { lvInput.value = ""; pushProfile(); }
  }
  loaderSeg.addEventListener("click", (e) => { const b = e.target.closest("button"); if (b) setLoader(b.dataset.v, true); });
  loaderSeg.addEventListener("keydown", (e) => {
    const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return; e.preventDefault();
    const bs = $$("button", loaderSeg), i = bs.findIndex((b) => b.getAttribute("aria-checked") === "true"), n = bs[(i + d + bs.length) % bs.length];
    setLoader(n.dataset.v, true); n.focus();
  });
  function renderProfile() {
    profileSel.set(st.profiles.map((p) => ({ value: p.name, label: p.name, meta: `${p.loader} ${p.mcVersion}` })), st.currentProfile);
    assignSel.set(st.profiles.map((p) => ({ value: p.name, label: p.name })), assignSel.value ?? st.currentProfile);
    const p = curProfile(); if (!p) return;
    if (document.activeElement !== mcInput) mcInput.value = p.mcVersion;
    if (document.activeElement !== lvInput) lvInput.value = p.loaderVersion;
    setLoader(p.loader, false);
    $("#drop-hint-text").textContent = `Déposez les .jar pour les ajouter au profil « ${p.name} »`;
  }

  const modsBody = $("#mods-body"), modsGrid = $("#mods-grid");
  function renderMods() {
    const files = new Set(st.mods.map((m) => m.file));
    for (const f of st.modSel) if (!files.has(f)) st.modSel.delete(f);
    const on = st.mods.filter((m) => m.enabled).length;
    $("#mods-count").textContent = st.mods.length ? `${on} actif${on > 1 ? "s" : ""} sur ${st.mods.length}` : "";
    $("#mods-empty").hidden = st.mods.length > 0; modsGrid.hidden = !st.mods.length;
    modsBody.innerHTML = st.mods.map((m, i) => `<tr id="mod-row-${i}" data-file="${esc(m.file)}" aria-selected="${st.modSel.has(m.file)}" class="${m.enabled ? "" : "disabled"} ${m.isNew ? "is-new" : ""} ${st.modCursor === m.file ? "cursor" : ""}">
      <td class="c-check"><button type="button" class="cbx" role="checkbox" tabindex="-1" aria-checked="${m.enabled}" aria-label="${m.enabled ? "Désactiver" : "Activer"} ${esc(m.file)}"></button></td>
      <td class="mono" title="${esc(m.file + (m.enabled ? "" : ".disabled"))}"><span class="fname">${esc(m.file)}</span>${m.enabled ? "" : '<span class="muted">.disabled</span>'}</td>
      <td title="${esc(`${m.name} ${m.version} [${m.loader}]`)}">${esc(m.name)} <span class="muted">${esc(m.version)}</span><span class="ldr">${esc(m.loader)}</span>${m.flag ? `<span class="flag">${esc(m.flag)}</span>` : ""}</td>
      <td class="c-size mono">${fmtKb(m.sizeKb)}</td></tr>`).join("");
    paintMods();
  }
  function paintMods() {
    for (const tr of modsBody.rows) { const f = tr.dataset.file; tr.setAttribute("aria-selected", st.modSel.has(f)); tr.classList.toggle("cursor", st.modCursor === f); }
    const ci = st.mods.findIndex((m) => m.file === st.modCursor);
    if (ci >= 0) modsGrid.setAttribute("aria-activedescendant", `mod-row-${ci}`); else modsGrid.removeAttribute("aria-activedescendant");
    updateEnabled();
  }
  const toggleMod = (file) => { const m = st.mods.find((x) => x.file === file); if (m) { m.enabled = !m.enabled; renderMods(); send("mods.toggle", { profile: st.currentProfile, file, enabled: m.enabled }); } };
  modsBody.addEventListener("click", (e) => {
    const tr = e.target.closest("tr"); if (!tr) return; const f = tr.dataset.file;
    if (e.target.closest(".cbx")) toggleMod(f);
    else { if (e.ctrlKey) st.modSel.has(f) ? st.modSel.delete(f) : st.modSel.add(f); else st.modSel = new Set([f]); }
    st.modCursor = f; if (e.target.closest(".cbx")) renderMods(); else paintMods(); modsGrid.focus({ preventScroll: true });
  });
  modsGrid.addEventListener("keydown", (e) => {
    const order = st.mods.map((m) => m.file); if (!order.length) return;
    const i = Math.max(0, order.indexOf(st.modCursor));
    const go = (n) => { e.preventDefault(); const f = order[Math.max(0, Math.min(order.length - 1, n))]; st.modCursor = f; if (!e.ctrlKey) st.modSel = e.shiftKey ? new Set([...st.modSel, f]) : new Set([f]); paintMods(); $("#mods-body tr.cursor")?.scrollIntoView({ block: "nearest" }); };
    if (e.key === "ArrowDown") go(i + 1); else if (e.key === "ArrowUp") go(i - 1); else if (e.key === "Home") go(0); else if (e.key === "End") go(order.length - 1);
    else if (e.key === " ") { e.preventDefault(); toggleMod(order[i]); }
    else if (e.key === "Delete") { e.preventDefault(); if (!st.modSel.size) st.modSel.add(order[i]); run("mods.remove"); }
  });
  modsGrid.addEventListener("focus", () => { if (!st.modCursor && st.mods[0]) { st.modCursor = st.mods[0].file; paintMods(); } });

  // glisser-déposer de fichiers
  const dz = $("#dropzone"); let dragDepth = 0;
  const hasFiles = (e) => [...(e.dataTransfer?.types || [])].includes("Files");
  document.addEventListener("dragenter", (e) => { if (!hasFiles(e)) return; e.preventDefault(); if (dragDepth++ === 0) { document.body.classList.add("dragging-files"); activateTab("tab-profile"); } });
  document.addEventListener("dragleave", (e) => { if (!hasFiles(e)) return; if (--dragDepth <= 0) { dragDepth = 0; document.body.classList.remove("dragging-files"); dz.classList.remove("over"); } });
  document.addEventListener("dragover", (e) => { if (!hasFiles(e)) return; e.preventDefault(); const inside = dz.contains(e.target); e.dataTransfer.dropEffect = inside ? "copy" : "none"; dz.classList.toggle("over", inside); });
  document.addEventListener("drop", (e) => {
    if (!hasFiles(e)) return; e.preventDefault(); dragDepth = 0; document.body.classList.remove("dragging-files"); dz.classList.remove("over");
    if (!dz.contains(e.target)) return;
    const files = [...e.dataTransfer.files];
    const jars = files.filter((f) => /\.jar$/i.test(f.name));
    if (files.length && !jars.length) return UI.toast("Seuls les fichiers .jar sont acceptés.", "warn");
    if (files.length > jars.length) UI.toast(`${files.length - jars.length} fichier(s) ignoré(s) : pas un .jar.`, "warn");
    send("mods.drop", { profile: st.currentProfile, files: jars.map((f) => ({ name: f.name, size: f.size })) }, jars);
  });

  // ============================================================ téléchargement
  function renderDownload(d) {
    const el = $("#dl"); el.hidden = false; el.className = "dl";
    const pct = d.total ? Math.round((d.done / d.total) * 100) : 0;
    el.innerHTML = `<div class="dl-top">${icon("download")}<b>${esc(d.label || "Téléchargement")}</b><div class="bar" role="progressbar" aria-label="Préparation du profil" aria-valuemin="0" aria-valuemax="${d.total}" aria-valuenow="${d.done}" aria-valuetext="${d.done} sur ${d.total} fichiers"><span style="width:${pct}%"></span></div><span class="mono">${d.done.toLocaleString("fr-FR")} / ${d.total.toLocaleString("fr-FR")}</span></div>
      <div class="dl-file">${esc(d.file || " ")}</div>`;
    $("#st-progress").hidden = false; $("#st-bar").style.width = pct + "%"; $("#st-count").textContent = `${d.done}/${d.total}`;
    $("#st-msg").textContent = `${d.label || "Téléchargement"} : ${d.done}/${d.total}`;
    $("#btn-prepare").classList.add("is-busy"); $("#btn-prepare .lbl").textContent = "Préparation…";
  }
  function renderDownloadDone(d) {
    const el = $("#dl"); el.hidden = false; el.className = "dl " + (d.ok ? "done" : "failed");
    const flags = d.flagged || [];
    el.innerHTML = `<div class="dl-top">${icon(d.ok ? "check" : "error")}<b>${esc(d.message)}</b><button class="btn xs ghost icon" style="margin-left:auto" data-dismiss aria-label="Masquer le compte rendu">${icon("close")}</button></div>
      ${flags.length ? `<p class="f-lbl">${flags.length} téléchargement${flags.length > 1 ? "s" : ""} signalé${flags.length > 1 ? "s" : ""}</p><ul class="flags">${flags.map((f) => `<li class="${f.level === "error" ? "err" : ""}">${icon(f.level === "error" ? "error" : "warn")}<span>${esc(f.text)}</span></li>`).join("")}</ul>` : ""}`;
    $("[data-dismiss]", el).addEventListener("click", () => { el.hidden = true; $("#btn-prepare").focus(); });
    $("#st-progress").hidden = true; $("#st-msg").textContent = "Prêt.";
    $("#btn-prepare").classList.remove("is-busy"); $("#btn-prepare .lbl").textContent = "Préparer";
    UI.toast(d.message, d.ok ? (flags.length ? "warn" : "ok") : "error");
  }

  // ============================================================ réglages
  const form = $("#settings-form");
  const NUMS = ["RamMb", "Width", "Height", "CascadeStep", "LaunchDelaySec", "CompanionPortBase"];
  function renderSettings() {
    for (const [k, v] of Object.entries(st.settings)) {
      const el = form.elements[k]; if (!el) continue;
      if (el.type === "checkbox") el.checked = !!v; else el.value = v;
    }
    $("#set-ram-range").value = st.settings.RamMb; $("#snapshots").checked = !!st.settings.ShowSnapshots;
    setDirty(false);
  }
  const setDirty = (d) => { st.dirty = d; $("#set-dirty").hidden = !d; };
  form.addEventListener("input", (e) => {
    if (e.target.id === "set-ram-range") form.elements.RamMb.value = e.target.value;
    if (e.target.name === "RamMb") $("#set-ram-range").value = e.target.value;
    e.target.removeAttribute("aria-invalid"); setDirty(true);
  });
  function readSettings() {
    const out = {}, errs = [];
    for (const el of form.elements) {
      if (!el.name) continue;
      if (el.type === "checkbox") out[el.name] = el.checked;
      else if (NUMS.includes(el.name)) {
        const v = Number(el.value), ok = el.value !== "" && Number.isInteger(v) && v >= +el.min && v <= +el.max;
        el.setAttribute("aria-invalid", String(!ok)); if (!ok) errs.push(`${el.labels[0]?.textContent || el.name} : entre ${el.min} et ${el.max}`); out[el.name] = v;
      } else out[el.name] = el.value.trim();
    }
    const j = out.JavaOverride, jErr = j && !/javaw?\.exe$/i.test(j);
    form.elements.JavaOverride.setAttribute("aria-invalid", String(!!jErr));
    $("#java-err").hidden = !jErr; $("#java-err").innerHTML = jErr ? icon("error") + "Indiquez le chemin complet de java.exe ou javaw.exe." : "";
    if (jErr) errs.push("java.exe imposé");
    return { out, errs };
  }
  form.addEventListener("submit", (e) => {
    e.preventDefault();
    const { out, errs } = readSettings();
    if (errs.length) { UI.toast(`À corriger : ${errs.join(", ")}.`, "error", 5000); form.querySelector("[aria-invalid='true']")?.focus(); return; }
    send("settings.save", { settings: { ...out, ShowSnapshots: $("#snapshots").checked } });
  });

  // ============================================================ aperçu
  function renderPreview() {
    const p = st.previews[st.previewSel];
    $("#pv-empty").hidden = !!p; $("#pv-figure").hidden = !p;
    if (p) { $("#pv-img").src = p.image; $("#pv-img").alt = `Capture du jeu de ${p.bot}`; $("#pv-cap").textContent = `${p.bot} · ${p.time} · ${p.path}`; }
    $("#pv-strip").innerHTML = st.previews.map((x, i) => `<button type="button" class="thumb-btn" role="option" aria-selected="${i === st.previewSel}" data-i="${i}"><img src="${x.image}" alt="">${esc(x.bot)} · ${esc(x.time)}</button>`).join("");
  }
  $("#pv-strip").addEventListener("click", (e) => { const b = e.target.closest(".thumb-btn"); if (b) { st.previewSel = +b.dataset.i; renderPreview(); } });

  // ============================================================ onglets du panneau droit
  const sideTabs = $$("#side-tabs [role='tab']");
  function activateTab(id, focus = false) {
    sideTabs.forEach((t) => { const on = t.id === id; t.setAttribute("aria-selected", on); t.tabIndex = on ? 0 : -1; $("#" + t.getAttribute("aria-controls")).hidden = !on; if (on && focus) t.focus(); });
  }
  $("#side-tabs").addEventListener("click", (e) => { const t = e.target.closest("[role='tab']"); if (t) activateTab(t.id); });
  $("#side-tabs").addEventListener("keydown", (e) => {
    const i = sideTabs.findIndex((t) => t.getAttribute("aria-selected") === "true");
    const d = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (d) { e.preventDefault(); activateTab(sideTabs[(i + d + sideTabs.length) % sideTabs.length].id, true); }
    if (e.key === "Home") { e.preventDefault(); activateTab(sideTabs[0].id, true); }
    if (e.key === "End") { e.preventDefault(); activateTab(sideTabs.at(-1).id, true); }
  });

  // ============================================================ consoles
  const consoleEl = $("#console"), ctabs = $("#console-tabs");
  const levelSeg = $("#level-seg");
  levelSeg.innerHTML = [["all", "Tout"], ["info", "Infos"], ["warn", "Avert."], ["error", "Erreurs"]].map(([v, l], i) => `<button type="button" role="radio" aria-checked="${i === 0}" tabindex="${i ? -1 : 0}" data-v="${v}">${l}</button>`).join("");
  levelSeg.addEventListener("click", (e) => { const b = e.target.closest("button"); if (b) setLevel(b.dataset.v); });
  levelSeg.addEventListener("keydown", (e) => { const d = { ArrowRight: 1, ArrowLeft: -1 }[e.key]; if (!d) return; e.preventDefault(); const bs = $$("button", levelSeg); const i = bs.findIndex((b) => b.dataset.v === st.level); const n = bs[(i + d + bs.length) % bs.length]; setLevel(n.dataset.v); n.focus(); });
  function setLevel(v) { st.level = v; $$("button", levelSeg).forEach((b) => { b.setAttribute("aria-checked", b.dataset.v === v); b.tabIndex = b.dataset.v === v ? 0 : -1; }); renderConsole(); }
  $("#log-filter").addEventListener("input", (e) => { st.filter = e.target.value.trim().toLowerCase(); renderConsole(); });
  $("#btn-follow").addEventListener("click", (e) => { st.follow = !st.follow; e.currentTarget.setAttribute("aria-pressed", st.follow); if (st.follow) consoleEl.scrollTop = consoleEl.scrollHeight; });
  consoleEl.addEventListener("scroll", () => { const atEnd = consoleEl.scrollHeight - consoleEl.scrollTop - consoleEl.clientHeight < 24; if (st.follow !== atEnd) { st.follow = atEnd; $("#btn-follow").setAttribute("aria-pressed", atEnd); } });

  const passes = (l) => (st.level === "all" || (st.level === "info" ? ["info", "ok", "cmd"].includes(l.level) : l.level === st.level)) && (!st.filter || l.text.toLowerCase().includes(st.filter));
  const lineHtml = (l) => {
    let t = esc(l.text);
    if (st.filter) t = t.replace(new RegExp(esc(st.filter).replace(/[.*+?^${}()|[\]\\]/g, "\\$&"), "gi"), (m) => `<mark>${m}</mark>`);
    return `<div class="ln ${l.level}"><time>${esc(l.time)}</time><span class="tx">${t}</span></div>`;
  };
  function renderConsole() {
    const lines = (st.logs[st.tab] || []).filter(passes);
    consoleEl.innerHTML = lines.length ? lines.slice(-1500).map(lineHtml).join("") : `<p class="console-empty">${st.logs[st.tab]?.length ? "Aucune ligne ne correspond au filtre." : st.tab ? `Pas encore de sortie pour ${esc(st.tab)}. Elle apparaîtra au lancement.` : "Le journal est vide."}</p>`;
    consoleEl.setAttribute("aria-label", st.tab ? `Console de ${st.tab}` : "Journal BotBench");
    if (st.follow) consoleEl.scrollTop = consoleEl.scrollHeight;
  }
  function renderConsoleTabs() {
    const tabs = ["", ...st.bots.map((b) => b.name).filter((n) => st.logs[n]?.length || alive(n) || runOf(n).kind === "crash")];
    if (!tabs.includes(st.tab)) st.tab = "";
    ctabs.innerHTML = tabs.map((t) => `<button role="tab" type="button" data-t="${esc(t)}" aria-selected="${t === st.tab}" tabindex="${t === st.tab ? 0 : -1}" aria-controls="console">${t ? `<span class="dot k-${runOf(t).kind}" aria-hidden="true"></span>${esc(t)}` : `${icon("terminal")}Journal BotBench`}${st.unread[t] ? `<span class="badge" aria-label="${st.unread[t]} erreur(s) non lue(s)">${st.unread[t]}</span>` : ""}</button>`).join("");
  }
  function openConsole(t) { st.tab = t; st.unread[t] = 0; renderConsoleTabs(); renderConsole(); document.getElementById("window").classList.remove("dock-collapsed"); }
  ctabs.addEventListener("click", (e) => { const b = e.target.closest("[role='tab']"); if (b) openConsole(b.dataset.t); });
  ctabs.addEventListener("keydown", (e) => {
    const bs = $$("[role='tab']", ctabs), i = bs.findIndex((b) => b.dataset.t === st.tab), d = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (!d) return; e.preventDefault(); const n = bs[(i + d + bs.length) % bs.length]; openConsole(n.dataset.t); $(`[data-t="${CSS.escape(n.dataset.t)}"]`, ctabs)?.focus();
  });
  function addLog(l) {
    const tab = l.tab || ""; const arr = st.logs[tab] || (st.logs[tab] = []);
    arr.push(l); if (arr.length > MAX_LINES) arr.splice(0, arr.length - MAX_LINES);
    if (tab === st.tab) {
      if (passes(l)) { $(".console-empty", consoleEl)?.remove(); consoleEl.insertAdjacentHTML("beforeend", lineHtml(l)); if (st.follow) consoleEl.scrollTop = consoleEl.scrollHeight; }
    } else if (l.level === "error") { st.unread[tab] = (st.unread[tab] || 0) + 1; renderConsoleTabs(); }
    else if (arr.length === 1) renderConsoleTabs();
    if (!tab && l.level !== "cmd") $("#st-msg").textContent = l.text.length > 140 ? l.text.slice(0, 140) + "…" : l.text;
  }

  // ============================================================ pilotage
  const targetSel = UI.select($("#target-select"), { up: true, onChange: (v) => { st.target = v; updateEnabled(); } });
  function renderTargets() {
    targetSel.set([{ value: "*", label: "Tous", meta: `${st.bots.filter((b) => piloted(b.name)).length} pilotés` },
      ...st.bots.map((b) => ({ value: b.name, label: b.name, meta: piloted(b.name) ? KIND_LABEL[runOf(b.name).kind] : "non piloté" }))], st.target ?? "*");
  }
  const targetValue = () => targetSel.value || "*";
  const hasTargets = () => st.companion && (targetValue() === "*" ? st.bots.some((b) => piloted(b.name)) : piloted(targetValue()));
  const cmdInput = $("#cmd-input");
  $("#pilot").addEventListener("submit", (e) => { e.preventDefault(); run(cmdInput.value.trim().startsWith("/") ? "control.command" : "control.chat"); });

  // ============================================================ commandes
  const ask = (title, label, def, opts = {}) => UI.dialog({
    title, deco: opts.deco || "bot-sit.svg", desc: opts.desc || "",
    body: `<div class="dlg-field"><label for="dlg-name">${esc(label)}</label><input class="input" id="dlg-name" name="name" value="${esc(def)}" autocomplete="off" spellcheck="false" ${opts.max ? `maxlength="${opts.max}"` : ""}>${opts.help ? `<p class="dlg-help">${esc(opts.help)}</p>` : ""}</div>`,
    buttons: [{ id: "cancel", label: "Annuler" }, { id: "ok", label: opts.ok || "Valider", kind: "primary", submit: true }],
    validate: (v) => opts.validate?.(v.name) || (!v.name ? { message: "Ce champ est requis.", field: "name" } : null)
  });
  const confirmDlg = (title, desc, buttons, deco = "block-ember.svg") => UI.dialog({ title, desc, deco, buttons });
  const botNameRule = (except) => (n) => !validName(n) ? { message: "Pseudo invalide : 3 à 16 caractères, lettres, chiffres ou _.", field: "name" }
    : st.bots.some((b) => b.name.toLowerCase() === n.toLowerCase() && b.name !== except) ? { message: "Ce pseudo existe déjà.", field: "name" } : null;
  const copyText = (t, msg) => navigator.clipboard?.writeText(t).then(() => UI.toast(msg, "ok"), () => UI.toast("Copie refusée par le système.", "error"));

  const CMDS = {
    "server.ping": () => serverInput.value.trim() ? send("server.ping", { address: (st.currentServer = serverInput.value.trim()) }) : flagEmptyServer(),
    "server.detect": () => serverInput.value.trim() ? send("server.detect", { address: (st.currentServer = serverInput.value.trim()), profile: st.currentProfile }) : flagEmptyServer(),
    "server.save": async () => {
      const addr = serverInput.value.trim(); if (!addr) return flagEmptyServer();
      const ex = st.servers.find((s) => s.address === addr);
      let prof = ex?.profile || st.currentProfile, sel;
      const r = await UI.dialog({
        title: "Enregistrer le serveur", deco: "block-moss.svg", desc: `Adresse <b class="mono">${esc(addr)}</b>`,
        body: `<div class="dlg-field"><label for="dlg-name">Nom de ce serveur</label><input class="input" id="dlg-name" name="name" value="${esc(ex?.name || addr)}" autocomplete="off"></div>
          <div class="dlg-field"><span class="f-lbl" id="dlg-prof-lbl">Profil de jeu conseillé</span><div class="select wide" id="dlg-prof" data-labelledby="dlg-prof-lbl"></div><p class="dlg-help">Choisi automatiquement quand vous sélectionnez ce serveur.</p></div>`,
        buttons: [{ id: "cancel", label: "Annuler" }, { id: "ok", label: "Enregistrer", kind: "primary", submit: true }],
        init: (f) => { sel = UI.select($("#dlg-prof", f), { onChange: (v) => (prof = v) }); sel.set(st.profiles.map((p) => ({ value: p.name, label: p.name, meta: `${p.loader} ${p.mcVersion}` })), prof); },
        validate: (v) => (!v.name ? { message: "Donnez un nom au serveur.", field: "name" } : null)
      });
      if (r.choice === "ok") send("server.save", { address: addr, name: r.values.name, profile: prof });
    },
    "server.remove": () => { const addr = serverInput.value.trim(); if (!st.servers.some((s) => s.address === addr)) return UI.toast("Ce serveur n’est pas dans la liste enregistrée.", "warn"); send("server.remove", { address: addr }); },

    "bot.add": async () => { const r = await ask("Nouveau bot", "Pseudo", nextFree("Bot"), { help: "3 à 16 caractères : lettres, chiffres, _. L’UUID hors ligne est calculé à partir du pseudo.", max: 16, validate: botNameRule(), ok: "Créer le bot" }); if (r.choice === "ok") send("bot.add", { name: r.values.name }); },
    "bot.batch": async () => {
      const r = await UI.dialog({
        title: "Génération en lot", deco: "bot-sit.svg", wide: true, desc: "Crée Prefixe1 à PrefixeN, en sautant les pseudos qui existent déjà.",
        body: `<div class="dlg-row"><div class="dlg-field"><label for="b-prefix">Préfixe</label><input class="input" id="b-prefix" name="prefix" value="Bot" maxlength="14" autocomplete="off"></div>
          <div class="dlg-field" style="flex:0 0 120px"><label for="b-count">Nombre</label><input class="input mono" id="b-count" name="count" type="number" min="1" max="50" value="${Math.min(50, st.bots.filter((b) => /^Bot\d+$/.test(b.name)).length + 2)}"></div></div>
          <div class="dlg-field"><span class="f-lbl">Aperçu</span><div class="chips" id="b-preview" aria-live="polite"></div></div>`,
        buttons: [{ id: "cancel", label: "Annuler" }, { id: "ok", label: "Créer les bots", kind: "primary", submit: true }],
        init: (f) => {
          const upd = () => {
            const p = f.elements.prefix.value.trim(), n = Math.min(50, Math.max(0, parseInt(f.elements.count.value) || 0));
            const names = Array.from({ length: n }, (_, i) => p + (i + 1));
            $("#b-preview", f).innerHTML = names.map((x) => { const ex = st.bots.some((b) => b.name.toLowerCase() === x.toLowerCase()); return `<span class="chip ${ex ? "is-skip" : "is-new"}" title="${ex ? "existe déjà, ignoré" : "sera créé"}">${esc(x)}</span>`; }).join("") || '<span class="dlg-help">Rien à créer.</span>';
            const made = names.filter((x) => !st.bots.some((b) => b.name.toLowerCase() === x.toLowerCase())).length;
            $(".dlg-foot .primary", f).textContent = made ? `Créer ${made} bot${made > 1 ? "s" : ""}` : "Rien à créer";
          };
          f.addEventListener("input", upd); upd();
        },
        validate: (v) => {
          const n = parseInt(v.count);
          if (!/^[A-Za-z0-9_]{1,14}$/.test(v.prefix)) return { message: "Préfixe : lettres, chiffres ou _ uniquement.", field: "prefix" };
          if (!(n >= 1 && n <= 50)) return { message: "Nombre : entre 1 et 50.", field: "count" };
          if (!validName(v.prefix + n)) return { message: `« ${v.prefix}${n} » n’est pas un pseudo valide (3 à 16 caractères).`, field: "prefix" };
          return null;
        }
      });
      if (r.choice === "ok") send("bot.batch", { prefix: r.values.prefix, count: parseInt(r.values.count) });
    },
    "bot.rename": async () => {
      const [n] = selectedBots(); if (!n) return;
      if (alive(n)) return UI.toast("Arrêtez ce bot avant de le renommer.", "warn");
      const r = await ask("Renommer le bot", "Nouveau pseudo", n, { max: 16, validate: botNameRule(n), ok: "Renommer", help: "Le nouveau pseudo donne un nouvel UUID hors ligne : l’inventaire du serveur ne suit pas." });
      if (r.choice === "ok" && r.values.name !== n) { st.selected = new Set([r.values.name]); st.cursor = r.values.name; send("bot.rename", { name: n, newName: r.values.name }); }
    },
    "bot.delete": async () => {
      const list = selectedBots().length ? selectedBots() : checkedBots(); if (!list.length) return;
      if (list.some(alive)) return UI.toast("Arrêtez d’abord les bots en cours.", "warn");
      const r = await confirmDlg(`Supprimer ${list.length} bot${list.length > 1 ? "s" : ""} ?`, `${list.map((n) => `<b>${esc(n)}</b>`).join(", ")}. Le dossier de jeu contient options, captures et journaux.`,
        [{ id: "cancel", label: "Annuler", left: true }, { id: "keep", label: "Supprimer, garder le dossier" }, { id: "all", label: "Supprimer avec le dossier", kind: "danger" }]);
      if (r.choice === "keep" || r.choice === "all") send("bot.delete", { names: list, deleteFolders: r.choice === "all" });
    },
    "bot.assignProfile": () => { const list = selOrChecked(); if (list.length && assignSel.value) send("bot.assignProfile", { names: list, profile: assignSel.value }); },
    "bot.openFolder": () => { const [n] = selectedBots(); if (n) send("bot.openFolder", { name: n }); },
    "bot.checkAll": () => { const all = st.bots.length > 0 && st.bots.every((b) => st.checked.has(b.name)); st.checked = all ? new Set() : new Set(st.bots.map((b) => b.name)); paintBots(); },
    "bot.launchChecked": () => { const l = toLaunch(); if (!l.length) return UI.toast("Cochez (ou sélectionnez) les bots à lancer.", "warn"); send("bot.launch", { names: l, companion: st.companion }); },
    "bot.launchSelected": () => send("bot.launch", { names: selectedBots(), companion: st.companion }),
    "bot.launchAll": () => send("bot.launchAll", { companion: st.companion }),
    "bot.stopSelected": () => { const l = selOrChecked(); if (!l.length) return UI.toast("Sélectionnez les bots à arrêter.", "warn"); send("bot.stop", { names: l }); },
    "bot.stopAll": () => send("bot.stopAll"),
    "bot.toggleCompanion": () => { const c = $("#companion"); c.checked = !c.checked; c.dispatchEvent(new Event("change")); },

    "profile.new": async () => { const r = await ask("Nouveau profil", "Nom du profil", `Profil ${st.profiles.length + 1}`, { deco: "block-cream.svg", help: "Exemple : « Fabric 26.1.2 ». Version et loader se règlent ensuite.", ok: "Créer", validate: (n) => st.profiles.some((p) => p.name === n) ? { message: "Ce nom de profil existe déjà.", field: "name" } : null }); if (r.choice === "ok") send("profile.new", { name: r.values.name }); },
    "profile.rename": async () => { const p = curProfile(); if (!p) return; const r = await ask("Renommer le profil", "Nouveau nom", p.name, { deco: "block-cream.svg", ok: "Renommer", validate: (n) => n !== p.name && st.profiles.some((x) => x.name === n) ? { message: "Ce nom de profil existe déjà.", field: "name" } : null }); if (r.choice === "ok" && r.values.name !== p.name) send("profile.rename", { name: p.name, newName: r.values.name }); },
    "profile.delete": async () => { const p = curProfile(); if (!p) return; if (st.profiles.length < 2) return UI.toast("Gardez au moins un profil.", "warn"); const r = await confirmDlg(`Supprimer le profil « ${p.name} » ?`, "Ses mods restent dans <span class=\"mono\">BotBench-data\\profiles</span>. Les bots qui l’utilisent passeront au profil par défaut.", [{ id: "cancel", label: "Annuler" }, { id: "ok", label: "Supprimer le profil", kind: "danger" }]); if (r.choice === "ok") send("profile.delete", { name: p.name }); },
    "profile.prepare": () => { const p = curProfile(); if (p && !st.busy) { pushProfile(); send("profile.prepare", { name: p.name }); } },

    "mods.add": () => send("mods.browse", { profile: st.currentProfile }),
    "mods.remove": async () => { const files = [...st.modSel]; if (!files.length) return; const r = await confirmDlg(`Retirer ${files.length} mod${files.length > 1 ? "s" : ""} du profil ?`, files.map((f) => `<span class="mono">${esc(f)}</span>`).join("<br>"), [{ id: "cancel", label: "Annuler" }, { id: "ok", label: "Retirer", kind: "danger" }], "crate.svg"); if (r.choice === "ok") send("mods.remove", { profile: st.currentProfile, files }); },
    "mods.copyFromServer": () => send("mods.copyFromServer", { profile: st.currentProfile }),
    "mods.openFolder": () => send("mods.openFolder", { profile: st.currentProfile }),
    "mods.refresh": () => send("mods.refresh", { profile: st.currentProfile }),

    "settings.save": () => form.requestSubmit(),
    "settings.browseJava": () => send("settings.browseJava"),
    "settings.openData": () => send("settings.openData"),

    "control.chat": () => { const t = cmdInput.value.trim(); if (!t) return cmdInput.focus(); send("control.chat", { target: targetValue(), text: t }); cmdInput.value = ""; },
    "control.command": () => { const t = cmdInput.value.trim().replace(/^\//, ""); if (!t) { cmdInput.focus(); return UI.toast("Écrivez la commande (sans /) dans le champ.", "warn"); } send("control.command", { target: targetValue(), command: t }); cmdInput.value = ""; },
    "control.status": () => send("control.status", { target: targetValue() }),
    "control.screenshot": () => { send("control.screenshot", { target: targetValue() }); activateTab("tab-preview"); },
    "control.forward": () => send("control.forward", { target: targetValue(), ms: 1000 }),
    "control.jump": () => send("control.jump", { target: targetValue(), ms: 300 }),
    "control.closeScreen": () => send("control.closeScreen", { target: targetValue() }),
    "control.disconnect": () => send("control.disconnect", { target: targetValue() }),

    "log.copy": () => copyText((st.logs[st.tab] || []).filter(passes).map((l) => `[${l.time}] ${l.text}`).join("\r\n"), "Console copiée."),
    "log.clear": () => { st.logs[st.tab] = []; st.unread[st.tab] = 0; renderConsole(); renderConsoleTabs(); send("log.clear", { tab: st.tab }); },
    "view.console": () => $("#window").classList.toggle("dock-collapsed"),
    "view.journal": () => openConsole(""),
    "view.focusCmd": () => { $("#window").classList.remove("dock-collapsed"); cmdInput.focus(); },
    "help.keys": () => UI.dialog({ title: "Raccourcis clavier", deco: "bot-sit.svg", wide: true, body: `<div class="kbd-table">${MENUS.map((m) => `<h4>${m.label}</h4>` + m.items().filter((i) => i.kbd).map((i) => `<span>${esc(i.label.replace("…", ""))}</span><kbd>${esc(i.kbd)}</kbd>`).join("")).join("")}<h4>Listes</h4><span>Cocher / décocher</span><kbd>Espace</kbd><span>Ouvrir la console du bot</span><kbd>Entrée</kbd><span>Menu contextuel</span><kbd>Maj+F10</kbd><span>Barre de menus</span><kbd>Alt</kbd></div>`, buttons: [{ id: "ok", label: "Fermer", kind: "primary" }] }),
    "help.about": () => UI.dialog({ title: "À propos de BotBench", deco: "ore-pile.svg", desc: "Comptes bots Minecraft hors ligne qui rejoignent un serveur de test, pour éprouver des mods Fabric, NeoForge et Forge.", body: `<dl class="kv"><dt>Dossier portable</dt><dd class="mono">${esc(st.root)}</dd><dt>Interface</dt><dd>HTML locale (WebView2), ${bb.isHost ? "connectée à l’hôte" : "mode démo"}</dd><dt>Polices</dt><dd>Bricolage Grotesque, JetBrains Mono (SIL OFL 1.1)</dd></dl>`, buttons: [{ id: "ok", label: "Fermer", kind: "primary" }] }),
    "window.minimize": () => send("window.minimize"), "window.maximize": () => send("window.maximize"), "window.close": () => send("window.close")
  };
  function flagEmptyServer() { serverInput.setAttribute("aria-invalid", "true"); serverInput.focus(); UI.toast("Indiquez l’adresse du serveur (hôte:port).", "warn"); }
  function run(name) { const c = CMDS[name]; if (!c) return console.warn("commande inconnue", name); if (isDisabled(name)) return; c(); }

  const NEEDS = {
    one: () => st.selected.size === 1, some: () => selOrChecked().length > 0, mods: () => st.modSel.size > 0,
  };
  function isDisabled(name) {
    const busyBlock = st.busy && ["profile.prepare"].includes(name);
    const pil = name.startsWith("control.") && !hasTargets();
    return busyBlock || pil || (name === "bot.stopAll" && !st.bots.some((b) => alive(b.name))) || (name === "bot.launchAll" && !st.bots.some((b) => !alive(b.name)));
  }
  function updateEnabled() {
    $$("[data-cmd]").forEach((b) => {
      const need = b.dataset.needs, n = b.dataset.cmd;
      const off = (need && !NEEDS[need]()) || isDisabled(n) || (n === "bot.launchChecked" && !toLaunch().some((x) => !alive(x))) || (n === "bot.stopSelected" && !selOrChecked().some(alive));
      if (b.closest("#pv-empty")) return void (b.disabled = !hasTargets());
      b.disabled = !!off;
    });
    cmdInput.disabled = !hasTargets();
    cmdInput.placeholder = hasTargets() ? "Texte du chat, ou /commande" : st.companion ? "Aucun bot piloté pour cette cible : lancez un bot" : "Mod compagnon désactivé : pilotage indisponible";
    $("#st-comp").innerHTML = `${icon("link")}<span>Compagnon ${st.companion ? "actif" : "désactivé"}</span>`;
  }
  document.addEventListener("click", (e) => {
    const w = e.target.closest("[data-action]"); if (w) return run(w.dataset.action);
    const b = e.target.closest("[data-cmd]"); if (!b || b.disabled) return;
    if (b.type === "submit" && b.form) return; // les formulaires gèrent eux-mêmes
    e.preventDefault(); run(b.dataset.cmd);
    if (b.closest("#server-pop")) togglePop(false);
  });
  $("#companion").addEventListener("change", (e) => { st.companion = e.target.checked; send("bot.setCompanion", { enabled: st.companion }); updateEnabled(); renderTargets(); });

  // ============================================================ menus
  const MENUS = [
    { label: "Fichier", items: () => [
      { label: "Ouvrir BotBench-data", icon: "folder", run: () => run("settings.openData") },
      { label: "Enregistrer les réglages", icon: "check", kbd: "Ctrl+S", run: () => { activateTab("tab-settings"); run("settings.save"); } },
      { sep: true },
      { label: "Quitter", icon: "close", kbd: "Alt+F4", run: () => run("window.close") }] },
    { label: "Serveur", items: () => [
      { label: "Ping", icon: "ping", kbd: "F5", run: () => run("server.ping") },
      { label: "Détecter la version", icon: "detect", kbd: "Ctrl+D", run: () => run("server.detect") },
      { sep: true },
      { label: "Enregistrer le serveur…", icon: "save", run: () => run("server.save") },
      { label: "Retirer de la liste", icon: "unsave", run: () => run("server.remove"), disabled: !st.servers.some((s) => s.address === serverInput.value.trim()) },
      { sep: true },
      { label: "Copier les mods d’un serveur…", icon: "serverCopy", run: () => run("mods.copyFromServer") }] },
    { label: "Bots", items: () => [
      { label: "Ajouter un bot…", icon: "botAdd", kbd: "Ctrl+N", run: () => run("bot.add") },
      { label: "Lot Bot1..N…", icon: "batch", kbd: "Ctrl+Maj+N", run: () => run("bot.batch") },
      { label: "Renommer…", icon: "edit", kbd: "F2", run: () => run("bot.rename"), disabled: st.selected.size !== 1 },
      { label: "Supprimer…", icon: "trash", kbd: "Suppr", run: () => run("bot.delete"), disabled: !selOrChecked().length, danger: true },
      { sep: true },
      { label: "Lancer les cochés", icon: "play", kbd: "Ctrl+Entrée", run: () => run("bot.launchChecked") },
      { label: "Lancer tous", icon: "playAll", kbd: "Ctrl+Maj+Entrée", run: () => run("bot.launchAll") },
      { label: "Arrêter la sélection", icon: "stop", kbd: "Ctrl+.", run: () => run("bot.stopSelected"), disabled: !selOrChecked().some(alive) },
      { label: "Arrêter tout", icon: "stopAll", kbd: "Ctrl+Maj+.", run: () => run("bot.stopAll"), disabled: !st.bots.some((b) => alive(b.name)) },
      { sep: true },
      { label: "Tout cocher", icon: "checkAll", kbd: "Ctrl+A", run: () => run("bot.checkAll") },
      { label: "Mod compagnon (pilotage)", checked: st.companion, run: () => run("bot.toggleCompanion") }] },
    { label: "Profil", items: () => [
      { label: "Nouveau profil…", icon: "plus", run: () => run("profile.new") },
      { label: "Renommer le profil…", icon: "edit", run: () => run("profile.rename") },
      { label: "Supprimer le profil…", icon: "trash", run: () => run("profile.delete"), danger: true },
      { sep: true },
      { label: "Préparer (télécharger)", icon: "download", kbd: "Ctrl+P", run: () => run("profile.prepare"), disabled: st.busy },
      { label: "Afficher les snapshots", checked: $("#snapshots").checked, run: () => $("#snapshots").click() },
      { sep: true },
      { label: "Ajouter des .jar…", icon: "jarAdd", kbd: "Ctrl+O", run: () => run("mods.add") },
      { label: "Ouvrir le dossier des mods", icon: "folder", run: () => run("mods.openFolder") },
      { label: "Actualiser les mods", icon: "refresh", run: () => run("mods.refresh") }] },
    { label: "Affichage", items: () => [
      { label: "Profil de jeu & mods", icon: "cube", kbd: "Ctrl+1", run: () => activateTab("tab-profile", true) },
      { label: "Réglages", icon: "gear", kbd: "Ctrl+2", run: () => activateTab("tab-settings", true) },
      { label: "Aperçu", icon: "image", kbd: "Ctrl+3", run: () => activateTab("tab-preview", true) },
      { sep: true },
      { label: "Consoles", checked: !$("#window").classList.contains("dock-collapsed"), kbd: "Ctrl+J", run: () => run("view.console") },
      { label: "Journal BotBench", icon: "terminal", run: () => run("view.journal") },
      { label: "Aller au champ de pilotage", icon: "chat", kbd: "Ctrl+L", run: () => run("view.focusCmd") },
      { sep: true },
      { label: "Agrandir / restaurer", icon: "max", run: () => run("window.maximize") }] },
    { label: "Aide", items: () => [
      { label: "Raccourcis clavier", icon: "keyboard", kbd: "F1", run: () => run("help.keys") },
      { label: "À propos de BotBench", icon: "info", run: () => run("help.about") }] }
  ];
  UI.menubar($("#menubar"), MENUS);

  // ============================================================ raccourcis globaux
  document.addEventListener("keydown", (e) => {
    if (UI.menu.isOpen || $("#dlg").open) return;
    const typing = e.target.matches("input, textarea") && e.target.type !== "checkbox";
    const k = e.key, c = e.ctrlKey || e.metaKey, s = e.shiftKey;
    const map = [
      [!c && k === "F5", "server.ping"], [c && !s && k.toLowerCase() === "d", "server.detect"],
      [c && !s && k.toLowerCase() === "n", "bot.add"], [c && s && k.toLowerCase() === "n", "bot.batch"],
      [!c && k === "F2" && st.selected.size === 1, "bot.rename"], [c && !typing && k.toLowerCase() === "a", "bot.checkAll"],
      [c && !s && k === "Enter" && e.target !== cmdInput, "bot.launchChecked"], [c && s && k === "Enter", "bot.launchAll"],
      [c && !s && k === ".", "bot.stopSelected"], [c && s && (k === "." || k === ">"), "bot.stopAll"],
      [c && k.toLowerCase() === "p", "profile.prepare"], [c && k.toLowerCase() === "o", "mods.add"],
      [c && k.toLowerCase() === "s", "settings.save"], [c && k.toLowerCase() === "j", "view.console"], [c && k.toLowerCase() === "l", "view.focusCmd"],
      [!c && k === "F1", "help.keys"]
    ];
    const hit = map.find(([cond]) => cond);
    if (hit) { e.preventDefault(); if (hit[1] === "settings.save") activateTab("tab-settings"); run(hit[1]); return; }
    if (c && ["1", "2", "3"].includes(k)) { e.preventDefault(); activateTab(sideTabs[+k - 1].id, true); }
  });

  // ============================================================ séparateurs
  const ws = $("#workspace"), win = $("#window");
  UI.splitter($("#split-x"), {
    axis: "x", min: () => 0, max: () => innerWidth,
    get: () => parseFloat(getComputedStyle(win).getPropertyValue("--split-x")) || 47,
    set: (x, ev, d) => {
      const r = ws.getBoundingClientRect(); let pct = d ? (parseFloat(getComputedStyle(win).getPropertyValue("--split-x")) || 47) + d / 2 : ((x - r.left - 12) / (r.width - 32)) * 100;
      pct = Math.max(30, Math.min(65, pct)); win.style.setProperty("--split-x", pct.toFixed(1) + "%");
    }
  });
  UI.splitter($("#split-y"), {
    axis: "y", min: () => 0, max: () => innerHeight,
    get: () => $("#dock").getBoundingClientRect().height,
    set: (y, ev, d) => {
      const cur = $("#dock").getBoundingClientRect().height;
      let h = d ? cur - d * 4 : innerHeight - y - parseFloat(getComputedStyle(win).getPropertyValue("--status-h")) - 4;
      h = Math.max(120, Math.min(innerHeight - 330, h)); win.style.setProperty("--dock-h", Math.round(h) + "px"); win.classList.remove("dock-collapsed");
    }
  });

  // ============================================================ événements de l'hôte
  bb.on("state", (d) => {
    Object.assign(st, { root: d.root, settings: d.settings, servers: d.servers, currentServer: d.currentServer, bots: d.bots, profiles: d.profiles, currentProfile: d.currentProfile, mcVersions: d.versions?.mc || [], companion: d.companion !== false });
    $("#st-root").textContent = d.root; $("#companion").checked = st.companion; serverInput.value = d.currentServer || "";
    renderSettings(); renderProfile(); renderBots(); renderServerStatus();
  });
  bb.on("servers", (d) => { st.servers = d.servers; if (d.current) { st.currentServer = d.current; serverInput.value = d.current; } });
  bb.on("server.status", (d) => { if (d.address && d.address !== st.currentServer) return; st.server = d; renderServerStatus(); });
  bb.on("bots", (d) => { st.bots = d.bots; renderBots(); });
  bb.on("bot.status", (d) => { st.run[d.name] = { status: d.status, kind: d.kind, pid: d.pid, port: d.port, position: d.position }; scheduleBots(); });
  let botsRaf = 0; const scheduleBots = () => { if (!botsRaf) botsRaf = requestAnimationFrame(() => { botsRaf = 0; renderBots(); }); };
  bb.on("log", addLog);
  bb.on("profiles", (d) => { st.profiles = d.profiles; st.currentProfile = d.current; renderProfile(); });
  bb.on("profile", (d) => { const p = st.profiles.find((x) => x.name === d.name); if (p) Object.assign(p, d); renderProfile(); });
  bb.on("versions.mc", (d) => { st.mcVersions = d.versions; $("#snapshots").checked = !!d.snapshots; });
  bb.on("versions.loader", (d) => { st.loaderVersions = d.versions || []; });
  bb.on("download.progress", renderDownload);
  bb.on("download.done", renderDownloadDone);
  bb.on("mods", (d) => { if (d.profile !== st.currentProfile) return; st.mods = d.mods; renderMods(); st.mods.forEach((m) => delete m.isNew); });
  bb.on("settings", (d) => { st.settings = d; renderSettings(); UI.toast("Réglages enregistrés.", "ok"); });
  bb.on("settings.javaPicked", (d) => { if (d.path) { form.elements.JavaOverride.value = d.path; form.elements.JavaOverride.dispatchEvent(new Event("input", { bubbles: true })); } });
  bb.on("preview", (d) => { st.previews.unshift(d); st.previews = st.previews.slice(0, 24); st.previewSel = 0; renderPreview(); });
  bb.on("status", (d) => { $("#st-msg").textContent = d.text; });
  bb.on("busy", (d) => { st.busy = !!d.busy; updateEnabled(); });
  bb.on("toast", (d) => UI.toast(d.text, d.level || "info"));
  bb.on("error", (d) => { UI.toast(d.message, "error", 5200); addLog({ tab: "", time: new Date().toTimeString().slice(0, 8), level: "error", text: `ERREUR${d.context ? ` (${d.context})` : ""} : ${d.message}` }); });
  bb.on("window.state", (d) => { const b = $("#btn-max"); b.setAttribute("aria-label", d.maximized ? "Restaurer" : "Agrandir"); $("use", b).setAttribute("href", d.maximized ? "#i-restore" : "#i-max"); });
  bb.on("confirm", async (d) => {
    const r = await confirmDlg(d.title, esc(d.message).replace(/\n/g, "<br>"), (d.buttons || [{ id: "ok", label: "OK" }]).map((b, i, a) => ({ ...b, kind: b.kind || (i === 0 && a.length > 1 ? "primary" : "") })).reverse());
    send("confirm.reply", { id: d.id, choice: r.choice });
  });

  // ============================================================ démarrage
  $("#demo-badge").hidden = bb.isHost;
  // Glisser la fenêtre : géré par WebView2 via app-region quand IsNonClientRegionSupportEnabled est actif ;
  // sinon l'hôte reçoit window.dragStart et lance le déplacement natif (voir BRIDGE.md).
  $(".titlebar").addEventListener("pointerdown", (e) => { if (e.button === 0 && e.detail === 1 && e.target.closest("[data-drag]") && !e.target.closest("button, nav")) send("window.dragStart"); });
  $(".titlebar").addEventListener("dblclick", (e) => { if (e.target.closest("[data-drag]") && !e.target.closest("button")) run("window.maximize"); });
  renderConsole(); renderPreview(); updateEnabled();
  window.__app = { st, run, activateTab, openConsole, render: () => { renderBots(); renderMods(); } };
  send("app.ready");
})();
