"""High-detail prop sets: the same props as street.py (street) and props.py (outdoor, office), rebuilt to the Written Style Bible in ArtSource/README.md
("High detail pass", props), then baked and exported.

Run from a command line (Blender 5.3), about ten minutes:
    blender -b --factory-startup --python ArtSource/Scripts/hd_props.py -- street [--report]
    blender -b --factory-startup --python ArtSource/Scripts/hd_props.py -- outdoor [--report]
    (also -- office, -- medical)

What it does:
- Builds the low-poly set first, exactly as its own script makes it, and exports it as PRP_<Set>_Collision.fbx: the game
  keeps colliding with those shapes, so collisions (and physics cost) stay the same however fine the look gets.
- Rebuilds every prop with HDProp: rounded, bevelled rims on every cylinder and disc, three-segment bevels on boxes,
  round parts with one edge every 3 cm, fan caps instead of n-gons, lumpy foliage and rocks, plus each prop's own
  secondary details (bolts, collars, caps, seams, hinges, trims: see EXTRAS).
- Fits each prop to its budget tier (Style Bible): over it, the prop is rebuilt coarser until it fits.
- Unwraps a "Detail" UV map across the whole set at one texel density and bakes one atlas for all of it:
  T_<Set>_Normal.png (wood grain, leaves, stone, paint, shingles...) and T_<Set>_Mask.png (R occlusion, G curvature,
  B roughness), the same channels as the characters.
- Saves ArtSource/Props/PRP_<Set>.blend, renders the preview, exports the FBX. Object names stay the same, so every
  prop already placed in a map keeps its mesh.
--report builds and prints the counts and budgets without baking or writing anything. --nobake writes everything but the maps
(quick checks of Unity's LODs; run again without it before committing).
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
H = {"__name__": "hd", "__file__": os.path.join(HERE, "hd.py")}                   # hd.py's character machinery (HDChar, catmull, curvature, weighted normals)
exec(compile(open(os.path.join(HERE, "hd.py"), encoding="utf-8").read(), "hd.py", "exec"), H)
S = {"__name__": "street", "__file__": os.path.join(HERE, "street.py")}    # street(), P, the prop palette
exec(compile(open(os.path.join(HERE, "street.py"), encoding="utf-8").read(), "street.py", "exec"), S)
LowP, PKEYS, R, T = S["P"], S["PKEYS"], Matrix.Rotation, Matrix.Translation


def palette_from_disk():
    """The shared prop palette as props.py made it: never written again here (Blender would save the glowing lamp
    cell, alpha 0, as opaque black)."""
    img = bpy.data.images.get("T_Props_Palette")
    if img: return img
    img = bpy.data.images.load(S["PTEX"], check_existing=True); img.name = "T_Props_Palette"; img.alpha_mode = 'CHANNEL_PACKED'
    return img


S["palette"] = palette_from_disk
PROJ, SRC = S["PROJ"], S["SRC"]

EDGE = .03            # target edge length on curves (m), at most 3x the old segment count
BEV_MAX = .03         # props bevel 22% of the smallest side like characters, but never rounder than 3 cm
SEG = 3
SHARP_ANGLE = 38.0
TEX_SIZE = 4096       # one atlas for the whole set
TEX_SIZES = {"office": 2048, "medical": 2048}   # per set: a smaller set gets a smaller atlas at the same density
UV_MARGIN = .0008     # gap between islands, as a share of the atlas: about 3 px at 4096
AO_FLOOR, CAVITY = .45, .35
FACETED = {"Gazebo", "StopSign"}          # 8-sided shapes that are octagons on purpose (radius 30 cm or more)
TIERS = (("Large", 6000, 3000, 1500), ("Medium", 2000, 1000, 500), ("Small", 600, 300, 0), ("Huge", 12000, 6000, 3000))


SLEEVES = {("TrafficCone", 'white')}   # stripes a few millimetres proud of the part they wrap
LANDMARKS = {"Statue", "Fountain", "BigTooth"}   # BigTooth: the dentist's mascot, a statue on a plinth
PACKED = {"Bookshelf", "Skeleton"}   # many separate parts (85 books; 40 bones): large tier, like a landmark
BEV_SOFT = .07           # upholstery is soft goods: rounder than the 3 cm cap on hard goods
SOFT = {("Sofa", 'orange'), ("Sofa", 'yellow'), ("OfficeChair", 'blue_d'), ("WaitingChairs", 'teal'),
        ("DentalChair", 'teal'), ("DentalChair", 'teal_d'), ("ExamTable", 'mint'), ("ChiroTable", 'blue_d'),
        ("SurgeryTable", 'teal'), ("SurgeryTable", 'teal_d'), ("SurgeryTable", 'white'), ("HospitalBed", 'white'), ("HospitalBed", 'sky')}   # props the map is built around: large tier whatever their size
# set name -> (function that builds it in street.py's namespace, short name for files, layout columns, spacing m)
SETS = {"street": ("street", "Street", 9, 6.5), "outdoor": ("outdoor", "Outdoor", 5, 13.0), "office": ("office", "Office", 6, 4.0),
        "medical": ("medical", "Medical", 5, 3.5)}
# LOD0 held under the tier where many small closed parts (door handles, mirrors, grille slats) keep Unity's LOD1 and
# LOD2 above half and a quarter: the five cars share one budget, so they stay alike
BUDGET = {"Car_Red": 5000, "Car_Blue": 5000, "Car_White": 5000, "Car_Taxi": 5000, "Ambulance": 5000,
          "JusticeScales": 1400, "Plant": 1650, "Sofa": 1400, "WaterCooler": 1450,
          "SinkCounter": 1500, "MedCabinet": 1500, "SurgeryLamp": 1600, "XrayScreen": 1700}
NO_DETAIL = {"FountainWater"}   # keeps its own see-through water material: no detail maps, no atlas space


def tier(dims, name=""):
    """Style Bible tiers by size: bounding box 3 m3 or more is large (gazebo, bridge, bus stop, tall lights),
    longest side under 0.6 m is small (litter), the rest medium (bins, signs, fence panels). Longest side 8 m or more
    is huge (the tank, the 12 m fountain): twice the large budget, the same density per metre as a car."""
    if max(dims) >= 8.0: return TIERS[3]
    if dims.x * dims.y * dims.z >= 3.0 or name[4:] in LANDMARKS or name[4:] in PACKED: return TIERS[0]
    if max(dims) < .6: return TIERS[2]
    return TIERS[1]


def unit_shape(n, p):
    return [(math.copysign(abs(math.cos(a)) ** (2 / p), math.cos(a)), math.copysign(abs(math.sin(a)) ** (2 / p), math.sin(a)))
            for a in (2 * math.pi * (k + .5) / n for k in range(n))]


def rounded_polygon(n, d):
    """Regular n-gon (circumradius 1, corners where the old loft put its points) with each corner rounded off over
    distance d: three points per corner on a quadratic curve."""
    C = [Vector((math.cos(2 * math.pi * (k + .5) / n), math.sin(2 * math.pi * (k + .5) / n))) for k in range(n)]
    pts = []
    for k in range(n):
        c, a, b = C[k], C[k - 1], C[(k + 1) % n]
        p1, p3 = c + (a - c).normalized() * d, c + (b - c).normalized() * d
        for t in (0, .5, 1):
            q = (1 - t) ** 2 * p1 + 2 * (1 - t) * t * c + t * t * p3; pts.append((q.x, q.y))
    return pts


def frame(a, b):
    """Matrix whose z runs from a to b (like kit's limb), and the length."""
    a, b = Vector(a), Vector(b); z = (b - a).normalized()
    x = (Vector((0, 0, 1)) if abs(z.y) > .9 else Vector((0, 1, 0))).cross(z).normalized(); y = z.cross(x)
    return T(a) @ Matrix((x, y, z)).transposed().to_4x4(), (b - a).length


class HDProp(H["HDChar"]):
    ALL = []
    coarse = {}       # name -> how many times the budget fit has made it coarser

    def __init__(s, name):
        super().__init__(name)
        s.grain = s.bm.faces.layers.int.new("grain")     # long axis of the part (0 x, 1 y, 2 z): wood grain runs along it
        s.parts = []; s.kind = "part"; s.exact = False; s.axis = 2
        k = HDProp.coarse.get(name, 0)
        s.drop = min(k, 3)                                # first fewer bevel segments and sides on small curves...
        s.edge = EDGE * 1.2 ** max(0, k - 3)              # ...then longer edges everywhere

    # ---- the same calls as props.P, at high detail
    def b(s, col, x, y, z, sx, sy, sz, bev=.012, rot=None, taper=1.0):
        if s.name == "Tank" and col == 'white': return          # the turret star: x_tank draws a real one
        if s.name == "Hedge":                                    # x_hedge models the leafy skin round a smaller core
            if col == 'green': return
            sx, sy, sz = 1.84, .56, .84
        if s.name in SKIP and SKIP[s.name](col, sx, sz): return     # parts the extras draw better (curved ribs, a real E, round wire)
        s.soft = (s.name, col) in SOFT
        s.book = s.name == "Bookshelf" and bev <= .003           # props.py's books: only the spine edges are rounded
        s.box("x", col, (x, y, z + sz / 2), (sx, sy, sz), bev, rot, taper); s.soft = s.book = False
    def cyl(s, col, x, y, z, r, h, n=10, r2=None): s.loft("x", col, T((x, y, z)), [(0, r, r), (h, r if r2 is None else r2, r if r2 is None else r2)], n)
    def rod(s, col, a, b, r=.02, n=6): s.cyl_ab(col, a, b, r, n)

    def limb(s, bone, color, a, b, r0, r1, n=8, cap=.5, flat=1.0):
        """Nearly flat-ended limbs (bottles, cans, rails) become cylinders with rounded rims: no dome rings to pay for."""
        if cap > .2: return super().limb(bone, color, a, b, r0, r1, n, cap, flat)
        M, L = frame(a, b); return s.loft(bone, color, M, [(0, r0, r0 * flat), (L, r1, r1 * flat)], n)
    def ball(s, col, x, y, z, rx, ry=None, rz=None, n=8, m=5): s.blob("x", col, (x, y, z), (rx, ry or rx, rz or rx), n, m)
    def legs(s, col, w, d, h, r=.025):
        for x in (-1, 1):
            for y in (-1, 1): s.b(col, x * w, y * d, 0, r * 2, r * 2, h, .004)

    # ---- extra shapes for the details
    def cyl_ab(s, col, a, b, r, n=10):
        """Cylinder from point a to point b, ends rounded."""
        M, L = frame(a, b); s.loft("x", col, M, [(0, r, r), (L, r, r)], n)

    def prism(s, col, a, b, r, n):
        """Exactly n-sided (nuts, bolts heads): not made round."""
        M, L = frame(a, b); s.exact = True; s.loft("x", col, M, [(0, r, r), (L, r, r)], n); s.exact = False

    def collar(s, col, centre, r, thick, axis='z', n=None):
        """Closed tube round a circle: bands, rims, collars."""
        c = Vector(centre); k = n or max(10, s.sides(8, r)); pts = []
        for i in range(k):
            a = 2 * math.pi * i / k; u, v = r * math.cos(a), r * math.sin(a)
            pts.append(c + (Vector((u, v, 0)) if axis == 'z' else Vector((0, u, v)) if axis == 'x' else Vector((u, 0, v))))
        s.tube("x", col, pts, thick, 3, closed=True)

    def bolt(s, x, y, z, r=.012, col='grey_d', face='-y'):
        """A hex bolt head 6 mm proud of a surface whose outside is at (x, y, z), facing -y, +y, +z, -x or +x."""
        d = {'-y': Vector((0, -1, 0)), '+y': Vector((0, 1, 0)), '+z': Vector((0, 0, 1)), '-x': Vector((-1, 0, 0)), '+x': Vector((1, 0, 0))}[face]
        p = Vector((x, y, z)); s.prism(col, p - d * .002, p + d * .006, r, 6)

    # ---- geometry
    def sides(s, n, reach):
        if s.exact: return n
        floor = ((8, 12, 16), (6, 10, 12), (6, 8, 10), (6, 6, 8))[s.drop][0 if reach < .03 else 1 if reach < .08 else 2]
        return max(n, min(n * SEG, max(floor, int(round(2 * math.pi * reach / s.edge)))))

    def bevel_of(s, m):
        """Bevel offset and segments for a part whose smallest side is m (Style Bible, props)."""
        soft = getattr(s, "soft", False)
        off = min(max(min((.3 if soft else .22) * m, BEV_SOFT if soft else BEV_MAX), .004), .45 * m)
        segs = max(1, (3 if m >= .05 else 2 if m >= .02 else 1) - min(s.drop, 2))
        return off, segs

    def round_ends(s, rows, thin=False):
        """Flat ends of a loft (discs, cylinders, plates) get a rounded rim instead of a sharp one. A thin sleeve round
        another part gets a 3 mm edge only: a wide rim would sink into the part it wraps."""
        def cap(r0, r1):
            t0, rx, ry, ox, oy = r0; L = abs(r1[0] - r0[0]); m = min(rx, ry)
            if m < .004 or L < 1e-4: return [r0]
            off, segs = (.003, 1) if thin else s.bevel_of(min(m, L)); sign = 1 if r1[0] >= t0 else -1
            return [(t0 + sign * (off - off * math.cos(th)), rx - off + off * math.sin(th), ry - off + off * math.sin(th), ox, oy)
                    for th in (math.pi / 2 * i / segs for i in range(segs + 1))]
        return cap(rows[0], rows[1]) + rows[1:-1] + cap(rows[-1], rows[-2])[::-1]

    def loft(s, bone, color, M, rings, n=10, p=2.0, poles=None, smooth=None, edge=None):
        rows = [tuple(r) + (0.0, 0.0)[len(r) - 3:] if len(r) < 5 else tuple(r) for r in rings]
        if smooth is None: smooth = poles is None and len(rows) >= 4     # long organic profiles (statue): smoothed
        if smooth: rows = H["catmull"](rows, 2)
        reach = max(max(r[1], r[2]) for r in rows)
        if poles is None: rows = s.round_ends(rows, (s.name, color) in SLEEVES)
        if s.name in FACETED and n == 8 and reach >= .3: shape = rounded_polygon(8, .06 / reach)
        else: shape = unit_shape(s.sides(n, reach), p)
        n2 = len(shape); V, F = [], []
        for t, rx, ry, ox, oy in rows:
            for u, v in shape: V.append(M @ Vector((ox + rx * u, oy + ry * v, t)))
        m = len(rows)
        for i in range(m - 1):
            for k in range(n2):
                q = (k + 1) % n2; F.append((i * n2 + k, i * n2 + q, (i + 1) * n2 + q, (i + 1) * n2 + k))
        ends = poles or ((rows[0][3], rows[0][4], rows[0][0]), (rows[-1][3], rows[-1][4], rows[-1][0]))
        for end, ring in ((0, 0), (1, m - 1)):
            V.append(M @ Vector(ends[end])); c = len(V) - 1
            for k in range(n2):
                q = (k + 1) % n2
                F.append((c, ring * n2 + q, ring * n2 + k) if end == 0 else (c, ring * n2 + k, ring * n2 + q))
        z = M.to_3x3() @ Vector((0, 0, 1)); s.axis = max(range(3), key=lambda i: abs(z[i]))
        return s._add(V, F, bone, color)

    def blob(s, bone, color, c, r, n=10, m=7, p=2.0, pv=2.0, rot=None):
        reach = max(r); mm = max(m, min(m * (3 if s.name in DENSE else 2), int(round(math.pi * reach / s.edge))))
        rings = []
        for i in range(1, mm):
            a = math.pi * i / mm; k = math.sin(a) ** (2 / pv); z = -math.cos(a)
            rings.append((math.copysign(abs(z) ** (2 / pv), z) * r[2], r[0] * k, r[1] * k))
        M = T(c) @ (rot.to_4x4() if rot else Matrix())
        s.kind = "blob"; out = s.loft(bone, color, M, rings, n, p, poles=((0, 0, -r[2]), (0, 0, r[2])), smooth=False); s.kind = "part"
        return out

    def box(s, bone, color, c, size, bevel=.01, rot=None, taper=1.0):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts:
            k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
        m = min(size)
        if getattr(s, "book", False):
            front = [f for f in t.faces if f.normal.y < -.9][0]
            bmesh.ops.bevel(t, geom=list(front.edges), offset=min(.004, .3 * m), segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
        elif not (s.drop >= 2 and max(size) < .04):           # under budget pressure, parts under 4 cm lose their bevel
            off, segs = s.bevel_of(m); off = min(max(bevel, off), .45 * m)
            bmesh.ops.bevel(t, geom=t.edges[:] + t.verts[:], offset=off, segments=segs, profile=.5, affect='EDGES', clamp_overlap=True)
        bmesh.ops.triangulate(t, faces=[f for f in t.faces if len(f.verts) > 4])
        t.verts.index_update(); Mr = rot.to_3x3() if rot else Matrix.Identity(3); M = T(c) @ Mr.to_4x4()
        longest = max(range(3), key=lambda q: size[q]); d = Mr @ Vector([1.0 if j == longest else 0.0 for j in range(3)])
        s.axis = max(range(3), key=lambda a: abs(d[a]))
        s._add([M @ v.co for v in t.verts], [[v.index for v in f.verts] for f in t.faces], bone, color); t.free()

    def ring(s, bone, color, c, rx, rz, w, depth, n=14, plane='xz', tilt=0.0):
        n2, ns = s.sides(n, max(rx, rz)), 6; V, F = [], []
        for k in range(n2):
            a = 2 * math.pi * (k + .5) / n2; ca, sa = math.cos(a), math.sin(a)
            for j in range(ns):
                b = 2 * math.pi * (j + .5) / ns; o, d = w * math.cos(b), depth * math.sin(b)
                q = Vector(((rx + o) * ca, d, (rz + o) * sa)) if plane == 'xz' else Vector(((rx + o) * ca, (rz + o) * sa, d))
                V.append(Vector(c) + Matrix.Rotation(tilt, 3, 'X') @ q)
        for k in range(n2):
            q = (k + 1) % n2
            for j in range(ns): F.append((k * ns + j, k * ns + (j + 1) % ns, q * ns + (j + 1) % ns, q * ns + j))
        s._add(V, F, bone, color)

    def revolve(s, color, r0, r1, z0, z1):
        """A ring wall (r0..r1 thick, z0..z1 high) turned round the z axis, with rounded edges: props.py builds the
        fountain's basin wall from 16 flat quads, which reads as a polygon at its size."""
        off, segs = s.bevel_of(min(r1 - r0, z1 - z0)); prof = []
        for (cr, cz, a0) in ((r1 - off, z0 + off, -90), (r1 - off, z1 - off, 0), (r0 + off, z1 - off, 90), (r0 + off, z0 + off, 180)):
            for i in range(segs + 1):
                a = math.radians(a0 + 90 * i / segs); prof.append((cr + off * math.cos(a), cz + off * math.sin(a)))
        n2 = s.sides(16, r1); m = len(prof); V, F = [], []
        for k in range(n2):
            a = 2 * math.pi * k / n2
            for r, z in prof: V.append(Vector((r * math.cos(a), r * math.sin(a), z)))
        for k in range(n2):
            q = (k + 1) % n2
            for j in range(m): F.append((k * m + j, q * m + j, q * m + (j + 1) % m, k * m + (j + 1) % m))
        s.ringwall = True; out = s._add(V, F, "x", color); s.ringwall = False; return out

    def _add(s, verts, faces, bone, color):
        if s.name == "Fountain" and len(verts) == 64 and not getattr(s, "ringwall", False):   # props.py's ringwall()
            rs = [math.hypot(v.x, v.y) for v in verts]; zs = [v.z for v in verts]
            return s.revolve(color, min(rs) / math.cos(math.pi / 16), max(rs), min(zs), max(zs))
        vs = [s.bm.verts.new(v) for v in verts]; u = S["uv_of"](color); ci = PKEYS.index(color)
        for f in faces:
            face = s.bm.faces.new([vs[i] for i in f]); face[s.surf] = ci; face[s.grain] = s.axis
            for l in face.loops: l[s.uv].uv = u
        s.parts.append((color, vs, s.kind)); s.axis = 2; return vs

    def done(s):
        if s.name in EXTRAS: EXTRAS[s.name](s)
        organic(s)
        bmesh.ops.triangulate(s.bm, faces=[f for f in s.bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        for f in s.bm.faces: f.smooth = True
        limit = math.radians(SHARP_ANGLE)
        for e in s.bm.edges: e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0.0) > limit)
        H["curvature"](s.bm)
        me = bpy.data.meshes.new("PRP_" + s.name); s.bm.to_mesh(me); s.bm.free(); me.materials.append(S["material"]())
        o = bpy.data.objects.new("PRP_" + s.name, me); HDProp.ALL.append(o); return o


# Foliage, rocks and crumpled paper: round parts pushed in and out along their normals by smooth noise, so the outline
# is lumpy instead of a perfect ellipsoid. (cells, amplitude m, noise frequency per m, also non-blob parts)
ORGANIC = {"Bush": (('green', 'green_l', 'green_d'), .09, 2.4, False), "TreeBig": (('green_l', 'green', 'olive'), .11, 1.5, False),
           "TreeAutumn": (('orange', 'yellow', 'red'), .09, 1.8, False), "PineTree": (('green_d',), .05, 2.6, True),
           "Rock": (('stone', 'stone_d'), .07, 3.0, False), "RockSmall": (('stone', 'stone_d'), .025, 6.0, False),
           "Litter_Paper": (('paper',), .022, 26.0, False), "Litter_Bag": (('white',), .05, 9.0, False),
           "Tree": (('green', 'green_l', 'green_d'), .1, 1.6, False), "Hedge": (('green', 'green_l'), .05, 3.5, False), "Planter": (('green', 'green_l', 'green_d'), .025, 9.0, False)}
DENSE = {"TreeBig", "TreeAutumn", "Tree"}               # crowns with rings close enough together to carry a second, smaller set of lumps
CRUMPLED = {"Litter_Paper", "Litter_Bag"}       # folds instead of lumps: sharp ridges between flat patches


def organic(s):
    spec = ORGANIC.get(s.name)
    if not spec: return
    cells, amp, freq, any_kind = spec; s.bm.normal_update()
    for color, vs, kind in s.parts:
        if color not in cells or not (kind == "blob" or any_kind): continue
        off = Vector((7.1, 3.3, 1.7))
        def lump(p):
            if s.name in CRUMPLED: return .35 - 1.6 * abs(noise.noise(p * freq + off))
            return noise.noise(p * freq + off) + (.45 * noise.noise(p * freq * 2.7 + off) if s.name in DENSE else 0.0)
        moves = [v.normal * amp * lump(v.co) for v in vs]
        for v, d in zip(vs, moves): v.co += d
        if s.name == "PineTree":                                    # nine drooping boughs round every skirt
            for v in vs:
                w = min(1.0, math.hypot(v.co.x, v.co.y)); k = math.cos(9 * math.atan2(v.co.y, v.co.x))
                v.co.x *= 1 + .07 * k * w; v.co.y *= 1 + .07 * k * w; v.co.z -= .09 * k * w


# ---- secondary details per prop (positions from street.py) -----------------------------------------------------
def x_dumpster(c):
    for y in (-.615, .615):
        for x in (-.88, .88): c.b('green_d', x, y, .2, .06, .03, 1.0, .01)          # corner stiffening ribs
    for x in (-.48, .48):
        for s in (-.15, .15): c.rod('black', (x + s, -.6, 1.255), (x + s, -.66, 1.25), .01)
        c.rod('black', (x - .17, -.66, 1.25), (x + .17, -.66, 1.25), .012)              # lid handles
        c.rod('grey_d', (x - .3, .64, 1.29), (x + .3, .64, 1.29), .022)                 # lid hinge barrels
    for x in (-.8, .8):
        for y in (-.45, .45): c.b('grey_d', x, y, .15, .16, .16, .02, .004)            # caster plates


def x_trashcan(c):
    for z, r in ((.12, .285), (.8, .307)): c.collar('black', (0, 0, z), r + .006, .008)
    c.collar('black', (0, 0, .985), .305, .012)


def x_recyclebin(c):
    for s in (-.12, .12): c.rod('blue_d', (s, -.345, 1.0), (s, -.375, 1.0), .01)
    c.rod('blue_d', (-.14, -.375, 1.0), (.14, -.375, 1.0), .012)
    for x in (-.2, .2): c.cyl_ab('blue_d', (x - .07, .35, .99), (x + .07, .35, .99), .018)


def x_can(c):
    for x in (-.058, .058): c.collar('grey_l', (x, 0, .034), .033, .003, 'x')
    c.b('grey_l', .064, .006, .028, .003, .012, .02, .001)


def x_bottle(c):
    c.rod('blue', (.128, 0, .04), (.15, 0, .04), .019)
    c.limb('x', 'white', (-.085, 0, .04), (.015, 0, .04), .0415, .0415, 8, .05)


def x_cup(c):
    c.collar('red', (.075, 0, .045), .046, .004, 'x')
    c.limb('x', 'wood_l', (-.02, 0, .045), (.03, 0, .045), .0398, .0437, 8, .02)


def x_pizza(c):
    c.b('wood_d', 0, -.212, .028, .38, .003, .004, .001); c.b('wood_d', .212, 0, .028, .003, .38, .004, .001)


def x_stopsign(c):
    c.ball('grey', 0, 0, 2.62, .037, .037, .02); c.cyl('grey_d', 0, 0, 0, .07, .02, 10)
    for z in (2.02, 2.52): c.b('grey_d', 0, .045, z, .1, .03, .06, .005)
    for z in (2.04, 2.56): c.bolt(0, -.022, z, .011, 'steel')


def x_streetsign(c):
    c.cyl('grey_d', 0, 0, 0, .08, .02, 10)
    for z in (2.78, 3.02):
        for zz in (z + .012, z + .208):
            for y in (-.017, .017): c.b('white', 0, y, zz - .006, .98, .004, .012, .001)
            for x in (-.017, .017): c.b('white', x, 0, zz - .006, .004, .98, .012, .001)


def x_trafficlight(c):
    c.cyl('grey_d', 0, 0, 0, .3, .03, 12); c.collar('grey', (0, 0, .32), .118, .01)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; c.bolt(.25 * math.cos(a), .25 * math.sin(a), .03, .016, 'grey', '+z')
    c.ball('grey_d', 5.3, 0, 5.3, .075); c.b('grey_d', .12, 0, 5.13, .06, .22, .34, .01)
    for x in (3.0, 5.0):
        c.collar('grey_d', (x, 0, 5.3), .078, .012, 'x')
        c.b('black', x, .165, 4.1, .6, .02, 1.1, .01)                                   # backplates
    c.b('grey_d', 0, -.11, 2.95, .08, .04, .5, .01)                                     # pedestrian head bracket


def x_streetlight(c):
    c.cyl('grey_d', 0, 0, 0, .26, .03, 12); c.collar('grey', (0, 0, .41), .1, .01); c.collar('grey', (0, 0, 6.8), .078, .012)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; c.bolt(.21 * math.cos(a), .21 * math.sin(a), .03, .015, 'grey', '+z')
    c.ball('grey', 0, 0, 7.0, .075)


def x_hydrant(c):
    for k in range(8):
        a = k * math.pi / 4; c.ball('grey_l', .132 * math.cos(a), .132 * math.sin(a), .665, .012)
    for k in range(6):
        a = k * math.pi / 3 + .3; c.bolt(.14 * math.cos(a), .14 * math.sin(a), .08, .012, 'grey_l', '+z')
    for a, b in (((.2, 0, .42), (.228, 0, .42)), ((-.2, 0, .42), (-.228, 0, .42)), ((0, -.2, .32), (0, -.228, .32))): c.prism('grey_l', a, b, .036, 5)
    c.prism('grey_l', (0, 0, .74), (0, 0, .795), .034, 5)


def x_mailbox(c):
    for s in (-.07, .07): c.rod('grey_d', (s, -.255, .99), (s, -.275, .99), .007)
    c.rod('grey_d', (-.08, -.275, .99), (.08, -.275, .99), .009)
    c.b('blue_d', 0, -.262, 1.02, .34, .025, .016, .004); c.b('blue_d', 0, 0, 1.092, .512, .512, .014, .004)
    for x in (-.2, .2):
        for y in (-.2, .2): c.b('blue_d', x, y, 0, .1, .1, .012, .003)


def x_bollard(c):
    c.cyl('white', 0, 0, .62, .114, .04, 10); c.cyl('grey_d', 0, 0, 0, .15, .02, 10)


def x_cone(c):
    c.cyl('white', 0, 0, .48, .081, .06, 10, .072)


def x_barrier(c):
    for x in (-.85, .85):
        for z in (.66, 1.06): c.bolt(x, -.031, z, .013)
        for y in (-.3, .3): c.b('grey_d', x, y, 0, .08, .1, .02, .004)
        c.b('grey_d', x, 0, 1.08, .04, .04, .08, .005)


def x_manhole(c):
    c.collar('black', (0, 0, .015), .405, .012)
    for x in (-.3, .3): c.cyl('black', x, 0, .013, .016, .006, 8)


def x_busstop(c):
    c.rod('grey_d', (-1.88, .88, 2.62), (1.88, .88, 2.62), .03)
    for x in (-.6, .6): c.b('grey', x, .68, .25, .05, .06, 2.15, .01)
    for z in (.2, 2.37): c.b('grey', 0, .68, z, 3.5, .06, .05, .01)
    c.b('grey', -1.75, 0, .25, .06, .05, 2.15, .01); c.b('grey', -1.75, 0, .2, .06, 1.4, .05, .01)
    for x in (-1.75, 1.75):
        for y in (-.68, .68): c.b('grey_d', x, y, 0, .16, .16, .015, .004)
    for d in (-.067, .067): c.b('wood_d', 0, .42 + d, .51, 2.4, .008, .003, .001)
    for z in (.683, .817): c.b('wood_d', 0, .594, z - .004, 2.4, .003, .008, .001)
    for x in (-1.22, 1.22): c.b('grey_d', x, .5, .45, .04, .3, .2, .008)               # bench ends


def x_picnic(c):
    for y in (-.2, 0, .2): c.b('wood_d', 0, y, .77, 1.8, .008, .002, .001)
    for y in (-.62, .62): c.b('wood_d', 0, y, .48, 1.8, .008, .002, .001)
    for x in (-.7, .7):
        for y in (-.3, -.1, .1, .3): c.bolt(x, y, .77, .011, 'grey_d', '+z')
        for y in (-.69, -.55, .55, .69): c.bolt(x, y, .48, .011, 'grey_d', '+z')


def x_newsbox(c):
    c.b('red_d', 0, -.226, .92, .4, .012, .02, .004); c.b('red_d', 0, -.226, .6, .4, .012, .02, .004)
    for x in (-.19, .19): c.b('red_d', x, -.226, .6, .02, .012, .34, .004)
    c.b('grey_d', 0, -.233, .52, .14, .02, .025, .005); c.b('grey_d', .14, -.1, 1.1, .14, .12, .06, .01)
    c.b('black', .14, -.1, 1.16, .05, .01, .002, .001)


def x_bikerack(c):
    for y in (-.3, .3):
        c.b('grey_d', 0, y, 0, 1.7, .06, .015, .004)
        for x in (-.82, .82): c.bolt(x, y, .015, .01, 'grey', '+z')


def x_paystation(c):
    for i in range(3):
        for j in range(3): c.b('black', -.04 + .04 * i, -.186, .94 + .035 * j, .03, .01, .025, .003)
    c.b('black', .12, -.186, .99, .06, .01, .008, .002); c.b('grey_d', 0, 0, 0, .54, .4, .05, .01)


def x_meter(c):
    c.ball('grey_l', 0, 0, 1.38, .1, .08, .04); c.b('grey_d', 0, -.085, 1.13, .05, .01, .06, .003)
    c.b('grey_d', 0, -.0795, 1.225, .14, .01, .105, .003); c.cyl('grey_d', 0, 0, 0, .07, .02, 8); c.collar('grey_d', (0, 0, 1.07), .043, .006)


def x_boomgate(c):
    c.cyl_ab('grey', (.3, -.13, 1.05), (.3, .13, 1.05), .07); c.b('yellow', 0, -.214, .15, .3, .008, .6, .003)
    c.b('grey_d', .1, -.222, .5, .03, .01, .05, .003); c.b('black', .3, 0, 4.2, .09, .07, .03, .006); c.b('grey_d', 0, 0, 0, .5, .5, .03, .008)


def x_gazebo(c):
    Rg = 3.4
    for k in range(8):                                   # ridge caps down the roof's eight corners
        a = math.radians(22.5 + 45 * k); ca, sa = math.cos(a), math.sin(a); nr, nz = .392, .92
        p0 = Vector((4.15 * ca, 4.15 * sa, 3.06)) + Vector((nr * ca, nr * sa, nz)) * .03
        p1 = Vector((.2 * ca, .2 * sa, 4.73)) + Vector((nr * ca, nr * sa, nz)) * .03
        c.tube("x", 'red', [p0, p0.lerp(p1, .5), p1], .035, 3)
        x, y = Rg * ca, Rg * sa
        c.b('white', x, y, .35, .22, .22, .08, .015, R(a, 3, 'Z')); c.b('white', x, y, 2.6, .22, .22, .15, .015, R(a, 3, 'Z'))


def x_slide(c):
    for x in (-.5, .5):
        for y in (-.5, .5): c.b('grey_d', x, y, 0, .16, .16, .015, .004)
        c.rod('grey_l', (x * .64, .5, 1.58), (x * .64, .5, 2.05), .025); c.rod('grey_l', (x * .64, .5, 2.05), (x * .64, .38, 2.12), .025)
    for x in (-.45, .45):
        for y in (-.45, .45): c.bolt(x, y, 1.58, .012, 'grey_d', '+z')


def x_swings(c):
    for x in (-.65, .65):
        for s in (-.2, .2): c.collar('grey_d', (x + s, 0, 2.45), .062, .012, 'x'); c.b('grey_d', x + s, 0, .44, .03, .2, .06, .005)
    for x in (-1.7, 1.7):
        for y in (-.85, .85): c.b('grey_d', x, y, 0, .16, .16, .02, .004)
    for x in (-1.8, 1.8): c.ball('red', x, 0, 2.45, .06)


def x_springrider(c):
    for k in range(6):
        a = k * math.pi / 3; c.bolt(.2 * math.cos(a), .2 * math.sin(a), .05, .012, 'grey', '+z')
    for x in (-1, 1): c.rod('black', (x * .11, -.25, .86), (x * .16, -.25, .86), .026)
    c.rod('red', (-.2, -.05, .5), (.2, -.05, .5), .015)


def x_sandtoys(c):
    for dx in (-.13, .13):
        for dy in (-.13, .13): c.b('sand', -.4 + dx, .1 + dy, .18, .07, .07, .05, .01)
    c.collar('red', (0, 0, .16), .121, .006)


def x_statue(c):
    for z in (1.02, 1.18, 1.34): c.ball('bronze_d', 0, -.243, z, .02, .012, .02)
    c.collar('bronze_d', (0, 0, 2.26), .133, .012)
    c.ball('bronze', 0, -.152, 2.07, .022, .032, .03)                                                  # nose
    for x in (-1, 1):
        c.ball('bronze_d', x * .036, -.142, 2.022, .04, .022, .017); c.ball('bronze_d', x * .055, -.13, 2.115, .017, .014, .02)   # moustache, eyes
        c.ball('bronze_d', x * .036, -.222, 1.868, .038, .022, .027)                                    # bow tie
        c.rod('bronze_d', (x * .135, -.232, 1.8), (x * .022, -.243, 1.44), .017)                         # lapels
    c.tube("x", 'bronze_d', [Vector((0, 0, 1.1)) + Vector((.345 * math.cos(a), .245 * math.sin(a), 0)) for a in (2 * math.pi * i / 24 for i in range(24))], .012, 3, closed=True)


def x_rock(c):
    c.ball('stone_d', .66, -.32, .05, .11, .09, .07); c.ball('stone', -.55, .3, .04, .08, .07, .05)


def x_lilypad(c):
    for k in range(5):
        a = .6 + k * 1.2; c.b('green_d', .17 * math.cos(a), .17 * math.sin(a), .02, .3, .012, .004, .001, R(a, 3, 'Z'))


def x_duck(c):
    c.ball('green_d', 0, -.15, .168, .046, .05, .05, 6, 4)      # neck: the low-poly head floated clear of the body
    for x in (-1, 1):
        c.ball('black', .042 * x, -.212, .261, .012)


def x_footbridge(c):
    L, Wb, rise, n = 9.0, 1.9, .55, 12
    for x in (-Wb / 2 + .05, Wb / 2 - .05):
        for i in range(0, n + 1, 2):
            t = -L / 2 + L * i / n; c.b('wood_d', x, t, rise * (1 - (t / (L / 2)) ** 2) + .95, .13, .13, .05, .01, None, .4)


def x_pine(c):
    c.ball('wood_d', 0, 0, .04, .22, .22, .1)


def x_treebig(c):
    c.ball('wood_d', 0, 0, .05, .34, .34, .14); c.limb('x', 'wood_d', (-.02, 0, 1.7), (-.8, -.35, 2.7), .08, .05, 6)


def x_treeautumn(c):
    c.ball('wood_d', 0, 0, .04, .25, .25, .11); c.limb('x', 'wood_d', (0, 0, 1.5), (.6, -.25, 2.2), .07, .045, 6)


def x_fenceiron(c):
    for x in (-1, 1): c.ball('gold', x, 0, 2.04, .045)


def x_post_caps(col, y):
    def f(c):
        for x in (-1, 1): c.b(col, x, y, 1.05 if col == 'white' else 1.95, .12, .12, .05, .01, None, .4)
    return f


def x_gate(col, latch=True):
    def f(c):
        for z in (.25, 1.5 if col != 'white' else .75): c.cyl('grey_d', -.012, .03, z, .02, .1, 8)
        if latch: c.b('grey_d', 1.14, -.04, .9, .05, .03, .1, .005)
    return f


def x_bankcounter(c):
    for x in (-1, 0, 1): c.b('wood_l', x, -.365, .2, .8, .012, .6, .004)
    c.b('black', 0, -.352, 0, 2.98, .022, .08, .005); c.rod('gold', (-1.52, -.41, 1.075), (1.52, -.41, 1.075), .012)


def x_atm(c):
    for i in range(3):
        for j in range(4): c.b('black', -.08 + .08 * i, -.43 + .03 * j, 1.03, .05, .02, .008, .002)
    c.b('grey_d', 0, -.33, 1.27, .44, .02, .32, .005, R(.2, 3, 'X')); c.b('black', 0, -.335, .7, .3, .03, .03, .006)
    c.b('grey_d', 0, -.4, 1.6, .7, .2, .03, .008)


def x_vault(c):
    c.cyl_ab('gold', (0, -.29, 1.25), (0, -.34, 1.25), .1)
    for k in range(3):
        a = k * math.pi / 3
        for sg in (-1, 1): c.ball('gold', sg * .4 * math.cos(a), -.29, 1.25 + sg * .4 * math.sin(a), .035)
    for z in (.55, 1.6): c.cyl('grey', 1.22, -.17, z, .06, .3, 10)


def x_safedeposit(c):
    c.b('grey_d', 0, 0, 0, 3.04, .54, .06, .01); c.b('grey_d', 0, 0, 2.14, 3.04, .54, .06, .01)


def x_cashcart(c):
    for x in (-.42, .42): c.rod('grey', (x, -.27, 1.05), (x, .27, 1.05), .02)
    for i in range(3):
        for j in range(2): c.b('white', -.28 + i * .28, -.13 + j * .26, .795, .05, .205, .13, .003)
    c.ball('rust', 0, 0, .57, .08, .08, .05)


def x_stanchion(c):
    c.cyl_ab('gold', (0, 0, .92), (.05, 0, .92), .022); c.collar('black', (0, 0, .006), .16, .006)


def x_flagpole(c):
    c.tube("x", 'white', [Vector((.065, 0, 1.2)), Vector((.065, 0, 6.9))], .004, 3)
    c.b('grey', .07, 0, 1.12, .02, .03, .14, .004)
    for z in (6.02, 6.88): c.ball('gold', .055, 0, z, .018)


def x_safe(c):
    c.b('grey_d', 0, -.355, .08, .58, .012, .66, .004)
    c.cyl_ab('black', (-.1, -.38, .45), (-.1, -.41, .45), .04); c.cyl_ab('gold', (.2, -.37, .47), (.2, -.4, .47), .03)
    for z in (.15, .55): c.cyl('grey', -.36, -.35, z, .022, .15, 8)


# ---- outdoor set (positions from props.py) ------------------------------------------------------------------------
CARS = {"Car_Red": ('red', 'red_d', False), "Car_Blue": ('blue', 'blue_d', False), "Car_White": ('white', 'grey', False),
        "Car_Taxi": ('yellow', 'grey_d', False), "Ambulance": ('white', 'red', True)}


def x_car(c):
    body, dark, van = CARS[c.name]
    seams, handles, mirror_y = ((-.98, .05), (-.1,), -1.5) if van else ((-.97, .2, 1.0), (.06, .86), -.95)   # clear of the arches
    for sx in (-1, 1):
        for y in seams: c.b(dark, sx * .932, y, .46, .006, .014, .36, .0015)                       # door shut lines
        for y in handles: c.b('grey_l', sx * .94, y, .72, .016, .14, .03, .006)                     # door handles
        c.rod(body, (sx * .9, mirror_y, .84), (sx * 1.0, mirror_y + .03, .9), .015)              # mirror arm and head
        c.b(body, sx * 1.04, mirror_y + .04, .86, .07, .05, .1, .015); c.b('sky', sx * 1.04, mirror_y + .07, .875, .05, .006, .07, .002)
        for y in (-1.45, 1.45):                                                                      # wheel arch lip
            arch = [(sx * .945, y + .43 * math.cos(a), .34 + .43 * math.sin(a)) for a in [math.radians(14 + 152 * i / 10) for i in range(11)]]
            c.tube("x", dark, arch, .028, 3)
        for y in (-1.45, 1.45):                                                                      # hub cap: one part, so the LODs can thin it
            c.cyl_ab('grey_d', (sx * .99, y, .34), (sx * 1.012, y, .34), .065, 10)
    for z in (.58, .63, .68): c.b('grey_d', 0, -2.36, z, .72, .012, .022, .004)                        # grille slats
    c.b('white', 0, -2.39, .37, .4, .01, .11, .003)                                                  # front plate
    if van:
        c.b(dark, 0, 2.003, .86, .012, .006, 1.0, .0015)                                              # rear doors
        for x in (-.12, .12): c.b('grey_l', x, 2.01, 1.25, .1, .016, .03, .006)
    else:
        for x in (-.32, .32): c.rod('grey_d', (x - .28, -1.04, .86), (x + .2, -1.0, .875), .008)    # wipers


def star(c, col, centre, normal, R_=.15, r=.06, depth=.004):
    """A flat five-pointed star (painted marking) facing `normal`: fan-triangulated, closed."""
    n = Vector(normal).normalized(); u = (Vector((0, 0, 1)) - n * n.z).normalized(); v = n.cross(u); c0 = Vector(centre)
    ring = [(R_ if i % 2 == 0 else r) * (math.cos(math.pi / 2 + i * math.pi / 5) * v + math.sin(math.pi / 2 + i * math.pi / 5) * u) for i in range(10)]
    f, b = c0 + n * depth, c0 - n * .006
    V = [f, b] + [f + p for p in ring] + [b + p for p in ring]
    F = [(0, 2 + i, 2 + (i + 1) % 10) for i in range(10)] + [(1, 12 + (i + 1) % 10, 12 + i) for i in range(10)]
    F += [(2 + i, 12 + i, 12 + (i + 1) % 10, 2 + (i + 1) % 10) for i in range(10)]
    c._add(V, F, "x", col)


def x_tank(c):
    for x in (-1, 1): star(c, 'white', (x * 1.07, .3, 1.72), (x, 0, .3))     # replaces props.py's five cubes
    for k in range(8):                                                                               # hatch ring bolts
        a = k * math.pi / 4; c.bolt(-.4 + .29 * math.cos(a), .5 + .29 * math.sin(a), 2.2, .014, 'olive_d', '+z')
    for x in (-1, 1):
        for k in range(6): c.bolt(x * 1.65, -2.25 + k * .9, 1.32, .014, 'olive_d', '+x' if x > 0 else '-x')    # skirt bolts
        c.collar('grey_d', (x * .75, -2.98, .72), .06, .015, axis='x')                                  # tow loops
        c.cyl_ab('grey_d', (x * .6, 2.88, .95), (x * .6, 3.04, .95), .06)                               # exhausts
    for k in range(5): c.b('olive_d', 0, 2.0 + k * .13, 1.46, .9, .05, .02, .006)                       # engine deck grille


def x_fountain(c):
    c.collar('stone_d', (0, 0, 1.2), .5, .02); c.collar('stone_d', (0, 0, 2.05), .31, .015)


def x_potty(c):
    c.b('white', 0, -1.104, 2.385, .32, .01, .09, .003); c.b('green', .38, -1.104, 2.39, .1, .01, .05, .002)   # WC plate, vacant sign
    c.cyl('grey_d', .55, .55, 3.0, .1, .04, 10)                                                      # vent cap
    for x in (-1, 1):
        for y in (-1, 1): c.bolt(x * 1.0, y * 1.0, 2.6, .014, 'grey_d', '+z')


def x_bench(c):
    for x in (-.7, .7):
        for y in (-.12, .06): c.bolt(x, y, .47, .01, 'grey_d', '+z')


def x_lamppost(c):
    c.cyl('grey_d', 0, 0, 0, .24, .03, 12)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; c.bolt(.19 * math.cos(a), .19 * math.sin(a), .03, .014, 'grey', '+z')
    c.collar('grey', (0, 0, .31), .07, .012); c.collar('grey', (0, 0, 3.68), .056, .012)
    for x in (-1, 1):
        for y in (-1, 1): c.rod('grey_d', (x * .135, y * .135, 3.75), (x * .135, y * .135, 4.11), .012)   # lamp cage
    c.ball('grey_d', 0, 0, 4.22, .05)


def x_tree(c):
    c.ball('wood_d', 0, 0, .04, .25, .25, .11); c.limb('x', 'wood_d', (0, 0, 1.5), (-.55, .3, 2.25), .07, .045, 6)


def x_hedge(c):     # clipped but not perfectly: four lumpy masses round a dark core, a few tufts on top
    for k in range(4):
        j = (.02, -.03, .03, -.01)[k]
        c.ball('green', -.7 + k * .467, j, .5, .36 + abs(j), .38, .5 + j, 6, 4)
    for k in range(3): c.ball('green_l', -.5 + k * .5, (.04, -.05, .02)[k], .9, .28, .26, .12, 6, 4)


def x_parkingstop(c):
    for x in (-.6, .6): c.bolt(x, 0, .12, .02, 'grey_d', '+z')


# ---- office set (positions from props.py) -------------------------------------------------------------------------
def x_desk(c):
    for z in (.1, .3, .5): c.rod('steel', (.47, .372, z + .12), (.63, .372, z + .12), .008)          # drawer pulls (drawers face +y)
    c.ball('grey_l', .2, -.12, .785, .03, .05, .016); c.b('grey_l', -.1, -.22, .77, .42, .14, .02)        # mouse, keyboard
    c.b('white', .44, .06, .8, .2, .28, .004, .002)                                                      # top sheet of the paper stack


def x_officechair(c):
    for a in range(5): c.ball('black', .28 * math.cos(a * 1.2566), .28 * math.sin(a * 1.2566), .035, .035, .035, .035, 8, 5)   # casters
    c.collar('grey_d', (0, 0, .41), .035, .01)
    for x in (-.25, .25):                                                                                # armrests
        c.rod('grey_d', (x, .05, .5), (x, .05, .66), .016); c.b('grey_d', x, .0, .66, .06, .3, .03)


def x_waitingchairs(c):
    for x in (-.84, -.3, .3, .84):
        c.rod('grey_d', (x, .05, .44), (x, .05, .64), .014); c.b('grey_d', x, -.02, .64, .05, .34, .03)
    for x in (-.75, .75):
        for y in (-.2, .2): c.bolt(x, y, .41, .01, 'steel', '+z')


def x_sofa(c):
    for x in (-.6, -.2, .2, .6):                                                                         # tufting buttons on the back
        for z in (.62, .76): c.ball('orange', x, .218, z, .02, .012, .02, 8, 5)


def x_coffeetable(c):
    c.ring("x", 'mint', (.38, 0, .47), .035, .035, .008, .008, 10, 'xz')                                # mug handle


def x_bookshelf(c):
    c.b('wood_d', 0, 0, 2.1, 1.26, .36, .05); c.b('wood_d', 0, -.01, 0, 1.12, .3, .06)                  # cornice and plinth


def x_filingcabinet(c):
    c.cyl_ab('steel', (.15, -.3, 1.2), (.15, -.312, 1.2), .014)                                        # lock
    for z in (.05, .46, .87): c.b('steel', 0, -.317, z + .29, .1, .006, .045, .002)                   # label holders


def x_reception(c):
    c.cyl('gold', -1.0, -.3, 1.15, .075, .015, 12); c.ball('gold', -1.0, -.3, 1.235, .015)            # bell base and plunger
    c.b('grey_l', .5, -.12, .75, .42, .14, .02); c.ball('grey_l', .85, -.1, .765, .03, .05, .016)       # keyboard, mouse
    c.b('wood_d', 0, -.37, 0, 2.8, .02, .08)                                                             # kick plate


def x_plant(c):
    c.collar('white', (0, 0, .41), .26, .018)


def x_whiteboard(c):
    for col, x in (('blue', -.3), ('red', -.12), ('black', .06)): c.cyl_ab(col, (x, -.075, .015), (x + .14, -.075, .015), .009, 8)
    c.b('grey_d', .35, -.07, 0, .13, .05, .035); c.b('black', .35, -.07, 0, .13, .05, .008, .002)     # eraser, felt


def x_conferencetable(c):
    for x in (-1.0, 0, 1.0): c.cyl_ab('blue_d', (x + .16, -.32, .78), (x + .16, -.18, .78), .005, 6)   # pens by the papers


def frame_fillet(c, w, h, y, z0, col='gold_l'):
    """Gilt inner moulding round a picture: four strips just proud of the frame's face."""
    for zz in (z0, z0 + h - .012): c.b(col, 0, y, zz, w, .006, .012, .002)
    for xx in (-w / 2 + .006, w / 2 - .006): c.b(col, xx, y, z0, .012, .006, h, .002)


def x_painting(c): frame_fillet(c, 1.02, .67, -.043, .04)


def x_diploma(c): frame_fillet(c, .54, .39, -.033, .03)


def x_toilet(c):
    c.b('white', 0, .28, .8, .5, .23, .04)                                                               # tank lid
    c.loft("x", 'grey_l', Matrix.Translation((0, -.05, .46)), [(0, .2, .28), (.025, .19, .27)], 10)    # seat lid, round like the bowl
    for x in (-.12, .12): c.cyl_ab('steel', (x - .025, .2, .45), (x + .025, .2, .45), .014)            # hinges


def x_bathsink(c):
    c.cyl('grey_d', 0, -.24, .9, .025, .006, 10)                                                         # drain
    for x in (-.09, .09): c.cyl('steel', x, -.06, .9, .022, .035, 10); c.ball('steel', x, -.06, .945, .018)   # taps


def x_watercooler(c):
    for z in (1.12, 1.26): c.collar('sky', (0, 0, z), .14, .008)
    c.b('grey_d', 0, -.2, .66, .2, .08, .015)                                                            # drip tray


def x_justicescales(c):
    c.collar('gold', (0, 0, .99), .03, .008)                                                            # one collar where the post meets the base


def x_boxstack(c):
    c.b('cream', -.1, .05, 1.1, .08, .56, .004, .0015, R(.25, 3, 'Z')); c.b('cream', .75, -.05, .5, .08, .56, .004, .0015, R(-.2, 3, 'Z'))


def x_lockers(c):
    for i in range(4): c.b('white', -.6 + i * .4, -.236, 1.42, .08, .006, .05, .002)                   # number plates


# ---- medical set (props.py medical())
# Parts props.py draws that the extras redraw: (colour, width, height) -> True to skip the old box
SKIP = {"Skeleton": lambda col, sx, sz: col == 'white' and abs(sz - .028) < 1e-4,        # flat rib slabs -> curved ribs
        "XrayScreen": lambda col, sx, sz: abs(sz - .018) < 1e-4,                            # straight rib bars on the film -> curved
        "EyeChart": lambda col, sx, sz: col == 'black' and sx > .15,                        # the top block -> a real E
        "Braces": lambda col, sx, sz: col == 'steel' and sx > .9,                           # flat wire strip -> round arch wire
        "BigTooth": lambda col, sx, sz: col == 'red',                                       # mouth bar -> a smile
        "ScreenDivider": lambda col, sx, sz: col == 'mint'}                                 # flat panels -> pleated curtains


def pleats(c, col, x, y, z0, z1, w, t, amp, waves, per=4):
    """A pleated curtain panel: both faces follow the same wave so the cloth keeps its thickness, side edges rounded.
    Quads along the panel, quad strips across its ends, fans only over the rounded edges: no n-gons."""
    n = waves * per; x0, x1, h = x - w / 2, x + w / 2, t / 2
    wy = lambda px: y + amp * math.sin(2 * math.pi * waves * (px - x0) / w)
    xs = [x0 + w * k / n for k in range(n + 1)]
    ring = [(px, wy(px) - h) for px in xs]                                                                   # front, left to right
    ring += [(x1 + h * math.cos(math.radians(a)), y + h * math.sin(math.radians(a))) for a in (-60, -30, 0, 30, 60)]
    ring += [(px, wy(px) + h) for px in reversed(xs)]                                                        # back, right to left
    ring += [(x0 + h * math.cos(math.radians(a)), y + h * math.sin(math.radians(a))) for a in (120, 150, 180, 210, 240)]
    m = len(ring); V = [Vector((px, py, z)) for z in (z0, z1) for px, py in ring]; F = []
    for k in range(m): q = (k + 1) % m; F.append((k, q, m + q, m + k))
    bk = lambda k: n + 6 + (n - k)
    for o in (0, m):
        for k in range(n): F.append((o + k, o + k + 1, o + bk(k + 1), o + bk(k)))
        F += [(o + n, o + n + 1 + i, o + n + 2 + i) for i in range(4)] + [(o + n, o + n + 5, o + bk(n))]
        F += [(o + bk(0), o + 2 * n + 7 + i, o + 2 * n + 8 + i) for i in range(4)] + [(o + bk(0), o + 2 * n + 11, o)]
    c.axis = 2; c._add(V, F, "x", col)


def x_dentalchair(c):
    for z in (.1, .41): c.collar('grey_d', (0, .1, z), .1, .012)                                          # pedestal collars
    for x in (-.36, .36): c.b('teal_d', x, .12, .68, .07, .44, .025)                                      # armrest pads
    c.ball('steel', .55, .5, 1.75, .045); c.ball('steel', .1, .15, 1.95, .03)                             # lamp arm knuckles
    for x0, x1 in ((.22, .3), (-.12, -.2)): c.cyl_ab('grey_d', (x0, .1, 1.9), (x1, .1, 1.9), .016)         # lamp handles
    for x, y in ((.55, .5), (-.55, .3)): c.cyl('grey_d', x, y, 0, .13, .03, 12)                            # pole feet
    c.b('grey_d', .45, -.45, 0, .24, .18, .035); c.b('black', .45, -.45, .035, .17, .12, .012)            # foot control
    c.collar('sky', (-.62, .25, 1.0), .06, .006)                                                           # cup rim


def x_examtable(c):
    for z in (.2, .44): c.rod('steel', (-.08, -.779, z), (.08, -.779, z), .009)                           # drawer pulls
    for x in (-.29, .29): c.b('steel', x, -.79, .62, .02, .08, .08)                                        # paper roll brackets
    c.cyl_ab('white', (-.28, -.8, .66), (.28, -.8, .66), .045)                                             # paper roll at the foot end


def x_chirotable(c):
    for x in (-1, 1): c.rod('steel', (x * .4, .55, .38), (x * .15, .42, .3), .015)                         # arm pad struts
    c.b('steel', 0, .66, .4, .3, .5, .06)                                                                   # head piece bracket
    c.rod('steel', (.15, -.3, .3), (.3, -.3, .4), .012); c.ball('black', .3, -.3, .4, .025)                 # tilt lever
    c.b('grey_d', 0, -.72, 0, .22, .14, .035)                                                               # foot pedal


def x_surgerytable(c):
    for z in (.12, .73): c.collar('grey_d', (0, 0, z), .14, .015)                                          # column collars
    for x in (-1, 1):
        c.rod('steel', (x * .335, -.92, .78), (x * .335, .92, .78), .011)                                   # side rails
        for y in (-.85, .85): c.b('steel', x * .325, y, .765, .03, .03, .03)                                # rail standoffs
        c.rod('steel', (x * .31, .35, .8), (x * .55, .35, .815), .014)                                      # arm board struts
        for y in (-.33, .33): c.bolt(x * .24, y, .1, .012, 'steel', '+z')                                   # base bolts
    c.tube("x", 'black', [(.335, -.3, .77), (.345, -.3, .68), (.36, -.3, .56)], .006, 3)                  # pendant cable
    c.b('grey_l', .36, -.3, .42, .07, .035, .14); c.b('blue', .36, -.32, .5, .035, .006, .035)            # control pendant


def x_surgerylamp(c):
    c.ball('white', 0, 0, -.45, .05)                                                                        # knuckle
    for x, y, z, top in ((.45, 0, -.72, -.55), (-.4, .2, -.66, -.5)):
        c.rod('white', (x, y, top), (x, y, z + .12), .025)                                                 # yoke down to the head
        c.cyl_ab('grey_d', (x, y, z - .01), (x, y, z - .11), .024)                                   # sterile handle


def x_ivstand(c):
    c.cyl('grey_d', 0, 0, .02, .045, .06)                                                                   # hub
    for a in range(4): c.ball('black', .26 * math.cos(a * math.pi / 2), .26 * math.sin(a * math.pi / 2), .025, .025)   # casters
    c.collar('grey_d', (0, 0, 1.2), .018, .009); c.cyl_ab('steel', (.018, 0, 1.2), (.05, 0, 1.2), .008)
    c.ball('black', .056, 0, 1.2, .014)                                                                     # height clamp and knob
    for x in (-.16, .16): c.ball('steel', x, 0, 1.88, .016)                                                 # bar end caps
    c.rod('steel', (.14, 0, 1.875), (.14, 0, 1.8), .005)                                                    # bag hook
    c.cyl_ab('white', (.14, 0, 1.55), (.123, 0, 1.472), .013)                                               # drip chamber


def x_hospitalbed(c):
    for x in (-.38, .38):
        for y in (-.85, .85): c.cyl_ab('black', (x - .05, y, .06), (x + .05, y, .06), .06)                 # caster wheels
    c.b('white', 0, .24, .46, .9, .1, .135)                                                                 # sheet turned down over the blanket
    c.b('wood_l', 0, -1.022, .4, .24, .014, .3); c.b('paper', 0, -1.032, .43, .2, .006, .23)               # chart clipboard
    c.b('steel', 0, -1.036, .66, .07, .012, .025)
    for y, z in ((.99, 1.05), (-.99, .7)): c.rod('grey_d', (-.47, y, z), (.47, y, z), .03)                 # head and foot board bumpers
    for x in (-.46, .46): c.rod('steel', (x, -.3, .56), (x, .5, .56), .012)                                # middle rail bar
    c.b('grey_l', .475, -.05, .48, .025, .18, .1)                                                           # rail control panel


def x_medcabinet(c):
    c.b('red', 0, -.222, 1.81, .045, .02, .09)                                                              # the cross's upright
    for x in (-.06, .06): c.rod('steel', (x, -.241, .36), (x, -.241, .56), .009)                            # door pulls
    for x in (-.455, .455): c.b('grey_l', x, -.236, .14, .014, .012, .64)                                  # piano hinges
    c.b('white', 0, 0, 1.9, 1.04, .46, .035)                                                                # cornice


def x_sinkcounter(c):
    for y in (-.21, .17): c.b('steel', -.4, y, .892, .55, .02, .015)                                       # rim round the basin
    for x in (-.665, -.135): c.b('steel', x, -.02, .892, .02, .36, .015)
    for dx in (-.1, .1): c.rod('steel', (-.4 + dx, .22, .88), (-.4 + dx, .14, .935), .01)                 # tap levers
    c.b('white', .1, .085, 1.06, .025, .06, .025)                                                           # soap pump
    for x in (-.07, .07): c.rod('steel', (x, .026, 1.62), (x, .026, 1.74), .009)                           # wall cabinet pulls
    c.b('grey_l', 0, .27, .88, 1.8, .02, .1)                                                                 # backsplash
    c.b('grey_d', 0, -.293, 0, 1.78, .008, .08)                                                              # kick plate


def x_xrayscreen(c):
    for x in (-.26, .26): c.b('steel', x, -.082, .6, .1, .012, .035)                                       # film clips
    c.b('grey_l', .52, -.066, .015, .05, .012, .03); c.ball('green', .52, -.068, .67, .01)               # switch, pilot light
    for i in range(5):                                                                                       # ribs on the chest film
        z = .14 + i * .1 + .009
        for sgn in (-1, 1):
            c.tube("x", 'white', [(-.26 + sgn * (.05 + .12 * t), -.081, z - .04 * t * t) for t in (0, .33, .66, 1)], .008, 3)


def x_skeleton(c):
    for i, w in enumerate((.3, .34, .34, .3, .24)):                                                      # ribs, curved round the chest
        z = 1.38 - i * .07 + .014
        for sgn in (-1, 1):
            pts = []
            for k in range(7):
                th = -math.pi / 2 + .45 + (math.pi / 2 + 1.35 - .45) * k / 6                                   # from the spine round to the breastbone
                pts.append((sgn * w / 2 * math.cos(th), -.045 - .07 * math.sin(th), z - .015 * k / 6))
            c.tube("x", 'white', pts, .013, 3)
    c.b('white', 0, -.112, 1.14, .045, .02, .24)                                                             # breastbone
    for x in (-1, 1):
        c.rod('white', (x * .025, -.1, 1.41), (x * .19, -.01, 1.42), .012)                                   # collarbones
        c.ball('white', x * .2, 0, 1.4, .035); c.ball('white', x * .25, 0, 1.1, .027)                        # shoulders, elbows
        c.ball('white', x * .1, -.015, .48, .034)                                                            # knee caps
        c.ball('white', x * .1, -.005, .93, .07, .035, .06)                                                  # hip bones
        for dx in (-.02, 0, .02): c.rod('white', (x * .25 + dx, -.06, .705), (x * .25 + dx * 1.3, -.065, .62), .007)   # fingers
    c.ball('black', 0, -.132, 1.585, .016, .01, .022)                                                        # nose
    c.b('grey_d', 0, -.112, 1.5, .09, .006, .006)                                                            # line between the teeth
    c.rod('steel', (0, .08, 1.3), (0, .03, 1.3), .01); c.collar('grey_d', (0, .08, 1.3), .018, .008)        # stand bracket


def x_bigtooth(c):
    for x in (-1, 1):
        for y in (-1, 1): c.ball('white', x * .09, y * .08, 1.28, .11, .1, .07)                            # cusps on the crown
        c.ball('white', x * .13 + .015, -.378, .995, .012)                                                  # eye highlights
        c.ball('pink', x * .24, -.315, .88, .05, .014, .032)                                                 # cheeks
    c.tube("x", 'red', [(-.08, -.352, .84), (-.04, -.366, .822), (0, -.37, .816), (.04, -.366, .822), (.08, -.352, .84)], .012, 3)   # smile
    c.b('gold', 0, -.41, .025, .22, .012, .05)                                                               # name plate


def x_eyechart(c):
    c.b('black', -.06, -.048, .72, .04, .008, .16)                                                           # the big E
    for z in (.72, .78, .84): c.b('black', .02, -.048, z, .12, .008, .04)
    c.b('red', 0, -.047, .2, .42, .006, .006)                                                                # red line above the last row
    for x in (-.295, .295):
        for z in (.015, .935): c.bolt(x, -.03, z, .007, 'steel', '-y')                                      # frame screws


def x_braces(c):
    for j in range(2): c.cyl_ab('steel', (-.475, -.09, .167 + j * .25), (.475, -.09, .167 + j * .25), .007, 8)   # round arch wire
    for x in (-.5, .5):
        for z in (.05, .55): c.cyl_ab('steel', (x, -.04, z), (x, -.048, z), .014, 8)                       # wall screws


def x_screendivider(c):
    for x in (-.62, 0, .62):
        pleats(c, 'mint', x, -.004, .2, 1.7, .54, .04, .004, 4)
        for z in (.2, 1.7): c.cyl_ab('steel', (x - .285, -.004, z), (x + .285, -.004, z), .026)              # rods the curtain hangs on
    for x in (-.31, .31):
        for z in (.4, 1.4): c.cyl('grey_d', x, 0, z, .014, .1, 8)                                            # hinges


EXTRAS = {"Dumpster": x_dumpster, "TrashCan": x_trashcan, "RecycleBin": x_recyclebin, "Litter_Can": x_can, "Litter_Bottle": x_bottle,
          "Litter_Cup": x_cup, "Litter_Pizza": x_pizza, "StopSign": x_stopsign, "StreetSign": x_streetsign, "TrafficLight": x_trafficlight,
          "StreetLight": x_streetlight, "FireHydrant": x_hydrant, "Mailbox": x_mailbox, "Bollard": x_bollard, "TrafficCone": x_cone,
          "RoadBarrier": x_barrier, "Manhole": x_manhole, "BusStop": x_busstop, "PicnicTable": x_picnic, "NewsBox": x_newsbox,
          "BikeRack": x_bikerack, "PayStation": x_paystation, "ParkingMeter": x_meter, "BoomGate": x_boomgate, "Gazebo": x_gazebo,
          "Slide": x_slide, "Swings": x_swings, "SpringRider": x_springrider, "SandToys": x_sandtoys, "Statue": x_statue,
          "Rock": x_rock, "LilyPad": x_lilypad, "Duck": x_duck, "FootBridge": x_footbridge, "PineTree": x_pine,
          "TreeBig": x_treebig, "TreeAutumn": x_treeautumn, "FenceIron": x_fenceiron, "FencePicket": x_post_caps('white', .01),
          "FenceWood": x_post_caps('wood_d', .02), "GateIron": x_gate('black'), "GatePicket": x_gate('white'),
          "GateWood": x_gate('wood_d', False), "BankCounter": x_bankcounter, "ATM": x_atm, "VaultDoor": x_vault,
          "SafeDeposit": x_safedeposit, "CashCart": x_cashcart, "Stanchion": x_stanchion, "Flagpole": x_flagpole, "Safe": x_safe,
          **{n: x_car for n in CARS}, "Tank": x_tank, "Fountain": x_fountain, "Potty": x_potty, "Bench": x_bench,
          "LampPost": x_lamppost, "Tree": x_tree, "Hedge": x_hedge,
          "Desk": x_desk, "OfficeChair": x_officechair, "WaitingChairs": x_waitingchairs, "Sofa": x_sofa,
          "CoffeeTable": x_coffeetable, "Bookshelf": x_bookshelf, "FilingCabinet": x_filingcabinet, "Reception": x_reception,
          "Plant": x_plant, "Whiteboard": x_whiteboard, "ConferenceTable": x_conferencetable, "Painting_A": x_painting,
          "Painting_B": x_painting, "Painting_C": x_painting, "Diploma": x_diploma, "Toilet": x_toilet, "BathSink": x_bathsink,
          "WaterCooler": x_watercooler, "JusticeScales": x_justicescales, "BoxStack": x_boxstack, "Lockers": x_lockers, "ParkingStop": x_parkingstop,
          "DentalChair": x_dentalchair, "ExamTable": x_examtable, "ChiroTable": x_chirotable, "SurgeryTable": x_surgerytable,
          "SurgeryLamp": x_surgerylamp, "IVStand": x_ivstand, "HospitalBed": x_hospitalbed, "MedCabinet": x_medcabinet,
          "SinkCounter": x_sinkcounter, "XrayScreen": x_xrayscreen, "Skeleton": x_skeleton, "BigTooth": x_bigtooth,
          "EyeChart": x_eyechart, "Braces": x_braces, "ScreenDivider": x_screendivider}

# ---- surfaces: tertiary pattern and roughness per palette cell, with per-prop exceptions --------------------------
PATTERNS = ["none", "paint", "wood", "foliage", "stone", "metal", "bronze", "paper", "rubber", "sand", "iron", "shingle", "masonry", "fabric"]
CELL = {'white': ("paint", .55), 'cream': ("paint", .7), 'grey': ("paint", .55), 'grey_l': ("paint", .5), 'grey_d': ("paint", .6),
        'black': ("iron", .6), 'steel': ("metal", .35), 'wood': ("wood", .82), 'wood_d': ("wood", .84), 'wood_l': ("wood", .8),
        'teal': ("paint", .55), 'teal_d': ("paint", .6), 'mint': ("paint", .6), 'blue': ("paint", .5), 'blue_d': ("paint", .55),
        'sky': ("none", .08), 'red': ("paint", .5), 'red_d': ("paint", .6), 'orange': ("paint", .5), 'yellow': ("paint", .5),
        'green': ("foliage", .9), 'green_d': ("foliage", .9), 'green_l': ("foliage", .9), 'olive': ("foliage", .9), 'olive_d': ("foliage", .9),
        'pink': ("paint", .6), 'purple': ("paint", .6), 'skin': ("paint", .7), 'lamp': ("none", .1), 'gold': ("none", .25),
        'stone': ("stone", .9), 'stone_d': ("stone", .92), 'sand': ("sand", .95), 'sign_green': ("paint", .45), 'paper': ("paper", .85),
        'bronze': ("bronze", .6), 'bronze_d': ("bronze", .62), 'gold_l': ("none", .25), 'navy': ("paint", .6), 'rust': ("paper", .85),
        'concrete': ("stone", .9), 'lens': ("none", .1), 'brick': ("stone", .9)}
OBJECT_CELL = {("Dumpster", 'green_d'): ("paint", .6), ("Dumpster", 'green'): ("paint", .55), ("Dumpster", 'black'): ("rubber", .7),
               ("TrashCan", 'green_d'): ("paint", .6), ("TrashCan", 'green'): ("paint", .55), ("TrashCan", 'black'): ("rubber", .75),
               ("RecycleBin", 'blue'): ("rubber", .65), ("RecycleBin", 'blue_d'): ("rubber", .7),
               ("CashCart", 'black'): ("rubber", .85), ("CashCart", 'green_l'): ("paper", .8), ("CashCart", 'mint'): ("paper", .8),
               ("Swings", 'black'): ("rubber", .85), ("TrafficCone", 'black'): ("rubber", .9), ("TrafficCone", 'orange'): ("rubber", .65),
               ("Manhole", 'grey_d'): ("iron", .7), ("Manhole", 'black'): ("iron", .75), ("Gazebo", 'red_d'): ("shingle", .85),
               ("Duck", 'wood_l'): ("paint", .8), ("Duck", 'wood_d'): ("paint", .8), ("Litter_Can", 'red'): ("paint", .35),
               ("Litter_Bottle", 'green_l'): ("none", .1), ("Litter_Cup", 'white'): ("paper", .8), ("Litter_Cup", 'wood_l'): ("paper", .85),
               ("Litter_Bag", 'white'): ("rubber", .6), ("Litter_Pizza", 'wood_l'): ("paper", .85), ("Litter_Pizza", 'wood_d'): ("paper", .85),
               ("BankCounter", 'stone'): ("stone", .3), ("SandToys", 'red'): ("rubber", .45), ("SandToys", 'blue'): ("rubber", .45),
               ("SpringRider", 'yellow'): ("rubber", .5), ("Reeds", 'green'): ("paint", .85), ("Reeds", 'green_d'): ("paint", .85),
               ("TreeAutumn", 'orange'): ("foliage", .9), ("TreeAutumn", 'yellow'): ("foliage", .9), ("TreeAutumn", 'red'): ("foliage", .9),
               ("Reeds", 'olive'): ("paint", .85), ("LilyPad", 'pink'): ("paint", .75),
               ("Car_Red", 'black'): ("rubber", .85), ("Car_Red", 'grey_l'): ("metal", .35), ("Car_Red", 'grey_d'): ("rubber", .7),
               ("Car_Blue", 'black'): ("rubber", .85), ("Car_Blue", 'grey_l'): ("metal", .35), ("Car_Blue", 'grey_d'): ("rubber", .7),
               ("Car_White", 'black'): ("rubber", .85), ("Car_White", 'grey_l'): ("metal", .35), ("Car_White", 'grey_d'): ("rubber", .7),
               ("Car_Taxi", 'black'): ("rubber", .85), ("Car_Taxi", 'grey_l'): ("metal", .35), ("Car_Taxi", 'grey_d'): ("rubber", .7),
               ("Ambulance", 'black'): ("rubber", .85), ("Ambulance", 'grey_l'): ("metal", .35), ("Ambulance", 'grey_d'): ("rubber", .7),
               ("Tank", 'olive'): ("paint", .78), ("Tank", 'olive_d'): ("paint", .8), ("Tank", 'black'): ("iron", .75),
               ("Potty", 'blue'): ("rubber", .6), ("Potty", 'blue_d'): ("rubber", .62), ("Fountain", 'white'): ("stone", .5), ("Fountain", 'stone'): ("masonry", .9),
               ("Desk", 'black'): ("rubber", 0.45),
               ("Desk", 'grey_l'): ("rubber", 0.6),
               ("Desk", 'white'): ("paper", 0.85),
               ("Reception", 'black'): ("rubber", 0.45),
               ("Reception", 'grey_l'): ("rubber", 0.6),
               ("Reception", 'white'): ("paper", 0.85),
               ("OfficeChair", 'blue_d'): ("fabric", 0.9),
               ("OfficeChair", 'grey_d'): ("rubber", 0.5),
               ("OfficeChair", 'black'): ("rubber", 0.6),
               ("WaitingChairs", 'teal'): ("fabric", 0.9),
               ("Sofa", 'orange'): ("fabric", 0.92),
               ("Sofa", 'yellow'): ("fabric", 0.92),
               ("Toilet", 'white'): ("none", 0.2),
               ("Toilet", 'grey_l'): ("paint", 0.45),
               ("BathSink", 'white'): ("none", 0.2),
               ("Whiteboard", 'white'): ("none", 0.15),
               ("WaterCooler", 'white'): ("paint", 0.5),
               ("Diploma", 'cream'): ("paper", 0.85),
               ("BoxStack", 'wood_l'): ("paper", 0.85),
               ("BoxStack", 'cream'): ("rubber", 0.5),
               ("StorageShelf", 'wood_l'): ("paper", 0.85),
               ("Plant", 'green'): ("paint", 0.65),
               ("Plant", 'green_d'): ("paint", 0.65),
               ("Plant", 'green_l'): ("paint", 0.65),
               ("ConferenceTable", 'white'): ("paper", 0.85),
               ("CoffeeTable", 'sky'): ("paper", 0.6),
               ("CoffeeTable", 'red'): ("paper", 0.6),
               ("Bookshelf", 'red_d'): ("paper", 0.8),
               ("Bookshelf", 'blue_d'): ("paper", 0.8),
               ("Bookshelf", 'green_d'): ("paper", 0.8),
               ("Bookshelf", 'gold'): ("paper", 0.8),
               ("Bookshelf", 'teal_d'): ("paper", 0.8),
               ("Bookshelf", 'cream'): ("paper", 0.8),
               ("Painting_A", 'sky'): ("paper", 0.85),
               ("Painting_A", 'green'): ("paper", 0.85),
               ("Painting_A", 'yellow'): ("paper", 0.85),
               ("Painting_A", 'orange'): ("paper", 0.85),
               ("Painting_A", 'purple'): ("paper", 0.85),
               ("Painting_A", 'cream'): ("paper", 0.85),
               ("Painting_A", 'teal_d'): ("paper", 0.85),
               ("Painting_A", 'gold'): ("paper", 0.85),
               ("Painting_A", 'red'): ("paper", 0.85),
               ("Painting_B", 'sky'): ("paper", 0.85),
               ("Painting_B", 'green'): ("paper", 0.85),
               ("Painting_B", 'yellow'): ("paper", 0.85),
               ("Painting_B", 'orange'): ("paper", 0.85),
               ("Painting_B", 'purple'): ("paper", 0.85),
               ("Painting_B", 'cream'): ("paper", 0.85),
               ("Painting_B", 'teal_d'): ("paper", 0.85),
               ("Painting_B", 'gold'): ("paper", 0.85),
               ("Painting_B", 'red'): ("paper", 0.85),
               ("Painting_C", 'sky'): ("paper", 0.85),
               ("Painting_C", 'green'): ("paper", 0.85),
               ("Painting_C", 'yellow'): ("paper", 0.85),
               ("Painting_C", 'orange'): ("paper", 0.85),
               ("Painting_C", 'purple'): ("paper", 0.85),
               ("Painting_C", 'cream'): ("paper", 0.85),
               ("Painting_C", 'teal_d'): ("paper", 0.85),
               ("Painting_C", 'gold'): ("paper", 0.85),
               ("Painting_C", 'red'): ("paper", 0.85),
               ("DentalChair", 'teal'): ("rubber", .45), ("DentalChair", 'teal_d'): ("rubber", .45), ("DentalChair", 'sky'): ("none", .2),
               ("ExamTable", 'mint'): ("rubber", .45), ("ExamTable", 'white'): ("paper", .85), ("ChiroTable", 'blue_d'): ("rubber", .45),
               ("SurgeryTable", 'teal'): ("rubber", .5), ("SurgeryTable", 'teal_d'): ("rubber", .5), ("SurgeryTable", 'white'): ("rubber", .5),
               ("HospitalBed", 'white'): ("fabric", .9), ("HospitalBed", 'sky'): ("fabric", .92), ("ScreenDivider", 'mint'): ("fabric", .9),
               ("Skeleton", 'white'): ("paper", .7), ("BigTooth", 'white'): ("none", .2), ("BigTooth", 'black'): ("none", .1),
               ("EyeChart", 'white'): ("paper", .85), ("EyeChart", 'black'): ("paper", .85), ("XrayScreen", 'sky'): ("none", .1),
               ("XrayScreen", 'white'): ("none", .15), ("Braces", 'white'): ("none", .2), ("SinkCounter", 'grey_l'): ("stone", .4),
               ("SinkCounter", 'teal'): ("none", .2), ("IVStand", 'red'): ("none", .2),
               **{("MedCabinet", k): ("none", .3) for k in ('red', 'sky', 'yellow', 'orange', 'mint')},
               ("Bench", 'grey_d'): ("iron", .7), ("LampPost", 'grey_d'): ("iron", .65), ("ParkingStop", 'yellow'): ("paint", .75)}


def tag_surfaces(ob):
    """Face attributes the bake reads: "pat" (pattern index) and "rough" (roughness)."""
    me = ob.data; name = ob.name[4:]
    pat = me.attributes.new("pat", 'INT', 'FACE'); rough = me.attributes.new("rough", 'FLOAT', 'FACE')
    surf = me.attributes["surf"].data
    for i, p in enumerate(me.polygons):
        cell = PKEYS[surf[i].value]; kind, r = OBJECT_CELL.get((name, cell), CELL[cell])
        pat.data[i].value = PATTERNS.index(kind); rough.data[i].value = r


def bake_material(target_image):
    m = bpy.data.materials.new("M_Bake"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); L = nt.links
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfDiffuse')
    coord = nt.nodes.new('ShaderNodeTexCoord')

    def attr(name):
        a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_type = 'GEOMETRY'; a.attribute_name = name; return a.outputs['Fac']

    def math_(op, a, b=None, clamp=False, c=None):
        n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
        for i, v in enumerate((a, b, c)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]

    def tex(kind, **kw):
        t = nt.nodes.new(kind)
        for k, v in kw.items():
            if k in t.inputs: t.inputs[k].default_value = v
            else: setattr(t, k, v)
        L.new(coord.outputs['Object'], t.inputs['Vector']); return t

    def noise(scale, detail=2.0): return tex('ShaderNodeTexNoise', Scale=scale, Detail=detail).outputs['Fac']

    def voronoi(scale): return math_('SUBTRACT', 1.0, tex('ShaderNodeTexVoronoi', Scale=scale).outputs['Distance'])   # domes

    pat, grain = attr("pat"), attr("grain")

    def wood():   # growth rings round the part's own long axis: straight grain along planks, posts and poles
        acc = None
        for i, d in enumerate("XYZ"):
            w = tex('ShaderNodeTexWave', wave_type='RINGS', rings_direction=d, Scale=7.0, Distortion=5.0, Detail=2.0).outputs['Fac']
            sel = math_('COMPARE', grain, float(i), c=.25)
            v = math_('MULTIPLY', w, sel); acc = v if acc is None else math_('ADD', acc, v)
        return acc
    def masonry():   # dressed stone blocks round a round wall: 60 cm long, 27 cm courses, 1.5 cm joints, stone noise on top
        xyz = nt.nodes.new('ShaderNodeSeparateXYZ'); L.new(coord.outputs['Object'], xyz.inputs[0])
        r = math_('SQRT', math_('ADD', math_('MULTIPLY', xyz.outputs[0], xyz.outputs[0]), math_('MULTIPLY', xyz.outputs[1], xyz.outputs[1])))
        uv = nt.nodes.new('ShaderNodeCombineXYZ'); L.new(math_('MULTIPLY', math_('ARCTAN2', xyz.outputs[1], xyz.outputs[0]), r), uv.inputs[0]); L.new(xyz.outputs[2], uv.inputs[1])
        br = nt.nodes.new('ShaderNodeTexBrick'); L.new(uv.outputs[0], br.inputs['Vector'])
        for k, v in (("Scale", 1.0), ("Mortar Size", .015), ("Mortar Smooth", .3), ("Brick Width", .6), ("Row Height", .27)): br.inputs[k].default_value = v
        br.offset = .5; br.squash = 1.0
        return math_('ADD', math_('SUBTRACT', 1.0, br.outputs['Fac']), math_('MULTIPLY', noise(10.0, 4.0), .3))
    # (pattern, strength, the pattern's average): features 2 cm or more, at least 2 texels at the set's density
    make = {"paint": (lambda: noise(40.0, 1.0), .1, .5), "wood": (wood, .45, .5), "foliage": (lambda: math_('ADD', voronoi(10.0), math_('MULTIPLY', voronoi(24.0), .4)), 1.6, .7),
            "stone": (lambda: math_('ADD', noise(10.0, 4.0), math_('MULTIPLY', noise(35.0, 2.0), .5)), .5, .75),
            "metal": (lambda: noise(30.0, 1.0), .06, .5), "bronze": (lambda: voronoi(30.0), .3, .5),
            "paper": (lambda: noise(45.0, 3.0), .2, .5), "rubber": (lambda: noise(50.0, 1.0), .12, .5),
            "sand": (lambda: noise(55.0, 2.0), .5, .5), "iron": (lambda: noise(35.0, 2.0), .22, .5),
            "shingle": (lambda: tex('ShaderNodeTexWave', wave_type='BANDS', bands_direction='Z', wave_profile='SAW', Scale=11.0).outputs['Fac'], .6, .5),
            "masonry": (masonry, .7, .8),
            "fabric": (lambda: math_('ADD', noise(28.0, 4.0), math_('MULTIPLY', noise(70.0, 1.0), .4)), .3, .7)}
    height = None
    for name, (fn, k, centre) in make.items():
        sel = math_('COMPARE', pat, float(PATTERNS.index(name)), c=.25)
        h = math_('MULTIPLY', math_('MULTIPLY', math_('SUBTRACT', fn(), centre), sel), k)
        height = h if height is None else math_('ADD', height, h)
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 1.0; bump.inputs['Distance'].default_value = .006
    L.new(height, bump.inputs['Height']); L.new(bump.outputs['Normal'], bsdf.inputs['Normal']); L.new(bsdf.outputs[0], out.inputs['Surface'])
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.only_local = True; ao.inputs['Distance'].default_value = .12
    comb = nt.nodes.new('ShaderNodeCombineColor')
    L.new(math_('MAXIMUM', ao.outputs['AO'], AO_FLOOR), comb.inputs[0])
    L.new(math_('MULTIPLY_ADD', height, CAVITY, True, attr("curv")), comb.inputs[1])     # curvature plus the pattern as cavity
    L.new(attr("rough"), comb.inputs[2])
    emit = nt.nodes.new('ShaderNodeEmission'); L.new(comb.outputs[0], emit.inputs['Color'])
    img = nt.nodes.new('ShaderNodeTexImage'); img.image = target_image; nt.nodes.active = img
    return m, emit, out


# ---- set build, budgets, UVs, bake ----------------------------------------------------------------------------
def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def build_hd():
    """Builds every prop, then rebuilds the ones over their tier budget coarser until all fit."""
    for it in range(20):
        S["clean"](); HDProp.ALL = []; S["P"] = HDProp; S[SET[0]]()
        over = []
        for o in HDProp.ALL:
            budget = min(tier(o.dimensions, o.name)[1], BUDGET.get(o.name[4:], 1 << 30))
            if tris(o) > budget: over.append(o.name); HDProp.coarse[o.name[4:]] = HDProp.coarse.get(o.name[4:], 0) + 1
        if not over: return HDProp.ALL
        print(f"HD props over budget (pass {it}): {[(n, tris(bpy.data.objects[n])) for n in over]}")
    print("HD WARNING: props still over budget after 20 passes"); return HDProp.ALL


def build_collision():
    """The low-poly set exactly as its own script builds it, renamed _Collision and exported on its own."""
    S["clean"](); S["P"] = LowP; LowP.ALL = []; S[SET[0]]()
    col = bpy.data.collections.new(f"PRP_{SET[1]}_Collision"); bpy.context.scene.collection.children.link(col)
    for i, o in enumerate(LowP.ALL):
        col.objects.link(o); o.name = o.data.name = o.name + "_Collision"; o.location = ((i % SET[2]) * SET[3], -(i // SET[2]) * SET[3], 0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, "Props", f"PRP_{SET[1]}_Collision.blend"))
    exp = {"__name__": "export"}; exec(compile(open(os.path.join(HERE, "export_to_unity.py"), encoding="utf-8").read(), "export_to_unity.py", "exec"), exp)
    exp["export_to_unity"]()


def layout(objs):
    col = bpy.data.collections.new(f"PRP_{SET[1]}"); bpy.context.scene.collection.children.link(col); cols, spacing = SET[2], SET[3]
    for i, o in enumerate(objs): col.objects.link(o); o.location = ((i % cols) * spacing, -(i // cols) * spacing, 0)
    water = next((o for o in objs if o.name == "PRP_FountainWater"), None)
    if water: water.location = bpy.data.objects["PRP_Fountain"].location             # as in the maps: inside its basin


def hidden_faces(ob):
    """Faces nobody can see get no space in the atlas: undersides on the ground, and faces buried inside or pressed
    against another part of the same prop (a post's foot in the floor, the gazebo's ceiling under its roof, a sticker's
    back). A face is hidden when its centre and points near each corner all are: inside a part (the first surface
    straight out is a back face) or covered within 1 cm."""
    me = ob.data
    if ob.name[4:] in NO_DETAIL: return set(range(len(me.polygons)))
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(bm)
    out = set()
    for f in bm.faces:
        n = f.normal
        if n.z < -.95 and f.calc_center_median().z < .02: out.add(f.index); continue
        c = f.calc_center_median(); pts = [c] + [v.co.lerp(c, .15) for v in f.verts]
        def buried(p):
            hit, hn, _, d = tree.ray_cast(p + n * 1e-3, n, 50.0)
            return hit is not None and (hn.dot(n) > 0 or d < .01)
        if all(buried(p) for p in pts): out.add(f.index)
    bm.free(); return out


def unwrap_detail(objs, hidden):
    vl = bpy.context.view_layer
    for o in vl.objects: o.select_set(False)
    for o in objs:
        me = o.data; me.uv_layers.new(name="Detail"); me.uv_layers.active = me.uv_layers["Detail"]; o.select_set(True)
        for f in me.polygons: f.select = f.index not in hidden[o.name]
    vl.objects.active = objs[0]
    with bpy.context.temp_override(active_object=objs[0], object=objs[0], selected_objects=objs, selected_editable_objects=objs):
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=0.0, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
        bpy.ops.uv.average_islands_scale()                  # one texel density across the whole set
        bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=UV_MARGIN, rotate=True, shape_method='CONCAVE')
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in objs:          # Detail first in the file (Unity's tangents come from it); ToonModelImport swaps them back
        me = o.data; pal = [0.0] * (2 * len(me.loops)); me.uv_layers["UVMap"].data.foreach_get("uv", pal)
        me.uv_layers.remove(me.uv_layers["UVMap"]); me.uv_layers.new(name="UVMap").data.foreach_set("uv", pal)
        me.uv_layers.active = me.uv_layers["Detail"]


def texel_density(objs, hidden):
    """Pixels per metre on every seen face of the set: median, 10th and 90th percentile (area weighted)."""
    samples = []
    for o in objs:
        if "Detail" not in o.data.uv_layers: continue          # NO_DETAIL props
        me = o.data; uv = me.uv_layers["Detail"].data
        for f in me.polygons:
            if f.index in hidden[o.name] or f.area < 1e-8: continue
            pts = [uv[l].uv for l in f.loop_indices]
            a = 0.0
            for i in range(1, len(pts) - 1):
                u, v = pts[i] - pts[0], pts[i + 1] - pts[0]; a += abs(u.x * v.y - u.y * v.x) / 2
            samples.append((TEX_SIZE * math.sqrt(a / f.area), f.area))
    samples.sort(); total = sum(w for _, w in samples); acc, out = 0.0, {}
    for d, w in samples:
        acc += w
        for q in (.1, .5, .9):
            if q not in out and acc >= q * total: out[q] = d
    return out


def bake(objs, short):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 16
    sc.render.bake.margin = 6; sc.render.bake.use_clear = True
    tex_dir = os.path.join(PROJ, "Assets", "HideSeek", "Art", "Textures")
    normal = bpy.data.images.new(f"T_{short}_Normal", TEX_SIZE, TEX_SIZE, alpha=False); normal.colorspace_settings.name = 'Non-Color'
    mask = bpy.data.images.new(f"T_{short}_Mask", TEX_SIZE, TEX_SIZE, alpha=False); mask.colorspace_settings.name = 'Non-Color'
    keep = {o: list(o.data.materials) for o in objs}
    mat, emit, out = bake_material(normal)
    for o in objs:
        o.data.materials.clear(); o.data.materials.append(mat); o.select_set(True)
    vl = bpy.context.view_layer; vl.objects.active = objs[0]
    with bpy.context.temp_override(active_object=objs[0], object=objs[0], selected_objects=objs):
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', uv_layer="Detail", margin=6)
        mat.node_tree.nodes.active.image = mask; mat.node_tree.links.new(emit.outputs[0], out.inputs['Surface'])
        bpy.ops.object.bake(type='EMIT', uv_layer="Detail", margin=6)
    for img in (normal, mask):
        img.filepath_raw = os.path.join(tex_dir, img.name + ".png"); img.file_format = 'PNG'; img.save(); print("Baked", img.filepath_raw)
    for o in objs:
        o.data.materials.clear()
        for m in keep[o]: o.data.materials.append(m)
    bpy.data.materials.remove(mat)


def report(objs):
    rows, total, ngons, nm = [], 0, 0, 0
    for o in sorted(objs, key=lambda o: o.name):
        me = o.data; t = tris(o); total += t; ng = sum(1 for p in me.polygons if len(p.vertices) > 4); ngons += ng
        bm = bmesh.new(); bm.from_mesh(me); bad = sum(1 for e in bm.edges if not e.is_manifold); bm.free(); nm += bad
        tname, b0 = tier(o.dimensions, o.name)[:2]
        rows.append(f"  {o.name:24s} {tname:6s} {t:6d} / {b0:5d}  coarse {HDProp.coarse.get(o.name[4:], 0)}  ngons {ng} nonmanifold {bad}")
    print("\n".join(rows)); print(f"HD set: {len(objs)} props, {total} triangles, ngons {ngons}, non-manifold edges {nm}")


NOBAKE = False     # --nobake: write the meshes and FBX but keep the maps already baked (quick LOD checks in Unity)


def main(which, report_only=False):
    global SET, TEX_SIZE
    SET = SETS[which]; TEX_SIZE = TEX_SIZES.get(which, TEX_SIZE)
    if not report_only: build_collision()
    objs = build_hd(); layout(objs)
    if report_only: report(objs); return
    for o in objs: H["weighted_normals"](o); tag_surfaces(o)
    hidden = {o.name: hidden_faces(o) for o in objs}
    seen = sum(f.area for o in objs for f in o.data.polygons if f.index not in hidden[o.name])
    print(f"Surface: {sum(f.area for o in objs for f in o.data.polygons):.0f} m2, seen {seen:.0f} m2")
    unwrap_detail([o for o in objs if o.name[4:] not in NO_DETAIL], hidden); report(objs)
    d = texel_density(objs, hidden); print(f"Texel density px/m: median {d[.5]:.0f}, 10% {d[.1]:.0f}, 90% {d[.9]:.0f}")
    if not NOBAKE: bake([o for o in objs if "Detail" in o.data.uv_layers], SET[1])
    for o in objs: o.data.uv_layers["UVMap"].active_render = True; o.data.uv_layers.active = o.data.uv_layers["UVMap"]
    blend = os.path.join(SRC, "Props", f"PRP_{SET[1]}.blend"); bpy.ops.wm.save_as_mainfile(filepath=blend)
    exp = {"__name__": "export"}; exec(compile(open(os.path.join(HERE, "export_to_unity.py"), encoding="utf-8").read(), "export_to_unity.py", "exec"), exp)
    exp["export_to_unity"]()
    try:   # preview, the same framing as street.py
        cam = S["studio"](); sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 8
        for o in bpy.data.objects:
            if o.name == "PreviewFloor": o.scale = (30, 30, 1)
            if o.type == 'LIGHT': o.hide_render = True
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.7, .2, -.5); bpy.data.collections["_Preview"].objects.link(sun)
        cols, sp = SET[2], SET[3]; rows = (len(objs) - 1) // cols + 1; cx, cy = (cols - 1) * sp / 2, -(rows - 1) * sp / 2; cam.data.lens = 50; w = max(cols * sp, rows * sp * 1.5); cam.data.clip_end = 500
        S["shoot"](cam, os.path.join(SRC, "Previews", f"PRP_{SET[1]}_HD.png"), 0, (1800, 1000), w * 1.1, 0, w * .62, (cx, cy))
    except Exception as e:
        print("preview skipped:", e)
    bpy.ops.wm.save_as_mainfile(filepath=blend)


if __name__ == "__main__":
    sys.exit("Run props_glb.py instead: this script on its own writes the old one-FBX-per-set files. It is still used by props_glb.py.")
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["street"]
    NOBAKE = "--nobake" in argv
    main(argv[0], "--report" in argv)
