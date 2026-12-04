import re,json,time,subprocess
OUT=__import__("os").path.normpath(__import__("os").path.join(__import__("os").path.dirname(__file__), "..")); UI=__import__("os").path.normpath(__import__("os").path.join(OUT, "..", "ui"))
FONT=f'''@font-face{{font-family:"Bricolage Grotesque";src:url("file://{UI}/fonts/BricolageGrotesque-var.woff2") format("woff2");font-weight:200 800;font-stretch:75% 100%}}
@font-face{{font-family:"JetBrains Mono";src:url("file://{UI}/fonts/JetBrainsMono-var.woff2") format("woff2");font-weight:100 800}}'''
full=f"{OUT}/logo-full.svg"; mark=f"{OUT}/logo-mark.svg"; small=f"{OUT}/logo-mark-small.svg"; mono=f"{OUT}/logo-mono.svg"; fullmono=f"{OUT}/logo-full-mono.svg"
def a(n): return f"file://{UI}/assets/{n}.svg"
# ---- banner ----
def floor():
    # isometric floor lines (2:1) across bottom
    s=""
    W,H=1280,640; dx,dy=64,32
    for i in range(-20,40):
        x0=i*dx; s+=f'<line x1="{x0}" y1="{H-230}" x2="{x0+ 230*2}" y2="{H}" />'
        s+=f'<line x1="{x0}" y1="{H}" x2="{x0+230*2}" y2="{H-230}" />' if False else ''
    for i in range(-20,40):
        x0=i*dx; s+=f'<line x1="{x0+460}" y1="{H-230}" x2="{x0}" y2="{H}" />'
    return s
banner=f'''<html><head><meta charset="utf-8"><style>{FONT}
*{{box-sizing:border-box}}body{{margin:0;width:1280px;height:640px;overflow:hidden;background:#0B0705;position:relative;font-family:"Bricolage Grotesque",sans-serif;color:#FFF2DF}}
.glow{{position:absolute;inset:0;background:radial-gradient(900px 420px at 18% 108%,rgba(255,122,51,.30),transparent 60%),radial-gradient(700px 360px at 92% -10%,rgba(255,122,51,.10),transparent 60%)}}
svg.fl{{position:absolute;left:0;bottom:0;width:1280px;height:230px;stroke:rgba(255,242,223,.07);stroke-width:1;-webkit-mask-image:linear-gradient(to top,#000,transparent);mask-image:linear-gradient(to top,#000,transparent)}}
.logo{{position:absolute;left:78px;top:196px;width:780px}}
.tag{{position:absolute;left:92px;top:400px;font-size:35px;line-height:1.25;font-weight:500;color:rgba(255,242,223,.86);letter-spacing:-.005em;width:760px}}
.chips{{position:absolute;left:92px;top:520px;display:flex;gap:12px;font:600 18px "JetBrains Mono",monospace}}
.chips span{{border:1.5px solid rgba(255,242,223,.28);border-radius:8px;padding:7px 14px;color:#FFF2DF}}
.chips span:first-child{{border-color:#FF7A33;color:#FF9A5C}}
.d{{position:absolute}}
</style></head><body><div class="glow"></div><svg class="fl" viewBox="0 0 1280 230">{floor()}</svg>
<img class="d" src="{a('block-cream')}" style="right:318px;bottom:-34px;width:168px;transform:rotate(0)">
<img class="d" src="{a('crate')}" style="right:-30px;bottom:-26px;width:300px">
<img class="d" src="{a('block-ember')}" style="right:176px;bottom:76px;width:120px">
<img class="d" src="{a('bot-sit')}" style="right:92px;top:46px;width:0">
<img class="d" src="{mark}" style="right:34px;top:34px;width:360px;filter:drop-shadow(0 30px 40px rgba(0,0,0,.6))">
<img class="logo" src="{OUT}/logo-wordmark.svg"><div class="tag">Bots de test Minecraft hors ligne, pour essayer vos mods sur un serveur.</div>
<div class="chips"><span>Fabric</span><span>NeoForge</span><span>Forge</span><span>Windows</span></div></body></html>'''
open("banner.html","w").write(banner)
# ---- readme logo (dark plate so it works on light & dark GitHub) ----
readme=f'''<html><head><meta charset="utf-8"><style>
body{{margin:0;width:800px;height:240px;background:transparent}}
.p{{width:800px;height:240px;border-radius:28px;background:#0B0705;box-shadow:inset 0 0 0 1.5px rgba(255,242,223,.14);position:relative;overflow:hidden}}
.p:before{{content:"";position:absolute;inset:0;background:radial-gradient(520px 200px at 12% 110%,rgba(255,122,51,.22),transparent 65%)}}
img{{position:absolute;left:44px;top:40px;width:712px}}
</style></head><body><div class="p"><img src="{full}"></div></body></html>'''
open("readme.html","w").write(readme)
# ---- board ----
sizes=[16,24,32,48,64,128,256]
def sz(bg,fg,label_col):
    s=""
    for n in sizes:
        src=small if n<=32 else mark
        s+=f'<figure><div class="t" style="width:{max(n,16)}px;height:{max(n,16)}px"><img src="{src}" width={n} height={n}></div><figcaption style="color:{label_col}">{n}</figcaption></figure>'
    return s
