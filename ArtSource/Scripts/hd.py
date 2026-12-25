"""High-detail character build: the same parts and skeleton as kit.py / chars.py, rebuilt to the Written Style Bible
in ArtSource/README.md ("High detail pass"), then baked and exported.

Run from a command line (Blender 5.3):
    blender -b --factory-startup --python ArtSource/Scripts/hd.py -- hider

What it does:
- Builds the character with HDChar: about 3x the segments around and along every part, rounded (not flat) caps with
  no n-gons, three-segment rounded bevels on every box, a rounded cross-section on bands, plus the model's own
  silhouette extras (see EXTRAS).
- Smooth shading with sharp edges above SHARP_ANGLE and face-area weighted normals, so curves read round and bevels
  catch a clean highlight.
- Adds a second UV map, "Detail", unwrapped at one texel density, and bakes two 1024 maps into it:
  T_<Name>_Normal.png (tangent space: fabric, ribbing, ripstop, sole grooves, skin grain) and
  T_<Name>_Mask.png (R = ambient occlusion, G = curvature with 0.5 flat, B = roughness).
- Saves ArtSource/Characters/Character_<Name>_01.blend, renders the preview, and exports the FBX with export_to_unity.py.
LODs are made by Unity at import (ToonModelImport), inside the same mesh.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
K = {"__name__": "kit"}
for f in ("kit.py", "chars.py"):
    exec(compile(open(os.path.join(HERE, f), encoding="utf-8").read(), f, "exec"), K)
PROJ, KEYS, R = K["PROJ"], K["KEYS"], Matrix.Rotation
SEG = 3              # at most this many segments around a part per original segment
JOINT_SWELL = {"UpperArm": 1.07, "LowerArm": 1.07,       # joint balls sit this much wider than the limb they join;
               "UpperLeg": 1.035, "LowerLeg": 1.035}     # less on the legs, where a wider knee reads as a knee pad
FACE_BOOST = 2       # face features (small head parts on the front of the face) get at least twice their segments
FACE_FRONT = -.12    # ... where the part's centre is this far forward (y) or more: eyes, nose, mouth, not ears or hair
FACE_CELLS = ('white', 'black', 'skin', 'red_dark', 'hair')
EDGE = 0.033         # target edge length (m): big parts get more segments, small ones (eyes, laces) stay light
EDGE_REF = 0.033     # the edge length JOINT_SWELL was tuned at (the Hider, the reference model)
BUDGET = 16000       # LOD0 triangles for a character (Style Bible); over it, EDGE grows 5% at a time until it fits
SHARP_ANGLE = 38.0   # degrees between faces above which an edge stays crisp
BEVEL_SEGMENTS, BEVEL_SHARE, BEVEL_MIN = 3, 0.22, 0.004   # bevel = 22% of the box's thinnest side, at least 4 mm;
                                                          # 3 segments from 5 cm thick, 2 from 2 cm, 1 below
TEX_SIZE = 1024
AO_FLOOR = 0.45      # darkest the baked occlusion goes
CAVITY = 0.45        # how much of the fabric pattern goes into the curvature channel

# Roughness per palette cell (0 glossy, 1 matte); a model's SPEC can override cells and height bands.
ROUGH = {'skin': .8, 'teal': .92, 'teal_dark': .86, 'cream': .8, 'mustard': .68, 'brown': .8, 'black': .12,
         'white': .2, 'red': .7, 'red_dark': .35, 'navy': .8, 'orange': .6, 'grey': .5, 'lamp': .1, 'hair': .85,
         'pink': .7}
ANY = (-9.0, 9.0)     # height band: the whole model


def catmull(rings, steps):
    """Extra rings between the given ones on a smooth curve, so a loft's profile bends instead of kinking."""
    rows = [tuple(r) + (0.0, 0.0)[len(r) - 3:] if len(r) < 5 else tuple(r) for r in rings]
    if len(rows) < 2 or steps < 2: return rows
    out = []
    for i in range(len(rows) - 1):
        p0, p1, p2 = rows[max(i - 1, 0)], rows[i], rows[i + 1]; p3 = rows[min(i + 2, len(rows) - 1)]
        for s in range(steps):
            t = s / steps
            out.append(tuple(.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3)
                             for a, b, c, d in zip(p0, p1, p2, p3)))
    out.append(rows[-1]); return out


