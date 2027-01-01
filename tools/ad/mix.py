#!/usr/bin/env python3
"""The sound of the 30-second ad: one piece of music with its piercing notes held down, and the game's own sounds placed on the picture."""
import subprocess,glob,sys,numpy as np
from scipy import signal as sg
SR=48000;L=30*SR;rng=np.random.default_rng(7);A='/storage/tmp-wildbrush/join/Assets/Wildbrush/'
def load(f,ss=0,t=None):
    c=['ffmpeg','-v','error','-ss',str(ss)]+(['-t',str(t)] if t else [])+['-i',f,'-ac','2','-ar',str(SR),'-f','f32le','-']
    return np.frombuffer(subprocess.run(c,capture_output=True).stdout,np.float32).reshape(-1,2).astype(float)
def snd(n): return load(next(iter(glob.glob(A+f'**/{n}.ogg',recursive=True))))
db=lambda d:10**(d/20)
def filt(x,kind,f,o=2): return sg.sosfilt(sg.butter(o,f,kind,fs=SR,output='sos'),x,axis=0)
def env(pts): t=np.arange(L)/SR; return np.interp(t,*zip(*pts))[:,None]
rms=lambda x:np.sqrt((x**2).mean())+1e-9
# --- music. Bar lines of the piece on the cuts: bass enters with the first axe blow, the chord of the title at 24.8 s.
START=float(sys.argv[2]) if len(sys.argv)>2 else 36.6
m=load('/storage/tmp-wildbrush/music/sunset.wav',START,31)
def calm(x):
    f,t,Z=sg.stft(x,SR,nperseg=4096,noverlap=3072); mag=20*np.log10(np.abs(Z)+1e-9)
    # A note above the middle may be no louder than a line that falls with height; what is over it is held down 5 : 1, slowly.
    line=np.interp(f,[0,300,440,660,1000,2000,5000,24000],[0,0,-26,-36,-41,-49,-58,-72])
    over=np.maximum(0,mag-line[:,None])*.8; over[f<330]=0
    over=sg.lfilter([.22],[1,-.78],over[:,::-1],axis=1)[:,::-1]; over=sg.lfilter([.35],[1,-.65],over,axis=1)
    over=np.apply_along_axis(lambda c:np.convolve(c,np.hanning(7)/np.hanning(7).sum(),'same'),0,over)
    tilt=np.interp(f,[0,60,200,900,2500,8000,24000],[-6,2,2.5,0,-3.5,-7,-14])
    return sg.istft(Z*db(tilt[:,None]-over),SR,nperseg=4096,noverlap=3072)[1][:len(x)]
m=np.stack([calm(m[:,0]),calm(m[:,1])],1)[:L]; m*=db(-19)/rms(m[7*SR:27*SR])
# --- a room for the sounds: soft early wood, short tail.
def room(x,sec,low): 
    n=int(sec*SR);h=rng.standard_normal((n,2))*np.exp(-6.9*np.arange(n)/n)[:,None];h=filt(h,'low',low);h/=np.sqrt((h**2).sum(0))
    return np.stack([sg.fftconvolve(x[:,c],h[:,c]) for c in (0,1)],1)
fx=np.zeros((L+4*SR,2));wet=np.zeros_like(fx)
def put(x,at,gain,pan=0.,send=.25,peak=True):
    x=x/np.abs(x).max()*db(gain); x=x*np.array([np.cos((pan+1)*np.pi/4),np.sin((pan+1)*np.pi/4)])*1.414
    i=int(at*SR); fx[i:i+len(x)]+=x[:len(fx)-i]; wet[i:i+len(x)]+=x[:len(fx)-i]*send
def bed(n,level,pts,lowcut=80,high=7000):
    x=snd(n);k=int(np.ceil(L/len(x)))+1; X=int(min(1.,len(x)/SR/4)*SR); f=np.linspace(0,1,X)[:,None]
    y=x.copy()
    for _ in range(k): y=np.concatenate([y[:-X],y[-X:]*np.sqrt(1-f)+x[:X]*np.sqrt(f),x[X:]])
    y=filt(filt(y[:L],'high',lowcut),'low',high); return y/rms(y)*db(level)*env(pts)
