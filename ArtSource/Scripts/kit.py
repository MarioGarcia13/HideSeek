import bpy, bmesh, math, os
from mathutils import Vector, Matrix
PROJ = r"E:\Unity Projects\My project"
SRC, ART = PROJ + r"\ArtSource", PROJ + r"\Assets\HideSeek\Art"
TEX = ART + r"\Textures\T_Characters_Palette.png"

PAL = {  # sRGB, one cell each in a 4x4 texture shared by both characters
 'skin': 'E8B08A', 'teal': '2F9E9A', 'teal_dark': '1F6F70', 'cream': 'F3E7CF',
 'mustard': 'E9B23C', 'brown': '6B4A36', 'black': '1E1E24', 'white': 'FAFAF7',
 'red': 'C93A32', 'red_dark': '8E2428', 'navy': '2B3350', 'orange': 'F08A2C',
 'grey': '6F7680', 'lamp': 'FFF3A0', 'hair': '3A2420', 'pink': 'D97F73'}
KEYS = list(PAL)
GLOW = {'lamp': 1.0}  # cells that glow in the toon shader: stored as alpha = 1 - glow
def uv_of(c):
    i = KEYS.index(c); return ((i % 4 + .5) / 4, (i // 4 + .5) / 4)

def palette():
    img = bpy.data.images.get("T_Characters_Palette")
    if img: return img
    n = 64; img = bpy.data.images.new("T_Characters_Palette", n, n); px = []
    for y in range(n):
        for x in range(n):
            h = PAL[KEYS[(y // 16) * 4 + x // 16]]; px += [int(h[k:k+2], 16) / 255 for k in (0, 2, 4)] + [1.0 - GLOW.get(KEYS[(y // 16) * 4 + x // 16], 0.0)]
    img.pixels = px; img.filepath_raw = TEX; img.file_format = 'PNG'; img.save()
    return img

def material():
    m = bpy.data.materials.get("Palette_Character_A")
    if m: return m
    m = bpy.data.materials.new("Palette_Character_A"); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .75
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = palette(); t.interpolation = 'Closest'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    return m

class Char:
    """Collects low-poly parts, each tied to one bone, into a single mesh."""
    def __init__(s, name):
        s.name = name; s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.groups = {}
    def _add(s, verts, faces, bone, color):
        vs = [s.bm.verts.new(v) for v in verts]; u = uv_of(color)
        for f in faces:
            for l in s.bm.faces.new([vs[i] for i in f]).loops: l[s.uv].uv = u
        s.groups.setdefault(bone, []).extend(vs); return vs
    def loft(s, bone, color, M, rings, n=10, p=2.0):
        """rings: (along, rx, ry[, ox, oy]) ; M maps local (x, y, along) to the character"""
        V, F = [], []
        for r in rings:
            t, rx, ry = r[:3]; ox, oy = r[3:] if len(r) > 3 else (0, 0)
            for k in range(n):
                a = 2 * math.pi * (k + .5) / n; c, d = math.cos(a), math.sin(a)
                V.append(M @ Vector((ox + rx * math.copysign(abs(c) ** (2 / p), c), oy + ry * math.copysign(abs(d) ** (2 / p), d), t)))
        m = len(rings)
        for i in range(m - 1):
            for k in range(n):
                q = (k + 1) % n; F.append((i*n+k, i*n+q, (i+1)*n+q, (i+1)*n+k))
        F.append(tuple(range(n - 1, -1, -1))); F.append(tuple((m-1)*n + k for k in range(n)))
        return s._add(V, F, bone, color)
    def blob(s, bone, color, c, r, n=10, m=7, p=2.0, pv=2.0, rot=None):
        rings = []
        for i in range(m):
            a = math.pi * (i + .5) / m; k = math.sin(a) ** (2 / pv); z = -math.cos(a)
            rings.append((math.copysign(abs(z) ** (2 / pv), z) * r[2], r[0] * k, r[1] * k))
        M = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix())
        return s.loft(bone, color, M, rings, n, p)
    def limb(s, bone, color, a, b, r0, r1, n=8, cap=.5, flat=1.0):
        a, b = Vector(a), Vector(b); z = (b - a).normalized(); L = (b - a).length
        x = (Vector((0, 0, 1)) if abs(z.y) > .9 else Vector((0, 1, 0))).cross(z).normalized(); y = z.cross(x)
        M = Matrix.Translation(a) @ Matrix((x, y, z)).transposed().to_4x4()
        R = [(-r0*cap, r0*.6, r0*.6*flat), (0, r0, r0*flat), (L, r1, r1*flat), (L + r1*cap, r1*.6, r1*.6*flat)]
        return s.loft(bone, color, M, R, n)
    def box(s, bone, color, c, size, bevel=.01, rot=None, taper=1.0):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts:
            k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x*size[0]*k, v.co.y*size[1]*k, v.co.z*size[2]))
        bmesh.ops.bevel(t, geom=t.edges[:], offset=bevel, segments=1, affect='EDGES')
        t.verts.index_update(); M = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix())
        s._add([M @ v.co for v in t.verts], [[v.index for v in f.verts] for f in t.faces], bone, color); t.free()
    def ring(s, bone, color, c, rx, rz, w, depth, n=14, plane='xz', tilt=0.0):
        """flat-ish band around an ellipse; plane 'xz' faces forward, 'xy' wraps around"""
        V, F = [], []
        for k in range(n):
            a = 2*math.pi*(k+.5)/n; ca, sa = math.cos(a), math.sin(a)
            for (o, d) in ((-w, -depth), (w, -depth), (w, depth), (-w, depth)):
                q = Vector(((rx+o)*ca, d, (rz+o)*sa)) if plane == 'xz' else Vector(((rx+o)*ca, (rz+o)*sa, d))
                V.append(Vector(c) + Matrix.Rotation(tilt, 3, 'X') @ q)
        for k in range(n):
            q = (k+1) % n
            for j in range(4): F.append((k*4+j, k*4+(j+1) % 4, q*4+(j+1) % 4, q*4+j))
        s._add(V, F, bone, color)
    def both(s, fn):
        for side, sx in (('L', 1), ('R', -1)): fn(side, sx)
    def finish(s):
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:]); s.bm.verts.index_update()
        idx = {b: [v.index for v in vs] for b, vs in s.groups.items()}
        me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free(); me.materials.append(material())
        ob = bpy.data.objects.new(s.name + "_Mesh", me)
        col = bpy.data.collections.new(s.name); bpy.context.scene.collection.children.link(col); col.objects.link(ob)
        arm = armature(s.name, col)
        for b, ids in idx.items():
            assert b in arm.data.bones, b
            ob.vertex_groups.new(name=b).add(ids, 1.0, 'REPLACE')
        ob.parent = arm; mod = ob.modifiers.new("Armature", 'ARMATURE'); mod.object = arm
        return arm, ob