class HDChar(K["Char"]):
    def __init__(s, name):
        super().__init__(name); s.surf = s.bm.faces.layers.int.new("surf"); s.bm.verts.layers.float.new("curv")
        s.bm.verts.layers.float.new("jnt"); s.joints = []

    def _add(s, verts, faces, bone, color):
        vs = [s.bm.verts.new(v) for v in verts]; u = K["uv_of"](color); ci = KEYS.index(color)
        for f in faces:
            face = s.bm.faces.new([vs[i] for i in f]); face[s.surf] = ci
            for l in face.loops: l[s.uv].uv = u
        s.groups.setdefault(bone, []).extend(vs); return vs

    def loft(s, bone, color, M, rings, n=10, p=2.0, poles=None, smooth=True, edge=None):
        """Like kit's loft, with SEG x the segments, smoothed rings, and fan caps (to a pole) instead of n-gons."""
        rows = catmull(rings, 2) if smooth else [tuple(r) + (0.0, 0.0)[len(r) - 3:] if len(r) < 5 else tuple(r) for r in rings]
        reach = max(max(r[1], r[2]) for r in rows)
        face = FACE_BOOST if bone == "Head" and color in FACE_CELLS and reach < .08 and M.translation.y <= FACE_FRONT else 1   # eyes, nose, mouth
        n2 = max(n * face, min(n * SEG, int(round(2 * math.pi * reach / (edge or EDGE)))))
        V, F = [], []
        for t, rx, ry, ox, oy in rows:
            for k in range(n2):
                a = 2 * math.pi * (k + .5) / n2; c, d = math.cos(a), math.sin(a)
                V.append(M @ Vector((ox + rx * math.copysign(abs(c) ** (2 / p), c), oy + ry * math.copysign(abs(d) ** (2 / p), d), t)))
        m = len(rows)
        for i in range(m - 1):
            for k in range(n2):
                q = (k + 1) % n2; F.append((i*n2+k, i*n2+q, (i+1)*n2+q, (i+1)*n2+k))
        ends = poles or ((rows[0][3], rows[0][4], rows[0][0]), (rows[-1][3], rows[-1][4], rows[-1][0]))
        for end, ring in ((0, 0), (1, m - 1)):
            V.append(M @ Vector(ends[end])); c = len(V) - 1
            for k in range(n2):
                q = (k + 1) % n2
                F.append((c, ring*n2+q, ring*n2+k) if end == 0 else (c, ring*n2+k, ring*n2+q))
        return s._add(V, F, bone, color)

    def blob(s, bone, color, c, r, n=10, m=7, p=2.0, pv=2.0, rot=None):
        swell = JOINT_SWELL.get(bone.split(".")[0])
        if swell:
            # A joint ball as wide as the sleeve meets it at a grazing angle, and the two surfaces cross back and
            # forth in a torn line. A little wider, they meet at an angle: one clean crease, like bunched cloth.
            # Coarser models (a larger EDGE, to fit the budget) have flatter facets that wander further from the true
            # surface, so the gap grows with EDGE; at EDGE_REF (the Hider) it is exactly JOINT_SWELL.
            swell = 1 + (swell - 1) * EDGE / EDGE_REF
            r = tuple(v * swell for v in r); s.joints.append((Vector(c), max(r)))
        # Where a ball meets a sleeve at a shallow angle, a small error in the ball's radius moves the crease a long
        # way up or down: a ball with few rings gives a wavy, torn crease. Joint balls keep the reference density.
        edge = min(EDGE, EDGE_REF) if swell else EDGE
        face = FACE_BOOST if bone == "Head" and color in FACE_CELLS and max(r) < .08 and c[1] <= FACE_FRONT else 1
        rings, mm = [], max(int(m * (1 + (face - 1) / 2)), min(m * 2, int(round(math.pi * max(r) / edge))))
        for i in range(1, mm):
            a = math.pi * i / mm; k = math.sin(a) ** (2 / pv); z = -math.cos(a)
            rings.append((math.copysign(abs(z) ** (2 / pv), z) * r[2], r[0] * k, r[1] * k))
        M = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix())
        return s.loft(bone, color, M, rings, n, p, poles=((0, 0, -r[2]), (0, 0, r[2])), smooth=False, edge=edge)

    def limb(s, bone, color, a, b, r0, r1, n=8, cap=.5, flat=1.0):
        a, b = Vector(a), Vector(b); z = (b - a).normalized(); L = (b - a).length
        x = (Vector((0, 0, 1)) if abs(z.y) > .9 else Vector((0, 1, 0))).cross(z).normalized(); y = z.cross(x)
        M = Matrix.Translation(a) @ Matrix((x, y, z)).transposed().to_4x4()
        R0 = [(-r0*cap*math.sin(math.radians(g)), r0*math.cos(math.radians(g)), r0*math.cos(math.radians(g))*flat) for g in (65, 40, 18)]
        R1 = [(L + r1*cap*math.sin(math.radians(g)), r1*math.cos(math.radians(g)), r1*math.cos(math.radians(g))*flat) for g in (18, 40, 65)]
        rings = R0 + [(0, r0, r0*flat), (L, r1, r1*flat)] + R1
        return s.loft(bone, color, M, rings, n, poles=((0, 0, -r0*cap), (0, 0, L + r1*cap)), smooth=False)

    def box(s, bone, color, c, size, bevel=.01, rot=None, taper=1.0):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts:
            k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x*size[0]*k, v.co.y*size[1]*k, v.co.z*size[2]))
        off = min(max(bevel, BEVEL_SHARE * min(size), BEVEL_MIN), .45 * min(size))
        segs = BEVEL_SEGMENTS if min(size) >= .05 else 2 if min(size) >= .02 else 1    # tiny boxes: one chamfer is enough
        if bone == "Head": off, segs = .45 * min(size), BEVEL_SEGMENTS                  # brows and mouth: soft capsules
        bmesh.ops.bevel(t, geom=t.edges[:] + t.verts[:], offset=off, segments=segs, profile=.5, affect='EDGES', clamp_overlap=True)
        bmesh.ops.triangulate(t, faces=[f for f in t.faces if len(f.verts) > 4])
        t.verts.index_update(); M = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix())
        s._add([M @ v.co for v in t.verts], [[v.index for v in f.verts] for f in t.faces], bone, color); t.free()

    def ring(s, bone, color, c, rx, rz, w, depth, n=14, plane='xz', tilt=0.0):
        """Band round an ellipse with a rounded (6-sided) cross-section instead of a square one."""
        n2, ns = max(n, min(n * SEG, int(round(2 * math.pi * max(rx, rz) / EDGE)))), 6; V, F = [], []
        for k in range(n2):
            a = 2*math.pi*(k+.5)/n2; ca, sa = math.cos(a), math.sin(a)
            for j in range(ns):
                b = 2*math.pi*(j+.5)/ns; o, d = w*math.cos(b), depth*math.sin(b)
                q = Vector(((rx+o)*ca, d, (rz+o)*sa)) if plane == 'xz' else Vector(((rx+o)*ca, (rz+o)*sa, d))
                V.append(Vector(c) + Matrix.Rotation(tilt, 3, 'X') @ q)
        for k in range(n2):
            q = (k+1) % n2
            for j in range(ns): F.append((k*ns+j, k*ns+(j+1) % ns, q*ns+(j+1) % ns, q*ns+j))
        s._add(V, F, bone, color)

    def tube(s, bone, color, points, r, n=6, closed=False):
        """Piping along a path (seams, zips, laces): a round tube with rounded ends."""
        pts = [Vector(p) for p in points]; V, F = [], []; n2 = n * 2; m = len(pts); x = None; prev = None
        for i, p in enumerate(pts):
            d = (pts[(i+1) % m] - pts[i-1]) if closed else (pts[min(i+1, m-1)] - pts[max(i-1, 0)])
            d.normalize()
            if x is None:     # parallel transport: each ring's frame follows the last one, so the tube never twists
                ref = min((Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), key=lambda a: abs(a.dot(d)))
                x = ref.cross(d).normalized()
            else:
                x = (prev.rotation_difference(d) @ x); x = (x - d * x.dot(d)).normalized()
            prev = d; y = d.cross(x)
            for k in range(n2):
                a = 2*math.pi*k/n2; V.append(p + (x*math.cos(a) + y*math.sin(a)) * r)
        last = m if closed else m - 1
        for i in range(last):
            j = (i+1) % m
            for k in range(n2):
                q = (k+1) % n2; F.append((i*n2+k, i*n2+q, j*n2+q, j*n2+k))
        if not closed:
            for end, ring in ((0, 0), (1, m-1)):
                d = (pts[0] - pts[1]) if end == 0 else (pts[-1] - pts[-2]); V.append(pts[ring] + d.normalized() * r * .8); c = len(V)-1
                for k in range(n2):
                    q = (k+1) % n2; F.append((c, ring*n2+q, ring*n2+k) if end == 0 else (c, ring*n2+k, ring*n2+q))
        s._add(V, F, bone, color)

    def finish(s):
        if getattr(type(s), "extras_fn", None): type(s).extras_fn(s)
        bmesh.ops.triangulate(s.bm, faces=[f for f in s.bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        for f in s.bm.faces: f.smooth = True
        limit = math.radians(SHARP_ANGLE)
        for e in s.bm.edges:
            e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0.0) > limit)
        curvature(s.bm); joint_falloff(s.bm, s.joints)
        return super().finish()


