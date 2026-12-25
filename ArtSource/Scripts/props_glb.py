"""Every map prop, built to the art pipeline rules (D:\\ClaudeData\\ART_RULES.md) and exported as one GLB per object.

    blender -b --factory-startup --python ArtSource/Scripts/props_glb.py -- medical [--report] [--nobake]
    (also -- office, -- outdoor, -- street)

The shapes and their details come from props.py, street.py and hd_props.py. This script decides how fine each one is:
- Small props (under 3 m3 and under 8 m long) get at most 800 triangles. Every part is priced at nine levels of detail, and
  the triangles go where they remove the most visible error; the smallest details are left out first. Matching parts always
  share a level. Faces nobody can see (undersides on the floor, faces buried in another part) are removed. Edges that are
  too small to model are rounded in the baked normal map instead.
- Large props have no budget in the rules, so they keep the Style Bible's (ArtSource/README.md).
Then, for the set: one baked detail atlas (T_<Set>_Normal, T_<Set>_Mask), origin at the bottom centre, names from
prop_names.py, Assets/Models/<Category>/<Name>.glb with the palette material inside, the low-poly collision shapes the
maps use (Assets/Models/Collision), Assets/Models/props_<set>.json (what the Unity side reads) and preview sheets.
"""
import bpy, bmesh, json, math, os, sys
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from prop_names import NAMES, MATERIAL, collision_name
N = {"__name__": "hd_props", "__file__": os.path.join(HERE, "hd_props.py")}
exec(compile(open(os.path.join(HERE, "hd_props.py"), encoding="utf-8").read(), "hd_props.py", "exec"), N)
H, S, PKEYS, HDProp, T, R = N["H"], N["S"], N["PKEYS"], N["HDProp"], N["T"], N["R"]
PROJ = N["PROJ"]; MODELS = os.path.join(PROJ, "Assets", "Models")

BUDGET, AIM = 800, 790                  # triangles for a small prop; the fit aims a little under
LARGE_M3, LARGE_M = 3.0, 8.0            # from this size a prop is large
TINY_M, TINY_AIM = .6, 400              # litter and other hand-sized things need far less
N["BUDGET"]["FootBridge"] = 6000         # long but light: the large tier, not the huge one
KEEP = {("Skeleton", 'black'), ("BigTooth", 'black'), ("BigTooth", 'red'), ("Duck", 'black'), ("SpringRider", 'black')}   # faces: never left out
ROUND = {"Manhole", "TrashCan"}        # seen from above, where a rim with few sides shows: its corners count in full
SHARP = 75.0                            # small props: edges flatter than this are smooth-shaded (a few sides must read as round)
SIDES = (5, 6, 8, 10, 10, 12, 16, 20, 24)      # sides of a round part at levels 1-9
RIMS = (0, 0, 0, 0, 1, 1, 1, 1, 2)             # segments on its rims
BOXES = (0, -1, 1, 1, 1, 2, 2, 2, 3)           # bevel segments on a box; -1 = only the four longest edges
# Collision shapes the maps use as mesh colliders (every other solid prop collides with a box)
MESH_COLLIDED = None                    # filled from collision_used.json next to this script


def is_large(dims): return max(dims) >= LARGE_M or dims.x * dims.y * dims.z >= LARGE_M3


