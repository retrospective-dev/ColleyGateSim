"""Turn ./mapraw into the compact game assets in ./assets.  python tools/bake_map.py
World space: metres, +x east, +z south, origin = ORIGIN."""
import sys, math, json, gzip, struct, random, pathlib, collections
import multiprocessing as mp
import numpy as np, shapely, pyarrow.parquet as pq
from shapely import wkb, affinity
from shapely.geometry import Point, LineString, Polygon, MultiPolygon, box
from shapely.ops import substring
from shapely.strtree import STRtree
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, map_coordinates, maximum_filter, median_filter

sys.path.insert(0, str(pathlib.Path(__file__).parent)); import roofs

LON0, LAT0 = -2.0845, 52.4592
KX, KZ = 111320*math.cos(math.radians(LAT0)), 111250.0
HX, HZ = 1280, 1200          # half extents of the playable map
TILE, CELL = 80, 4
OUT = pathlib.Path('assets'); OUT.mkdir(exist_ok=True)
GRASS, ROAD, PAVE, DRIVE, YARD, PATH, WATER, WOOD, FIELD, RAIL = range(10)

def areal(g): return MultiPolygon(polys(g)) if g.geom_type != 'Polygon' else g
def proj(g): return shapely.transform(g, lambda c: np.column_stack([(c[:,0]-LON0)*KX, -(c[:,1]-LAT0)*KZ]))
def rows(n):
    r = pq.read_table(f'mapraw/{n}.parquet').to_pylist()
    for x in r: x['g'] = proj(wkb.loads(x['geometry'])); x['name'] = (x.get('names') or {}).get('primary')
    return r
def polys(g):
    if g.is_empty: return []
    if g.geom_type == 'Polygon': return [g]
    return [p for q in getattr(g,'geoms',[]) for p in polys(q)]
R2 = lambda v: round(float(v), 2)
pt = lambda c: [R2(c[0]), R2(c[1])]

# ---------------------------------------------------------------- terrain
def sampler(z, sigma):
    d = np.load(f'mapraw/dem{z}.npz'); h = gaussian_filter(d['h'].astype('f8'), sigma) if sigma else d['h'].astype('f8'); k = 2**z
    def f(X, Z):
        lon, lat = np.asarray(X)/KX+LON0, -np.asarray(Z)/KZ+LAT0
        px = ((lon+180)/360*k-d['x0'])*256-.5
        py = ((1-np.arcsinh(np.tan(np.radians(lat)))/math.pi)/2*k-d['y0'])*256-.5
        return map_coordinates(h, [py, px], order=1, mode='nearest')
    return f

def along(g, step):
    n = max(2, int(g.length/step)+1); d = np.linspace(0, g.length, n)
    return d, np.array([g.interpolate(x).coords[0] for x in d])

def snap_stream(g, dem):
    """Mapped streams are a few metres out in places: slide each point sideways into the bottom of the surveyed channel."""
    if g.length < 12: return g
    d, p = along(g, 5); t = np.gradient(p, axis=0); t /= np.maximum(np.hypot(*t.T), 1e-6)[:,None]; nrm = np.column_stack([-t[:,1], t[:,0]])
    o = np.arange(-8, 8.1, 1); q = p[:,None]+nrm[:,None]*o[None,:,None]; h = dem(q[...,0], q[...,1])+.012*np.abs(o)
    off = o[h.argmin(1)]; off = gaussian_filter(off, 1.6, mode='nearest')
    return LineString(p+nrm*off[:,None])

def bake_dem(edges, streams, ponds, roads):
    """Heights from the Environment Agency LIDAR, plus the two things a bare-earth survey leaves out: bridge decks and a level water surface."""
    fine, coarse = sampler(15, .55), sampler(12, .8)
    xs, zs = np.arange(-HX, HX+1, CELL), np.arange(-HZ, HZ+1, CELL); X, Z = np.meshgrid(xs, zs); a = fine(X, Z)
    P = shapely.points(X.ravel(), Z.ravel()); T = STRtree(P); flat = a.ravel()
    raw = flat.copy()
    for e, d0, d1 in edges:                                  # road bridges: carry the road straight across the gap
        g = LineString(e['p']); L = g.length; d0, d1 = max(0, d0-9), min(L, d1+9)
        if d1-d0 < 3: continue
        A, B = (g.interpolate(x) for x in (d0, d1)); ha, hb = fine([A.x, B.x], [A.y, B.y]); w = e['w']/2+e['v']
        for i in T.query(substring(g, d0, d1).buffer(w+6), predicate='contains'):
            t = min(1, max(0, (g.project(P[i])-d0)/(d1-d0))); y = ha+(hb-ha)*t; k = min(1, max(0, (w+6-g.distance(P[i]))/3))
            if y > flat[i]: flat[i] += (y-flat[i])*k
    # unlabelled culverts and small bridges: where a road profile has an impossible kink, regrade that stretch only
    look = lambda x, z: map_coordinates(flat.reshape(a.shape), [(np.asarray(z)+HZ)/CELL, (np.asarray(x)+HX)/CELL], order=1, mode='nearest')
    for _ in range(2):
        n = 0
        for e in roads:
            g = LineString(e['p'])
            if e['c'] in ('service','unknown','track') or g.length < 14: continue
            d, p = along(g, 2); h = look(p[:,0], p[:,1]); k = np.abs(h[4:]-2*h[2:-2]+h[:-4])/4
            if k.max() < .1: continue
            hot = np.zeros(len(d)); hot[2:-2][k > .1] = 1; hot = np.minimum(1, gaussian_filter(maximum_filter(hot, 13), 2))*np.clip(np.minimum(d, d[-1]-d)/6, 0, 1)
            t = gaussian_filter(median_filter(h, 17, mode='nearest'), 5, mode='nearest'); w = e['w']/2+e['v']; n += 1; near = T.query(g.buffer(w+5), predicate='contains')
            for i in near:
                q = g.project(P[i]); m = np.interp(q, d, hot)*min(1, max(0, (w+5-g.distance(P[i]))/3))
                if m > 0: flat[i] += (np.interp(q, d, t)-np.interp(q, d, h))*m
        print('regraded', n, 'road stretches')
    culvert = set(T.query([LineString(e['p']).buffer(e['w']/2+e['v']+3) for e in roads if e['c'] not in ('unknown','track')], predicate='contains')[1].tolist())   # water runs under roads, not through them
    for g in streams:
        for i in T.query(g.buffer(2.9), predicate='contains'):
            if int(i) in culvert: continue
            q = g.interpolate(g.project(P[i])); flat[i] = min(flat[i], float(fine([q.x], [q.y])[0])-.12)
    for g in ponds:
        ins = T.query(g, predicate='contains')
        if len(ins): flat[ins] = np.percentile(flat[ins], 20)-.1
    a = flat.reshape(a.shape).astype('<f4')
    fx = np.arange(-7000, 7001, 50); FX, FZ = np.meshgrid(fx, fx); b = coarse(FX, FZ).astype('<f4')
    with gzip.open(OUT/'terrain.bin.gz', 'wb') as fo:
        for g, hx, hz, st in ((a,HX,HZ,CELL),(b,7000,7000,50)):
            fo.write(struct.pack('<5i', g.shape[1], g.shape[0], hx, hz, st)); fo.write(g.tobytes())
    # how faithful is the grid the game walks on?
    rs = np.random.default_rng(1); u, v = rs.uniform(-HX, HX, 60000), rs.uniform(-HZ, HZ, 60000); ref = sampler(15, 0)(u, v)
    e = map_coordinates(raw.reshape(a.shape), [(v+HZ)/CELL, (u+HX)/CELL], order=1)-ref
    print(f'terrain {a.shape} {a.min():.1f}..{a.max():.1f} m, error against the survey: rms {e.std():.2f} m, 95% within {np.percentile(abs(e),95):.2f} m; changed cells {(abs(flat-raw)>.3).sum()}')