def joint_falloff(bm, joints):
    """Point attribute "jnt": 1 on and right around a joint ball (elbow, knee, shoulder, hip), fading to 0 at 1.6x its
    radius. Occlusion baked where a ball meets its sleeve only fits the rest pose; once the joint bends it is a dark
    line in the wrong place. A model can ask (SPEC "joint_ao": False) to leave that crease to the live shading."""
    layer = bm.verts.layers.float["jnt"]
    for v in bm.verts:
        w = 0.0
        for c, r in joints:
            t = ((v.co - c).length - r * 1.05) / (r * .55)
            w = max(w, 1.0 - min(max(t, 0.0), 1.0))
        v[layer] = w


CURV_START, CURV_FULL = 14.0, 70.0   # curvature (1/m): rounder than ~7 cm radius starts to count, ~1.4 cm is full


def curvature(bm):
    """Per-vertex mean curvature (about 1/radius) into a point attribute "curv": 0.5 flat or gently curved, towards 1
    on tight convex forms (bevels, piping, small rounded parts), towards 0 on tight concave ones."""
    layer = bm.verts.layers.float["curv"]; bm.normal_update()
    for v in bm.verts:
        if not v.link_edges: v[layer] = .5; continue
        acc, n = 0.0, 0
        for e in v.link_edges:
            d = e.other_vert(v).co - v.co; L2 = d.length_squared
            if L2 > 1e-12: acc += v.normal.dot(d) / L2; n += 1
        k = -2.0 * acc / max(n, 1)
        t = max(0.0, min(1.0, (abs(k) - CURV_START) / (CURV_FULL - CURV_START)))
        v[layer] = .5 + .5 * math.copysign(t, k)


