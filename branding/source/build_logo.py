import math, io, os
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
import uharfbuzz as hb
from shapely.geometry import Polygon, box, MultiPolygon
from shapely.ops import unary_union
COAL="#0B0705";CREAM="#FFF2DF";EMBER="#FF7A33";TAN="#D9BE97";BROWN="#A68866";SLABTOP="#EAD3B2";SLABR="#7A5F45"
OUT=__import__("os").path.normpath(__import__("os").path.join(__import__("os").path.dirname(__file__), "..")); K=0.8660254
def f(v): 
    s=f"{v:.2f}".rstrip('0').rstrip('.'); return "0" if s in("-0","") else s
def P(pts): return " ".join(f"{f(x)},{f(y)}" for x,y in pts)
def poly(pts,fill,extra=""): return f'<polygon points="{P(pts)}" fill="{fill}"{extra}/>'
def rect(x,y,w,h,fill): return f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" fill="{fill}"/>'
def iso(cx,cy,R):
    h=R/2;k=R*K
    return dict(T=(cx,cy-R),UR=(cx+k,cy-h),LR=(cx+k,cy+h),B=(cx,cy+R),LL=(cx-k,cy+h),UL=(cx-k,cy-h),C=(cx,cy))
def eyep(O,U,V,u0,u1,v0,v1):
    pt=lambda u,v:(O[0]+U[0]*u+V[0]*v,O[1]+U[1]*u+V[1]*v)
    return [pt(u0,v0),pt(u1,v0),pt(u1,v1),pt(u0,v1)]
def cube_faces(c,R,eye):
    UL,C,UR=c['UL'],c['C'],c['UR']
    return ([c['T'],UR,C,UL],[UL,C,c['B'],c['LL']],[C,UR,c['LR'],c['B']],
            eyep(UL,(C[0]-UL[0],C[1]-UL[1]),(0,R),*eye[0]),eyep(C,(UR[0]-C[0],UR[1]-C[1]),(0,R),*eye[1]))
def svg(body,title,vb="0 0 256 256"):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{vb}" role="img" aria-labelledby="t"><title id="t">{title}</title>{body}</svg>\n'

# ---------------- geometry ----------------
M=dict(R=70,SR=108,th=20,sy=159,stalk=10,tip=18,rise=30,eye=[(.18,.80,.36,.72),(.20,.82,.36,.72)])
S=dict(R=104,cy=128,stalk=20,tip=38,rise=14,eye=[(.10,.88,.30,.76),(.12,.90,.30,.76)])
def main_parts():
    R=M['R'];sy=M['sy'];SR=M['SR'];th=M['th'];k=SR*K;h=SR/2
    slab=dict(top=[(128,sy-h),(128+k,sy),(128,sy+h),(128-k,sy)],
              left=[(128-k,sy),(128,sy+h),(128,sy+h+th),(128-k,sy+th)],
              right=[(128,sy+h),(128+k,sy),(128+k,sy+th),(128,sy+h+th)])
    slab['hull']=[(128,sy-h),(128+k,sy),(128+k,sy+th),(128,sy+h+th),(128-k,sy+th),(128-k,sy)]
    cy=sy-R/2-2; c=iso(128,cy,R); top,left,right,e1,e2=cube_faces(c,R,M['eye'])
    ty=c['T'][1]; tipy=ty-M['rise']; base=cy-R/2
    stalk=[(128-M['stalk']/2,tipy+M['tip']/2),(128+M['stalk']/2,tipy+M['tip']/2),(128+M['stalk']/2,base),(128-M['stalk']/2,base)]
    tip=[(128-M['tip']/2,tipy),(128+M['tip']/2,tipy),(128+M['tip']/2,tipy+M['tip']),(128-M['tip']/2,tipy+M['tip'])]
    hexa=[c[x] for x in("T","UR","LR","B","LL","UL")]
    return dict(slab=slab,top=top,left=left,right=right,e1=e1,e2=e2,stalk=stalk,tip=tip,hexa=hexa)
def small_parts():
    R=S['R'];c=iso(128,S['cy'],R);top,left,right,e1,e2=cube_faces(c,R,S['eye'])
    ty=c['T'][1];base=S['cy']-R/2;tipy=ty-S['rise']-S['tip']/2
    # tip centred above, stalk from tip to top-face centre
    tipy=max(10,ty-S['tip']-S['rise']+14)
    stalk=[(128-S['stalk']/2,tipy+S['tip']/2),(128+S['stalk']/2,tipy+S['tip']/2),(128+S['stalk']/2,base),(128-S['stalk']/2,base)]
    tip=[(128-S['tip']/2,tipy),(128+S['tip']/2,tipy),(128+S['tip']/2,tipy+S['tip']),(128-S['tip']/2,tipy+S['tip'])]
    return dict(top=top,left=left,right=right,e1=e1,e2=e2,stalk=stalk,tip=tip,hexa=[c[x] for x in("T","UR","LR","B","LL","UL")])
OL=' stroke="%s" stroke-width="%s" stroke-linejoin="round"'
def color_mark(title="BotBench"):
    p=main_parts();sl=p['slab']
    s=poly(sl['hull'],COAL,OL%(COAL,10))+poly(sl['top'],SLABTOP)+poly(sl['left'],BROWN)+poly(sl['right'],SLABR)
    s+=poly(p['hexa'],COAL,OL%(COAL,10))+poly(p['top'],CREAM)+poly(p['left'],TAN)+poly(p['right'],BROWN)+poly(p['e1'],EMBER)+poly(p['e2'],EMBER)
    st,ti=p['stalk'],p['tip']
    s+=poly(st,COAL,OL%(COAL,4))+poly(st,TAN)+poly(ti,COAL,OL%(COAL,4))+poly(ti,EMBER)
    return s
