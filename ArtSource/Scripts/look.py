import sys,glob,os,subprocess,numpy as np
from PIL import Image,ImageDraw
def load(f,sr=48000): return np.frombuffer(subprocess.run(["ffmpeg","-v","error","-i",f,"-ac","1","-ar",str(sr),"-f","f32le","-"],capture_output=True).stdout,np.float32).copy()
if __name__=="__main__":
    d=sys.argv[1]; fs=[f for f in sorted(glob.glob(d+"/*.wav"))]
    W,Hh=300,95; cols=6; im=Image.new("RGB",(cols*W,((len(fs)+cols-1)//cols)*Hh),"white"); dr=ImageDraw.Draw(im)
    for i,f in enumerate(fs):
        x=load(f); n=os.path.basename(f)[:-4]; pk=abs(x).max(); e=abs(x); w=480
        env=np.array([np.sqrt((x[j:j+w]**2).mean()) for j in range(0,len(x)-w+1,w)])
        db=20*np.log10(env+1e-9); on=np.argmax(db>db.max()-25)*10
        ons=[0]; 
        pks=[j*10 for j in range(2,len(db)-1) if db[j]>db.max()-14 and db[j]>=max(db[max(0,j-8):j+8]) ]
        act=(db>db.max()-30).nonzero()[0]; 
        S=abs(np.fft.rfft(x))**2; fr=np.fft.rfftfreq(len(x),1/48000); cen=(S*fr).sum()/S.sum()
        print(f"{n:22s} {len(x)/48:6.0f}ms pk{20*np.log10(pk+1e-9):6.1f} rmsmax{db.max():6.1f} on{on:5d} end{act[-1]*10:6d} cen{cen:6.0f} peaks{pks[:8]}")
        X,Y=(i%cols)*W,(i//cols)*Hh
        s=np.array_split(x,W-6)
        for k,c in enumerate(s): dr.line((X+k,Y+55-c.max()/pk*38,X+k,Y+55-c.min()/pk*38),fill=(30,80,160))
        dr.text((X+3,Y+1),n+f" {20*np.log10(pk+1e-9):.0f}dB",fill="black"); dr.rectangle((X,Y,X+W-1,Y+Hh-1),outline="gray")
    im.save(sys.argv[2])