# ---- silhouette and secondary-form extras, per model -------------------------------------------------------------
def hider_extras(c):
    def se(v, e): return math.copysign(abs(v) ** e, v)
    # aglets on the hood strings: small metal tips that catch the rim light
    c.both(lambda S, x: c.limb("Chest", 'grey', (.055*x, -.179, 1.075), (.056*x, -.181, 1.045), .0125, .011, 6, .4))
    # hood centre seam, from just above the face opening over the crown to the nape; it follows the hood blob's
    # own superellipse profile (centre (0, .035, 1.555), radii .225 / .25, exponent 2.3) and sits 3 mm proud
    cy, cz, ry, rz, e = .035, 1.555, .225, .25, 2 / 2.3
    pts = []
    for i in range(18):
        a = math.pi * (.76 + i * (1.32 - .76) / 17)            # from the hood rim, past the top (a = pi), down the back
        side = -1 if a < math.pi else 1
        aa = a if a < math.pi else 2 * math.pi - a
        y, z = cy + side * ry * math.sin(aa) ** e, cz - rz * se(math.cos(aa), e)
        d = Vector((0, y - cy, z - cz)).normalized(); pts.append(Vector((0, y, z)) + d * .004)
    c.tube("Head", 'teal_dark', pts, .0065, 3)
    # backpack: piping round the outer panel (inside its bevel), a zip pull on the pocket, a grab handle on top
    path = []
    for i in range(28):
        t = 2 * math.pi * i / 28; zz = 1.03 + .136 * se(math.sin(t), 1 / 3); hx = .104 + (.090 - .104) * (zz - .894) / (1.166 - .894)
        path.append((hx * se(math.cos(t), 1 / 3), .267, zz))
    c.tube("Chest", 'brown', path, .0055, 3, closed=True)
    c.box("Chest", 'grey', (.05, .294, 1.02), (.016, .006, .03), .002)
    c.tube("Chest", 'brown', [(-.06, .205, 1.205), (-.045, .212, 1.245), (0, .215, 1.262), (.045, .212, 1.245), (.06, .205, 1.205)], .011, 4)

    def feet(S, x):
        # rubber toe bumper, and three laces across the tongue (tongue: centre (.115, -.085, .118), tilted .45 rad)
        c.blob("Foot."+S, 'white', (.115*x, -.14, .05), (.07, .035, .035), 10, 6, 2.4, 2.2)
        rot = R(.45, 3, 'X'); up = rot @ Vector((0, 0, 1)); along = rot @ Vector((0, 1, 0)); mid = Vector((.115*x, -.085, .118))
        for dy in (-.022, 0, .022):
            o = mid + along * dy + up * .011
            c.tube("Foot."+S, 'white', [o + Vector((-.027, 0, -.006)), o + Vector((0, 0, .002)), o + Vector((.027, 0, -.006))], .0055, 4)
    c.both(feet)


def loft_point(rx, ry, p, a, out=0.0):
    """Point on a loft ring (superellipse, exponent p) at angle a, pushed out by `out` along the ring's radius."""
    c, d = math.cos(a), math.sin(a)
    v = Vector((rx * math.copysign(abs(c) ** (2 / p), c), ry * math.copysign(abs(d) ** (2 / p), d), 0))
    return v + v.normalized() * out


def blob_top(r, p, pv, dx, dy):
    """Height above a blob's centre of its upper surface at (dx, dy) (same shape rules as HDChar.blob)."""
    k = min(1.0, (abs(dx / r[0]) ** p + abs(dy / r[1]) ** p) ** (1 / p))
    sa = k ** (pv / 2); ca = math.sqrt(max(0.0, 1 - sa * sa))
    return r[2] * ca ** (2 / pv)


