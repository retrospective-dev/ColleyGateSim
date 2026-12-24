"""Second pass over assets/map.json.gz, after bake_map.py: re-roofs buildings whose roof misses the walls, splits wide
houses into the pairs and terraces they are, and gives every home a door, a front path and a fenced back garden.
Moves no building and no road.  python tools/tidy_map.py [untidied map.json.gz]   Safe to run twice."""
import collections, gzip, json, math, pathlib, struct, sys
import numpy as np, shapely
from shapely import affinity
from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import unary_union
from shapely.strtree import STRtree
F = pathlib.Path(__file__).resolve().parent.parent/'assets/map.json.gz'
R2 = lambda v: round(float(v), 2)

def rect(q):
    c, u = np.array(q[:2]), np.array([math.cos(q[2]), math.sin(q[2])]); w = np.array([-u[1], u[0]])
    return Polygon([c+u*a*q[3]+w*b*q[4] for a, b in ((-1,-1),(1,-1),(1,1),(-1,1))])

def biggest(m):
    """Largest all-true rectangle in a grid: area, row0, row1, col0, col1."""
    best = (0, 0, 0, 0, 0); h = np.zeros(m.shape[1]+1, int)
    for r in range(m.shape[0]):
        h[:-1] = np.where(m[r], h[:-1]+1, 0); st = []
        for c in range(len(h)):
            s = c
            while st and st[-1][1] >= h[c]:
                s, k = st.pop()
                if k*(c-s) > best[0]: best = (k*(c-s), r-k+1, r+1, s, c)
            st.append((s, h[c]))
    return best

def roof(p):
    """Covers a footprint with rectangles that stay inside it, biggest first."""
    c = list(p.exterior.coords); e = max(zip(c, c[1:]), key=lambda s: math.dist(*s)); a = math.atan2(e[1][1]-e[0][1], e[1][0]-e[0][0])
    q = affinity.rotate(p, -a, origin=(0, 0), use_radians=True); x0, z0, x1, z1 = q.bounds; g = max(.2, math.sqrt(p.area)/90)
    nx, nz = int((x1-x0)/g), int((z1-z0)/g); inn = q.buffer(.12); m = np.array([[inn.covers(box(x0+i*g, z0+j*g, x0+(i+1)*g, z0+(j+1)*g)) for i in range(nx)] for j in range(nz)], bool)
    free = m.copy(); out = []; total = m.sum()
    for _ in range(7):
        # a wing may run back under a roof that is already there, so valleys close up, but it has to cover something new
        k, r0, r1, c0, c1 = biggest(free)
        if k*g*g < 3 or min(r1-r0, c1-c0)*g < 1.5: break
        while r0 > 0 and m[r0-1, c0:c1].all(): r0 -= 1
        while r1 < nz and m[r1, c0:c1].all(): r1 += 1
        while c0 > 0 and m[r0:r1, c0-1].all(): c0 -= 1
        while c1 < nx and m[r0:r1, c1].all(): c1 += 1
        free[r0:r1, c0:c1] = False; hx, hz = (c1-c0)*g/2, (r1-r0)*g/2; X, Z = x0+(c0+c1)*g/2, z0+(r0+r1)*g/2
        x, z = X*math.cos(a)-Z*math.sin(a), X*math.sin(a)+Z*math.cos(a); al = hx >= hz
        out.append([R2(x), R2(z), round(a if al else a+math.pi/2, 4), R2(max(hx, hz)), R2(min(hx, hz))])
        if free.sum() < .03*total: break
    return out

GRASS, ROAD, PAVE, DRIVE, YARD, PATH, WATER, WOOD, FIELD, RAIL = range(10)
def surface():
    b = gzip.open(F.parent/'surface.bin.gz').read(); w, h = struct.unpack('<2i', b[:8]); a = np.frombuffer(b, 'u1', w*h, 8).reshape(h, w)
    return lambda q: int(a[min(h-1, max(0, int((q[1]+h/4)*2))), min(w-1, max(0, int((q[0]+w/4)*2)))])

