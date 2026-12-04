// usage: node render.mjs jobs.json   jobs: [{src:"file.svg|file.html", out:"x.png", w, h, transparent:true}]
import { chromium } from 'playwright';
import fs from 'fs'; import path from 'path';
const jobs = JSON.parse(fs.readFileSync(process.argv[2],'utf8'));
const b = await chromium.launch(); const ctx = await b.newContext({deviceScaleFactor:+(process.argv[3]||1)});
const p = await ctx.newPage();
for (const j of jobs) {
  await p.setViewportSize({width:j.w,height:j.h});
  const abs = path.resolve(j.src);
  if (j.src.endsWith('.svg')) {
    const svg = fs.readFileSync(abs,'utf8');
    await p.setContent(`<html><body style="margin:0;background:${j.bg||'transparent'}"><img id=i style="display:block;width:${j.w}px;height:${j.h}px" src="data:image/svg+xml;base64,${Buffer.from(svg).toString('base64')}"></body></html>`);
    await p.waitForFunction(()=>document.getElementById('i').complete);
  } else { await p.goto('file://'+abs); await p.evaluate(()=>document.fonts.ready); await p.waitForTimeout(150); }
  await p.screenshot({path:j.out, omitBackground: j.transparent!==false && j.src.endsWith('.svg') || !!j.transparent});
}
await b.close();