def build_rail(seg):
    """Track centre lines at surveyed height, level across bridges; tunnels are left out."""
    dem = sampler(15, .8); out = []; bed = []; bx = box(-HX+3, -HZ+3, HX-3, HZ-3)
    for s in seg:
        if s['subtype'] != 'rail' or s['g'].geom_type != 'LineString': continue
        g = s['g']; L = g.length; fl = [(f['values'], f['between'] or [0,1]) for f in s['rail_flags'] or []]
        tun = [b for v, b in fl if 'is_tunnel' in v]; br = [b for v, b in fl if 'is_bridge' in v]
        d, p = along(g, 5); f = d/L; keep = shapely.contains_xy(bx, p[:,0], p[:,1])
        for a, b in tun: keep &= ~((f >= a) & (f <= b))
        h = dem(p[:,0], p[:,1]); onb = np.zeros(len(d), bool)
        for a, b in br:
            m = (d >= a*L-6) & (d <= b*L+6); onb |= m; i = np.flatnonzero(m)
            if len(i) and i[0] > 0 and i[-1] < len(d)-1: h[i] = np.interp(d[i], [d[i[0]-1], d[i[-1]+1]], [h[i[0]-1], h[i[-1]+1]])
        h = gaussian_filter(h, 3)                             # track is graded: no bumps
        i = 0
        while i < len(d):
            if not keep[i]: i += 1; continue
            j = i
            while j+1 < len(d) and keep[j+1]: j += 1
            if j-i > 2:
                out.append([[R2(p[k,0]), R2(p[k,1]), R2(h[k]), int(onb[k])] for k in range(i, j+1)])
                k = i
                while k < j:
                    if onb[k]: k += 1; continue
                    m = k
                    while m < j and not onb[m+1]: m += 1
                    if m > k: bed.append(LineString(p[k:m+1]).buffer(2.3, cap_style='flat'))
                    k = m+1
            i = j+1
    print('rail', len(out), 'tracks', round(sum(len(t) for t in out)*5), 'm'); return out, bed

def build_canopy():
    """Real tree positions and heights from the 1 m canopy model, tallest first, spaced by crown size; and the wooded ground beneath."""
    d = np.load('mapraw/canopy.npz'); W, S, E, N = d['b']; raw = d['h'].astype('f4'); H, WW = raw.shape
    c = gaussian_filter(raw, 1.0); mpp = (E-W)*KX/WW; my = math.asinh(math.tan(math.radians(N))); sy = math.asinh(math.tan(math.radians(S)))
    def world(r, q):
        lat = np.degrees(np.arctan(np.sinh(my-(r+.5)/H*(my-sy)))); return (W+(q+.5)/WW*(E-W)-LON0)*KX, -(lat-LAT0)*KZ
    rs = np.random.default_rng(3); peak = (c == maximum_filter(c, 5)) & (c > 2.6); r1, q1 = np.nonzero(peak); r2, q2 = np.nonzero(c > 3.2); m = rs.random(len(r2)) < .12; r2, q2 = r2[m], q2[m]
    o1, o2 = np.argsort(-c[r1,q1]), rs.permutation(len(r2)); R, Q = np.r_[r1[o1], r2[o2]], np.r_[q1[o1], q2[o2]]
    taken = np.zeros(c.shape, bool); T = []
    for r, q in zip(R, Q):
        if taken[r, q]: continue
        h = float(c[r, q]); k = max(2, int((1.9+.29*h)/mpp)); T.append((r, q, max(h, float(raw[max(0,r-2):r+3, max(0,q-2):q+3].max())*.95)))
        a, b = max(0, r-k), max(0, q-k); yy, xx = np.ogrid[a-r:min(H, r+k+1)-r, b-q:min(WW, q+k+1)-q]; taken[a:r+k+1, b:q+k+1] |= yy*yy+xx*xx <= k*k
    T = np.array(T); x, z = world(T[:,0], T[:,1])
    # woodland floor: broad areas under closed canopy
    f = gaussian_filter((c > 4).astype('f4'), 5/mpp)[::3, ::3] > .55; import rasterio.features as rf
    wood = []
    for g, v in rf.shapes(f.astype('u1'), mask=f):
        rings = []
        for ring in g['coordinates']:
            a = np.array(ring); X, Z = world(a[:,1]*3-.5, a[:,0]*3-.5); rings.append(np.column_stack([X, Z]))
        p = Polygon(rings[0], rings[1:]).buffer(0)
        if p.area > 250: wood += polys(p.buffer(2).buffer(-2).simplify(1.2))
    print('canopy', len(T), 'trees, tallest', T[:,2].max().round(1), 'm; woodland', round(sum(w.area for w in wood)/1e4), 'ha'); return x, z, T[:,2], wood