class RuleProp(HDProp):
    levels = {}                          # small prop -> one level for all, or {part: level}; not listed = built as hd_props.py does

    def __init__(s, name):
        super().__init__(name); s.partno = s.bm.faces.layers.int.new("part"); s.info = []; s.lvl = RuleProp.levels.get(name)

    def lv(s):
        if s.lvl is None: return None
        return s.lvl if isinstance(s.lvl, int) else s.lvl.get(len(s.parts), 0)

    def _add(s, verts, faces, bone, color):
        i = len(s.parts); info = getattr(s, "pending", None) or dict(kind="raw", area=.05); s.pending = None
        if s.lvl is not None and s.lv() == 0: s.parts.append((color, [], s.kind)); s.info.append((color, info)); s.axis = 2; return []
        vs = super()._add(verts, faces, bone, color); s.info.append((color, info))
        for v in vs:
            for f in v.link_faces: f[s.partno] = i
        return vs

    def sides(s, n, reach):
        L = s.lv()
        if L is None or s.exact: return super().sides(n, reach)
        least = 4 if reach < .012 else 5 if reach < .03 else 6 if reach < .06 else 8 if reach < .2 else 10
        most = min(n * 3, max(16, int(round(2 * math.pi * reach / .03))))
        return max(min(least, n), min(most, max(least, SIDES[max(L, 1) - 1])))

    def loft(s, bone, color, M, rings, n=10, p=2.0, poles=None, smooth=None, edge=None):
        L = s.lv()
        if L is None: return super().loft(bone, color, M, rings, n, p, poles, smooth, edge)
        rows = [tuple(r) + (0.0, 0.0)[len(r) - 3:] if len(r) < 5 else tuple(r) for r in rings]
        reach = max(max(r[1], r[2]) for r in rows); T_ = abs(rows[-1][0] - rows[0][0]); L1 = max(L, 1)
        if poles is None and len(rows) >= 4 and smooth is not False and L1 >= 6: rows = H["catmull"](rows, 2)
        blob = getattr(s, "blobbing", False)
        off = 0.0
        if poles is None:
            off = s.rim(min(min(rows[0][1:3]), T_))
            if RIMS[L1 - 1] and not s.exact: s.rimsegs = RIMS[L1 - 1]; rows = s.round_ends(rows, (s.name, color) in N["SLEEVES"])
        shape = N["rounded_polygon"](8, .06 / reach) if s.name in N["FACETED"] and n == 8 and reach >= .3 and L1 >= 5 else N["unit_shape"](s.sides(n, reach), p)
        n2 = len(shape); V, F = [], []
        for t, rx, ry, ox, oy in rows:
            for u, v in shape: V.append(M @ Vector((ox + rx * u, oy + ry * v, t)))
        m = len(rows)
        for i in range(m - 1):
            for k in range(n2):
                q = (k + 1) % n2; F.append((i * n2 + k, i * n2 + q, (i + 1) * n2 + q, (i + 1) * n2 + k))
        for end, ring in ((0, 0), (1, m - 1)):
            if poles is None: F.append(tuple(ring * n2 + k for k in (range(n2 - 1, -1, -1) if end == 0 else range(n2)))); continue
            V.append(M @ Vector(poles[end])); c = len(V) - 1
            for k in range(n2):
                q = (k + 1) % n2; F.append((c, ring * n2 + q, ring * n2 + k) if end == 0 else (c, ring * n2 + k, ring * n2 + q))
        z = M.to_3x3() @ Vector((0, 0, 1)); s.axis = max(range(3), key=lambda i: abs(z[i]))
        s.pending = dict(kind="blob" if blob else "loft", r=reach, T=T_, n=n2, off=off, L=L1, sharp=poles is None)
        return s._add(V, F, bone, color)

    def rim(s, m): return min(max(min(.22 * m, N["BEV_MAX"]), .004), .45 * m)

    def bevel_of(s, m):
        if s.lv() is None: return super().bevel_of(m)
        soft = getattr(s, "soft", False)
        return min(max(min((.3 if soft else .22) * m, N["BEV_SOFT"] if soft else N["BEV_MAX"]), .004), .45 * m), getattr(s, "rimsegs", 1)

    def blob(s, bone, color, c, r, n=10, m=7, p=2.0, pv=2.0, rot=None):
        L = s.lv()
        if L is None: return super().blob(bone, color, c, r, n, m, p, pv, rot)
        reach = max(r); mm = max(4, int(round(s.sides(n, reach) * (.62 if reach > .06 else .5)))); rings = []
        for i in range(1, mm):
            a = math.pi * i / mm; k = math.sin(a) ** (2 / pv); z = -math.cos(a)
            rings.append((math.copysign(abs(z) ** (2 / pv), z) * r[2], r[0] * k, r[1] * k))
        M = T(c) @ (rot.to_4x4() if rot else Matrix()); s.kind = "blob"; s.blobbing = True
        out = s.loft(bone, color, M, rings, n, p, poles=((0, 0, -r[2]), (0, 0, r[2])), smooth=False); s.kind = "part"; s.blobbing = False
        return out

    def limb(s, bone, color, a, b, r0, r1, n=8, cap=.5, flat=1.0):
        if s.lv() is None or cap <= .2: return super().limb(bone, color, a, b, r0, r1, n, cap, flat)
        M, L = N["frame"](a, b); fine = s.lv() >= 6                       # dome ends: one ring, two from level 6
        g0 = (45, 0) if fine else (0,)
        rings = [(-r0 * cap * math.sin(math.radians(g)), r0 * math.cos(math.radians(g)), r0 * math.cos(math.radians(g)) * flat) for g in g0]
        rings += [(L + r1 * cap * math.sin(math.radians(g)), r1 * math.cos(math.radians(g)), r1 * math.cos(math.radians(g)) * flat) for g in g0[::-1]]
        return s.loft(bone, color, M, rings, n, poles=((0, 0, -r0 * cap), (0, 0, L + r1 * cap)), smooth=False)

    def box(s, bone, color, c, size, bevel=.01, rot=None, taper=1.0):
        L = s.lv()
        if L is None: return super().box(bone, color, c, size, bevel, rot, taper)
        L1 = max(L, 1); book = getattr(s, "book", False); segs = BOXES[L1 - 1]; m = min(size)
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1); longest = max(range(3), key=lambda q: size[q])
        along = [e for e in t.edges if abs((e.verts[0].co - e.verts[1].co)[longest]) > .5]
        for v in t.verts:
            k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
        off, _ = s.bevel_of(m); off = min(max(bevel, off), .45 * m)
        if segs and not book:
            geom = along if segs < 0 else t.edges[:] + t.verts[:]
            bmesh.ops.bevel(t, geom=geom, offset=off, segments=abs(segs), profile=.5, affect='EDGES', clamp_overlap=True)
        t.verts.index_update(); Mr = rot.to_3x3() if rot else Matrix.Identity(3); M = T(c) @ Mr.to_4x4()
        d = Mr @ Vector([1.0 if j == longest else 0.0 for j in range(3)]); s.axis = max(range(3), key=lambda a: abs(d[a]))
        s.pending = dict(kind="box", size=tuple(size), off=0.0 if book else off, L=L1, sharp=segs <= 0)
        s._add([M @ v.co for v in t.verts], [[v.index for v in f.verts] for f in t.faces], bone, color); t.free()

    def tube(s, bone, color, points, r, n=6, closed=False):
        L = s.lv()
        if L is None: return super().tube(bone, color, points, r, n, closed)
        L1 = max(L, 1); pts = [Vector(p) for p in points]; full = pts
        length = sum((a - b).length for a, b in zip(pts, pts[1:]))
        if L1 <= 3 and len(pts) >= 6: pts = pts[::2] if closed or len(pts) % 2 else pts[::2] + [pts[-1]]
        n2 = min(2 * n, (3, 4, 4, 5, 6, 6, 8, 8, 10)[L1 - 1]); V, F = [], []; m = len(pts); x = prev = None
        for i, p in enumerate(pts):
            d = (pts[(i + 1) % m] - pts[i - 1]) if closed else (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]); d.normalize()
            if x is None:
                ref = min((Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), key=lambda a: abs(a.dot(d))); x = ref.cross(d).normalized()
            else: x = prev.rotation_difference(d) @ x; x = (x - d * x.dot(d)).normalized()
            prev = d; y = d.cross(x)
            for k in range(n2): a = 2 * math.pi * (k + .5) / n2; V.append(p + (x * math.cos(a) + y * math.sin(a)) * r)
        for i in range(m if closed else m - 1):
            j = (i + 1) % m
            for k in range(n2): q = (k + 1) % n2; F.append((i * n2 + k, i * n2 + q, j * n2 + q, j * n2 + k))
        if not closed: F += [tuple(range(n2 - 1, -1, -1)), tuple((m - 1) * n2 + k for k in range(n2))]
        s.pending = dict(kind="tube", r=r, T=length, n=n2, off=0, L=L1, bend=len(pts) < len(full), corners=len(pts) if closed and s.name in ROUND else 0)
        s._add(V, F, bone, color)

    def ring(s, bone, color, c, rx, rz, w, depth, n=14, plane='xz', tilt=0.0):
        L = s.lv()
        if L is None: return super().ring(bone, color, c, rx, rz, w, depth, n, plane, tilt)
        n2, ns = s.sides(n, max(rx, rz)), 4 if L < 6 else 6; V, F = [], []
        for k in range(n2):
            a = 2 * math.pi * (k + .5) / n2; ca, sa = math.cos(a), math.sin(a)
            for j in range(ns):
                b = 2 * math.pi * (j + .5) / ns; f = 1.3 if ns == 4 else 1; o, d = f * w * math.cos(b), f * depth * math.sin(b)
                q = Vector(((rx + o) * ca, d, (rz + o) * sa)) if plane == 'xz' else Vector(((rx + o) * ca, (rz + o) * sa, d))
                V.append(Vector(c) + Matrix.Rotation(tilt, 3, 'X') @ q)
        for k in range(n2):
            q = (k + 1) % n2
            for j in range(ns): F.append((k * ns + j, k * ns + (j + 1) % ns, q * ns + (j + 1) % ns, q * ns + j))
        s.pending = dict(kind="loft", r=max(rx, rz), T=max(w, depth) * 2, n=n2, off=0, L=max(L, 1), sharp=False)
        s._add(V, F, bone, color)

    def done(s):
        if s.lvl is None:
            o = super().done(); o["large"] = 1; return o
        if s.name in N["EXTRAS"]: N["EXTRAS"][s.name](s)
        N["organic"](s); bm = s.bm
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        for f in bm.faces: f.smooth = True
        limit = math.radians(SHARP)
        for e in bm.edges: e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0.0) > limit)
        H["curvature"](bm); curv = bm.verts.layers.float["curv"]
        for f in bm.faces:                                    # curvature sits on vertices: on an unrounded part it would flood whole faces
            if f[s.partno] < len(s.info) and s.info[f[s.partno]][1].get("sharp"):
                for v in f.verts: v[curv] = .5
        me = bpy.data.meshes.new("PRP_" + s.name); bm.to_mesh(me); bm.free(); me.materials.append(S["material"]())
        o = bpy.data.objects.new("PRP_" + s.name, me); HDProp.ALL.append(o); RuleProp.infos[s.name] = s.info; return o