def seeker_extras(c):
    KN, AN = K["KN"], K["AN"]
    # jacket: a yoke seam round the chest, a slider and pull on the zip
    ring = [Vector((0, 0, 1.19)) + loft_point(.245, .168, 2.7, 2 * math.pi * i / 28, .003) for i in range(28)]
    c.tube("Chest", 'red_dark', ring, .005, 3, closed=True)
    c.box("Chest", 'grey', (0, -.186, 1.207), (.024, .010, .022), .003)
    c.box("Chest", 'grey', (0, -.190, 1.18), (.014, .005, .032), .002)
    # head torch: a bezel round the lens
    c.ring("Head", 'grey', (0, -.253, 1.655), .051, .051, .004, .006, 14, 'xz')
    # belt pouch: a snap on the flap
    c.blob("Hips", 'black', (.2185, -.06, .83), (.004, .011, .011), 8, 4)

    def legs(S, x):
        # cargo pocket and flap on the outside of the thigh
        c.box("UpperLeg."+S, 'navy', (.192*x, -.008, .575), (.028, .105, .125), .008)
        c.box("UpperLeg."+S, 'navy', (.197*x, -.008, .645), (.03, .112, .034), .006)
        # knee pad strap, under the pad (lower leg radius there .0765)
        z, r = .372, .0765 + .004; ctr = KN.lerp(AN, (KN.z - z) / (KN.z - AN.z))
        pts = [Vector((ctr.x * x + r * math.cos(2 * math.pi * i / 14), ctr.y + r * math.sin(2 * math.pi * i / 14), z)) for i in range(14)]
        c.tube("LowerLeg."+S, 'black', pts, .0055, 3, closed=True)
        # boot laces across the vamp (boot: centre (.115, -.035, .07), radii (.08, .142, .074), p 2.6, pv 2.4)
        r = (.08, .142, .074)
        for dy in (-.07, -.048, -.026):
            pts = [Vector((.115 * x + dx, -.035 + dy, .07 + blob_top(r, 2.6, 2.4, dx, dy) + .003)) for dx in (-.03, 0, .03)]
            c.tube("Foot."+S, 'grey', pts, .0045, 3)
    c.both(legs)


def palette_from_disk():
    """The shared palette as chars.py made it. kit.palette() would write it again, and Blender saves the glowing
    lamp cell (alpha 0) as opaque black, which would switch off the Seeker's head lamp."""
    img = bpy.data.images.get("T_Characters_Palette")
    if img: return img
    img = bpy.data.images.load(K["TEX"], check_existing=True); img.name = "T_Characters_Palette"; img.alpha_mode = 'CHANNEL_PACKED'
    return img


EXTRAS = {"hider": (K["hider"], hider_extras, "Character_Hider_01"), "seeker": (K["seeker"], seeker_extras, "Character_Seeker_01")}

# Tertiary surface per model: (pattern, palette cells, strength, the pattern's average (subtracted so the cavity term
# centres on 0), height band in object space). Cells shared by different things (mustard = backpack and shoes on the
# Hider; black = boots, belt and pupils on the Seeker) are told apart by height. Roughness overrides work the same way.
SPEC = {
    "hider": {
        "layers": [("fleece", ('teal', 'cream', 'pink'), .45, .5, ANY), ("rib", ('teal_dark',), .7, .5, ANY),
                   ("twill", ('brown',), .6, .5, ANY), ("ripstop", ('mustard',), .7, .08, (.2, 9.0)),
                   ("skin", ('mustard',), .25, .5, (-9.0, .2)), ("sole", ('white',), 1.0, .5, (-9.0, .05)),
                   ("skin", ('skin',), .18, .5, ANY)],
        "rough": {}, "rough_bands": []},
    "seeker": {
        # Many small closed parts (laces, straps, zip, pockets) that Unity's LOD maker cannot thin out keep this model's
        # LOD2 near 28% of LOD0 (the Hider's is 26%); LOD0 is held lower so LOD2 stays inside the 4,300 budget.
        "budget": 15100,
        "joint_ao": False,   # elbows bend in the idle pose: baked occlusion at the elbow crease tore (see joint_falloff)
        "layers": [("ripstop", ('red',), .5, .08, ANY),                     # technical nylon jacket
                   ("rib", ('red_dark',), .6, .5, (1.2, 9.0)),               # collar
                   ("teeth", ('red_dark',), .8, .5, (-9.0, 1.2)),            # zip
                   ("twill", ('navy',), .6, .5, ANY),                        # cargo trousers
                   ("pebble", ('black',), .35, .5, (-9.0, .25)),             # leather boots
                   ("webbing", ('black',), .5, .5, (.25, 1.3)),              # belt, knee pad straps
                   ("sole", ('grey',), 1.0, .5, (-9.0, .05)),                # boot soles
                   ("pebble", ('grey',), .35, .5, (.3, .55)),                # knee pads
                   ("ripstop", ('grey',), .5, .08, (.7, .9)),                # belt pouch
                   ("pebble", ('orange',), .3, .5, ANY),                     # leather gloves
                   ("strands", ('hair',), .35, .5, ANY),
                   ("skin", ('skin',), .18, .5, ANY)],
        "rough": {'red': .86, 'orange': .82, 'mustard': .3, 'cream': .45, 'grey': .4},                  # metal buckle and badge, reflective tape, torch housing
        "rough_bands": [(('red_dark',), (1.2, 9.0), .86), (('black',), (-9.0, .25), .8), (('black',), (.25, 1.3), .85), (('black',), (1.6, 9.0), .85),
                        (('grey',), (-9.0, .3), .8), (('grey',), (.3, .9), .7)]},
}