# ---------------------------------------------------------------- roads
WIDTH = dict(trunk=7.4, primary=7.4, secondary=7.0, tertiary=6.6, unclassified=6.2, residential=5.6,
             living_street=5, service=3.8, unknown=3.6, track=3)
PAVEMENT = dict(trunk=2.4, primary=2.2, secondary=2.1, tertiary=2, unclassified=1.8, residential=1.8, living_street=1.5)

BRIDGES = []
def build_roads(seg):
    use = collections.Counter(); roads = []; foot = []
    for s in seg:
        if s['subtype'] != 'road' or s['g'].geom_type != 'LineString': continue
        if s['class'] in WIDTH:
            roads.append(s)
            for c in s['connectors']: use[c['connector_id']] += 1
        elif s['subclass'] not in ('sidewalk','crosswalk'): foot.append(s)
    nodes, nid, edges = [], {}, []
    def node(c, p):
        if c not in nid: nid[c] = len(nodes); nodes.append(pt(p))
        return nid[c]
    for s in roads:
        g, L = s['g'], s['g'].length
        cs = sorted(s['connectors'], key=lambda c: c['at'])
        keep = [c for c in cs if use[c['connector_id']] > 1 or c['at'] in (0.0, 1.0)]
        ow = 0
        for r in s['access_restrictions'] or []:
            w = r['when'] or {}
            if r['access_type']=='denied' and w.get('heading') and not w.get('mode') and not w.get('vehicle') and not r['between']:
                ow = 1 if w['heading']=='backward' else -1
        w = WIDTH[s['class']]
        if ow and s['class'] in ('trunk','primary','secondary','tertiary'): w = min(w, 6.4)
        mph = 30
        for q in s['speed_limits'] or []:
            if q['max_speed']: mph = q['max_speed']['value']
        for a, b in zip(keep, keep[1:]):
            line = substring(g, a['at']*L, b['at']*L)
            if line.geom_type != 'LineString' or line.length < .5: continue
            c = list(line.coords)
            if ow == -1: c = c[::-1]
            A, B = (a, b) if ow != -1 else (b, a)
            for f in s['road_flags'] or []:
                if 'is_bridge' in f['values']:
                    lo, hi = f['between'] or [0,1]; lo, hi = max(lo, a['at']), min(hi, b['at'])
                    if hi > lo: BRIDGES.append((len(edges), (lo-a['at'])*L if ow != -1 else (b['at']-hi)*L, (hi-a['at'])*L if ow != -1 else (b['at']-lo)*L))
            edges.append(dict(a=node(A['connector_id'], c[0]), b=node(B['connector_id'], c[-1]), p=[pt(q) for q in c],
                w=w, c=s['class'], n=s['name'] or '', o=int(ow != 0), s=mph, v=PAVEMENT.get(s['class'], 0),
                k=s['subclass'] or ''))
    return nodes, edges, foot

# ---------------------------------------------------------------- buildings
def rect_cover(poly):
    """Cover a footprint with a few rectangles in its dominant orientation; each gets its own pitched roof."""
    c = np.array(poly.exterior.coords); d = np.diff(c, axis=0); ln = np.hypot(*d.T)
    ang = np.arctan2(d[:,1], d[:,0]) % (math.pi/2)
    a4 = math.atan2((ln*np.sin(4*ang)).sum(), (ln*np.cos(4*ang)).sum())/4
    o = poly.centroid
    q = affinity.rotate(poly, -a4, origin=o, use_radians=True)
    def snap(v):
        v = np.sort(v); out = [[v[0]]]
        for x in v[1:]: (out[-1].append(x) if x-out[-1][-1] < .7 else out.append([x]))
        return np.array([np.mean(g) for g in out])
    qc = np.array(q.exterior.coords); xs, ys = snap(qc[:,0]), snap(qc[:,1])
    if len(xs) < 2 or len(ys) < 2 or len(xs)*len(ys) > 700: return [], 0
    mx, my = np.meshgrid((xs[1:]+xs[:-1])/2, (ys[1:]+ys[:-1])/2, indexing='ij')
    ins = shapely.contains_xy(q, mx.ravel(), my.ravel()).reshape(mx.shape)
    todo = ins.copy(); out = []
    for _ in range(9):
        best = (0,)
        for i in range(len(xs)-1):
            for j in range(len(ys)-1):
                if not ins[i,j]: continue
                jm = len(ys)-1
                for i2 in range(i, len(xs)-1):
                    k = j
                    while k < jm and ins[i2,k]: k += 1
                    jm = k
                    if jm == j: break
                    gain = sum((xs[u+1]-xs[u])*(ys[v+1]-ys[v]) for u in range(i,i2+1) for v in range(j,jm) if todo[u,v])
                    ar = (xs[i2+1]-xs[i])*(ys[jm]-ys[j]); sc = gain*.9+ar*.1 if gain > 0 else 0
                    if sc > best[0]: best = (sc, i, i2+1, j, jm)
        if best[0] < 5: break
        _, i, i2, j, j2 = best; todo[i:i2, j:j2] = False
        if xs[i2]-xs[i] < 1.4 or ys[j2]-ys[j] < 1.4: continue
        out.append((xs[i], xs[i2], ys[j], ys[j2]))
    cov = shapely.union_all([box(a,c,b,d) for a,b,c,d in out]) if out else Polygon()
    ok = cov.intersection(q).area/q.area if cov.area < q.area*1.12 else 0
    res = []
    for a,b,c_,d_ in out:
        m = affinity.rotate(Point((a+b)/2,(c_+d_)/2), a4, origin=o, use_radians=True)
        res.append([m.x, m.y, a4, (b-a)/2, (d_-c_)/2])
    return res, ok