RuleProp.infos = {}
_pleats = N["pleats"]
def pleats(c, col, x, y, z0, z1, w, t, amp, waves, per=4):
    L = c.lv(); c.pending = dict(kind="raw", area=w * (z1 - z0))
    if L is None: return _pleats(c, col, x, y, z0, z1, w, t, amp, waves, per)
    if L <= 5: waves, per = (3, 2) if L <= 2 else (4, 2)
    return _pleats(c, col, x, y, z0, z1, w, t, amp * (2.2 if per == 2 else 1), waves, per)
N["pleats"] = pleats


def error(info, L):
    """Visible error in m2 left when a part is drawn at level L (0 = left out)."""
    k = info["kind"]
    if k == "raw": return info["area"] * (1.5 if L == 0 else .15 / L)
    if k == "box":
        a, b, c = info["size"]
        if L == 0: return 1.5 * (a * b + b * c + c * a) / 3
        edges = 4 * (a + b + c); seg = BOXES[L - 1]; left = {0: 1.0, -1: 1 - max(a, b, c) / (a + b + c), 1: .16, 2: .05, 3: .02}[seg]
        return .4 * info["off"] * edges * left
    r, T_ = info["r"], info["T"]
    if L == 0: return 1.5 * (math.pi * r * r if k == "blob" else max(2 * r * T_, .7 * math.pi * r * r if k == "loft" else 0))
    n = info["n"]; e = r * (1 - math.cos(math.pi / n)) * ((T_ + r) * 2 if k != "blob" else 7 * r)
    if k == "loft": e += .4 * info["off"] * 2 * math.pi * r * (1.0, .16, .05)[RIMS[L - 1]]
    if k == "tube" and info.get("bend"): e += .15 * r * T_
    if info.get("corners"): e += T_ * T_ / (2 * math.pi) * (1 - math.cos(math.pi / info["corners"]))
    return e