# ---- bake ---------------------------------------------------------------------------------------------------------
def node(nt, kind, loc, **inputs):
    n = nt.nodes.new(kind); n.location = loc
    for k, v in inputs.items(): n.inputs[k].default_value = v
    return n


def surf_is(nt, attr, names, x, y):
    """1 where the face's palette cell is one of names."""
    out = None
    for i, name in enumerate(names):
        cmp = nt.nodes.new('ShaderNodeMath'); cmp.operation = 'COMPARE'; cmp.location = (x, y - 60*i)
        nt.links.new(attr.outputs['Fac'], cmp.inputs[0]); cmp.inputs[1].default_value = KEYS.index(name); cmp.inputs[2].default_value = .25
        if out is None: out = cmp
        else:
            add = nt.nodes.new('ShaderNodeMath'); add.operation = 'MAXIMUM'; nt.links.new(out.outputs[0], add.inputs[0]); nt.links.new(cmp.outputs[0], add.inputs[1]); out = add
    return out


def bake_material(target_image, spec):
    m = bpy.data.materials.new("M_Bake"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); L = nt.links
    out = node(nt, 'ShaderNodeOutputMaterial', (1400, 0)); bsdf = node(nt, 'ShaderNodeBsdfDiffuse', (1200, 0))
    attr = nt.nodes.new('ShaderNodeAttribute'); attr.attribute_type = 'GEOMETRY'; attr.attribute_name = "surf"; attr.location = (-900, 0)
    coord = nt.nodes.new('ShaderNodeTexCoord'); coord.location = (-900, 400)

    def tex(kind, y, **kw):
        t = nt.nodes.new(kind); t.location = (-500, y)
        for k, v in kw.items(): setattr(t, k, v)
        L.new(coord.outputs['Object'], t.inputs['Vector']); return t
    sep = nt.nodes.new('ShaderNodeSeparateXYZ'); sep.location = (-500, -800); L.new(coord.outputs['Object'], sep.inputs[0])

    def band(lo, hi):   # 1 where the object-space height is between lo and hi
        a = nt.nodes.new('ShaderNodeMath'); a.operation = 'GREATER_THAN'; L.new(sep.outputs['Z'], a.inputs[0]); a.inputs[1].default_value = lo
        b = nt.nodes.new('ShaderNodeMath'); b.operation = 'LESS_THAN'; L.new(sep.outputs['Z'], b.inputs[0]); b.inputs[1].default_value = hi
        m = nt.nodes.new('ShaderNodeMath'); m.operation = 'MULTIPLY'; L.new(a.outputs[0], m.inputs[0]); L.new(b.outputs[0], m.inputs[1]); return m

    def wave(direction, scale, profile='SIN', distortion=0.0, y=0):
        t = tex('ShaderNodeTexWave', y, wave_type='BANDS', bands_direction=direction, wave_profile=profile)
        t.inputs['Scale'].default_value = scale; t.inputs['Distortion'].default_value = distortion; return t.outputs['Fac']

    def noise(scale, detail, y=0):
        t = tex('ShaderNodeTexNoise', y); t.inputs['Scale'].default_value = scale; t.inputs['Detail'].default_value = detail; return t.outputs['Fac']

    def ripstop():   # thin raised lines where either saw wraps
        mx = nt.nodes.new('ShaderNodeMath'); mx.operation = 'MAXIMUM'
        for i, d in enumerate(('X', 'Z')):
            p = nt.nodes.new('ShaderNodeMath'); p.operation = 'POWER'; p.inputs[1].default_value = 12; L.new(wave(d, 40, 'SAW'), p.inputs[0]); L.new(p.outputs[0], mx.inputs[i])
        return mx.outputs[0]
    patterns = {
        "fleece": lambda: noise(190, 3), "rib": lambda: wave('Z', 34), "twill": lambda: wave('DIAGONAL', 100),
        "ripstop": ripstop, "sole": lambda: wave('Z', 30), "skin": lambda: noise(300, 2),
        "pebble": lambda: noise(160, 1),                   # leather grain, about 6 mm
        "webbing": lambda: wave('Z', 160),                 # woven strap ribs, 6 mm
        "teeth": lambda: wave('Z', 260),                   # zip teeth, 4 mm
        "strands": lambda: wave('X', 70, distortion=6.0),  # wavy hair strands
    }
    made = {}
    height = None
    for i, (pname, names, k, centre, (lo, hi)) in enumerate(spec["layers"]):
        if pname not in made: made[pname] = patterns[pname]()
        h = made[pname]
        mask = surf_is(nt, attr, names, -200, 900 - 160*i)
        if (lo, hi) != ANY:
            mm = nt.nodes.new('ShaderNodeMath'); mm.operation = 'MULTIPLY'; L.new(mask.outputs[0], mm.inputs[0]); L.new(band(lo, hi).outputs[0], mm.inputs[1]); mask = mm
        mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.location = (200, 600 - 120*i)
        sub = nt.nodes.new('ShaderNodeMath'); sub.operation = 'SUBTRACT'; sub.inputs[1].default_value = centre; L.new(h, sub.inputs[0])
        L.new(sub.outputs[0], mul.inputs[0]); L.new(mask.outputs[0], mul.inputs[1])
        sc = nt.nodes.new('ShaderNodeMath'); sc.operation = 'MULTIPLY'; sc.inputs[1].default_value = k; L.new(mul.outputs[0], sc.inputs[0])
        if height is None: height = sc
        else:
            a = nt.nodes.new('ShaderNodeMath'); a.operation = 'ADD'; L.new(height.outputs[0], a.inputs[0]); L.new(sc.outputs[0], a.inputs[1]); height = a
    bump = node(nt, 'ShaderNodeBump', (900, 0), Strength=1.0, Distance=.004)
    L.new(height.outputs[0], bump.inputs['Height']); L.new(bump.outputs['Normal'], bsdf.inputs['Normal']); L.new(bsdf.outputs[0], out.inputs['Surface'])

    # mask: emission of (AO, curvature, roughness), used by the EMIT bake
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.location = (600, -500); ao.samples = 16; ao.inputs['Distance'].default_value = .05
    curv = nt.nodes.new('ShaderNodeAttribute'); curv.attribute_type = 'GEOMETRY'; curv.attribute_name = "curv"; curv.location = (600, -700)
    rough = None
    for name, v in dict(ROUGH, **spec["rough"]).items():
        is_ = surf_is(nt, attr, (name,), 300, -900)
        mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = v; L.new(is_.outputs[0], mul.inputs[0])
        if rough is None: rough = mul
        else:
            a = nt.nodes.new('ShaderNodeMath'); a.operation = 'ADD'; L.new(rough.outputs[0], a.inputs[0]); L.new(mul.outputs[0], a.inputs[1]); rough = a
    for names, (lo, hi), v in spec["rough_bands"]:   # rough = rough * (1 - m) + v * m
        sel = nt.nodes.new('ShaderNodeMath'); sel.operation = 'MULTIPLY'; L.new(surf_is(nt, attr, names, 300, -1100).outputs[0], sel.inputs[0]); L.new(band(lo, hi).outputs[0], sel.inputs[1])
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; L.new(sel.outputs[0], inv.inputs[1])
        rest = nt.nodes.new('ShaderNodeMath'); rest.operation = 'MULTIPLY'; L.new(rough.outputs[0], rest.inputs[0]); L.new(inv.outputs[0], rest.inputs[1])
        mix = nt.nodes.new('ShaderNodeMath'); mix.operation = 'MULTIPLY_ADD'; L.new(sel.outputs[0], mix.inputs[0]); mix.inputs[1].default_value = v; L.new(rest.outputs[0], mix.inputs[2]); rough = mix
    comb = nt.nodes.new('ShaderNodeCombineColor'); comb.location = (900, -600)
    # curvature: the large forms (vertex curvature) plus the fabric pattern as fine cavity, so ribs and weave read as
    # tone in light and shade, where a toon ramp hides most of what a normal map does
    cav = nt.nodes.new('ShaderNodeMath'); cav.operation = 'MULTIPLY_ADD'; cav.use_clamp = True
    L.new(height.outputs[0], cav.inputs[0]); cav.inputs[1].default_value = CAVITY; L.new(curv.outputs['Fac'], cav.inputs[2])
    # AO floor: texels buried inside an overlapping part bake black, and bleed into torn dark lines where rigid parts meet
    aof = nt.nodes.new('ShaderNodeMath'); aof.operation = 'MAXIMUM'; aof.inputs[1].default_value = AO_FLOOR; L.new(ao.outputs['AO'], aof.inputs[0])
    if not spec.get("joint_ao", True):
        jnt = nt.nodes.new('ShaderNodeAttribute'); jnt.attribute_type = 'GEOMETRY'; jnt.attribute_name = "jnt"; jnt.location = (600, -900)
        clear = nt.nodes.new('ShaderNodeMath'); clear.operation = 'MAXIMUM'; L.new(aof.outputs[0], clear.inputs[0]); L.new(jnt.outputs['Fac'], clear.inputs[1]); aof = clear
    L.new(aof.outputs[0], comb.inputs[0]); L.new(cav.outputs[0], comb.inputs[1]); L.new(rough.outputs[0], comb.inputs[2])
    emit = node(nt, 'ShaderNodeEmission', (1200, -600)); L.new(comb.outputs[0], emit.inputs['Color'])
    img = nt.nodes.new('ShaderNodeTexImage'); img.location = (1200, 400); img.image = target_image; nt.nodes.active = img
    return m, emit, bsdf, out