PEND = []
def shop_looks(blds):
    """Known shopfronts from tools/shops.json, checked against the signs actually on the map."""
    L = {k: v for k, v in json.loads(pathlib.Path(__file__).with_name('shops.json').read_text('utf-8')).items() if k[0] != '_'}; on = {s[0] for b in blds for s in b.get('s', [])}
    keys = {'fascia','text','label','front','door','shutter','awning','hanging','upper','upperColour','windows','source'}
    for k, v in L.items():
        if k not in on: raise SystemExit(f'shops.json: no shop called {k!r} on the map')
        if set(v)-keys: raise SystemExit(f'shops.json: {k}: unknown {set(v)-keys}')
        for c in ('fascia','text','front','upperColour'):
            if c in v: v[c] = int(v[c], 16)
    print('real shopfronts', len(L), 'of', len(on)); return L

# Public-facing places only (shops, pubs, churches, schools). Names are matched to the map's own place records.
SIGNS = """Nisa Local|Colley Gate Pharmacy|Chainmakers Fish And Chips Shop|Colley-Vape|Costcutter - The Broadstone|Paint & Barrel|
The Wicklow Witch|Sam's hair salon|Domestic Appliance Repair Centre|Party Occasions|Vakas Balti|Grill Box - B63|World of Pizza|
The Little Chop House|Chinnar Balti Tandoori|Windmill Supermarket|Vision male image and grooming|Vintage Gamer|Fixit-geek|
Bud-dys|Oshenna|Windmill Launderette and Dry Cleaners|Builders Mart|Che Bello|Windmill Hill Post Office|Colley Gate Computers|
Gate barber’s|Round Of Beef Free House|GS Convenience|CRW Barbers|Bhandal Dental Practice|Beecher's Chippy|Premier Convenience|
The Gift Horse|Halesowen Roofing|Golden Cup|Rainbow Street|Ants Antiques & Secondhand Furniture|RS Motors and Parts|Decorrum|
Cradley Library|Cradley Community Centre|St Peter's Church|Colley Lane Fish Bar|The Chainmaker|Overend Methodist Church|
Randhawa Conveniences Store|Haden Vale Pharmacy|Drive In Autocentres|Cradley Church of England Primary School|
The Elms Health Centre|Timbertree Primary School|West Midlands Hospital|Lyde Green Tyres|Flooring Surgeons|Angel Ales|
Black Country Caravans and Camping|Cradley Sports & Social Club"""
SIGNS = {s.strip() for s in SIGNS.replace('\n','').split('|')}
SHORT = {'Costcutter - The Broadstone':'Costcutter','Chainmakers Fish And Chips Shop':'Chainmakers Fish & Chips','Round Of Beef Free House':'Round Of Beef',
 'Gate barber’s':"Gate Barber's",'Windmill Launderette and Dry Cleaners':'Windmill Launderette','Vision male image and grooming':'Vision Grooming',
 'Ants Antiques & Secondhand Furniture':"Ants Antiques",'Windmill Hill Post Office':'Post Office','Domestic Appliance Repair Centre':'Appliance Repairs',
 'Cradley Church of England Primary School':'Cradley CE Primary School','Grill Box - B63':'Grill Box','Randhawa Conveniences Store':'Randhawa Stores',
 'Black Country Caravans and Camping':'Black Country Caravans','Colley-Vape':'Colley Vape','World of Pizza':'Saporito'}
# Real left-to-right order, seen from the road, where the map pins get it wrong.
ORDER = {n: i for row in (['Saporito','Grill Box','Vakas Balti'],) for i, n in enumerate(row)}
CIVIC = ('Library','Centre','Church','School','Hospital','Club','Methodist')

# No real business, school or church is named in the game. Signs are swapped for made-up ones once everything has been matched.
# Trade words matter: Interior.Theme and World.Wares read them to pick the rooms and the window stock.
MADE_UP = {'The Park Lane Tavern': 'The Crooked Kettle Tavern', 'Cradley Community Centre': 'The Big Room Community Centre', "Little Hands Children's Centre": "Wobbly Blocks Children's Centre",
 'Cradley Library': 'Town Library', 'Cradley Sports & Social Club': 'Bostin Sports & Social Club', 'The Elms Health Centre': 'Nettlebed Health Centre',
 "St Peter's Church": "St Wulfgar's Church", 'Serviceline Midlands': 'Spanner & Daughters', 'Cradley CE Primary School': 'Anvil Rise Primary School',
 'Angel Ales': 'Cloudy Pint Ales', 'Overend Methodist Church': 'Lantern Row Church', 'Randhawa Stores': 'Odds & Ends Stores',
 'Drive In Autocentres': 'Bodge It Autocentre', 'Timbertree Primary School': 'Conker Bank Primary School', 'Haden Vale Pharmacy': 'Sniffles Pharmacy',
 'Black Country Caravans': 'Wobbly Wheels Caravans', 'The Chainmaker': 'The Rusty Link', 'Colley Lane Fish Bar': 'The Slippery Haddock Fish Shop',
 'Lyde Green Tyres': 'Roundabout Tyres', 'Party Occasions': 'Pop Goes The Party', 'West Midlands Hospital': 'Thistledown Hospital',
 'Premier Convenience': 'Top Of The Hill Convenience', 'The Gift Horse': 'The Ribbon Box', 'Decorrum': 'Paste & Paper',
 'The Laurels': 'The Magpies', 'Windmill Supermarket': 'Sunny Side Supermarket', 'Chinnar Balti Tandoori': 'Ginger Lantern Balti',
 'The Little Chop House': 'The Merry Puddler', 'Saporito': 'Wonky Slice Pizza', 'Grill Box': 'Hot Coals Grill',
 'Vakas Balti': 'Copper Ladle Balti', 'The Wicklow Witch': 'The Cackling Crow Inn', 'Paint & Barrel': 'Doodles & Daubs',
 'Appliance Repairs': 'Plugs & Fuses Repairs', 'Vision Grooming': 'Sharp Side Grooming', 'Vintage Gamer': 'Vintage Gamer',
 'Fixit-geek': 'Cracked Screen Phones', "Sam's hair salon": 'Curl Up Hair Salon', 'Colleygate Barbers': 'Clipper Row Barbers',
 "Sam's": "Dolly's", 'Ants Antiques': 'Attic Treasure Antiques', 'Colley Gate Pharmacy': 'Spoonful Pharmacy',
 'Nisa Local': 'Nip In Stores', 'Colley Vape': 'Cumulus Vape', 'Golden Cup': 'Jade Teapot',
 'Chainmakers Fish & Chips': "Battered Bob's Fish & Chips", 'Rainbow Street': 'Marzipan Lane', 'RS Motors and Parts': 'Grease Monkey Motors',
 'PW Europarts': 'Nuts & Bolts Autoparts', 'Round Of Beef': 'Side Of Bacon', 'Halesowen Roofing': 'Slate Of The Art Roofing',
 'Windmill Launderette': 'Bubble Trouble Launderette', 'Oshenna': 'Velvet Moon', 'Bud-dys': "Buster's",
 'Flooring Surgeons': 'Underfoot Flooring', 'Builders Mart': 'Brick & Bag Builders', 'Che Bello': 'Fancy That',
 'Post Office': 'Parcels & Post', 'GS Convenience': 'Open Late Convenience', 'CRW Barbers': 'Short Back Barbers',
 'Bhandal Dental Practice': 'Pearly Row Dental Practice', 'Colley Gate Computers': 'Control Alt Computers', "Gate Barber's": 'The Hot Towel Barbers',
 "Beecher's Chippy": "Vinegar Joe's Fish Shop", 'Costcutter': 'Penny Pincher Stores', 'Maan News': 'Paper Round News',
 'Lutley Oak': 'The Stumpy Oak'}