board=f'''<html><head><meta charset="utf-8"><style>{FONT}
*{{box-sizing:border-box}}body{{margin:0;width:1800px;height:1320px;background:#0B0705;font-family:"Bricolage Grotesque",sans-serif;color:#FFF2DF;position:relative;overflow:hidden}}
h1{{position:absolute;left:64px;top:44px;margin:0;font-size:40px;font-weight:700;letter-spacing:-.01em}}
.sub{{position:absolute;left:64px;top:98px;font-size:20px;color:#A89A89}}
.card{{position:absolute;border-radius:20px;overflow:hidden;border:1.5px solid rgba(255,242,223,.14)}}
.lab{{position:absolute;left:24px;top:18px;font:600 14px "JetBrains Mono",monospace;letter-spacing:.08em;text-transform:uppercase;color:#A89A89}}
.lab.l{{color:#6B5A48}}
figure{{margin:0;display:flex;flex-direction:column;align-items:center;gap:12px}}figcaption{{font:500 14px "JetBrains Mono",monospace}}
.row{{position:absolute;left:28px;right:28px;bottom:34px;display:flex;align-items:flex-end;justify-content:space-between}}
.sw{{display:flex;gap:14px;position:absolute;left:64px;bottom:44px}}
.sw div{{width:150px;height:84px;border-radius:12px;padding:10px 12px;font:600 14px "JetBrains Mono",monospace;display:flex;flex-direction:column;justify-content:flex-end;gap:2px;border:1.5px solid rgba(255,242,223,.16)}}
.sw small{{font-weight:400;opacity:.8}}
</style></head><body>
<h1>BotBench — logo</h1><div class="sub">Tête-bloc sur l’établi : un bot-cube à visière braise, posé sur un banc de voxels. Version simplifiée pour 16 à 32 px.</div>
<div class="card" style="left:64px;top:150px;width:700px;height:760px;background:radial-gradient(420px 320px at 50% 60%,rgba(255,122,51,.16),transparent 70%),#120C09"><div class="lab">Symbole</div><img src="{mark}" style="position:absolute;left:70px;top:110px;width:560px"></div>
<div class="card" style="left:788px;top:150px;width:948px;height:370px;background:#18110D"><div class="lab">Tailles réelles — fond sombre</div><div class="row">{sz('#18110D','',"#A89A89")}</div></div>
<div class="card" style="left:788px;top:540px;width:948px;height:370px;background:#FBF6EE;border-color:#D9CCBB"><div class="lab l">Tailles réelles — fond clair</div><div class="row">{sz('#FBF6EE','',"#6B5A48")}</div></div>
<div class="card" style="left:64px;top:934px;width:560px;height:240px;background:#0B0705;display:flex;align-items:center;justify-content:center"><div class="lab">Mono crème</div><img src="{mono}" height=170 style="margin-top:20px"><img src="{OUT}/work/mono-small.svg" height=100 style="margin:20px 0 0 30px"></div>
<div class="card" style="left:648px;top:934px;width:1088px;height:240px;background:#120C09;display:flex;align-items:center;justify-content:center"><div class="lab">Logo complet</div><img src="{full}" height=150 style="margin-top:18px"></div>
<div class="card" style="left:64px;top:1198px;width:560px;height:96px;background:#EDE3D3;border-color:#D9CCBB;display:flex;align-items:center;justify-content:center"><div class="lab l" style="top:10px">Fond clair : plaque charbon</div><div style="background:#0B0705;border-radius:12px;padding:8px 18px;margin-top:24px"><img src="{full}" height=40></div></div>
<div class="sw" style="left:648px;bottom:30px"><div style="background:#0B0705;color:#FFF2DF">Charbon<small>#0B0705</small></div><div style="background:#FFF2DF;color:#0B0705">Crème<small>#FFF2DF</small></div><div style="background:#FF7A33;color:#1F0E04">Braise<small>#FF7A33</small></div><div style="background:#D9BE97;color:#0B0705">Sable<small>#D9BE97</small></div><div style="background:#A68866;color:#0B0705">Bois<small>#A68866</small></div><div style="background:#7A5F45;color:#FFF2DF">Écorce<small>#7A5F45</small></div></div>
</body></html>'''
open("board.html","w").write(board)
t=int(time.time())
json.dump([{"src":"banner.html","out":f"{OUT}/banner-github.png","w":1280,"h":640,"transparent":False},
 {"src":"readme.html","out":f"{OUT}/logo-readme.png","w":800,"h":240,"transparent":True},
 {"src":"board.html","out":f"{OUT}/board.png","w":1800,"h":1320,"transparent":False}],open("jobs_pages.json","w"))