def unwrap_detail(ob):
    me = ob.data; uv = me.uv_layers.new(name="Detail"); me.uv_layers.active = uv
    with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
        bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=.004, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
        bpy.ops.uv.pack_islands(margin=.004, rotate=True)
        bpy.ops.object.mode_set(mode='OBJECT')
    # Detail goes first in the file: Unity builds its MikkTSpace tangents from the first UV map, the same way Cycles
    # bakes the normal map, so the two match exactly. ToonModelImport swaps the maps back (palette first) on import.
    pal = [0.0] * (2 * len(me.loops)); me.uv_layers["UVMap"].data.foreach_get("uv", pal)
    me.uv_layers.remove(me.uv_layers["UVMap"])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", pal)
    me.uv_layers.active = me.uv_layers["Detail"]
    return me.uv_layers["Detail"]


def weighted_normals(ob):
    mod = ob.modifiers.new("Weighted", 'WEIGHTED_NORMAL'); mod.keep_sharp = True; mod.mode = 'FACE_AREA'; mod.weight = 50
    with bpy.context.temp_override(active_object=ob, object=ob):
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_move_to_index(modifier="Weighted", index=0)
        bpy.ops.object.modifier_apply(modifier="Weighted")


def bake(ob, short, spec):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 96
    sc.render.bake.margin = 12; sc.render.bake.use_clear = True
    tex_dir = os.path.join(PROJ, "Assets", "HideSeek", "Art", "Textures")
    normal = bpy.data.images.new(f"T_{short}_Normal", TEX_SIZE, TEX_SIZE, alpha=False, float_buffer=False); normal.colorspace_settings.name = 'Non-Color'
    mask = bpy.data.images.new(f"T_{short}_Mask", TEX_SIZE, TEX_SIZE, alpha=False, float_buffer=False); mask.colorspace_settings.name = 'Non-Color'
    keep = list(ob.data.materials); arm_mods = [m for m in ob.modifiers if m.type == 'ARMATURE']
    for m in arm_mods: m.show_render = False
    mat, emit, bsdf, out = bake_material(normal, spec); ob.data.materials.clear(); ob.data.materials.append(mat)
    for p in ob.data.polygons: p.material_index = 0
    with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob]):
        bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', uv_layer="Detail", margin=12)
        nt = mat.node_tree; nt.nodes.active.image = mask; nt.links.new(emit.outputs[0], out.inputs['Surface'])
        bpy.ops.object.bake(type='EMIT', uv_layer="Detail", margin=12)
    for img in (normal, mask):
        img.filepath_raw = os.path.join(tex_dir, img.name + ".png"); img.file_format = 'PNG'; img.save()
        print("Baked", img.filepath_raw)
    ob.data.materials.clear()
    for m in keep: ob.data.materials.append(m)
    for m in arm_mods: m.show_render = True
    bpy.data.materials.remove(mat)