def rename(blds):
    for b in blds:
        for s in b.get('s', []):
            if s[0] not in MADE_UP: raise SystemExit(f'MADE_UP has no name for {s[0]!r}')
            s[0] = MADE_UP[s[0]]

def load_scan(rects):
    """The 1 m LIDAR surface, aligned to the building footprints. None if it was not downloaded."""
    f = pathlib.Path('mapraw/dsm.npz')
    if not f.exists(): print('NO ROOF SCAN: roofs will be guessed'); return None
    from rasterio.warp import transform
    def osgb(x, z):
        lon, lat = np.atleast_1d(x)/KX+LON0, -np.atleast_1d(z)/KZ+LAT0
        e, n = transform('EPSG:4326', 'EPSG:27700', lon.ravel(), lat.ravel()); return np.array(e).reshape(lon.shape), np.array(n).reshape(lon.shape)
    d = np.load(f); s = roofs.Scan(d['h'], float(d['e0']), float(d['n1']), osgb)
    print('roof scan aligned: contrast %.2f m at shift %.2f, %.2f' % roofs.register(rects, s)); return s

def measure(rec, poly, scan, ground):
    """Replace guessed eaves, storeys and roof shape with measured ones. Returns False where the scan shows no building (newer than the survey)."""
    R = []
    for r in rec['r']:
        b = roofs.fit(r, scan)
        if b is None: return False
        R.append((r[3]*r[4], b))
    if not R:
        c = poly.representative_point(); x0, y0, x1, y1 = poly.bounds; X, Z = np.meshgrid(np.arange(x0, x1, 1.5), np.arange(y0, y1, 1.5)); k = shapely.contains_xy(poly.buffer(-.6), X, Z)
        h = scan(X[k], Z[k]) if k.sum() > 2 else scan([c.x], [c.y])
        if not np.isfinite(h).all() or np.median(h)-ground < 1.7: return False
        rec['y'] = R2(np.median(h)); return True
    main = max(R, key=lambda q: q[0])[1]
    if main['eave']-ground < 1.5 or main['eave']-ground > 45: return False
    rec['r'] = []
    for _, b in R:
        if b['eave']-ground < 1.2: b.update(eave=max(ground+2.1, min(main['eave'], ground+2.3)), rise=0., hip=(0,0), kind='flat')   # tree or gap in the scan: keep it low and flat
        c = b['chimney']; q = next(r for (_, o), r in zip(R, rec['r0']) if o is b)
        rec['r'].append([q[0], q[1], round(b['a'], 4), R2(b['hl']), R2(b['hw']), R2(b['eave']), R2(b['rise']), b['hip'][0], b['hip'][1], R2(c[0]) if c else 0, R2(c[1]) if c else 0])
    rec['y'] = R2(main['eave']); P = np.array(rec['p']); mid = (P+np.roll(P, -1, 0))/2; tops = []
    for m in mid:                                                # each wall stops at the eaves of the roof it carries
        best = (1.2, main['eave'])
        for r in rec['r']:
            c, s = math.cos(r[2]), math.sin(r[2]); u, v = (m[0]-r[0])*c+(m[1]-r[1])*s, -(m[0]-r[0])*s+(m[1]-r[1])*c; d = max(abs(u)-r[3], abs(v)-r[4])
            if -.6 < d < best[0]: best = (d, r[5])
        tops.append(R2(best[1]))
    rec['h'] = tops; kinds = collections.Counter(b['kind'] for _, b in R); STAT.update(kinds); ERR.extend(b['err'] for _, b in R)
    return True
STAT, ERR = collections.Counter(), []

