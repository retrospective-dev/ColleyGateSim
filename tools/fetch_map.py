"""Download the raw open data for Colley Gate (Overture Maps + AWS terrain tiles) into ./mapraw.
   pip install pyarrow shapely pillow numpy scipy ; python tools/fetch_map.py"""
import math, os, io, sys, urllib.request, pathlib, concurrent.futures as cf
import numpy as np
from PIL import Image
import pyarrow.dataset as ds, pyarrow.parquet as pq, pyarrow.fs as fs, pyarrow.compute as pc

RELEASE = '2026-12-16.0'
W, S, E, N = -2.1045, 52.4475, -2.0645, 52.4709
OUT = pathlib.Path('mapraw'); OUT.mkdir(exist_ok=True)

def overture(theme, typ):
    kw = {'proxy_options': os.environ['HTTPS_PROXY']} if os.environ.get('HTTPS_PROXY') else {}
    s3 = fs.S3FileSystem(anonymous=True, region='us-west-2', **kw)
    f = (pc.field('bbox','xmin')<E)&(pc.field('bbox','xmax')>W)&(pc.field('bbox','ymin')<N)&(pc.field('bbox','ymax')>S)
    d = ds.dataset(f'overturemaps-us-west-2/release/{RELEASE}/theme={theme}/type={typ}/', filesystem=s3, format='parquet')
    t = d.to_table(filter=f); pq.write_table(t, OUT/f'{typ}.parquet'); return f'{typ}: {t.num_rows}'

def tiles(z, w, s, e, n):
    k = 2**z
    fx = lambda lon: (lon+180)/360*k
    fy = lambda lat: (1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*k
    x0,x1,y0,y1 = int(fx(w)),int(fx(e)),int(fy(n)),int(fy(s))
    def get(xy):
        u = f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{xy[0]}/{xy[1]}.png'
        a = np.asarray(Image.open(io.BytesIO(urllib.request.urlopen(u,timeout=60).read())).convert('RGB')).astype('f8')
        return xy, a[...,0]*256+a[...,1]+a[...,2]/256-32768
    im = np.zeros(((y1-y0+1)*256,(x1-x0+1)*256),'f4')
    with cf.ThreadPoolExecutor(8) as p:
        for (x,y),a in p.map(get,[(x,y) for x in range(x0,x1+1) for y in range(y0,y1+1)]):
            im[(y-y0)*256:(y-y0+1)*256,(x-x0)*256:(x-x0+1)*256]=a
    np.savez(OUT/f'dem{z}.npz', h=im, x0=x0, y0=y0, z=z); return f'dem{z}: {im.shape} {im.min():.0f}..{im.max():.0f} m'

jobs = [(overture,a) for a in [('transportation','segment'),('buildings','building'),('base','land_use'),('base','land'),('base','water'),('places','place'),('base','infrastructure')]]
jobs += [(tiles,(14,W-.01,S-.006,E+.01,N+.006)),(tiles,(11,W-.12,S-.07,E+.12,N+.07))]
with cf.ThreadPoolExecutor(4) as p:
    for r in [p.submit(f,*a) for f,a in jobs]: print(r.result(), flush=True)