def build(levels, only=None):
    S["clean"](); HDProp.ALL = []; RuleProp.infos = {}; RuleProp.levels = levels; S["P"] = RuleProp; S[N["SET"][0]]()
    return {o.name[4:]: o for o in HDProp.ALL}


def unseen(o):
    """Faces of a small prop nobody can ever see: undersides on the floor, and faces buried in another part or pressed
    against one. Points all over the face are tried (its corners, its edges, and a grid of 3 cm), and every one has to
    be hidden. Lumpy parts (leaves, crumpled paper) are never touched: their folds hide a face only from some sides."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(bm); out = set()
    lumpy = o.name[4:] in N["ORGANIC"]
    for f in bm.faces:
        n = f.normal; c = f.calc_center_median()
        if n.z < -.95 and c.z < .02: out.add(f.index); continue
        if lumpy: continue
        def buried(p):
            hit, hn, _, d = tree.ray_cast(p + n * 5e-4, n, 50.0)
            return hit is not None and (hn.dot(n) > 0 or d < .006)
        if not buried(c): continue
        co = [v.co for v in f.verts]; pts = [v.lerp(c, .02) for v in co]
        for a, b in zip(co, co[1:] + co[:1]):
            k = min(12, max(2, int((b - a).length / .03) + 1)); pts += [a.lerp(b, i / k).lerp(c, .02) for i in range(1, k)]
        for i in range(1, len(co) - 1):
            A, B, C = co[0], co[i], co[i + 1]; k = min(10, max(3, int(max((B - A).length, (C - A).length, (C - B).length) / .03)))
            pts += [A + (B - A) * (u / k) + (C - A) * (v / k) for u in range(1, k) for v in range(1, k - u)]
        if all(buried(p) for p in pts): out.add(f.index)
    bm.free(); return out


def seen_triangles(o):
    """Triangles per part, without the faces nobody can see."""
    hid = unseen(o); part = o.data.attributes["part"].data; out = {}
    for p in o.data.polygons:
        if p.index not in hid: out[part[p.index].value] = out.get(part[p.index].value, 0) + len(p.vertices) - 2
    return out


def fit_small(names, dims):
    """Chooses a level for every part of every small prop: a greedy knapsack over nine whole-prop builds."""
    cost, err, infos = {}, {}, {}
    for L in range(1, 10):
        objs = build({n: L for n in names})
        for n in names:
            seen = seen_triangles(objs[n]); infos[n] = RuleProp.infos[n]
            bulk = {}
            for color, info in infos[n]: bulk[color] = bulk.get(color, 0) + error(info, 0)
            for i, (color, info) in enumerate(infos[n]):       # a detail in its own colour is missed far more than one that blends in
                share = bulk[color] / sum(bulk.values()); k = 1.0 if share > .25 else 3.0
                if (n, color) in KEEP: k = 1000.0
                cost[n, i, L] = seen.get(i, 0); err[n, i, L] = error(info, L); err[n, i, 0] = k * error(info, 0)
    def key(color, info):
        if info["kind"] == "box": return (color, "box", tuple(sorted(round(v, 2) for v in info["size"])))
        if info["kind"] == "raw": return (color, "raw", round(info["area"], 2))
        return (color, info["kind"], round(info["r"], 3), round(info["T"], 2))
    aim, chosen = {n: TINY_AIM if max(dims[n]) < TINY_M else AIM for n in names}, {}
    for attempt in range(8):
        for n in names:
            groups = {}
            for i, (color, info) in enumerate(infos[n]): groups.setdefault(key(color, info), []).append(i)
            level = {g: 0 for g in groups}; spent = 0
            C = lambda g, L: 0 if L == 0 else sum(cost[n, i, L] for i in groups[g]); E = lambda g, L: sum(err[n, i, L] for i in groups[g])
            while True:
                best = None
                for g, l0 in level.items():
                    for L in range(l0 + 1, 10):
                        dc, de = C(g, L) - C(g, l0), E(g, l0) - E(g, L)
                        if de <= 1e-9 or spent + dc > aim[n]: continue
                        score = de / max(dc, .5)
                        if best is None or score > best[0]: best = (score, g, L, dc)
                if best is None: break
                level[best[1]] = best[2]; spent += best[3]
            chosen[n] = {i: level[g] for g, ids in groups.items() for i in ids}
        objs = build(chosen); wrong = []
        for n in names:
            t = sum(seen_triangles(objs[n]).values())
            if t > BUDGET: aim[n] -= max(8, t - BUDGET + 6); wrong.append((n, t))
        if not wrong: break
        print("over budget, trying again:", wrong)
    dropped = {n: sum(1 for v in chosen[n].values() if v == 0) for n in names}
    return objs, chosen, dropped


def remove_hidden(o):
    hid = unseen(o); bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in hid], context='FACES'); bm.to_mesh(o.data); bm.free()


def make_large(names):
    """Large props, exactly as hd_props.py fits them to the Style Bible."""
    coarse = HDProp.coarse
    for it in range(20):
        objs = build({n: 1 for n in ALLSMALL}); over = []
        for n in names:
            o = objs[n]; budget = min(N["tier"](o.dimensions, o.name)[1], N["BUDGET"].get(n, 1 << 30))
            if N["tris"](o) > budget: over.append(n); coarse[n] = coarse.get(n, 0) + 1
        if not over: return
    print("WARNING: large props still over budget", over)


def edge_wear(mat, emit, small_edges):
    """The bake for props with unrounded edges: a Bevel node rounds them in the normal map and paints them a little
    lighter in the curvature channel, about one and a half texels wide."""
    nt = mat.node_tree; L = nt.links; bump = next(n for n in nt.nodes if n.type == 'BUMP'); bev = nt.nodes.new('ShaderNodeBevel'); bev.samples = 6
    a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_type = 'GEOMETRY'; a.attribute_name = "small"
    r = nt.nodes.new('ShaderNodeMath'); r.operation = 'MULTIPLY'; r.inputs[1].default_value = small_edges; L.new(a.outputs['Fac'], r.inputs[0])
    L.new(r.outputs[0], bev.inputs['Radius']); L.new(bev.outputs[0], bump.inputs['Normal'])
    geo = nt.nodes.new('ShaderNodeNewGeometry'); dot = nt.nodes.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'
    L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs['Normal'], dot.inputs[1])
    comb = next(n for n in nt.nodes if n.type == 'COMBINE_COLOR'); g = comb.inputs[1].links[0].from_socket
    k = nt.nodes.new('ShaderNodeMath'); k.operation = 'MULTIPLY_ADD'; k.use_clamp = True; k.inputs[1].default_value = -.9; k.inputs[2].default_value = .9
    L.new(dot.outputs['Value'], k.inputs[0]); m = nt.nodes.new('ShaderNodeMath'); m.operation = 'MULTIPLY'; L.new(k.outputs[0], m.inputs[0]); L.new(a.outputs['Fac'], m.inputs[1])
    add = nt.nodes.new('ShaderNodeMath'); add.operation = 'ADD'; add.use_clamp = True; L.new(g, add.inputs[0]); L.new(m.outputs[0], add.inputs[1]); L.new(add.outputs[0], comb.inputs[1])


def material_for(short):
    m = S["material"]().copy(); m.name = MATERIAL.format(set=short); return m


def pivot(o):
    """Bottom centre of the object, where the rules want its origin."""
    vs = [v.co for v in o.data.vertices]
    lo, hi = [Vector([f(v[i] for v in vs) for i in range(3)]) for f in (min, max)]
    return Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))


def export(o, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for x in bpy.context.view_layer.objects: x.select_set(x is o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_yup=True, export_apply=False, export_texcoords=True,
                              export_normals=True, export_tangents=True, export_materials='EXPORT', export_animations=False, export_skins=False,
                              export_morph=False, export_cameras=False, export_lights=False, export_extras=False, export_attributes=False)


def sheet(objs, path, yaw, light=True):
    """All props of the set side by side, each scaled to the same size, from one direction."""
    cols = 8 if len(objs) > 30 else 6; col = bpy.data.collections.new("_Preview"); sc = bpy.context.scene; sc.collection.children.link(col)
    for i, o in enumerate(sorted(objs, key=lambda o: o.name)):
        c = bpy.data.objects.new("_" + o.name, o.data); col.objects.link(c); k = 1 / max(o.dimensions)
        c.scale = (k,) * 3; c.rotation_euler = (0, 0, math.radians(yaw)); c.location = ((i % cols) * 1.35, 0, -(i // cols) * 1.35 + (1 - o.dimensions.z * k) * .0)
    rows = (len(objs) - 1) // cols + 1; cam = bpy.data.objects.new("_Cam", bpy.data.cameras.new("_Cam")); col.objects.link(cam); cam.data.type = 'ORTHO'
    cam.data.ortho_scale = cols * 1.35 * 1.02; tgt = Vector(((cols - 1) * .675, 0, -(rows - 1) * .675 + .45)); cam.location = tgt + Vector((0, -30, 11)); cam.data.clip_end = 100
    cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler(); sc.camera = cam
    for e, rot in ((3.2, (.75, .15, -.6)), (1.0, (.9, 0, 2.2))):
        l = bpy.data.objects.new("_Sun", bpy.data.lights.new("_Sun", 'SUN')); l.data.energy = e; l.rotation_euler = rot; col.objects.link(l)
    w = sc.world or bpy.data.worlds.new("World"); sc.world = w; w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.5, .55, .62, 1); bg.inputs[1].default_value = .6
    for o in objs: o.hide_render = True
    sc.render.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 16; sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x = 1920; sc.render.resolution_y = int(1920 * rows / cols * 1.02) + 60; sc.render.filepath = path; sc.render.image_settings.file_format = 'PNG'
    bpy.ops.render.render(write_still=True)
    for x in list(col.objects): bpy.data.objects.remove(x)
    bpy.data.collections.remove(col)
    for o in objs: o.hide_render = False


def main(which, report_only, nobake):
    global ALLSMALL
    N["SET"] = N["SETS"][which]; short = N["SET"][1]; N["TEX_SIZE"] = N["TEX_SIZES"].get(which, N["TEX_SIZE"])
    dims = {n: o.dimensions.copy() for n, o in build({}).items()}
    ALLSMALL = [n for n, d in dims.items() if not is_large(d)]; large = [n for n in dims if n not in ALLSMALL]
    if large: make_large(large)
    objs, chosen, dropped = fit_small(ALLSMALL, dims)
    before = {n: N["tris"](o) for n, o in objs.items()}
    for n in ALLSMALL: remove_hidden(objs[n])
    for n in sorted(objs): o = objs[n]; print(f"PROP {NAMES[n]:24s} {n:16s} {'large' if n in large else 'small'} {N['tris'](o):6d}  parts {len(RuleProp.infos.get(n, []))} left out {dropped.get(n, 0)}")
    olist = list(objs.values())
    if report_only:
        N["layout"](olist); bpy.context.view_layer.update()
        for o in olist: H["weighted_normals"](o)
        out = os.environ.get("SHEETS")
        if out:
            for yaw in (25, 205): sheet(olist, os.path.join(out, f"{which}_{yaw}.png"), yaw)
        return

    N["layout"](olist)
    for o in olist:
        H["weighted_normals"](o); N["tag_surfaces"](o); a = o.data.attributes.new("small", 'FLOAT', 'FACE')
        a.data.foreach_set("value", [0.0 if o.name[4:] in large else 1.0] * len(o.data.polygons))
    hidden = {o.name: (N["hidden_faces"](o) if o.name[4:] in large else set()) for o in olist}
    detailed = [o for o in olist if o.name[4:] not in N["NO_DETAIL"]]
    N["unwrap_detail"](detailed, hidden)
    d = N["texel_density"](olist, hidden); print(f"Texel density px/m: median {d[.5]:.0f}, 10% {d[.1]:.0f}, 90% {d[.9]:.0f}")
    make_bake = N["bake_material"]
    def with_edges(img):
        mat, emit, out = make_bake(img); edge_wear(mat, emit, 1.5 / d[.5]); return mat, emit, out
    N["bake_material"] = with_edges
    if not nobake: N["bake"](detailed, short)

    # palette first (UV0), Detail second (UV1), tangents from Detail: what the toon shader reads
    for o in detailed:
        me = o.data; det = [0.0] * (2 * len(me.loops)); me.uv_layers["Detail"].data.foreach_get("uv", det); me.uv_layers.remove(me.uv_layers["Detail"])
        me.uv_layers.new(name="Detail").data.foreach_set("uv", det); me.uv_layers.active = me.uv_layers["Detail"]; me.uv_layers["UVMap"].active_render = True
    mat = material_for(short); mat.name = MATERIAL.format(set=short); rows = []; home = {o.name: o.location.copy() for o in olist}; where = {}
    for o in olist:
        n = o.name[4:]; p = pivot(o); where[n] = p
        o.data.transform(T(-p)); o.location = (0, 0, 0); o.data.materials.clear(); o.data.materials.append(mat)
        o.name = o.data.name = NAMES[n]; bpy.context.view_layer.update()
        category = NAMES[n].split("_")[0]; export(o, os.path.join(MODELS, category, NAMES[n] + ".glb"))
        rows.append(dict(key=n, name=NAMES[n], set=short, large=n in large, triangles=N["tris"](o), budget=N["tier"](dims[n], "PRP_" + n)[1] if n in large else BUDGET,
                         size=[round(v, 4) for v in o.dimensions], pivot=[p.x, p.y, p.z], leftOut=dropped.get(n, 0), collision=""))
    # collision shapes: the low-poly set as its own script builds it, on the same origins as the models
    used_file = os.path.join(HERE, "collision_used.json"); used = json.load(open(used_file)) if os.path.exists(used_file) else None
    keep = {o.name: o for o in olist}; S["P"] = N["LowP"]; N["LowP"].ALL = []; S[N["SET"][0]](); shapes = []
    for o in N["LowP"].ALL:
        n = o.name[4:].split(".")[0]
        o.data.transform(T(-where[n])); row = next(r for r in rows if r["key"] == n)
        vs = [v.co for v in o.data.vertices]; row["boxMin"], row["boxMax"] = [[f(v[i] for v in vs) for i in range(3)] for f in (min, max)]
        if used is not None and n not in used: bpy.data.objects.remove(o); continue
        o.name = o.data.name = collision_name(NAMES[n]); o.data.materials.clear(); bpy.context.scene.collection.objects.link(o)
        while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
        export(o, os.path.join(MODELS, "Collision", o.name + ".glb")); row["collision"] = o.name; shapes.append(o)
    json.dump(rows, open(os.path.join(MODELS, f"props_{which}.json"), "w"), indent=1)
    col = bpy.data.collections.new("Collision"); bpy.context.scene.collection.children.link(col)
    for o in shapes: bpy.context.scene.collection.objects.unlink(o); col.objects.link(o)
    prev = os.path.join(N["SRC"], "Previews")
    for tag, yaw in (("Front", 25), ("Back", 205)): sheet(olist, os.path.join(prev, f"Props_{short}_{tag}.png"), yaw)
    col.hide_render = True
    for o in olist: o.location = home["PRP_" + next(k for k, v in NAMES.items() if v == o.name)]      # spread out again for editing
    bpy.data.images["T_Props_Palette"].use_fake_user = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(N["SRC"], "Props", f"Props_{short}.blend"))
    print(f"SET {short}: {len(rows)} props, {sum(r['triangles'] for r in rows)} triangles, {len(shapes)} collision shapes")


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    main(argv[0], "--report" in argv, "--nobake" in argv)
