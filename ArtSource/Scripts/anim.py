import bpy, math
from mathutils import Vector, Matrix, Quaternion
V = Vector
def rx(d): return Matrix.Rotation(math.radians(d), 4, 'X')
def ry(d): return Matrix.Rotation(math.radians(d), 4, 'Y')
def rz(d): return Matrix.Rotation(math.radians(d), 4, 'Z')
def lerp(a, b, t): return a + (b - a) * t
def ease(t): return t * t * (3 - 2 * t)
def keys(t, *ks):
    """smooth interpolation through (time, value) pairs"""
    for (t0, a), (t1, b) in zip(ks, ks[1:]):
        if t <= t1: return lerp(a, b, ease(max(0, (t - t0) / (t1 - t0))))
    return ks[-1][1]

class Rig:
    def __init__(s, arm):
        s.arm = arm; s.B = arm.data.bones; s.rest = {b.name: b.matrix_local.copy() for b in s.B}; s.order = [b.name for b in s.B]; s.last = {}
        s.l1 = s.B["UpperLeg.L"].length; s.l2 = s.B["LowerLeg.L"].length
    def begin(s, pos=(0, 0, 0), rot=Matrix()):
        s.M = {}; r = s.rest["Hips"]; h = r.translation + V(pos)
        s.M["Hips"] = Matrix.Translation(h) @ rot @ Matrix.Translation(-r.translation) @ r
        s.extra = {}
    def base(s, n):
        p = s.B[n].parent.name; s.get(p); return s.M[p] @ s.rest[p].inverted() @ s.rest[n]
    def get(s, n):
        if n not in s.M: s.M[n] = s.base(n)
        return s.M[n]
    def turn(s, n, rot):
        """rotate about character axes on top of what the parent does"""
        b = s.base(n); h = b.translation; s.M[n] = Matrix.Translation(h) @ rot @ Matrix.Translation(-h) @ b
    def face(s, n, rot):
        """absolute orientation: rest pose turned by rot"""
        s.M[n] = Matrix.Translation(s.base(n).translation) @ (rot @ s.rest[n]).to_3x3().to_4x4()
    def aim(s, n, d):
        h = s.base(n).translation; r3 = s.rest[n].to_3x3(); q = r3.col[1].rotation_difference(V(d).normalized())
        s.M[n] = Matrix.Translation(h) @ (q.to_matrix() @ r3).to_4x4()
    def leg(s, S, yc, pitch, lift=0.0, spread=.0):
        """foot centre yc metres from the middle (front is negative), pitch = heel up, lift = height above ground"""
        x = 1 if S == "L" else -1; a = math.radians(pitch); py = -.11 if pitch > 0 else .07
        off = Matrix.Rotation(a, 3, 'X') @ V((0, -py, .11))
        ank = V((x * (.112 + spread), yc + .01 + py, lift)) + off
        H = s.base("UpperLeg." + S).translation; d = ank - H; L = min(d.length, (s.l1 + s.l2) * .998); u = d.normalized()
        k = (s.l1**2 - s.l2**2 + L*L) / (2*L); h = math.sqrt(max(0, s.l1**2 - k*k)); f = V((x * .12, -1, 0)); f = (f - u * f.dot(u)).normalized()
        knee = H + u * k + f * h
        s.aim("UpperLeg." + S, knee - H); s.aim("LowerLeg." + S, H + u * L - knee); s.face("Foot." + S, rx(pitch))
        s.reach = max(getattr(s, 'reach', 0), d.length / (s.l1 + s.l2))
    def arm_(s, S, up, fore):
        x = 1 if S == "L" else -1; T = s.get("Chest").to_3x3() @ s.rest["Chest"].to_3x3().inverted()
        s.aim("UpperArm." + S, T @ V((up[0] * x, up[1], up[2]))); s.aim("LowerArm." + S, T @ V((fore[0] * x, fore[1], fore[2])))
    def key(s, f):
        for n in s.order:
            m = s.get(n); p = s.B[n].parent
            b = (s.rest[n].inverted() @ m) if p is None else (s.M[p.name] @ s.rest[p.name].inverted() @ s.rest[n]).inverted() @ m
            pb = s.arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'; q = b.to_quaternion()
            if n in s.last and s.last[n].dot(q) < 0: q.negate()
            s.last[n] = q.copy(); pb.rotation_quaternion = q; pb.keyframe_insert("rotation_quaternion", frame=f)
            if n == "Hips": pb.location = b.translation; pb.keyframe_insert("location", frame=f)

TAU = 2 * math.pi
def sw(a): return math.sin(math.radians(a))
def swing_arm(a, bend, out=.22):
    """a = forward angle of the upper arm, bend = extra angle at the elbow"""
    r, q = math.radians(a), math.radians(a + bend); return (out, -math.sin(r), -math.cos(r)), (out * .3 - .1 * (bend > 45), -math.sin(q), -math.cos(q))

def idle(r, t):
    b = math.sin(TAU * t); r.begin((0, 0, -.018 + .006 * b), rx(0)); r.turn("Spine", rx(2 + .8 * b)); r.turn("Chest", rx(-1 + 1.2 * b))
    r.turn("Head", rz(7 * math.sin(TAU * t)) @ rx(-1 - b)); r.leg("L", -.015, 0, spread=.02); r.leg("R", .02, 0, spread=.02)
    for S in "LR": r.arm_(S, *swing_arm(3 + 1.5 * b, 14, .20))