# Air, not the game's forest_loop: its bird beeps at 4.7 and 7.7 kHz every three seconds.
w=filt(filt(rng.standard_normal((L,2)),'low',420,1),'high',160); w*=1+.35*np.sin(2*np.pi*np.arange(L)/SR/7.3)[:,None]
beds=w/rms(w)*db(-43)*env([(0,.3),(4,.4),(6,1),(21,1),(22,.4),(27,.4),(30,0)])
beds+=bed('sea_loop',-33,[(0,0),(.8,1),(2.7,1),(3.9,0),(20.8,0),(22.2,.9),(24.6,.9),(25.2,.7),(27,.6),(30,0)],70,5000)
beds+=bed('fire_loop',-32,[(0,0),(2.8,0),(3.5,1),(5.6,1),(6.4,0),(30,0)],120,6500)
beds+=bed('river_loop',-35,[(0,0),(7.9,0),(8.7,1),(11,1),(11.9,0),(30,0)],100,4500)
soft=lambda n,h:filt(snd(n),'low',h)
for t,n,g in((5.98,'chop_2',-13),(6.99,'chop_1',-7),(8.16,'chop_2',-8)): put(soft(n,5200),t,g,-.15,.45)
put(soft('door_open',5000),3.15,-19,.1,.3)
for t,n in((9.45,'oar_1'),(11.05,'oar_2')): put(soft(n,4200),t,-12.5,.25 if n=='oar_1' else -.25,.3)
put(soft('door_close',3500),11.86,-14,-.3,.2)
for i,t in enumerate((14.97,15.56,16.16,16.76)): put(soft(f'snow0{i%3+1}',5000),t,-16.5+(i%2),(-.2,.2)[i%2],.15)
for i,t in enumerate((17.38,17.98,18.58,19.1)): put(soft(f'leaves0{i%2+1}',4500),t,-16+(i%2),(-.2,.2)[i%2],.15)
# The old engine: slow uneven firing, dull, from the driver's seat, up a little in speed and away with the cut.
n=int(3.1*SR);t=np.arange(n)/SR;f0=np.interp(t,[0,.35,.9,1.3,3.1],[11,13,27,24,41]);ph=np.cumsum(f0)/SR
e=sum(np.sin(2*np.pi*k*ph+k)*a for k,a in((1,.5),(2,1),(3,.55),(4,.5),(6,.25),(8,.12)))*(1+.25*np.sin(np.pi*ph))+filt(rng.standard_normal(n),'low',500)*.5
e=filt(filt(e,'high',45),'low',340)*np.interp(t,[0,.12,.4,.9,2.3,3.1],[0,.5,.6,1,.9,0]); put(np.stack([e,e],1),12.15,-14,0,.06)
# Into the title: air that swells and stops on the chord, and one low soft drum on it.
n=int(1.6*SR);a=filt(filt(rng.standard_normal((n,2)),'low',1500),'high',250)*(np.linspace(0,1,n)**2.6)[:,None]; put(a,23.2,-25,0,.5)
n=int(1.6*SR);t=np.arange(n)/SR;d=np.sin(2*np.pi*(73.4*t+14*(1-np.exp(-t*22))/22))*np.exp(-t*3.6)*np.minimum(1,t/.006); put(np.stack([d,d],1),24.8,-18.5,0,.5)
tail=room(wet[:L],1.5,3200)[:L]; sfx=fx[:L]+tail*.9
# The music gives way a little where a sound speaks.
lev=sg.sosfiltfilt(sg.butter(1,3,'low',fs=SR,output='sos'),np.abs(sfx).max(1)); duck=1-np.clip(lev/.06,0,1)*.2
mus=m*duck[:,None]*env([(0,0),(1.2,1),(27.2,1),(30,0)]); mus=mus+room(mus,2.4,2600)[:L]*.16
out=mus+beds+sfx; out[:, :]*=env([(0,1),(29.4,1),(30,0)])
np.save('/storage/tmp-wildbrush/music/mus.npy',mus);np.save('/storage/tmp-wildbrush/music/sfx.npy',sfx+beds)
from scipy.io import wavfile
wavfile.write(sys.argv[1],SR,(out*.7).astype(np.float32))