# joints, metres. Front is -Y. Arms rest in an A-pose.
D = Vector((math.sin(math.radians(38)), 0, -math.cos(math.radians(38))))
SH = Vector((.225, 0, 1.17)); EL = SH + D * .25; WR = EL + D * .23 + Vector((0, -.015, 0)); HA = WR + D * .13
HIP, KN, AN, TOE = Vector((.105, 0, .74)), Vector((.11, -.012, .42)), Vector((.112, .01, .11)), Vector((.115, -.15, .03))
def sd(v, sx): return Vector((v.x * sx, v.y, v.z))

def armature(name, col):
    ad = bpy.data.armatures.new(name + "_Rig"); arm = bpy.data.objects.new(name, ad); col.objects.link(arm)
    vl = bpy.context.view_layer; vl.update(); [o.select_set(False) for o in vl.objects if o]; vl.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); E = ad.edit_bones
    def b(n, h, t, par=None, con=False):
        e = E.new(n); e.head, e.tail = h, t
        if par: e.parent = E[par]; e.use_connect = con
    b("Hips", (0, 0, .74), (0, 0, .86)); b("Spine", (0, 0, .86), (0, 0, 1.02), "Hips", True); b("Chest", (0, 0, 1.02), (0, 0, 1.22), "Spine", True)
    b("Neck", (0, 0, 1.22), (0, 0, 1.31), "Chest", True); b("Head", (0, 0, 1.31), (0, 0, 1.8), "Neck", True)
    for S, x in (("L", 1), ("R", -1)):
        b("Shoulder."+S, (.04*x, 0, 1.18), sd(SH, x), "Chest"); b("UpperArm."+S, sd(SH, x), sd(EL, x), "Shoulder."+S, True)
        b("LowerArm."+S, sd(EL, x), sd(WR, x), "UpperArm."+S, True); b("Hand."+S, sd(WR, x), sd(HA, x), "LowerArm."+S, True)
        b("UpperLeg."+S, sd(HIP, x), sd(KN, x), "Hips"); b("LowerLeg."+S, sd(KN, x), sd(AN, x), "UpperLeg."+S, True); b("Foot."+S, sd(AN, x), sd(TOE, x), "LowerLeg."+S, True)
    bpy.ops.object.mode_set(mode='OBJECT'); ad.display_type = 'STICK'; arm.show_in_front = True
    return arm