def report(ob):
    me = ob.data; tris = sum(len(p.vertices) - 2 for p in me.polygons); ngons = sum(1 for p in me.polygons if len(p.vertices) > 4)
    bm = bmesh.new(); bm.from_mesh(me); nm = sum(1 for e in bm.edges if not e.is_manifold); bm.free()
    print(f"HD {ob.name}: verts {len(me.vertices)}, tris {tris}, ngons {ngons}, non-manifold edges {nm}, uv {[u.name for u in me.uv_layers]}")


def main(which, report_only=False):
    build, extras, name = EXTRAS[which]
    K["Char"] = HDChar; HDChar.extras_fn = staticmethod(extras)
    K["palette"] = palette_from_disk
    global EDGE
    for step in range(40):
        K["clean"](); arm, ob = build()
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if tris <= SPEC[which].get("budget", BUDGET): break
        print(f"HD over budget at EDGE {EDGE:.4f}: {tris} triangles"); EDGE *= 1.025
    print(f"HD EDGE {EDGE:.4f}")
    ob.name = ob.data.name = name; arm.name = arm.data.name = name.replace("Character", "Rig")      # the art pipeline rules' names
    for v in ob.data.vertices: v.co.z = max(v.co.z, 0.0)      # soles rest exactly on the ground
    if report_only: report(ob); return
    weighted_normals(ob); unwrap_detail(ob); ob.data.uv_layers.active = ob.data.uv_layers["UVMap"]
    report(ob)
    ob.data.uv_layers.active = ob.data.uv_layers["Detail"]; bake(ob, name.split("_")[1], SPEC[which]); ob.data.uv_layers.active = ob.data.uv_layers["UVMap"]
    ob.data.uv_layers["UVMap"].active_render = True
    blend = os.path.join(PROJ, "ArtSource", "Characters", name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend)
    exp = {"__name__": "export"}; exec(compile(open(os.path.join(HERE, "export_to_unity.py"), encoding="utf-8").read(), "export_to_unity.py", "exec"), exp)
    exp["export_to_unity"]()
    # preview render, same studio as the first pass, kept out of the export
    sc = bpy.context.scene; cam = K["studio"](); sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'CYCLES'
    prev = os.path.join(PROJ, "ArtSource", "Previews")
    for yaw, tag in ((20, ""), (160, "_Back")):
        K["shoot"](cam, os.path.join(prev, f"{name}_HD{tag}.png"), yaw)
    bpy.ops.wm.save_as_mainfile(filepath=blend)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["hider"]
    main(argv[0], "--report" in argv)