def gait(r, t, reach, duty, lift, hip, bob, lean, armf, armb, bend, heel, toe=-14, kick=.0, spread=-.02, roll=3, yaw=8):
    c = math.cos(TAU * t); r.begin((.012 * math.sin(TAU * t), 0, hip - bob * math.cos(2 * TAU * (t - duty / 2))), rz(-yaw * c) @ rx(lean * .6) @ ry(roll * math.sin(TAU * t)))
    r.turn("Spine", rz(yaw * c) @ rx(lean * .25)); r.turn("Chest", rz(yaw * .9 * c) @ rx(lean * .15)); r.face("Head", rx(lean * .15))
    for S, p in (("L", t), ("R", t + .5)):
        p %= 1
        if p < duty:
            u = p / duty; y = lerp(-reach / 2, reach / 2, u); a = keys(u, (0, toe), (.22, 0), (.5, 0), (1, heel)); r.leg(S, y, a, 0, spread)
        else:
            u = (p - duty) / (1 - duty); y = lerp(reach / 2, -reach / 2, ease(u)) + kick * math.sin(math.pi * u) * (1 - u); a = keys(u, (0, heel), (.35, heel + 22), (.8, toe * .5), (1, toe)); r.leg(S, y, a, lift * math.sin(math.pi * min(1, u * 1.08)) ** 1.2 if u < .925 else 0, spread)
        s = math.cos(TAU * p)          # arm opposite to its own leg
        r.arm_(S, *swing_arm(lerp(armf, -armb, (s + 1) / 2), bend + 10 * (1 - s) / 2))
def walk(r, t): gait(r, t, .60, .56, .09, -.045, .016, 5, 34, 26, 24, 34)
def run(r, t): gait(r, t, .70, .30, .20, -.055, -.035, 15, 62, 58, 78, 40, -10, .16, -.03, 4, 13)

def crouch_top(r, lean, t, b):
    r.turn("Spine", rx(lean * .3)); r.turn("Chest", rx(lean * .2 + b)); r.face("Head", rz(9 * math.sin(TAU * t)) @ rx(2))
    for S in "LR": r.arm_(S, (.30, -.45, -.85), (-.15, -1, .25 + .03 * b))
def crouch_idle(r, t):
    b = math.sin(TAU * t); r.begin((0, .06, -.365 + .006 * b), rx(20)); r.leg("L", -.10, 0, spread=.05); r.leg("R", .13, 26, spread=.04); crouch_top(r, 16, t, b)
def crouch_walk(r, t):
    r.begin((.02 * math.sin(TAU * t), .05, -.35 - .012 * math.cos(2 * TAU * (t - .28))), rx(24) @ ry(4 * math.sin(TAU * t)))
    for S, p in (("L", t), ("R", t + .5)):
        p %= 1; d = .56
        if p < d: u = p / d; r.leg(S, lerp(-.30, .30, u), keys(u, (0, -6), (.2, 0), (.45, 0), (1, 42)), 0, .03)
        else: u = (p - d) / (1 - d); r.leg(S, lerp(.30, -.30, ease(u)), keys(u, (0, 42), (.4, 40), (1, -6)), .07 * math.sin(math.pi * u), .03)
    r.turn("Spine", rx(5)); r.turn("Chest", rx(4) @ rz(5 * math.cos(TAU * t))); r.face("Head", rx(2))
    for S, p in (("L", 0), ("R", .5)):
        k = .12 * math.cos(TAU * (t + p)); r.arm_(S, (.30, -.42 + k, -.85), (-.12, -1, .22 - k))
def air(r, t):
    b = math.sin(TAU * t); r.begin((0, 0, .0), rx(7)); r.turn("Chest", rx(-3)); r.face("Head", rx(6))
    r.leg("L", -.17, 12, .20 + .01 * b, .01); r.leg("R", .14, 42, .10 - .01 * b, .01)
    r.arm_("L", (.95, -.15, -.15 + .05 * b), (.7, -.7, .25)); r.arm_("R", (.95, -.05, -.10 - .05 * b), (.7, -.6, .35))
def catch(r, t):
    r.begin((0, 0, -.03), rx(2)); w = keys(t, (0, 0), (.24, 1), (.45, 0), (1, 0)); g = keys(t, (0, 0), (.24, 0), (.45, 1), (.62, 1), (1, 0))
    r.turn("Spine", rz(-12 * w + 10 * g) @ rx(-3 * w + 10 * g)); r.turn("Chest", rz(-16 * w + 20 * g) @ rx(6 * g)); r.face("Head", rx(2))
    r.leg("L", -.05, 0); r.leg("R", .05, 0)
    u0, f0 = swing_arm(3, 14, .20); mix = lambda a, b, c: tuple(a[i] * (1 - w - g) + b[i] * w + c[i] * g for i in range(3))
    r.arm_("R", mix(u0, (.8, .35, .25), (-.12, -1, .06)), mix(f0, (.35, -.35, 1), (-.22, -1, .10)))
    r.arm_("L", mix(u0, (.5, -.7, -.5), (.45, .55, -.75)), mix(f0, (.1, -1, .3), (.2, -.5, -.85)))

CLIPS = {  # name: (function, frames at 30 fps)
 "Idle": (idle, 72), "Walk": (walk, 15), "Run": (run, 12), "CrouchIdle": (crouch_idle, 72), "CrouchWalk": (crouch_walk, 16), "Air": (air, 30), "Catch": (catch, 16)}

def make_clips(arm):
    r = Rig(arm); arm.animation_data_create(); bpy.context.scene.render.fps = 30
    for n, (fn, N) in CLIPS.items():
        act = bpy.data.actions.new(n); act.use_fake_user = True; arm.animation_data.action = act; r.last = {}; r.reach = 0
        step = 4 if N > 40 else 1
        for f in range(0, N + 1, step): fn(r, f / N); r.key(f)
        act.use_frame_range = True; act.frame_start, act.frame_end = 0, N; print(n, N, 'leg reach', round(r.reach, 3))
    return r
