/* BotBench — icônes originales (24×24, trait). Injectées en sprite pour <svg><use href="#i-…"></svg>. */
(() => {
  const I = {
    ping: '<path d="M4 18a11 11 0 0 1 16 0"/><path d="M7.5 14.5a6.5 6.5 0 0 1 9 0"/><circle cx="12" cy="18.5" r="1.4" fill="currentColor"/><path d="M12 4v4"/>',
    detect: '<path d="M12 3 19 7v8l-7 4-7-4V7z"/><path d="M5 7l7 4 7-4M12 11v8"/><circle cx="17.5" cy="17.5" r="3"/><path d="m20 20 2 2"/>',
    save: '<path d="M6 3h12v18l-6-4-6 4z"/><path d="M9.5 9.5 11.5 11.5 15 8"/>',
    unsave: '<path d="M6 3h12v18l-6-4-6 4z"/><path d="M9 9.5h6"/>',
    play: '<path d="M7 4.5v15l12.5-7.5z" fill="currentColor" stroke-linejoin="round"/>',
    playAll: '<path d="M4 5v14l9-7z" fill="currentColor"/><path d="M12 5v14l9-7z" fill="currentColor"/>',
    stop: '<rect x="6" y="6" width="12" height="12" rx="2" fill="currentColor"/>',
    stopAll: '<rect x="3.5" y="7" width="9" height="10" rx="1.6" fill="currentColor"/><rect x="11.5" y="7" width="9" height="10" rx="1.6"/>',
    checkAll: '<rect x="3.5" y="3.5" width="17" height="17" rx="3"/><path d="m8 12.5 3 3 5.5-6.5"/>',
    botAdd: '<rect x="4" y="6" width="12" height="10" rx="2"/><path d="M7 10h1M12 10h1M10 3v3M7 19h6"/><path d="M19 13v6M16 16h6"/>',
    batch: '<rect x="7" y="3" width="13" height="10" rx="2"/><path d="M4 7v9a2 2 0 0 0 2 2h10"/><path d="M10.5 8h.5M15.5 8h.5"/><path d="M4 21h9"/>',
    edit: '<path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z"/><path d="m13.5 6.5 4 4"/>',
    trash: '<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/><path d="M10 11v5M14 11v5"/>',
    folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    cube: '<path d="M12 3 20 7.5v9L12 21l-8-4.5v-9z"/><path d="M4 7.5 12 12l8-4.5M12 12v9"/>',
    download: '<path d="M12 4v11M7 10.5l5 5 5-5"/><path d="M4 19h16"/>',
    jarAdd: '<path d="M8 3h6v3l2 2v11a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V8l2-2z"/><path d="M6 11h10"/><path d="M19 4v6M16 7h6"/>',
    serverCopy: '<rect x="3" y="4" width="11" height="6" rx="1.5"/><rect x="3" y="12" width="11" height="6" rx="1.5"/><path d="M6 7h.5M6 15h.5"/><path d="M16 11h5M18.5 8.5 21 11l-2.5 2.5"/>',
    refresh: '<path d="M20 12a8 8 0 1 1-2.3-5.6"/><path d="M20 4v4.5h-4.5"/>',
    gear: '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M4.2 7l2.6 1.5M17.2 15.5l2.6 1.5M4.2 17l2.6-1.5M17.2 8.5 19.8 7"/><circle cx="12" cy="12" r="6.5"/>',
    image: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="m3 16 5-5 4 4 3-3 6 6"/><circle cx="16" cy="9" r="1.5"/>',
    chat: '<path d="M4 5h16v11H9l-5 4z"/><path d="M8 9.5h8M8 12.5h5"/>',
    terminal: '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="m7 9 3 3-3 3M12 15h5"/>',
    pulse: '<path d="M3 12h4l2-5 4 10 2-5h6"/>',
    camera: '<path d="M4 8h3l2-3h6l2 3h3v11H4z"/><circle cx="12" cy="13" r="3.5"/>',
    forward: '<path d="M4 12h13M12 6l6 6-6 6"/><path d="M21 5v14"/>',
    jump: '<path d="M12 16V4M7 9l5-5 5 5"/><path d="M5 20h14"/>',
    closeScreen: '<rect x="3" y="4" width="18" height="15" rx="2"/><path d="M3 8h18M9.5 11.5l5 5M14.5 11.5l-5 5"/>',
    plug: '<path d="M9 3v5M15 3v5M7 8h10v3a5 5 0 0 1-10 0z"/><path d="M12 16v5"/><path d="M3 3l18 18"/>',
    copy: '<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V5a1 1 0 0 0-1-1H5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h3"/>',
    eraser: '<path d="m4 15 9-9 7 7-6 6H8z"/><path d="m9 10 7 7M14 19h6"/>',
    min: '<path d="M6 12h12"/>',
    max: '<rect x="6" y="6" width="12" height="12" rx="1.5"/>',
    restore: '<rect x="5" y="8" width="11" height="11" rx="1.5"/><path d="M8 5h10a1 1 0 0 1 1 1v10"/>',
    close: '<path d="m6 6 12 12M18 6 6 18"/>',
    chevron: '<path d="m7 10 5 5 5-5"/>',
    search: '<circle cx="11" cy="11" r="6"/><path d="m20 20-4.5-4.5"/>',
    link: '<path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>',
    cup: '<path d="M5 9h11v5a5 5 0 0 1-5 5h-1a5 5 0 0 1-5-5z"/><path d="M16 10.5h1.5a2.5 2.5 0 0 1 0 5H16"/><path d="M9 3c-1 1.5 1 2 0 3.5M12.5 3c-1 1.5 1 2 0 3.5"/>',
    chip: '<rect x="6" y="6" width="12" height="12" rx="2"/><path d="M9 2.5v3.5M15 2.5v3.5M9 18v3.5M15 18v3.5M2.5 9H6M2.5 15H6M18 9h3.5M18 15h3.5"/>',
    monitor: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
    timer: '<circle cx="12" cy="13" r="7.5"/><path d="M12 9v4l2.5 2.5M9.5 2.5h5"/>',
    eyeOff: '<path d="M3 12s3.5-6 9-6c1.6 0 3 .5 4.2 1.2M21 12s-3.5 6-9 6c-1.6 0-3-.5-4.2-1.2"/><path d="M4 4l16 16"/><path d="M9.9 10a3 3 0 0 0 4.1 4.1"/>',
    warn: '<path d="M12 4 2.5 20h19z"/><path d="M12 10v4.5"/><circle cx="12" cy="17.2" r=".9" fill="currentColor"/>',
    error: '<circle cx="12" cy="12" r="9"/><path d="m9 9 6 6M15 9l-6 6"/>',
    check: '<path d="m5 12.5 4.5 4.5L19 7.5"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    keyboard: '<rect x="2.5" y="6" width="19" height="12" rx="2"/><path d="M6 10h1M9.5 10h1M13 10h1M16.5 10h1M7 14h10"/>',
    help: '<circle cx="12" cy="12" r="9"/><path d="M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.7.3-1 .9-1 1.7"/><circle cx="12" cy="16.8" r=".9" fill="currentColor"/>',
    info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5.5"/><circle cx="12" cy="7.8" r=".9" fill="currentColor"/>',
    layers: '<path d="m12 3 9 5-9 5-9-5z"/><path d="m3 13 9 5 9-5"/>',
    pin: '<path d="M12 21s-6.5-6-6.5-11a6.5 6.5 0 0 1 13 0c0 5-6.5 11-6.5 11z"/><circle cx="12" cy="10" r="2.3"/>',
    follow: '<path d="M12 4v13M6.5 11.5 12 17l5.5-5.5"/><path d="M5 20.5h14"/>',
    filter: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8z"/>',
    upload: '<path d="M12 16V5M7 9.5l5-5 5 5"/><path d="M4 19h16"/>',
    dots: '<circle cx="6" cy="12" r="1.3" fill="currentColor"/><circle cx="12" cy="12" r="1.3" fill="currentColor"/><circle cx="18" cy="12" r="1.3" fill="currentColor"/>',
    fabric: '<path d="M5 15 15 5l4 4L9 19z"/><path d="m8 12 4 4M11 9l4 4"/>',
    neoforge: '<path d="M4 9h12l4-3v5l-4 2H9l-1 3h6v3H6v-3l1-3H4z"/>',
    forge: '<path d="M3 8h13l5-2v4l-5 2h-3v3l2 2v2H7v-2l2-2v-3H6a3 3 0 0 1-3-3z"/>',
    vanilla: '<path d="M12 3 19.5 7.5v9L12 21l-7.5-4.5v-9z"/>'
  };
  const ns = 'http://www.w3.org/2000/svg';
  const sprite = document.createElementNS(ns, 'svg');
  sprite.setAttribute('aria-hidden', 'true');
  sprite.style.cssText = 'position:absolute;width:0;height:0;overflow:hidden';
  sprite.innerHTML = Object.entries(I).map(([k, v]) =>
    `<symbol id="i-${k}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${v}</symbol>`).join('');
  document.body.prepend(sprite);
  window.BB_ICONS = Object.keys(I);
})();
