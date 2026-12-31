#!/usr/bin/env python3
"""Cuts the ad: a list of (film, from second, seconds, words or None) in ad.json, half-second word fades, the game's own sound, evened out.  ad-cut.py <ad.json> <out.mp4>"""
import json,subprocess,sys
W='/storage/tmp-wildbrush/daily/words/'
cuts=json.load(open(sys.argv[1])); inp=[]; f=[]; n=0; v=''; total=sum(c[2] for c in cuts)
for i,(film,at,long,word,*over) in enumerate(cuts):
    inp+=['-ss',str(at),'-t',str(long),'-i',film]; k=n; n+=1
    f.append(f'[{k}:v]scale=1920:1080:flags=lanczos,fps=30,setsar=1,format=yuv420p[b{i}]')
    if word:
        inp+=['-loop','1','-t',str(long),'-i',W+word+'.png']; w=n; n+=1
        end=long-.35
        f.append(f'[{w}:v]fps=30,format=rgba,fade=in:st=0.25:d=0.4:alpha=1'+('' if word=='z' else f',fade=out:st={end:.2f}:d=0.35:alpha=1')+f'[w{i}];[b{i}][w{i}]overlay=shortest=1,format=yuv420p[v{i}]')
    else: f.append(f'[b{i}]null[v{i}]')
    # Every scene on the same loudness, with short fades so no cut clicks.
    f.append(f'[{k}:a]aresample=48000,aformat=channel_layouts=stereo,dynaudnorm=f=250:g=15:p=0.5:m=12,afade=in:d=0.12,afade=out:st={long-.15:.2f}:d=0.15,apad,atrim=0:{long}[a{i}]')
    if over:
        inp+=['-i',over[0]]; f[-1]=f[-1].replace(f'[a{i}]',f'[c{i}]')
        f.append(f'[{n}:a]aresample=48000,aformat=channel_layouts=stereo,volume=1.0,apad,atrim=0:{long},afade=out:st={long-.5:.2f}:d=0.5[r{i}];[c{i}][r{i}]amix=inputs=2:duration=first:normalize=0[a{i}]'); n+=1
    v+=f'[v{i}][a{i}]'
f.append(v+f'concat=n={len(cuts)}:v=1:a=1[vv][aa];[vv]fade=in:d=0.4,fade=out:st={total-.7:.2f}:d=0.7[vo];[aa]loudnorm=I=-17:TP=-1.5,afade=out:st={total-1.2:.2f}:d=1.2[ao]')
subprocess.run(['taskset','-c','0-7','nice','-n','10','ffmpeg','-hide_banner','-loglevel','error','-y',*inp,'-filter_complex',';'.join(f),'-map','[vo]','-map','[ao]','-c:v','libx264','-preset','fast','-crf','19','-maxrate','12M','-bufsize','24M','-pix_fmt','yuv420p','-c:a','aac','-ar','48000','-b:a','160k','-movflags','+faststart',sys.argv[2]],check=True)
print(total,'seconds')