def build_buildings(raw, edges, places):
    B = []
    for b in raw:
        for p in polys(b['g']):
            p = shapely.orient_polygons(p.buffer(0).simplify(.15)) if p.is_valid else None
            if p is None or p.geom_type != 'Polygon' or p.area < 6: continue
            c = p.centroid
            if abs(c.x) > HX-8 or abs(c.y) > HZ-8: continue
            B.append(dict(poly=p, cls=b['class'], h=b['height'], name=b['name']))
    ps = [b['poly'] for b in B]; tree = STRtree(ps)
    rl = [LineString(e['p']) for e in edges if e['c'] not in ('service','unknown','track')]
    rw = [e for e in edges if e['c'] not in ('service','unknown','track')]
    rt = STRtree(rl)
    signs = collections.defaultdict(list); seen = set(); where = {}
    for p in places:
        if p['name'] not in SIGNS or p['name'] in seen or p.get('operating_status') == 'permanently_closed': continue
        cand = [int(i) for i in tree.query(p['g'].buffer(22)) if ps[i].area > 28]
        if not cand: continue
        def cost(i):
            return ps[i].distance(p['g']) + 4*len(signs[i])*(ps[i].area < 160) - (6 if B[i]['cls']=='retail' else 0) + (5 if B[i]['cls'] in ('garage','garages') else 0)
        i = min(cand, key=cost)
        if ps[i].distance(p['g']) > 20: continue
        seen.add(p['name']); signs[i].append(SHORT.get(p['name'], p['name'])); where[p['name'] if p['name'] not in SHORT else SHORT[p['name']]] = p['g']
    print('signs placed', len(seen), 'missing', SIGNS-seen)
    out = []; gardens = []; fences = []
    for i, b in enumerate(B):
        p, cls, area = b['poly'], b['cls'], b['poly'].area
        rnd = random.Random(i*7919+13)
        near = [int(j) for j in tree.query(p.buffer(.5)) if j != i]
        res = cls in ('residential','house','semidetached_house','detached','apartments')
        if cls in ('garage','garages') or (cls is None and area < 34) or (res and area < 24): kind = 'garage'
        elif i in signs and not any(k in n for n in signs[i] for k in CIVIC): kind = 'shop'
        elif cls == 'retail': kind = 'shop' if area < 900 else 'shed'
        elif cls == 'industrial' or (area > 700 and not i in signs): kind = 'shed'
        elif cls in ('school','library','church') or i in signs: kind = 'civic'
        elif area > 330: kind = 'flats' if res else 'shed'
        else: kind = 'house'
        h = b['h'] or 0
        fl = 1 if kind=='garage' else 2
        if kind in ('house','shop') and h and h < 3.1 and area > 60: fl = 1
        if kind in ('house','flats','shop') and h > 8.2: fl = 3
        if kind == 'flats': fl = max(2, min(8, round(h/2.8))) if h else 3
        eave = {'garage':2.3,'shed':max(4.5, min(11, h+.8)),'civic':max(4.2, min(9, h))}.get(kind, fl*2.65+.15)
        c = np.array(p.exterior.coords)[:-1]
        c = c[::-1] if shapely.is_ccw(p.exterior) else c     # fixed winding: outward normal = (dz,-dx) of edge, checked below
        n = len(c); mids = (c+np.roll(c,-1,0))/2; dv = np.roll(c,-1,0)-c; ln = np.hypot(*dv.T)
        nor = np.column_stack([dv[:,1], -dv[:,0]])/np.maximum(ln,1e-6)[:,None]
        k = int(ln.argmax())
        if p.contains(Point(mids[k]+nor[k]*.05)): nor = -nor
        # which wall faces the street?
        front, bs = -1, 1e9; rd = None
        for e in range(n):
            if ln[e] < 2.2: continue
            m = Point(mids[e]); j = int(rt.nearest(m)); q = rl[j].interpolate(rl[j].project(m)); d = m.distance(q)
            v = np.array([q.x-m.x, q.y-m.y])/max(d,.01); dot = float(v@nor[e])
            if dot < .5: continue
            sc = d*(1.6-dot*.6) - min(ln[e], 8)*.5
            if sc < bs: front, bs, rd, fd = e, sc, j, d
        # each sign goes on the street wall nearest its own map point, favouring the main road and spreading along the frontage
        placed = []; load = collections.Counter()
        for nm in signs.get(i, []):
            best = None
            for e in range(n):
                if ln[e] < 3: continue
                m = Point(mids[e]); hit = None
                for j in rt.query(m.buffer(30)):
                    q = rl[j].interpolate(rl[j].project(m)); d = m.distance(q); v = np.array([q.x-m.x, q.y-m.y])/max(d,.01)
                    if d < 30 and float(v@nor[e]) > .6:
                        sc = d + 5*('trunk primary secondary tertiary'.split().index(rw[j]['c']) if rw[j]['c'] in ('trunk','primary','secondary','tertiary') else 5)
                        if hit is None or sc < hit: hit = sc
                if hit is None or any(ps[j].contains(Point(mids[e]+nor[e]*.6)) for j in near): continue
                a, bb = c[e], c[(e+1)%n]; w = LineString([a, bb]).distance(where[nm])
                sc = hit + w*.7 + (12 if (load[e]+1)*3.6 > ln[e] else 0)
                if best is None or sc < best[0]: best = (sc, e)
            if best: placed.append([nm, best[1]]); load[best[1]] += 1
            elif front >= 0: placed.append([nm, front])
        for e in load: # order along the wall
            grp = sorted([x for x in placed if x[1] == e], key=lambda x: LineString([c[e], c[(e+1)%n]]).project(where[x[0]])); 
            if all(x[0] in ORDER for x in grp): grp.sort(key=lambda x: ORDER[x[0]])
            placed = [x for x in placed if x[1] != e]+grp
        if load: front = load.most_common(1)[0][0]
        kinds = []
        for e in range(n):
            o = Point(mids[e]+nor[e]*.45)
            if any(ps[j].contains(o) for j in near): kinds.append(0); continue
            if front < 0: kinds.append(1); continue
            dot = float(nor[e]@nor[front]); kinds.append(2 if dot > .8 else 3 if dot < -.8 else 1)
        rects, cov = rect_cover(p) if (kind not in ('shed','flats') or area < 2500) else ([], 0)
        roof = []
        if rects and cov > .62:
            for t,(x,z,a,hl,hw) in enumerate(rects):
                u = np.array([math.cos(a), math.sin(a)]); along = hl >= hw
                if t == 0 and kind in ('house','shop'):     # terraces and semis: ridge runs through to the neighbour
                    for j in near:
                        if ps[j].area < 25: continue
                        v = np.array([ps[j].centroid.x-x, ps[j].centroid.y-z]); v /= max(np.hypot(*v), .01)
                        if abs(v@u) > .85: along = True; break
                        if abs(v@u) < .5: along = False; break
                roof.append([R2(x), R2(z), round(a if along else a+math.pi/2, 4), R2(hl if along else hw), R2(hw if along else hl)])
        rec = dict(p=[pt(q) for q in c], k=kind, f=fl, e=R2(eave), w=kinds, d=front, r=roof)
        if not roof or cov < .97:
            tr = shapely.constrained_delaunay_triangles(p); rec['t'] = [R2(v) for g in tr.geoms for q in list(g.exterior.coords)[:3] for v in q]
        if placed: rec['s'] = placed
        elif b['name'] and kind in ('civic','shop'): rec['s'] = [[b['name'], front]]
        if any(ps[j].area > 25 for j in near): rec['j'] = 1
        out.append(rec); PEND.append((rec, p))
        # front garden: boundary wall/hedge on one half, drive on the other
        if kind == 'house' and front >= 0:
            e = rw[rd]; off = e['w']/2+e['v']; D = fd-off
            if 2.2 < D < 16 and ln[front] < 25:
                m, t, no = mids[front], dv[front]/ln[front], nor[front]; W = max(ln[front], 5.2)/2
                side = 1 if rnd.random() < .5 else -1; dw = min(3.1, W)
                base = m+no*(D-.12)
                a0, a1 = base+t*side*W, base+t*side*(W-dw); b0, b1 = m+t*side*W, m+t*side*(W-dw)
                # timber fences: down one side of the back garden and across the end
                bk = -no; depth = max(float((q-m)@bk) for q in c); s0 = m+bk*(depth+.4)-t*side*W; L = rnd.uniform(9, 13)
                while L > 2.5:
                    ln2 = LineString([s0, s0+bk*L, s0+bk*L+t*side*2*W])
                    if len([j for j in tree.query(ln2, predicate='dwithin', distance=.25) if j != i]) == 0 and ln2.distance(rl[int(rt.nearest(ln2))]) > 5.5: break
                    L -= 1.5
                if L > 2.5: fences.append([*pt(s0), *pt(s0+bk*L), 3]); fences.append([*pt(s0+bk*L), *pt(s0+bk*L+t*side*2*W), 3])
                gardens.append(dict(i=len(out)-1, drive=Polygon([a0+no*.4, a1+no*.4, b1, b0]) if D > 3 else None,
                    wall=[pt(a1), pt(base-t*side*W)], t=rnd.choice([0,0,0,1,1,2]),
                    car=[*pt((a0+a1+b0+b1)/4), round(math.atan2(no[0], no[1]), 3)] if D > 5.2 and rnd.random() < .42 else None))
    scan = load_scan([r for b, p in PEND for r in b['r'][:1] if p.area > 45][::4])
    if scan:
        dtm = sampler(15, .55); n = 0
        for rec, p in PEND:
            rec['r0'] = rec['r']; g = float(np.median(dtm(*np.array(rec['p']).T)))
            if measure(rec, p, scan, g):
                n += 1; storeys = (rec['y']-g-.1)/2.65
                if rec['k'] in ('house','shop','flats'): rec['f'] = max(1, round(storeys))
            else: rec['r'] = [r[:5] for r in rec['r0']]
            del rec['r0']
        print(f'measured {n}/{len(PEND)} buildings, roofs {dict(STAT)}, median fit error {np.median(ERR):.2f} m; storeys', sorted(collections.Counter(b['f'] for b, _ in PEND if b['k'] == 'house').items()))
    return out, gardens, B, fences

