"""Signed-distance-field font atlas.  python tools/bake_font.py <font.otf> [name]"""
import sys, gzip, struct
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt
UP, EM, PAD, W = 6, 40, 5, 512
f = ImageFont.truetype(sys.argv[1], EM*UP); asc, desc = f.getmetrics()
chars = [chr(c) for c in range(32,127)]+list("£©°·–’é")
H = 512 if len(sys.argv)<3 else 1024; atlas = np.zeros((H, W), 'u1'); x = y = 0; recs = b''; lh = (asc+desc)//UP+2*PAD
for ch in chars:
    adv = f.getlength(ch)/UP; w = int(adv+.999)+2*PAD
    if x+w > W: x = 0; y += lh
    im = Image.new('L', (w*UP, lh*UP)); ImageDraw.Draw(im).text((PAD*UP, PAD*UP), ch, font=f, fill=255)
    a = np.asarray(im) > 127
    sd = (edt(a)-edt(~a))/UP if a.any() else np.full(a.shape, -PAD)
    sd = sd[UP//2::UP, UP//2::UP]
    atlas[y:y+lh, x:x+w] = np.clip(128+sd*127/PAD, 0, 255)
    recs += struct.pack('<i5f', ord(ch), x, y, w, lh, adv); x += w
assert y+lh <= H
with gzip.open('engine/assets/'+(sys.argv[2] if len(sys.argv)>2 else 'font')+'.bin.gz','wb') as o:
    o.write(struct.pack('<6i', W, H, len(chars), EM, PAD, asc//UP)+recs+atlas.tobytes())
print('font ok', y+lh)
