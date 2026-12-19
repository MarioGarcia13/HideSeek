"""Cuts, levels and loops the raw Mirelo recordings. Run in ArtSource/Sounds: python ../Scripts/sounds.py <output folder> 0.3
0.3 is the door swing in seconds, so a closing door is heard when it meets the frame. Needs numpy, pillow and ffmpeg."""
import numpy as np,wave,os,sys
from look import load
SR=48000; OUT=sys.argv[1]; os.makedirs(OUT,exist_ok=True)
for f in os.listdir(OUT):
    if f.endswith(".wav"): os.remove(os.path.join(OUT,f))
def hp(x,fc):
    X=np.fft.rfft(x,len(x)*2); f=np.fft.rfftfreq(len(x)*2,1/SR); return np.fft.irfft(X*(f**4/(f**4+fc**4)),len(x)*2)[:len(x)]
def rmsmax(x,w=480): return max(np.sqrt((x[j:j+w]**2).mean()) for j in range(0,max(1,len(x)-w+1),w//2))
def save(n,x):
    pk=abs(x).max(); x=np.clip(x,-1,1)
    with wave.open(os.path.join(OUT,n+".wav"),"wb") as w: w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR);w.writeframes((x*32767).astype("<i2").tobytes())
def level(x,db,peak=.89):
    g=10**(db/20)/rmsmax(x); y=x*g
    p=abs(y).max()
    if p>peak: y=np.where(abs(y)>peak*.6,np.sign(y)*(peak*.6+peak*.4*np.tanh((abs(y)-peak*.6)/(peak*.4))),y)  # soft limit
    return y
def cut(src,a,b,fin=2,fout=40,delay=0,db=-12,fc=45):
    x=hp(load(src),fc)[int(a*48):int(b*48)].copy(); i,o=int(fin*48),int(min(fout,b-a)*48)
    x[:i]*=np.linspace(0,1,i); x[-o:]*=np.linspace(1,0,o)**1.5
    return np.concatenate([np.zeros(int(delay*48)),level(x,db)])
R,S="Mirelo_take1/","Mirelo_take2/"
P=[ # name, source, start, end, options
("SFX_StepConcrete_01",R+"SFX_StepConcrete_01",78,330),("SFX_StepConcrete_02",R+"SFX_StepConcrete_02",98,330),("SFX_StepConcrete_03",R+"SFX_StepConcrete_03",632,860),("SFX_StepConcrete_04",R+"SFX_StepConcrete_04",15,260),
("SFX_StepTile_01",S+"SFX_StepTile_01",738,960),("SFX_StepTile_02",S+"SFX_StepTile_02",140,360),("SFX_StepTile_03",S+"SFX_StepTile_03",8,230),("SFX_StepTile_04",S+"SFX_StepTile_04",5,230),
("SFX_StepWood_01",R+"SFX_StepWood_01",382,660),("SFX_StepWood_02",R+"SFX_StepWood_02",566,840),("SFX_StepWood_03",R+"SFX_StepWood_03",266,540),("SFX_StepWood_04",R+"SFX_StepWood_04",0,270),
("SFX_StepCarpet_01",R+"SFX_StepCarpet_01",332,560),("SFX_StepCarpet_02",R+"SFX_StepCarpet_02",4,230),("SFX_StepCarpet_03",R+"SFX_StepCarpet_03",706,940),("SFX_StepCarpet_04",R+"SFX_StepCarpet_04",128,360),
("SFX_Jump_01",R+"SFX_Jump_01",5,400,dict(fout=200,db=-15)),("SFX_Jump_02",R+"SFX_Jump_02",390,700,dict(fin=10,fout=150,db=-15)),
("SFX_Land_01",R+"SFX_Land_01",0,350,dict(fout=200,db=-10)),("SFX_Land_02",R+"SFX_Land_02",160,520,dict(fout=200,db=-10)),
("SFX_Swing_01",R+"SFX_Swing_01",690,980,dict(fin=30,fout=120)),("SFX_Swing_02",R+"SFX_Swing_02",140,440,dict(fin=30,fout=100)),("SFX_Swing_03",R+"SFX_Swing_03",560,860,dict(fin=30,fout=120)),
("SFX_PhaseWall_01",R+"SFX_PhaseWall_01",0,850,dict(fin=20,fout=400,db=-15)),("SFX_PhaseWall_02",R+"SFX_PhaseWall_02",40,900,dict(fin=40,fout=400,db=-15)),
("SFX_Caught_01",R+"SFX_Caught_01",0,900,dict(fout=300)),
("SFX_DoorOpen_01",R+"SFX_DoorOpen_01",40,620,dict(fout=200)),("SFX_DoorOpen_02",R+"SFX_DoorOpen_02",130,620,dict(fout=200)),
("SFX_GateOpen_01",R+"SFX_GateOpen_01",0,900,dict(fout=300,db=-10)),("SFX_GateOpen_02",R+"SFX_GateOpen_02",220,960,dict(fin=15,fout=300,db=-10)),
("SFX_PottyOpen_01",R+"SFX_PottyOpen_01",420,960,dict(fin=20,fout=150)),("SFX_PottyOpen_02",R+"SFX_PottyOpen_02",65,600,dict(fout=200)),
("SFX_HatchOpen_01",R+"SFX_HatchOpen_01",300,960,dict(fin=60,fout=150)),("SFX_HatchOpen_02",R+"SFX_HatchOpen_02",380,990,dict(fin=60,fout=120)),
("SFX_HatchClose_01",R+"SFX_HatchClose_01",290,960,dict(fin=60,fout=150)),("SFX_HatchClose_02",R+"SFX_HatchClose_02",390,985,dict(fin=60,fout=100)),
("SFX_CountdownTick_01",R+"SFX_CountdownTick_01",168,420,dict(fout=120)),("SFX_RouletteTick_01",R+"SFX_RouletteTick_01",818,940,dict(fout=60,fc=150)),
("SFX_RoundStart_01",S+"SFX_RoundStart_02",0,1480,dict(fout=500,db=-11)),("SFX_RoundWon_01",R+"SFX_RoundWon_01",0,1950,dict(fout=500)),("SFX_RoundLost_01",R+"SFX_RoundLost_01",0,1980,dict(fout=80)),
("UI_Click_01",S+"UI_Click_01",8,140,dict(fout=90,fc=120)),("UI_Hover_01",S+"UI_Hover_02",5,100,dict(fout=80,fc=300,db=-14)),
]
# A shut door is heard when it meets the frame, not when it starts to move: thud at the end of the swing.
CL=float(sys.argv[2])*1000 
P+=[("SFX_DoorClose_01",R+"SFX_DoorClose_01",225,700,dict(fout=200,delay=CL-15)),("SFX_DoorClose_02",R+"SFX_DoorClose_02",190,800,dict(fin=20,fout=200,delay=max(0,CL-200))),
("SFX_GateClose_01",R+"SFX_GateClose_01",15,900,dict(fout=300,db=-10,delay=CL-35)),("SFX_GateClose_02",R+"SFX_GateClose_02",40,700,dict(fout=250,db=-10,delay=CL-130)),
("SFX_PottyClose_01",R+"SFX_PottyClose_01",5,700,dict(fout=250,delay=CL-35)),("SFX_PottyClose_02",R+"SFX_PottyClose_02",0,750,dict(fout=250,delay=CL-20))]
for p in P: save(p[0],cut(p[1]+".wav",p[2],p[3],**(p[4] if len(p)>4 else {})))
def mix(*xs):
    y=np.zeros(max(len(x) for x in xs))
    for x in xs: y[:len(x)]+=x
    return y
a=cut(R+"SFX_RouletteChosen_01.wav",0,1300,fout=500,db=-12); b=cut(S+"SFX_RouletteChosen_01.wav",0,1480,fout=600,db=-15); save("SFX_RouletteChosen_01",level(mix(a,b),-10))
a=cut(R+"SFX_SeekStart_01.wav",0,1500,fout=700,db=-9); b=cut(S+"SFX_SeekStart_01.wav",0,1980,fout=100,db=-13); save("SFX_SeekStart_01",level(mix(a,b),-9))
n=cut(R+"SFX_TimeAlert_01.wav",0,700,fout=450); lo=np.interp(np.arange(0,len(n)*1.26)/1.26,np.arange(len(n)),n)
save("SFX_TimeAlert_01",level(mix(n[:],np.concatenate([np.zeros(int(.24*SR)),lo])),-12))
def loop(n,src,fc,db,even=False):
    x=hp(load(src),fc)[int(.03*SR):int(-.03*SR)]
    if even:
        w=SR; e=np.array([np.sqrt((x[max(0,c-w):c+w]**2).mean()) for c in range(0,len(x),4800)]); x=x*(e.mean()/np.interp(np.arange(len(x)),np.arange(len(e))*4800,e))
    k=SR; t=np.linspace(0,np.pi/2,k); y=x[:-k].copy(); y[:k]=x[:k]*np.sin(t)+x[-k:]*np.cos(t)
    y*=10**(db/20)/np.sqrt((y**2).mean()); p=abs(y).max(); y=y if p<.95 else y*.95/p
    j=abs(y[0]-y[-1]); print(n,"seam step",round(j,4),"typical step",round(np.abs(np.diff(y)).mean(),4),"max",round(np.abs(np.diff(y)).max(),4),f"{len(y)/SR:.1f}s rms {20*np.log10(np.sqrt((y**2).mean())):.1f}"); save(n,y)
loop("AMB_Outdoors_01",S+"AMB_Outdoors_01.wav",120,-20,True); loop("AMB_Indoors_01",R+"AMB_Indoors_01.wav",110,-22); loop("AMB_Tunnel_01",R+"AMB_Tunnel_01.wav",60,-20); loop("SFX_Fountain_01",R+"SFX_Fountain_01.wav",80,-19,True)
