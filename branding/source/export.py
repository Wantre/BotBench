import json, struct, io, subprocess, os
from PIL import Image
OUT=__import__("os").path.normpath(__import__("os").path.join(__import__("os").path.dirname(__file__), ".."))
os.makedirs(f"{OUT}/png",exist_ok=True)
sizes=[16,24,32,48,64,128,256,512,1024]
jobs=[]
for s in sizes:
    src="logo-mark-small.svg" if s<=32 else "logo-mark.svg"
    jobs.append({"src":f"{OUT}/{src}","out":f"{OUT}/png/logo-{s}.png","w":s,"h":s,"transparent":True})
json.dump(jobs,open("jobs_png.json","w"))
subprocess.check_call(["node","render.mjs","jobs_png.json"])
# ICO : BMP (32 bpp) for <=48, PNG for >=64
ico_sizes=[16,24,32,48,64,128,256]
entries=[]
for s in ico_sizes:
    im=Image.open(f"{OUT}/png/logo-{s}.png").convert("RGBA")
    if s<=48:
        w=h=s; px=im.load()
        rows=b""; mask=b""
        mrow=((w+31)//32)*4
        for y in range(h-1,-1,-1):
            r=bytearray(); m=bytearray(mrow)
            for x in range(w):
                R,G,B,A=px[x,y]; r+=bytes((B,G,R,A))
                if A==0: m[x//8]|=0x80>>(x%8)
            rows+=bytes(r); mask+=bytes(m)
        hdr=struct.pack("<IiiHHIIiiII",40,w,h*2,1,32,0,len(rows)+len(mask),0,0,0,0)
        data=hdr+rows+mask
    else:
        b=io.BytesIO(); im.save(b,"PNG",optimize=True); data=b.getvalue()
    entries.append((s,data))
head=struct.pack("<HHH",0,1,len(entries)); off=6+16*len(entries); dirs=b""; blob=b""
for s,d in entries:
    dirs+=struct.pack("<BBBBHHII",0 if s>=256 else s,0 if s>=256 else s,0,0,1,32,len(d),off+len(blob)); blob+=d
open(f"{OUT}/botbench.ico","wb").write(head+dirs+blob)
print("ico bytes",len(head+dirs+blob))
