import math
COAL="#0B0705";CREAM="#FFF2DF";EMBER="#FF7A33";TAN="#D9BE97";BROWN="#A68866"
def P(pts): return " ".join(f"{x:.2f},{y:.2f}" for x,y in pts)
def svg(body,title): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" role="img"><title>{title}</title>{body}</svg>\n'

# ---- A : tête-bloc (cube iso + antenne + visière) ----
def cubeA(cx=128,cy=156,R=82, antenna=True):
    h=R/2
    T=(cx,cy-R); UR=(cx+R*0.866,cy-h); LR=(cx+R*0.866,cy+h); B=(cx,cy+R); LL=(cx-R*0.866,cy+h); UL=(cx-R*0.866,cy-h); C=(cx,cy)
    top=[T,UR,C,UL]; left=[UL,C,B,LL]; right=[C,UR,LR,B]
    s=f'<polygon points="{P([T,UR,LR,B,LL,UL])}" fill="{COAL}" stroke="{COAL}" stroke-width="10" stroke-linejoin="round"/>'
    s+=f'<polygon points="{P(top)}" fill="{CREAM}"/><polygon points="{P(left)}" fill="{TAN}"/><polygon points="{P(right)}" fill="{BROWN}"/>'
    # visor eyes : parallelograms on left/right faces
    def eye(face,u0,u1,v0,v1):
        # face param: origin O, u along horizontal edge, v down
        O,U,V=face
        pt=lambda u,v:(O[0]+U[0]*u+V[0]*v,O[1]+U[1]*u+V[1]*v)
        return [pt(u0,v0),pt(u1,v0),pt(u1,v1),pt(u0,v1)]
    # left face: O=UL, u→C (right-down), v→down by R
    L=(UL,(C[0]-UL[0],C[1]-UL[1]),(0,R))
    Rf=(C,(UR[0]-C[0],UR[1]-C[1]),(0,R))
    s+=f'<polygon points="{P(eye(L,0.20,0.78,0.40,0.72))}" fill="{EMBER}"/>'
    s+=f'<polygon points="{P(eye(Rf,0.22,0.80,0.40,0.72))}" fill="{EMBER}"/>'
    if antenna:
        s=f'<rect x="{cx-5}" y="22" width="10" height="{cy-R+h-22}" fill="{TAN}" stroke="{COAL}" stroke-width="0"/>'+s
        s=f'<rect x="{cx-9}" y="16" width="18" height="18" fill="{EMBER}"/>'+s
    return s
A=svg(cubeA(),"BotBench concept A")
open("a.svg","w").write(A)
# ---- B : bot sur l'établi (pixel, 16 grid) ----
def rect(c,r,w,h,f): return f'<rect x="{c*16}" y="{r*16}" width="{w*16}" height="{h*16}" fill="{f}"/>'
b=rect(7,0,2,1,EMBER)+rect(7,1,2,1,TAN)
b+=rect(1,4,2,3,TAN)+rect(13,4,2,3,TAN)+rect(3,2,10,7,CREAM)
b+=rect(5,4,2,2,EMBER)+rect(9,4,2,2,EMBER)+rect(6,7,4,1,COAL)
b+=rect(0,10,16,2,TAN)+rect(0,10,16,1,CREAM)+rect(1,12,2,4,BROWN)+rect(13,12,2,4,BROWN)
B=svg(b,"BotBench concept B"); open("b.svg","w").write(B)
# ---- C : B voxel ----
rows=["1111.","1...1","1...1","1111.","1...1","1...1","1111."]
u=30; ox=(256-5*u)/2; oy=(256-7*u)/2; c=""
for r,row in enumerate(rows):
    for k,ch in enumerate(row):
        if ch=="1":
            f=EMBER if (r==1 and k==4) else CREAM
            x=ox+k*u;y=oy+r*u
            c+=f'<rect x="{x:.0f}" y="{y:.0f}" width="{u}" height="{u}" fill="{f}" stroke="{COAL}" stroke-width="4"/>'
            if f==CREAM: c+=f'<rect x="{x+2:.0f}" y="{y+u-9:.0f}" width="{u-4}" height="7" fill="{TAN}"/>'
open("c.svg","w").write(svg(c,"BotBench concept C"))