def clean():
    if bpy.context.object and bpy.context.object.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for c in list(bpy.data.collections): bpy.data.collections.remove(c)
    bpy.data.orphans_purge(do_recursive=True)

def hand(c, color, side, x, k=1.0):
    d = sd(D, x); w = sd(WR, x); rot = Vector((0, 0, 1)).rotation_difference(d).to_matrix()
    c.blob("Hand."+side, color, w + d*.065*k, (.042*k, .062*k, .075*k), 8, 5, 2.6, 2.6, rot)
    c.limb("Hand."+side, color, w + d*.03 + Vector((-.005*x, -.045*k, 0)), w + d*.075*k + Vector((-.012*x, -.085*k, 0)), .023*k, .02*k, 6)

def studio(ortho=2.3):
    col = bpy.data.collections.new("_Preview"); sc = bpy.context.scene; sc.collection.children.link(col)
    def lamp(n, loc, e, size, color):
        l = bpy.data.lights.new(n, 'AREA'); l.energy, l.size, l.color = e, size, color
        o = bpy.data.objects.new(n, l); o.location = loc; o.rotation_euler = (Vector((0, 0, .9)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); col.objects.link(o)
    lamp("Key", (-2.2, -3, 3.2), 170, 1.6, (1, .95, .88)); lamp("Fill", (3, -2.2, 1.6), 60, 2.5, (.8, .88, 1)); lamp("Rim", (1.5, 3, 3), 130, 1.5, (1, 1, 1))
    me = bpy.data.meshes.new("PreviewFloor"); me.from_pydata([(-6,-6,0),(6,-6,0),(6,6,0),(-6,6,0)], [], [(0,1,2,3)])
    fm = bpy.data.materials.new("M_PreviewFloor"); fm.use_nodes = True
    next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.42, .45, .5, 1)
    me.materials.append(fm); col.objects.link(bpy.data.objects.new("PreviewFloor", me))
    w = sc.world or bpy.data.worlds.new("World"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.42, .45, .5, 1); bg.inputs[1].default_value = .55
    cd = bpy.data.cameras.new("PreviewCam"); cam = bpy.data.objects.new("PreviewCam", cd); col.objects.link(cam); cd.lens = 70; sc.camera = cam
    sc.view_settings.view_transform = 'Standard'
    return cam

def shoot(cam, path, yaw, size=(620, 820), dist=5.2, z=.9, up=.45, look=(0, 0)):
    sc = bpy.context.scene; a = math.radians(yaw); t = Vector((look[0], look[1], z))
    cam.location = t + Vector((math.sin(a) * dist, -math.cos(a) * dist, up)); cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = size; sc.render.resolution_percentage = 100; sc.render.image_settings.file_format = 'PNG'
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