# ---------------------------------------------------------------- ground surfaces
G = {}
def init(layers, lt): G['L'] = layers; G['T'] = lt
def bake_tile(t):
    ix, iz = t; x0, z0 = -HX+ix*TILE, -HZ+iz*TILE; bx = box(x0, z0, x0+TILE, z0+TILE)
    done = Polygon(); parts = []
    for typ, geoms, tree in zip(G['T'], G['L'], TREES):
        if geoms is None: g = bx
        else:
            idx = tree.query(bx)
            if len(idx) == 0: continue
            g = areal(shapely.union_all([geoms[i] for i in idx], grid_size=.01).intersection(bx))
        g = areal(shapely.set_precision(g.difference(done, grid_size=.01), .01))
        if g.is_empty or g.area < .05: continue
        parts.append((typ, g)); done = areal(shapely.union_all([done, g], grid_size=.01))
    tris = collections.defaultdict(list); kerb = []; ras = np.zeros((TILE*2, TILE*2), 'u1')
    for typ, g in parts:
        for p in polys(g):
            im = Image.new('1', (TILE*2, TILE*2)); d = ImageDraw.Draw(im); f = lambda r: [((x-x0)*2-.5, (z-z0)*2-.5) for x, z in r.coords]
            d.polygon(f(p.exterior), fill=1)
            for h in p.interiors: d.polygon(f(h), fill=0)
            m = np.asarray(im); ras[m & (ras == 0)] = typ+1
        for cx in range(TILE//CELL):
            for cz in range(TILE//CELL):
                cb = box(x0+cx*CELL, z0+cz*CELL, x0+(cx+1)*CELL, z0+(cz+1)*CELL)
                q = g.intersection(cb)
                for p in polys(q):
                    if p.area < .002: continue
                    for tr in shapely.constrained_delaunay_triangles(p).geoms:
                        c = list(tr.exterior.coords)[:3]
                        if (c[1][0]-c[0][0])*(c[2][1]-c[0][1])-(c[1][1]-c[0][1])*(c[2][0]-c[0][0]) > 0: c = c[::-1]
                        tris[typ] += c
                if typ == ROAD and not q.is_empty:
                    ex, ez = (x0+cx*CELL, x0+(cx+1)*CELL), (z0+cz*CELL, z0+(cz+1)*CELL)
                    inner = lambda a, b: not any(abs(a[0]-v)+abs(b[0]-v) < .03 for v in ex) and not any(abs(a[1]-v)+abs(b[1]-v) < .03 for v in ez)
                    for p in polys(q):
                        for ring in [shapely.orient_polygons(p).exterior, *shapely.orient_polygons(p).interiors]:
                            rc = list(ring.coords)
                            for a, b in zip(rc, rc[1:]):
                                if math.dist(a, b) > .03 and inner(a, b): kerb += [*a, *b]
    ras[ras == 0] = 1; ras -= 1
    blob = b''
    for typ, v in sorted(tris.items()):
        a = np.round(np.array(v, 'f8')*100).astype('<i4'); u, inv = np.unique(a, axis=0, return_inverse=True)
        blob += struct.pack('<3i', typ, len(u), len(inv))+u.astype('<i4').tobytes()+inv.ravel().astype('<u2').tobytes()
    blob = struct.pack('<2i', ix, iz)+struct.pack('<2i', len(tris), len(kerb)//4)+blob+np.array(kerb, '<f4').tobytes()
    return ix, iz, blob, ras
TREES = []

def main():
    seg, land, lu, water, places, infra = (rows(n) for n in ('segment','land','land_use','water','place','infrastructure'))
    nodes, edges, foot = build_roads(seg)
    blds, gardens, B, fences = build_buildings(rows('building'), edges, places)
    print('nodes', len(nodes), 'edges', len(edges), 'buildings', len(blds), collections.Counter(b['k'] for b in blds))
    L = lambda e: LineString(e['p'])
    road = [L(e).buffer(e['w']/2, quad_segs=6) for e in edges]
    pave = [L(e).buffer(e['w']/2+e['v'], quad_segs=6, cap_style='flat') for e in edges if e['v']]
    kinds = lambda src, ks: [p for x in src for p in polys(x['g']) if (x['class'] in ks or x['subtype'] in ks)]
    paths = [f['g'].buffer(.9) for f in foot]
    dem = sampler(15, .4); inb = box(-HX,-HZ,HX,HZ)
    lines = [(w['class'], snap_stream(p, dem)) for w in water if 'Line' in w['g'].geom_type for p in getattr(w['g'].intersection(inb.buffer(40)), 'geoms', [w['g'].intersection(inb.buffer(40))]) if p.geom_type == 'LineString']
    ponds = [p for p in kinds(water, ('pond','reservoir','water','river','canal')) if p.area < 4e5]
    bake_dem([(edges[i], a, b) for i, a, b in BRIDGES], [g for _, g in lines], ponds, edges)
    streams = [g.buffer({'river':2.6,'canal':5}.get(c, .9)) for c, g in lines]+ponds
    tx, tz, th, canopy = build_canopy(); rail, bed = build_rail(seg)
    drives = [g['drive'] for g in gardens if g['drive'] is not None and g['drive'].is_valid]
    parking = [p for x in infra if x['class']=='parking' for p in polys(x['g'])]
    yard = kinds(lu, ('industrial','retail','pedestrian','hospital','construction'))+parking
    yard += [b['poly'].buffer(5) for b, r in zip(B, blds) if r['k'] == 'shop']
    woods = canopy
    fields = kinds(lu, ('pitch','park','playground','recreation_ground','meadow','farmland','grass','cemetery','grave_yard','allotments','school'))
    stack = [(ROAD,road),(PAVE,pave),(DRIVE,drives),(RAIL,bed),(PATH,paths),(WATER,streams),(YARD,yard),(WOOD,woods),(FIELD,fields),(GRASS,None)]
    global TREES; TREES = [STRtree(g) if g else None for _, g in stack]
    nx, nz = 2*HX//TILE, 2*HZ//TILE
    ras = np.zeros((nz*TILE*2, nx*TILE*2), 'u1')
    with mp.get_context('fork').Pool(4, init, ([g for _, g in stack], [t for t, _ in stack])) as pool, gzip.open(OUT/'ground.bin.gz','wb',6) as fo:
        fo.write(struct.pack('<2i', nx, nz))
        for ix, iz, blob, r in pool.imap_unordered(bake_tile, [(x,z) for x in range(nx) for z in range(nz)], 8):
            fo.write(blob); ras[iz*TILE*2:(iz+1)*TILE*2, ix*TILE*2:(ix+1)*TILE*2] = r
    with gzip.open(OUT/'surface.bin.gz','wb',6) as fo: fo.write(struct.pack('<2i', ras.shape[1], ras.shape[0])+ras.tobytes())
    print('surfaces', np.bincount(ras.ravel(), minlength=10)//4)
    # trees: every one stands where the canopy survey has one
    rng = random.Random(5); bt = STRtree([b['poly'] for b in B]); trees = []
    for x, z, h in zip(tx, tz, th):
        if abs(x) > HX-3 or abs(z) > HZ-3 or ras[int((z+HZ)*2), int((x+HX)*2)] in (ROAD, WATER, RAIL, PATH): continue
        if len(bt.query(Point(x, z), predicate='dwithin', distance=1.3)): continue
        trees.append([R2(x), R2(z), R2(min(3.2, max(.33, h/7.6))), 5 if h > 6 and rng.random() < .07 else rng.randrange(5)])
    print('trees', len(trees))
    I = collections.defaultdict(list)
    for x in infra:
        if x['g'].geom_type == 'Point' and x['class'] in ('bus_stop','crossing','traffic_signals','post_box','bench','bollard'):
            if abs(x['g'].x) < HX and abs(x['g'].y) < HZ: I[x['class']].append(pt(x['g'].coords[0]))
    rename(blds)
    data = dict(nodes=nodes, edges=edges, buildings=blds, trees=trees, infra=I, rail=rail, look=shop_looks(blds),
        walls=[[*g['wall'][0], *g['wall'][1], g['t']] for g in gardens if g['t'] < 2]+fences, parked=[g['car'] for g in gardens if g['car']])
    with gzip.open(OUT/'map.json.gz','wt',9) as fo: json.dump(data, fo, separators=(',',':'))
if __name__ == '__main__': main()
