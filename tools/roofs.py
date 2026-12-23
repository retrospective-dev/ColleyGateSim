"""Measure real roofs from the Environment Agency 1 m LIDAR surface model (mapraw/dsm.npz, British National Grid)."""
import math, numpy as np
from scipy.ndimage import map_coordinates

class Scan:
    def __init__(self, h, e0, n1, to_osgb, shift=(0., 0.)):
        """h: 1 m heights, row 0 at northing n1 going south; to_osgb: world x,z arrays -> easting, northing."""
        self.h, self.e0, self.n1, self.f, self.shift = h, e0, n1, to_osgb, shift
    def __call__(self, x, z):
        e, n = self.f(np.asarray(x, float)+self.shift[0], np.asarray(z, float)+self.shift[1])
        return map_coordinates(self.h, [self.n1-n-.5, e-self.e0-.5], order=1, mode='nearest')

def shapes(a, b, hl, hw):
    """Unit roof surfaces (0 at the eaves, 1 at the ridge) with the ridge along `a`."""
    g = 1-abs(b)/hw
    e0, e1 = (a+hl)/hw, (hl-a)/hw
    yield 'gable', g, (0, 0)
    if hl > hw*.8:
        yield 'hip', np.minimum(g, np.minimum(e0, e1)), (1, 1)
        yield 'hip0', np.minimum(g, e0), (1, 0)
        yield 'hip1', np.minimum(g, e1), (0, 1)

def solve(u, z):
    """Least squares z = eave + rise*u, re-fitted once without chimneys, trees and other outliers."""
    m = np.ones(len(z), bool)
    for _ in range(3):
        A = np.column_stack([np.ones(m.sum()), u[m]]); c, *_ = np.linalg.lstsq(A, z[m], rcond=None); r = z-(c[0]+c[1]*u)
        lim = max(.35, 2.2*np.median(abs(r))); k = abs(r-np.median(r)) < lim
        if k.sum() < max(5, .55*len(z)): break
        m = k
    return c[0], c[1], np.minimum(abs(r), 1.2).mean()

def fit(rect, scan):
    """rect = [x, z, angle, half length, half width] -> dict(a, hl, hw, eave, rise, hip, kind, err) or None."""
    x, z, a, hl, hw = rect; best = None
    n1, n2 = max(4, int(hl*2.4)), max(4, int(hw*2.4)); pad = min(.55, hl*.25, hw*.25)
    p, q = np.meshgrid(np.linspace(-hl+pad, hl-pad, n1), np.linspace(-hw+pad, hw-pad, n2)); p, q = p.ravel(), q.ravel()
    c, s = math.cos(a), math.sin(a); h = scan(x+p*c-q*s, z+p*s+q*c)
    if not np.isfinite(h).all(): return None
    med = np.median(h); flat = np.minimum(abs(h-med), 1.2).mean()
    best = dict(a=a, hl=hl, hw=hw, eave=med, rise=0., hip=(0, 0), kind='flat', err=flat); score = flat+.0
    for turn in (0, 1):
        P, Q, L, W, A = (p, q, hl, hw, a) if not turn else (q, -p, hw, hl, a+math.pi/2)
        for kind, u, hip in shapes(P, Q, L, W):
            e, r, err = solve(u, h); cost = err*1.0+.05+.012*sum(hip)
            if r < .5 or r/W > 1.7: continue
            if cost < score: score = cost; best = dict(a=A, hl=L, hw=W, eave=e, rise=r, hip=hip, kind=kind, err=err)
        e, r, err = solve(Q/W/2+.5, h); cost = err+.07                                 # lean-to: high side at +Q
        if abs(r) > .5 and cost < score:
            score = cost; t = A if r > 0 else A+math.pi
            best = dict(a=t, hl=L, hw=W, eave=min(e, e+r), rise=abs(r), hip=(-1, -1), kind='lean', err=err)
    b = best; b['chimney'] = None
    if b['kind'] in ('gable','hip','hip0','hip1'):
        c, s = math.cos(b['a']), math.sin(b['a']); t = np.arange(-b['hl']+.2, b['hl']-.1, .4)
        for v in (0, -.9, .9):
            top = scan(x+t*c-v*s, z+t*s+v*c)-(b['eave']+b['rise']*(1-abs(v)/b['hw'])); i = int(top.argmax())
            if .45 < top[i] < 3 and (b['chimney'] is None or top[i] > b['chimney'][1]): b['chimney'] = (float(t[i]), float(top[i]))
    return b

def register(rects, scan, reach=6):
    """National Grid conversion is only good to a few metres here, so slide the scan until buildings stand out most from their surroundings."""
    I, O = [], []
    for x, z, a, hl, hw in rects:
        c, s = math.cos(a), math.sin(a)
        for sd in (-1, 1):
            for v in (-.5, 0, .5):
                for w, l, along in ((hw, hl, 0), (hl, hw, 1)):
                    for k, B in ((-1.0, I), (1.0, O)):
                        p, q = (v*l, sd*(w+k)) if not along else (sd*(w+k), v*l)
                        B.append((x+p*c-q*s, z+p*s+q*c))
    I, O = np.array(I), np.array(O); best = (-9, 0, 0)
    for step, span in ((1., reach), (.25, 1.)):
        c0 = best[1:]
        for dx in np.arange(c0[0]-span, c0[0]+span+.01, step):
            for dz in np.arange(c0[1]-span, c0[1]+span+.01, step):
                scan.shift = (dx, dz); v = float(np.clip(scan(*I.T)-scan(*O.T), -1, 4).mean())
                if v > best[0]: best = (v, dx, dz)
    scan.shift = best[1:]; return best
