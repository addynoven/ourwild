# The ad's words as see-through pictures, 1920 x 1080, in the game's own fonts.
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
F='/storage/tmp-wildbrush/join/Assets/Wildbrush/Features/Studio/Resources/Fonts/'
def words(name, rows, y, x=None):
    lay=Image.new('RGBA',(1920,1080)); d=ImageDraw.Draw(lay)
    for text,font,size in rows:
        f=ImageFont.truetype(F+font,size); w=d.textlength(text,font=f)
        d.text(((1920-w)/2 if x is None else x,y),text,font=f,fill=(255,250,238,255)); y+=int(size*1.3)
    dark=Image.new('RGBA',(1920,1080),(14,18,34,0)); a=lay.split()[3].filter(ImageFilter.GaussianBlur(16)).point(lambda v:min(255,int(v*1.5)))
    dark.putalpha(a.point(lambda v:int(v*.75))); dark.alpha_composite(lay); dark.save(f'/storage/tmp-wildbrush/daily/words/{name}.png')
S,B='Fraunces-Light.ttf','Figtree-Medium.ttf'
import os; os.makedirs('/storage/tmp-wildbrush/daily/words',exist_ok=True)
for n,t in dict(a='The lights went out.',b='Find a cabin.',c='Chop wood.',d='Row somewhere quiet.',e='Mend the old 4x4.',f='Walk through every season.',g='Bring five lights back.').items(): words(n,[(t,S,84)],850)
words('z',[('Wildbrush',S,190),('Free in your browser. Alone or with friends.',B,56),('addynoven.github.io/wildbrush/play',B,46)],330)
p='/storage/tmp-wildbrush/daily/words/z.png'; im=Image.open(p); bg=Image.new('RGBA',im.size,(26,16,36,105)); bg.alpha_composite(im); bg.save(p)
