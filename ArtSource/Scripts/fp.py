# First-person arm clips. The game puts the camera at height 1.42 of this rig, so hands around 1.2 sit low in view.
def hand_to(r, S, pos, hand=(0, -1, .15), elbow=(.5, .25, -1)):
    x = 1 if S == "L" else -1; H = r.base("UpperArm." + S).translation
    a, b = r.B["UpperArm." + S].length, r.B["LowerArm." + S].length; T = V((pos[0] * x, pos[1], pos[2])); d = T - H; L = min(d.length, (a + b) * .995); u = d.normalized()
    k = (a*a - b*b + L*L) / (2*L); h = math.sqrt(max(0, a*a - k*k)); p = V((elbow[0] * x, elbow[1], elbow[2])); p = (p - u * p.dot(u)).normalized()
    E = H + u * k + p * h; r.aim("UpperArm." + S, E - H); r.aim("LowerArm." + S, H + u * L - E); r.aim("Hand." + S, (hand[0] * x, hand[1], hand[2]))
REST = (.165, -.33, 1.235)
def off(p, dx=0, dy=0, dz=0): return (p[0] + dx, p[1] + dy, p[2] + dz)
def fp_idle(r, t):
    b = math.sin(TAU * t); r.begin()
    for S in "LR": hand_to(r, S, off(REST, 0, 0, .006 * b))
def fp_walk(r, t):
    r.begin()
    for S, p in (("L", 0), ("R", .5)):
        c = math.cos(TAU * (t + p)); hand_to(r, S, off(REST, 0, -.035 * c, .012 * math.cos(2 * TAU * t) + .012 * c))
def fp_run(r, t):
    r.begin()
    for S, p in (("L", 0), ("R", .5)):
        c = math.cos(TAU * (t + p)); hand_to(r, S, off(REST, -.02 - .015 * c, .01 - .085 * c, .01 + .05 * c + .012 * math.cos(2 * TAU * t)), (-.15, -1, .5))
def fp_air(r, t):
    b = math.sin(TAU * t); r.begin()
    for S in "LR": hand_to(r, S, off(REST, .07, -.01, .06 + .008 * b), (.35, -1, .35))
def fp_catch(r, t):
    r.begin(); w = keys(t, (0, 0), (.2, 1), (.42, 0), (1, 0)); g = keys(t, (0, 0), (.2, 0), (.42, 1), (.6, 1), (1, 0))
    hand_to(r, "R", off(REST, .05 * w - .13 * g, .10 * w - .10 * g, .07 * w + .07 * g), (-.25 * g, -1, .15 + .6 * w))
    hand_to(r, "L", off(REST, .02 * g, .05 * g, -.04 * g))
def fp_use(r, t):
    r.begin(); g = keys(t, (0, 0), (.4, 1), (.55, 1), (1, 0))
    hand_to(r, "R", off(REST, -.06 * g, -.10 * g, .05 * g), (-.1 * g, -1, .15 + .35 * g)); hand_to(r, "L", REST)
CLIPS.update({"FP_Idle": (fp_idle, 72), "FP_Walk": (fp_walk, 15), "FP_Run": (fp_run, 12), "FP_Air": (fp_air, 30), "FP_Catch": (fp_catch, 16), "FP_Use": (fp_use, 12)})