def small_mark():
    p=small_parts()
    s=poly(p['hexa'],COAL,OL%(COAL,12))
    s+=poly(p['top'],CREAM)+poly(p['left'],TAN)+poly(p['right'],BROWN)+poly(p['e1'],EMBER)+poly(p['e2'],EMBER)
    return s
def mono_paths(parts_order,g=5.0,holes=None):
    """parts_order: list of (name,pts) bottom→top. returns list of shapely geoms with gaps"""
    holes=holes or {}
    polys=[(n,Polygon(pts)) for n,pts in parts_order]
    res=[]
    for i,(n,pg) in enumerate(polys):
        g_i=pg
        above=[q.buffer(g,join_style=2) for _,q in polys[i+1:]]
        if above: g_i=g_i.difference(unary_union(above))
        for hpts in holes.get(n,[]): g_i=g_i.difference(Polygon(hpts))
        res.append(g_i)
    return res
def geom_path(g):
    ds=[]
    geoms=g.geoms if isinstance(g,MultiPolygon) else [g]
    for gg in geoms:
        if gg.is_empty or gg.area<1: continue
        for ring in [gg.exterior]+list(gg.interiors):
            pts=list(ring.coords)[:-1]
            ds.append("M"+" L".join(f"{f(x)} {f(y)}" for x,y in pts)+"Z")
    return " ".join(ds)
def mono_mark(color=CREAM,small=False):
    if small: p=small_parts(); order=[("top",p['top']),("left",p['left']),("right",p['right'])]; g=5.5
    else:
        p=main_parts();sl=p['slab']
        order=[("st",sl['top']),("sl",sl['left']),("sr",sl['right']),("top",p['top']),("left",p['left']),("right",p['right']),("stalk",p['stalk']),("tip",p['tip'])]; g=5
    geoms=mono_paths(order,g,holes={"left":[p['e1']],"right":[p['e2']]})
    d=" ".join(geom_path(x) for x in geoms)
    return f'<path fill="{color}" fill-rule="evenodd" d="{d}"/>'

# ---------------- wordmark ----------------
def wordmark(text="BotBench",wght=700,tracking=0):
    tt=TTFont(__import__('os').path.join(OUT, '..', 'ui', 'fonts', 'BricolageGrotesque-var.woff2'))
    inst=instantiateVariableFont(tt,{"wght":wght,"opsz":96,"wdth":100},inplace=False)
    inst.flavor=None; buf=io.BytesIO(); inst.save(buf); data=buf.getvalue()
    face=hb.Face(data); font=hb.Font(face); b=hb.Buffer(); b.add_str(text); b.guess_segment_properties()
    hb.shape(font,b,{"kern":True,"liga":False})
    gs=inst.getGlyphSet(); order=inst.getGlyphOrder()
    x=0; items=[]
    for info,pos in zip(b.glyph_infos,b.glyph_positions):
        name=order[info.codepoint]; items.append((name,x+pos.x_offset)); x+=pos.x_advance+tracking
    return inst,gs,items,x-tracking
def word_svg_parts(scale,x0,baseline,split=3):
    inst,gs,items,width=wordmark()
    parts=[[],[]]
    for i,(name,gx) in enumerate(items):
        pen=SVGPathPen(gs,ntos=lambda v:f(v))
        tp=TransformPen(pen,(scale,0,0,-scale,x0+gx*scale,baseline))
        gs[name].draw(tp); parts[0 if i<split else 1].append(pen.getCommands())
    cap=inst['OS/2'].sCapHeight*scale
    return " ".join(parts[0])," ".join(parts[1]),width*scale,cap

def full_svg(two_tone=True,mono=False):
    sc=0.205
    # symbol on 256 box, then wordmark
    gap=24
    cap=700*sc
    mid=150   # optical middle of symbol body
    baseline=mid+cap/2
    a,b,w,cap=word_svg_parts(sc,256+gap,baseline)
    W=256+gap+w+8
    if mono:
        sym=mono_mark(); col=CREAM
        body=sym+f'<path fill="{col}" d="{a} {b}"/>'
    else:
        body=color_mark()+f'<path fill="{CREAM}" d="{a}"/><path fill="{EMBER if two_tone else CREAM}" d="{b}"/>'
    return svg(body,"BotBench",f"0 0 {f(W)} 256"),W

if __name__=="__main__":
    os.makedirs(OUT,exist_ok=True)
    open(f"{OUT}/logo-mark.svg","w").write(svg(color_mark(),"BotBench"))
    open(f"{OUT}/logo-mark-small.svg","w").write(svg(small_mark(),"BotBench"))
    open(f"{OUT}/logo-mono.svg","w").write(svg(mono_mark(),"BotBench"))
    open("mono-small.svg","w").write(svg(mono_mark(small=True),"BotBench"))
    s,W=full_svg(); open(f"{OUT}/logo-full.svg","w").write(s); print("full W",W)
    a,b,w,cap=word_svg_parts(0.205,4,160)
    open(f"{OUT}/logo-wordmark.svg","w").write(svg(f'<path fill="{CREAM}" d="{a}"/><path fill="{EMBER}" d="{b}"/>',"BotBench",f"0 0 {f(w+8)} 180"))
    s,W=full_svg(mono=True); open(f"{OUT}/logo-full-mono.svg","w").write(s)