def clear_doors(buildings, walls):
    """Nothing stands across a front door: fences there go, front walls get a gap."""
    boxes = []
    for b in buildings:
        d = b.get('d', -1); P = b['p']
        if d is None or d < 0 or not b.get('o'): continue
        a, c = np.array(P[d], float), np.array(P[(d+1) % len(P)], float); L = np.hypot(*(c-a))
        if L < .1: continue
        u = (c-a)/L; v = np.array([-u[1], u[0]]); v = v if np.dot((a+c)/2-np.mean(P, 0), v) > 0 else -v
        for o in b['o']: q = a+u*o; boxes.append(Polygon([q-u*.7-v*.4, q+u*.7-v*.4, q+u*.7+v*1.1, q-u*.7+v*1.1]))
    T = STRtree(boxes); out, cut = [], 0
    for w in walls:
        g = LineString([w[:2], w[2:4]]); hit = [boxes[j] for j in T.query(g, predicate='intersects')]
        if not hit: out.append(w); continue
        cut += 1
        if w[4] == 3: continue
        q = g.difference(unary_union(hit)); out += [[*map(R2, h.coords[0]), *map(R2, h.coords[-1]), w[4]] for h in getattr(q, 'geoms', [q]) if h.length > .7]
    return out, cut
def main():
    raw = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else F
    m = json.load(gzip.open(raw)); B = m['buildings']; P = [Polygon(b['p']).buffer(0) for b in B]; T = STRtree(P); n = collections.Counter(); at = surface()
    for b, p in zip(B, P):
        if b['k'] == 'shed' and p.area > 900 and not b['r']: continue          # really are flat
        r = unary_union([rect(q) for q in b['r']]) if b['r'] else Polygon()
        if p.geom_type != 'Polygon' or p.difference(r).area <= max(3, .06*p.area) and r.difference(p).area <= max(3, .08*p.area): continue
        b['r'] = roof(p); cov = p.intersection(unary_union([rect(q) for q in b['r']])).area/p.area if b['r'] else 0; n['re-roofed'] += 1
        if cov < .8: b['r'] = []; n['made flat'] += 1
        if cov < .97: b['t'] = [R2(v) for g in shapely.constrained_delaunay_triangles(p).geoms for q in list(g.exterior.coords)[:3] for v in q]
    # ---- one front door, one path and one back garden for each home in a pair or a terrace
    fences, paths = [], []
    for i, (b, p) in enumerate(zip(B, P)):
        b.pop('u', None); b.pop('o', None)
        if b['k'] != 'house' or b['d'] < 0: continue
        a, c = (np.array(b['p'][(b['d']+k) % len(b['p'])]) for k in (0, 1)); L = float(np.hypot(*(c-a)))
        if L < 3: continue
        d = (c-a)/L; o = np.array([-d[1], d[0]])
        if p.contains(Point((a+c)/2+o*.3)): o = -o
        k = 1 if L < 9 else max(1, min(round(L/6), int(p.area//30))); uw = L/k; doors = []
        for u in range(k):
            bays = max(1, round(uw/3.1)); bw = uw/bays; first = u % 2 == 1 if k > 1 else (int(a[0]*7+a[1]*3) % 2 == 0)      # doors in pairs, side by side
            doors.append(R2(u*uw+(bw*(.24 if first else .76) if bays == 1 else (.5 if first else bays-.5)*bw)))
        b['o'] = doors; n['homes'] += k
        if k > 1: b['u'] = [R2(u*uw) for u in range(1, k)]; n['divided'] += 1
        for s in doors:
            q0 = a+d*s+o*.35; t = 0
            if at(q0+o*.5) != GRASS: continue
            while t < 17 and at(q0+o*t) == GRASS and not any(P[j].contains(Point(q0+o*(t+.4))) for j in T.query(Point(q0+o*(t+.4)))): t += .25
            if 1 < t < 17 and at(q0+o*(t+.1)) in (PAVE, ROAD, DRIVE, PATH, YARD): paths.append([*map(R2, q0), *map(R2, q0+o*(t+.15))])
        # back garden
        far = float(np.hypot(*(np.array(p.bounds[2:])-np.array(p.bounds[:2]))))+2; ends = []
        for s in [.12, *b.get('u', []), L-.12]:
            hit = p.intersection(LineString([a+d*s+o*.01, a+d*s-o*far]))
            if hit.is_empty: ends.append(None); continue
            back = max(float(np.dot(a-np.array(q), o)) for g in getattr(hit, 'geoms', [hit]) for q in g.coords); r0 = a+d*s-o*back; t = .3
            near = [P[j] for j in T.query(box(*(r0-15), *(r0+15))) if j != i]
            while t < 12.5 and at(r0-o*t) in (GRASS, DRIVE, YARD) and not any(g.distance(Point(r0-o*t)) < .15 for g in near): t += .25
            ends.append((r0, t))
        if sum(e is not None and e[1] > 3 for e in ends) < 2: continue
        depth = float(np.median([e[1] for e in ends if e and e[1] > 3]))
        ends = [(e[0], min(e[1], depth)) if e and e[1] > 1.5 else None for e in ends]
        for e in ends:
            if e: fences.append([i, e[0], e[0]-o*e[1]])
        for e, f in zip(ends, ends[1:]):
            if e and f: fences.append([i, e[0]-o*e[1], f[0]-o*f[1]])
    # next door's fence is the same fence; and none runs through a house, a road or a front path
    kept, lines, grid = [], [], collections.defaultdict(list); pl = [LineString([q[:2], q[2:]]) for q in paths]; pt = STRtree(pl)
    for i, a, c in fences:
        g = LineString([a, c]); L = g.length
        if L < 1.2 or any(j != i and P[j].distance(g) < .08 and P[j].intersection(g).length > .2 for j in T.query(g)) or pt.query(g, predicate='intersects').size: n['blocked'] += 1; continue
        mid = (a+c)/2; key = (int(mid[0]//20), int(mid[1]//20)); dup = False
        for x in (-1, 0, 1):
            for z in (-1, 0, 1):
                for h in grid[key[0]+x, key[1]+z]:
                    if all(h.distance(Point(a+(c-a)*f)) < 1.3 for f in (.15, .5, .85)): dup = True
        if dup: n['shared'] += 1; continue
        if any(at(a+(c-a)*f) in (ROAD, PAVE, PATH, WATER, RAIL) for f in np.linspace(.05, .95, 12)): n['blocked'] += 1; continue
        grid[key].append(g); kept.append([*map(R2, a), *map(R2, c), 3])
    # front walls and hedges, with a gap wherever a path goes through
    front = []
    for w in m['walls']:
        if w[4] == 3: continue
        g = LineString([w[:2], w[2:4]]); q = g.difference(unary_union([pl[j].buffer(.75) for j in pt.query(g.buffer(1))])) if pt.query(g.buffer(1)).size else g
        front += [[*map(R2, h.coords[0]), *map(R2, h.coords[-1]), w[4]] for h in getattr(q, 'geoms', [q]) if h.length > .7]
    m['walls'], n['off doors'] = clear_doors(m['buildings'], front+kept); m['paths'] = paths; n['fences'] = len(kept); n['paths'] = len(paths); n['front walls'] = len(front)
    with gzip.open(F, 'wt', 9) as f: json.dump(m, f, separators=(',', ':'))
    print(dict(n))
if __name__ == '__main__':
    if sys.argv[1:] == ['doors']: # just the last step, on a map already tidied
        with gzip.open(F, 'rt') as f: m = json.load(f)
        m['walls'], k = clear_doors(m['buildings'], m['walls']); print(k, 'moved off doors')
        with gzip.open(F, 'wt', 9) as f: json.dump(m, f, separators=(',', ':'))
    else: main()
