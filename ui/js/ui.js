/* BotBench — composants d'interface (menus, sélecteurs, combobox, dialogues, infobulles, toasts, séparateurs). */
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const icon = (n, cls = "i") => `<svg class="${cls}" aria-hidden="true"><use href="#i-${n}"/></svg>`;
  let uid = 0; const nextId = (p) => `${p}-${++uid}`;

  // ------------------------------------------------------------- infobulles
  const tip = $("#tip"); let tipTimer = 0, tipFor = null;
  function showTip(el) {
    const text = el.dataset.tip; if (!text) return;
    tip.textContent = text; tip.hidden = false; tipFor = el;
    const r = el.getBoundingClientRect(), t = tip.getBoundingClientRect();
    let x = Math.min(Math.max(8, r.left + r.width / 2 - t.width / 2), innerWidth - t.width - 8);
    let y = r.bottom + 8; if (y + t.height > innerHeight - 4) y = r.top - t.height - 8;
    tip.style.left = x + "px"; tip.style.top = y + "px";
  }
  function hideTip() { clearTimeout(tipTimer); tip.hidden = true; tipFor = null; }
  document.addEventListener("pointerover", (e) => {
    const el = e.target.closest("[data-tip]");
    if (el === tipFor) return; hideTip();
    if (el) tipTimer = setTimeout(() => showTip(el), 500);
  });
  document.addEventListener("focusin", (e) => { const el = e.target.closest("[data-tip]"); hideTip(); if (el && el.matches(":focus-visible")) tipTimer = setTimeout(() => showTip(el), 300); });
  document.addEventListener("pointerdown", hideTip, true);
  document.addEventListener("focusout", hideTip);
  document.addEventListener("keydown", (e) => { if (e.key === "Escape") hideTip(); }, true);

  // ------------------------------------------------------------- menus
  const layer = $("#menu-layer"); let openMenu = null;
  function closeMenu(restore = true) {
    if (!openMenu) return;
    const m = openMenu; openMenu = null; m.el.remove(); m.onClose?.();
    if (restore && m.returnFocus?.isConnected) m.returnFocus.focus({ preventScroll: true });
  }
  function openMenuAt(pos, items, opts = {}) {
    closeMenu(false);
    const el = document.createElement("div");
    el.className = "menu"; el.setAttribute("role", "menu"); el.id = nextId("menu");
    if (opts.label) el.setAttribute("aria-label", opts.label);
    el.innerHTML = items.map((it, i) => {
      if (it.sep) return '<div role="separator"></div>';
      const role = "checked" in it ? "menuitemcheckbox" : "menuitem";
      return `<button type="button" role="${role}" tabindex="-1" data-i="${i}" ${"checked" in it ? `aria-checked="${!!it.checked}"` : ""} ${it.disabled ? 'aria-disabled="true"' : ""} class="${it.danger ? "danger" : ""}">
        ${"checked" in it ? `<span class="mi-check">${it.checked ? icon("check") : ""}</span>` : icon(it.icon || "dots")}
        <span class="mi-l">${it.html || esc(it.label)}</span>${it.kbd ? `<kbd>${esc(it.kbd)}</kbd>` : ""}</button>`;
    }).join("");
    layer.append(el);
    const w = el.offsetWidth, h = el.offsetHeight;
    el.style.left = Math.max(4, Math.min(pos.x, innerWidth - w - 4)) + "px";
    el.style.top = Math.max(4, pos.y + h > innerHeight - 4 ? pos.y - h - (pos.h || 0) : pos.y) + "px";
    const btns = $$("[role^='menuitem']", el);
    const focusAt = (k) => { const b = btns[(k + btns.length) % btns.length]; b?.focus(); };
    openMenu = { el, onClose: opts.onClose, returnFocus: opts.returnFocus ?? document.activeElement };
    el.addEventListener("click", (e) => {
      const b = e.target.closest("[role^='menuitem']"); if (!b || b.getAttribute("aria-disabled") === "true") return;
      const it = items[+b.dataset.i]; closeMenu(); it.run?.();
    });
    el.addEventListener("pointermove", (e) => { const b = e.target.closest("[role^='menuitem']"); if (b && document.activeElement !== b) b.focus({ preventScroll: true }); });
    el.addEventListener("keydown", (e) => {
      const k = btns.indexOf(document.activeElement);
      if (e.key === "ArrowDown") { e.preventDefault(); focusAt(k + 1); }
      else if (e.key === "ArrowUp") { e.preventDefault(); focusAt(k - 1); }
      else if (e.key === "Home") { e.preventDefault(); focusAt(0); }
      else if (e.key === "End") { e.preventDefault(); focusAt(btns.length - 1); }
      else if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); closeMenu(); }
      else if (e.key === "Tab") { e.preventDefault(); closeMenu(); }
      else if ((e.key === "ArrowRight" || e.key === "ArrowLeft") && opts.onSide) { e.preventDefault(); opts.onSide(e.key === "ArrowRight" ? 1 : -1); }
      else if (e.key.length === 1 && /\S/.test(e.key)) {
        const start = k + 1, L = btns.length;
        for (let j = 0; j < L; j++) { const b = btns[(start + j) % L]; if (b.textContent.trim().toLowerCase().startsWith(e.key.toLowerCase())) { b.focus(); break; } }
      }
    });
    requestAnimationFrame(() => (opts.focusLast ? focusAt(btns.length - 1) : opts.focusFirst !== false && focusAt(0)));
    return el;
  }
  document.addEventListener("pointerdown", (e) => { if (openMenu && !openMenu.el.contains(e.target) && !e.target.closest(".mb-item")) closeMenu(false); }, true);
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && openMenu && !openMenu.el.contains(document.activeElement)) { e.preventDefault(); closeMenu(); } }, true);
  addEventListener("blur", () => closeMenu(false));
  addEventListener("resize", () => closeMenu(false));

  // ------------------------------------------------------------- barre de menus
  function menubar(root, defs) {
    root.innerHTML = defs.map((d, i) => `<button class="mb-item" role="menuitem" aria-haspopup="menu" aria-expanded="false" tabindex="${i ? -1 : 0}" data-m="${i}">${d.label.replace(/^(.)/, "<u>$1</u>")}</button>`).join("");
    const items = $$(".mb-item", root); let active = -1;
    const open = (i, focusFirst = true) => {
      active = (i + items.length) % items.length; const b = items[active];
      items.forEach((x) => x.setAttribute("aria-expanded", "false")); b.setAttribute("aria-expanded", "true");
      const r = b.getBoundingClientRect();
      const menu = openMenuAt({ x: r.left, y: r.bottom + 4 }, defs[active].items(), {
        label: defs[active].label, returnFocus: b, focusFirst,
        onClose: () => { b.setAttribute("aria-expanded", "false"); active = -1; },
        onSide: (d) => open(active + d)
      });
      menu.setAttribute("aria-labelledby", b.id || (b.id = nextId("mb")));
    };
    root.addEventListener("click", (e) => { const b = e.target.closest(".mb-item"); if (!b) return; const i = +b.dataset.m; if (active === i) closeMenu(); else open(i, e.detail === 0); });
    root.addEventListener("pointerover", (e) => { const b = e.target.closest(".mb-item"); if (b && active >= 0 && +b.dataset.m !== active) open(+b.dataset.m, false); });
    root.addEventListener("keydown", (e) => {
      const b = e.target.closest(".mb-item"); if (!b) return; const i = +b.dataset.m;
      const move = (d) => { items[i].tabIndex = -1; const n = items[(i + d + items.length) % items.length]; n.tabIndex = 0; n.focus(); };
      if (e.key === "ArrowRight") { e.preventDefault(); move(1); } else if (e.key === "ArrowLeft") { e.preventDefault(); move(-1); }
      else if (e.key === "ArrowDown" || e.key === "Enter" || e.key === " ") { e.preventDefault(); open(i); }
      else if (e.key === "ArrowUp") { e.preventDefault(); open(i); }
      else if (e.key === "Escape") { b.blur(); document.body.classList.remove("alt-keys"); }
    });
    // Alt / F10 : focus sur la barre de menus ; Alt+lettre : ouvre le menu
    let altAlone = false;
    document.addEventListener("keydown", (e) => {
      if (e.key === "Alt") { altAlone = true; document.body.classList.add("alt-keys"); return; }
      altAlone = false;
      if (e.altKey && !e.ctrlKey && e.key.length === 1) {
        const i = defs.findIndex((d) => d.label[0].toLowerCase() === e.key.toLowerCase());
        if (i >= 0) { e.preventDefault(); open(i); }
      }
      if (e.key === "F10" && !e.shiftKey) { e.preventDefault(); items[0].focus(); document.body.classList.add("alt-keys"); }
    });
    document.addEventListener("keyup", (e) => {
      if (e.key === "Alt") { e.preventDefault(); if (altAlone) { if (root.contains(document.activeElement)) document.activeElement.blur(); else items[0].focus(); } else document.body.classList.remove("alt-keys"); altAlone = false; }
    });
    document.addEventListener("pointerdown", () => document.body.classList.remove("alt-keys"));
    return { open };
  }

  // ------------------------------------------------------------- listbox commun
  function listKeys(e, lb, onPick, onClose) {
    const opts = $$("li[role='option']", lb); if (!opts.length && e.key !== "Escape") return false;
    let k = opts.findIndex((o) => o.classList.contains("active"));
    const setActive = (n) => { opts.forEach((o) => o.classList.remove("active")); const o = opts[(n + opts.length) % opts.length]; o.classList.add("active"); o.scrollIntoView({ block: "nearest" }); return o; };
    switch (e.key) {
      case "ArrowDown": e.preventDefault(); return setActive(k + 1);
      case "ArrowUp": e.preventDefault(); return setActive(k < 0 ? opts.length - 1 : k - 1);
      case "Home": e.preventDefault(); return setActive(0);
      case "End": e.preventDefault(); return setActive(opts.length - 1);
      case "Enter": if (k >= 0) { e.preventDefault(); onPick(opts[k]); return true; } return false;
      case "Escape": e.preventDefault(); e.stopPropagation(); onClose(); return true;
    }
    return false;
  }
  const optHtml = (o, sel, id) => `<li role="option" id="${id}" data-v="${esc(o.value)}" aria-selected="${sel}">${o.sub ? `<span class="opt-main">${esc(o.label)}<span>${esc(o.sub)}</span></span>` : esc(o.label)}${o.meta ? `<small>${esc(o.meta)}</small>` : ""}</li>`;

  // ------------------------------------------------------------- sélecteur (bouton + liste)
  function select(host, { onChange, up = false } = {}) {
    const lid = nextId("lb");
    host.innerHTML = `<button type="button" class="select-btn" aria-haspopup="listbox" aria-expanded="false" aria-controls="${lid}" ${host.dataset.labelledby ? `aria-labelledby="${host.dataset.labelledby} ${lid}-v"` : ""}><span class="sv" id="${lid}-v"></span>${icon("chevron")}</button><ul class="listbox" role="listbox" id="${lid}" tabindex="-1" hidden></ul>`;
    if (up) host.classList.add("up");
    const btn = host.firstElementChild, lb = host.lastElementChild, sv = btn.firstElementChild;
    let options = [], value = null;
    const render = () => {
      const cur = options.find((o) => o.value === value);
      sv.textContent = cur ? cur.label : "—";
      lb.innerHTML = options.map((o, i) => optHtml(o, o.value === value, `${lid}-${i}`)).join("") || '<li class="opt-empty">Aucun choix</li>';
    };
    const close = (focus = true) => { lb.hidden = true; btn.setAttribute("aria-expanded", "false"); if (focus) btn.focus(); };
    const open = () => {
      render(); lb.hidden = false; btn.setAttribute("aria-expanded", "true");
      const sel = $("li[aria-selected='true']", lb) || $("li[role='option']", lb); sel?.classList.add("active"); sel?.scrollIntoView({ block: "nearest" });
      lb.focus();
    };
    const pick = (li) => { const v = li.dataset.v; close(); if (v !== value) { value = v; render(); onChange?.(v); } };
    btn.addEventListener("click", () => (lb.hidden ? open() : close()));
    btn.addEventListener("keydown", (e) => { if (e.key === "ArrowDown" || e.key === "ArrowUp") { e.preventDefault(); open(); } });
    lb.addEventListener("keydown", (e) => { const r = listKeys(e, lb, pick, close); if (r && r.id) lb.setAttribute("aria-activedescendant", r.id); if (e.key === "Tab") close(false); });
    lb.addEventListener("click", (e) => { const li = e.target.closest("li[role='option']"); if (li) pick(li); });
    lb.addEventListener("focusout", (e) => { if (!host.contains(e.relatedTarget)) close(false); });
    return {
      set(opts, v) { options = opts; if (v !== undefined) value = v; if (!options.some((o) => o.value === value)) value = options[0]?.value ?? null; render(); },
      get value() { return value; },
      set disabled(d) { btn.disabled = d; },
      button: btn
    };
  }

  // ------------------------------------------------------------- combobox éditable
  function combo(input, { getOptions, onCommit, filter = true }) {
    const wrap = input.parentElement, lb = $(".listbox", wrap), toggle = $("[data-combo-toggle]", wrap);
    let typed = false;
    const render = () => {
      const q = input.value.trim().toLowerCase();
      const all = getOptions();
      const list = filter && typed && q ? all.filter((o) => (o.label + " " + (o.sub || "")).toLowerCase().includes(q)) : all;
      lb.innerHTML = list.map((o, i) => optHtml(o, o.value === input.value, `${lb.id}-${i}`)).join("") || '<li class="opt-empty">Aucune correspondance : la valeur saisie sera utilisée</li>';
    };
    const open = () => { render(); lb.hidden = false; input.setAttribute("aria-expanded", "true"); };
    const close = () => { lb.hidden = true; input.setAttribute("aria-expanded", "false"); input.removeAttribute("aria-activedescendant"); typed = false; };
    const commit = (v) => { input.value = v; close(); onCommit?.(v); };
    input.addEventListener("input", () => { typed = true; open(); });
    input.addEventListener("keydown", (e) => {
      if (lb.hidden && (e.key === "ArrowDown" || (e.altKey && e.key === "ArrowDown"))) { e.preventDefault(); open(); return; }
      if (lb.hidden) { if (e.key === "Enter") { e.preventDefault(); commit(input.value.trim()); } return; }
      const r = listKeys(e, lb, (li) => commit(li.dataset.v), close);
      if (r && r.id) input.setAttribute("aria-activedescendant", r.id);
      else if (e.key === "Enter") { e.preventDefault(); commit(input.value.trim()); }
    });
    input.addEventListener("blur", () => setTimeout(() => { if (!wrap.contains(document.activeElement)) { if (!lb.hidden) { close(); onCommit?.(input.value.trim()); } } }, 120));
    toggle?.addEventListener("pointerdown", (e) => { e.preventDefault(); input.focus(); lb.hidden ? open() : close(); });
    lb.addEventListener("pointerdown", (e) => { e.preventDefault(); const li = e.target.closest("li[role='option']"); if (li) commit(li.dataset.v); });
    return { open, close, refresh: () => !lb.hidden && render() };
  }

  // ------------------------------------------------------------- dialogues
  const dlg = $("#dlg"); let dlgResolve = null;
  function dialog({ title, desc = "", body = "", deco = "", buttons, init, validate, wide = false }) {
    if (dlg.open) dlg.close("replace");
    dlg.style.width = wide ? "min(560px, calc(100vw - 40px))" : "";
    dlg.innerHTML = `<form method="dialog" class="dlg-in" novalidate>
      ${deco ? `<img class="dlg-deco" src="assets/${deco}" alt="" aria-hidden="true">` : ""}
      <h2 id="dlg-title">${esc(title)}</h2>
      ${desc ? `<p class="dlg-desc" id="dlg-desc">${desc}</p>` : ""}
      ${body}
      <p class="f-err" id="dlg-err" role="alert" hidden></p>
      <div class="dlg-foot">${buttons.map((b) => `<button type="${b.submit ? "submit" : "button"}" value="${b.id}" data-id="${b.id}" class="btn ${b.kind || ""} ${b.left ? "left" : ""}">${esc(b.label)}</button>`).join("")}</div>
    </form>`;
    if (!desc) dlg.removeAttribute("aria-describedby"); else dlg.setAttribute("aria-describedby", "dlg-desc");
    const form = dlg.firstElementChild, err = $("#dlg-err", dlg);
    const values = () => Object.fromEntries([...new FormData(form)].map(([k, v]) => [k, typeof v === "string" ? v.trim() : v]));
    const showErr = (m, field) => {
      err.innerHTML = m ? icon("error") + esc(m) : ""; err.hidden = !m;
      $$("[aria-invalid]", form).forEach((x) => x.removeAttribute("aria-invalid"));
      if (m && field) { const f = form.elements[field]; f?.setAttribute("aria-invalid", "true"); f?.setAttribute("aria-describedby", "dlg-err"); }
    };
    return new Promise((resolve) => {
      dlgResolve = resolve;
      const finish = (choice) => { const r = dlgResolve; dlgResolve = null; dlg.close(); r?.({ choice, values: values() }); };
      form.addEventListener("click", (e) => {
        const b = e.target.closest("button[data-id]"); if (!b || b.type === "submit") return;
        finish(b.dataset.id);
      });
      form.addEventListener("submit", (e) => {
        e.preventDefault();
        const id = e.submitter?.dataset.id || buttons.find((b) => b.submit)?.id;
        const v = validate?.(values(), id);
        if (v) { showErr(v.message || v, v.field); (v.field && form.elements[v.field])?.focus(); return; }
        finish(id);
      });
      dlg.onclose = () => { if (dlgResolve) { const r = dlgResolve; dlgResolve = null; r({ choice: "cancel", values: values() }); } };
      init?.(form, { showErr, values });
      dlg.showModal();
      const first = $("input:not([type=hidden]), select, textarea", form) || $(".dlg-foot .btn.primary, .dlg-foot .btn", form);
      first?.focus(); if (first?.select) first.select();
    });
  }

  // ------------------------------------------------------------- toasts
  function toast(text, level = "ok", ms = 3600) {
    const t = document.createElement("div");
    t.className = `toast ${level}`; t.innerHTML = icon(level === "error" ? "error" : level === "warn" ? "warn" : level === "info" ? "info" : "check") + `<span>${esc(text)}</span>`;
    $("#toasts").append(t);
    setTimeout(() => { t.classList.add("out"); setTimeout(() => t.remove(), 300); }, ms);
  }

  // ------------------------------------------------------------- séparateurs
  function splitter(el, { axis, get, set, min, max, step = 2 }) {
    const upd = () => el.setAttribute("aria-valuenow", Math.round(get()));
    el.addEventListener("pointerdown", (e) => {
      e.preventDefault(); el.setPointerCapture(e.pointerId); el.classList.add("dragging");
      const move = (ev) => { set(Math.min(max(), Math.max(min(), axis === "x" ? ev.clientX : ev.clientY), ev)); upd(); };
      const up = () => { el.classList.remove("dragging"); el.removeEventListener("pointermove", move); el.removeEventListener("pointerup", up); };
      el.addEventListener("pointermove", move); el.addEventListener("pointerup", up);
    });
    el.addEventListener("keydown", (e) => {
      const d = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[e.key]; if (!d) return;
      e.preventDefault(); set(null, null, d * step * (e.shiftKey ? 5 : 1)); upd();
    });
    upd();
    return { update: upd };
  }

  window.UI = { $, $$, esc, icon, menu: { open: openMenuAt, close: closeMenu, get isOpen() { return !!openMenu; } }, menubar, select, combo, dialog, toast, splitter };
})();
