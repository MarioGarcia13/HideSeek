# Street and park props for the Spiral Park map: one set, PRP_Street.blend -> PRP_Street.fbx.
# Runs on its own, also from the command line:
#   blender -b --python ArtSource/Scripts/street.py
# It loads kit.py and the shared helpers from props.py (same palette and material as the other prop sets).
# Front is -Y, origin at the bottom centre. Fence pieces are 2 m long along X, centred. Gate leaves start at the
# hinge (origin) and run 1.16 m along +X, like the game's doors.
import math, os, runpy
import bpy
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() else r"E:\Unity Projects\My project\ArtSource\Scripts"
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())
exec(open(os.path.join(HERE, "props.py"), encoding="utf-8").read().split("import runpy")[0])
T = Matrix.Translation
_b = P.b
def _b2(s, col, x, y, z, sx, sy, sz, bev=.012, rot=None, taper=1.0): return _b(s, col, x, y, z, sx, sy, sz, max(bev, .0015), rot, taper)
P.b = _b2                              # never a zero bevel: it leaves overlapping points
FACE = R(math.pi / 2, 4, 'X')          # loft axis -> -Y: discs and plates that face the front


def disc(c, col, x, y, z, r, depth, n=12):
    """Upright disc facing -Y, front face at y."""
    c.loft("x", col, T((x, y + depth, z)) @ FACE, [(0, r, r), (depth, r, r)], n)


def street():
    # ---------------------------------------------------------------- bins, litter
    c = P("Dumpster"); c.b('green_d', 0, 0, .16, 1.9, 1.2, 1.1, .03)
    for x in (-.48, .48): c.b('black', x, .02, 1.26, .94, 1.26, .07, .02, R(-.06, 3, 'X'))
    for y in (-.61, .61): c.b('grey_d', 0, y, .95, 1.96, .06, .08)
    for x in (-.97, .97): c.b('grey_d', x, 0, .45, .06, .9, .18)
    c.b('green', 0, -.605, .3, 1.6, .02, .55); c.b('white', -.55, -.62, .55, .4, .01, .12)
    for x in (-.8, .8):
        for y in (-.45, .45): c.cyl('black', x, y, 0, .08, .16, 8)
    c.done()
    c = P("TrashCan"); c.cyl('green_d', 0, 0, 0, .28, .9, 12, .31); c.cyl('black', 0, 0, .9, .34, .08, 12, .3); c.cyl('black', 0, 0, .98, .16, .06, 10)
    for k in range(6): c.b('green', .3 * math.cos(k * 1.047), .3 * math.sin(k * 1.047), .15, .04, .04, .6, .005)
    c.done()
    c = P("RecycleBin"); c.b('blue', 0, 0, 0, .6, .6, .95, .03, None, 1.06); c.b('blue_d', 0, 0, .95, .68, .68, .07, .02); c.b('white', 0, -.322, .5, .28, .01, .28, .0); c.done()
    c = P("Litter_Can"); c.limb('x', 'red', (-.06, 0, .034), (.06, 0, .034), .034, .034, 8, .05); c.done()
    c = P("Litter_Paper"); c.ball('paper', 0, 0, .05, .06, .055, .05, 6, 4); c.ball('paper', .14, .05, .04, .045, .04, .04, 6, 4); c.b('paper', -.12, .08, 0, .2, .26, .01, .002, R(.4, 3, 'Z')); c.done()
    c = P("Litter_Bottle"); c.limb('x', 'green_l', (-.12, 0, .04), (.06, 0, .04), .04, .04, 8, .2); c.limb('x', 'green_l', (.06, 0, .04), (.13, 0, .04), .04, .016, 6, .1); c.done()
    c = P("Litter_Bag"); c.ball('white', 0, 0, .15, .2, .18, .15, 8, 5); c.ball('white', .02, 0, .3, .06, .06, .06, 6, 4); c.ball('white', -.1, .06, .28, .04, .04, .06, 5, 3); c.done()
    c = P("Litter_Cup"); c.limb('x', 'white', (-.06, 0, .045), (.06, 0, .045), .035, .045, 8, .02); c.limb('x', 'red', (.06, 0, .045), (.075, 0, .045), .048, .048, 8, .02)
    c.rod('yellow', (.075, 0, .05), (.17, .03, .06), .006, 4); c.done()
    c = P("Litter_News"); c.b('paper', 0, 0, 0, .45, .32, .012, .002, R(.1, 3, 'Z')); c.b('grey_l', .05, .03, .012, .42, .3, .008, .002, R(-.25, 3, 'Z'))
    c.b('black', -.05, -.05, .021, .2, .06, .002, 0, R(.1, 3, 'Z')); c.done()
    c = P("Litter_Pizza"); c.b('wood_l', 0, 0, 0, .42, .42, .045, .005); c.b('red', 0, 0, .045, .2, .2, .003, 0); c.done()

    # ---------------------------------------------------------------- signs and lights
    c = P("StopSign"); c.cyl('grey', 0, 0, 0, .035, 2.62, 8)
    c.loft("x", 'white', T((0, .02, 2.3)) @ FACE, [(0, .40, .40), (.03, .40, .40)], 8)
    c.loft("x", 'red', T((0, -.01, 2.3)) @ FACE, [(0, .37, .37), (.012, .37, .37)], 8); c.done()
    c = P("StreetSign"); c.cyl('grey', 0, 0, 0, .04, 3.25, 8); c.cyl('grey', 0, 0, 3.25, .055, .05, 8)
    c.b('sign_green', 0, 0, 2.78, 1.05, .03, .22, .01); c.b('sign_green', 0, 0, 3.02, .03, 1.05, .22, .01)
    for z in (2.78, 3.02): c.b('white', 0, 0, z + .01, .06, .06, .2, .0)
    c.done()
    c = P("TrafficLight"); c.cyl('grey_d', 0, 0, 0, .2, .3, 10, .14); c.cyl('grey_d', 0, 0, .3, .11, 5.3, 10, .09)
    c.rod('grey_d', (0, 0, 5.3), (5.3, 0, 5.3), .07, 8); c.rod('grey_d', (0, 0, 4.6), (1.6, 0, 5.3), .04, 6)

    def head(x, y, top, hang=True):
        c.b('black', x, y, top - 1.0, .38, .3, 1.0, .03)
        for i, z in enumerate((top - .18, top - .5, top - .82)):
            disc(c, 'lens', x, y - .15, z, .12, .02, 10)
            c.b('black', x, y - .2, z + .1, .3, .14, .03, .005)                  # visor
        if hang: c.rod('grey_d', (x, y, top), (x, y, 5.3), .03, 6)
    head(3.0, 0, 5.15); head(5.0, 0, 5.15); head(0, -.27, 3.6, False); c.done()
    c = P("StreetLight"); c.cyl('grey', 0, 0, 0, .16, .4, 10, .11); c.cyl('grey', 0, 0, .4, .09, 6.6, 10, .07)
    c.limb('x', 'grey', (0, 0, 6.8), (0, -2.2, 7.05), .06, .05, 8); c.b('grey_l', 0, -2.45, 6.92, .36, .75, .22, .05, None, .8); c.b('lamp', 0, -2.45, 6.88, .28, .6, .05, .01)
    c.done()
    c = P("FireHydrant"); c.cyl('red', 0, 0, 0, .16, .08, 10); c.cyl('red', 0, 0, .08, .12, .52, 10); c.cyl('red', 0, 0, .6, .145, .06, 10)
    c.ball('red', 0, 0, .66, .12, .12, .1, 10, 5); c.cyl('grey_l', 0, 0, .74, .03, .06, 6)
    for a, b in (((0, 0, .42), (.2, 0, .42)), ((0, 0, .42), (-.2, 0, .42)), ((0, 0, .32), (0, -.2, .32))): c.limb('x', 'grey_l', a, b, .05, .05, 8, .1)
    c.done()
    c = P("Mailbox"); c.b('blue', 0, 0, .25, .5, .5, .85, .02); c.limb('x', 'blue', (0, -.25, 1.1), (0, .25, 1.1), .25, .25, 12, 0)
    c.legs('blue_d', .2, .2, .25, .03); c.b('grey_d', 0, -.255, .98, .3, .01, .04); c.b('white', 0, -.252, .55, .3, .01, .2); c.done()
    c = P("Bollard"); c.cyl('yellow', 0, 0, 0, .11, .95, 10); c.cyl('grey_d', 0, 0, .75, .116, .06, 10); c.ball('yellow', 0, 0, .95, .11, .11, .05, 10, 4); c.done()
    c = P("TrafficCone"); c.b('black', 0, 0, 0, .42, .42, .04, .01); c.cyl('orange', 0, 0, .04, .17, .66, 10, .03); c.cyl('white', 0, 0, .3, .123, .1, 10, .1); c.done()
    c = P("RoadBarrier")
    for z in (.55, .95):
        c.b('white', 0, 0, z, 2.0, .06, .22, .01)
        for i in range(5): c.b('orange', -.8 + i * .4, -.032, z + .02, .17, .006, .18, .0, R(.7, 3, 'Y'))
    for x in (-.85, .85):
        c.rod('grey_d', (x, -.3, 0), (x, 0, 1.15), .025); c.rod('grey_d', (x, .3, 0), (x, 0, 1.15), .025)
    c.cyl('orange', -.85, 0, 1.15, .07, .12, 8); c.cyl('orange', .85, 0, 1.15, .07, .12, 8); c.done()
    c = P("Manhole"); c.cyl('grey_d', 0, 0, 0, .42, .015, 14)
    for k in range(5): c.b('black', 0, -.24 + k * .12, .015, .6 - abs(k - 2) * .12, .02, .004, 0)
    c.done()

    # ---------------------------------------------------------------- street furniture
    c = P("BusStop"); W, D, H = 3.6, 1.5, 2.6
    for x in (-1.75, 1.75):
        for y in (-.68, .68): c.b('grey', x, y, 0, .08, .08, H)
    c.b('grey_l', 0, 0, H, W + .2, D + .2, .12, .02); c.b('sign_green', 0, -.86, H + .02, 1.2, .02, .2)
    c.b('sky', 0, .68, .25, W - .1, .04, 2.15); c.b('sky', -1.75, 0, .25, .04, D - .1, 2.15)
    c.b('blue', 1.75, 0, .2, .08, D - .1, 2.2); c.b('white', 1.7, 0, .5, .01, D - .3, 1.6); c.b('yellow', 1.69, 0, 1.3, .01, D - .4, .6)
    c.b('wood', 0, .42, .45, 2.4, .4, .06); c.b('wood', 0, .62, .55, 2.4, .05, .4)
    for x in (-1, 1): c.b('grey_d', x, .42, 0, .06, .3, .45)
    c.done()
    c = P("PicnicTable"); c.b('wood', 0, 0, .72, 1.8, .8, .05)
    for y in (-.62, .62): c.b('wood', 0, y, .43, 1.8, .28, .05)
    for x in (-.7, .7):
        c.rod('wood_d', (x, -.75, 0), (x, .12, .74), .035); c.rod('wood_d', (x, .75, 0), (x, -.12, .74), .035); c.b('wood_d', x, 0, .38, .06, 1.5, .05)
    c.done()
    c = P("NewsBox"); c.legs('grey_d', .2, .17, .35, .02); c.b('red', 0, 0, .35, .5, .44, .75, .02); c.b('sky', 0, -.222, .62, .36, .01, .3); c.b('white', 0, -.222, 1.0, .4, .01, .07); c.done()
    c = P("BikeRack")
    for x in (-.75, -.25, .25, .75):
        c.rod('grey_d', (x, -.3, 0), (x, -.3, .7), .025); c.rod('grey_d', (x, .3, 0), (x, .3, .7), .025); c.limb('x', 'grey_d', (x, -.3, .7), (x, .3, .7), .025, .025, 6, .2)
    c.done()
    c = P("PayStation"); c.b('grey_l', 0, 0, 0, .5, .36, 1.5, .03); c.b('black', 0, -.182, 1.05, .32, .01, .22); c.b('grey_d', 0, -.2, .8, .3, .06, .12)
    c.b('blue', 0, 0, 1.5, .52, .38, .28, .02); c.b('white', 0, -.192, 1.55, .16, .01, .18); c.done()
    c = P("ParkingMeter"); c.cyl('grey_d', 0, 0, 0, .04, 1.1, 8); c.b('grey_l', 0, 0, 1.08, .2, .16, .3, .04); c.b('white', 0, -.081, 1.24, .12, .01, .08); c.done()
    c = P("BoomGate"); c.b('yellow', 0, 0, 0, .42, .42, 1.05, .02); c.b('grey_d', 0, 0, .95, .5, .2, .2, .02)
    for i in range(6): c.b(('white', 'red')[i % 2], .3, 0, .9 + i * .55, .08, .06, .55, .005)
    c.done()

    # ---------------------------------------------------------------- park
    c = P("Gazebo"); Rg = 3.4
    c.cyl('wood_l', 0, 0, 0, 3.75, .35, 8); c.b('wood_l', 0, -3.62, 0, 1.6, .5, .17, .01); c.b('wood_l', 0, 3.62, 0, 1.6, .5, .17, .01)
    pts = [(Rg * math.cos(math.radians(22.5 + 45 * k)), Rg * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]
    for x, y in pts: c.cyl('white', x, y, .35, .09, 2.55, 8)
    for k in range(8):
        a, b = pts[k], pts[(k + 1) % 8]; mid = math.degrees(math.atan2(a[1] + b[1], a[0] + b[0])) % 360
        if abs(mid - 270) < 1 or abs(mid - 90) < 1: continue                           # front and back are open
        for z in (.45, 1.25): c.rod('white', (a[0], a[1], z), (b[0], b[1], z), .04, 6)
        for t in range(1, 8):
            q = (a[0] + (b[0] - a[0]) * t / 8, a[1] + (b[1] - a[1]) * t / 8); c.rod('white', (q[0], q[1], .35), (q[0], q[1], 1.25), .02, 5)
        # bench inside along this side
        m = ((a[0] + b[0]) * .42, (a[1] + b[1]) * .42); ang = math.atan2(b[1] - a[1], b[0] - a[0])
        c.b('wood', m[0], m[1], .78, 2.0, .38, .05, .01, R(ang, 3, 'Z'))
        for s in (-.7, .7): c.b('wood_d', m[0] + math.cos(ang) * s, m[1] + math.sin(ang) * s, .35, .06, .3, .43, .005, R(ang, 3, 'Z'))
    c.cyl('white', 0, 0, 2.75, 3.62, .16, 8)
    c.loft("x", 'red_d', T((0, 0, 2.9)), [(0, 4.15, 4.15), (.16, 4.15, 4.15), (1.85, .18, .18)], 8)
    c.cyl('white', 0, 0, 4.7, .12, .25, 8); c.ball('gold', 0, 0, 5.0, .12, .12, .14, 8, 5); c.done()
    c = P("Slide")
    for x in (-.5, .5):
        for y in (-.5, .5): c.cyl('red', x, y, 0, .05, 2.9, 8)
    c.b('yellow', 0, 0, 1.5, 1.08, 1.08, .08, .02); c.b('red', 0, 0, 2.85, 1.3, 1.3, .1, .03, None, .5)
    for x in (-.5, .5): c.rod('red', (x, -.5, 2.2), (x, .5, 2.2), .03)
    c.rod('red', (-.5, -.5, 2.2), (.5, -.5, 2.2), .03)
    for k in range(5): c.rod('grey_l', (-.3, .55 + k * .12, .3 * k), (.3, .55 + k * .12, .3 * k), .025)
    for x in (-.32, .32): c.rod('grey_l', (x, .5, 1.58), (x, 1.15, 0), .03)
    c.b('blue', 0, -2.05, .78, .62, 3.1, .06, .01, R(.53, 3, 'X'))
    for x in (-.33, .33): c.b('blue_d', x, -2.05, .8, .05, 3.1, .18, .01, R(.53, 3, 'X'))
    c.b('blue', 0, -3.75, 0, .62, .5, .1, .01); c.done()
    c = P("Swings")
    for x in (-1.7, 1.7):
        c.rod('red', (x, -.85, 0), (x, 0, 2.45), .05, 8); c.rod('red', (x, .85, 0), (x, 0, 2.45), .05, 8)
    c.rod('red', (-1.8, 0, 2.45), (1.8, 0, 2.45), .055, 8)
    for x in (-.65, .65):
        for s in (-.2, .2): c.rod('grey', (x + s, 0, 2.42), (x + s, 0, .5), .012, 4)
        c.b('black', x, 0, .45, .48, .18, .04, .01)
    c.done()
    c = P("SpringRider"); c.cyl('grey_d', 0, 0, 0, .26, .05, 10)
    for k in range(5): c.ring("x", 'steel', (0, 0, .1 + k * .07), .07, .07, .015, .015, 8, 'xy')
    c.ball('yellow', 0, 0, .6, .17, .33, .15, 8, 5); c.ball('yellow', 0, -.33, .8, .1, .14, .13, 8, 5); c.ball('black', 0, -.44, .84, .03, .03, .03, 5, 3)
    c.rod('red', (-.13, -.25, .86), (.13, -.25, .86), .02, 5); c.b('red', 0, .04, .72, .22, .26, .04, .01); c.b('orange', 0, .2, .7, .03, .2, .25, .01); c.done()
    c = P("SandToys"); c.cyl('red', 0, 0, 0, .09, .16, 10, .12); c.ring("x", 'grey_d', (0, 0, .17), .1, .1, .004, .004, 8, 'xz')
    c.b('blue', .3, .05, 0, .12, .18, .02, .005, R(.3, 3, 'Z')); c.rod('blue', (.33, .15, .01), (.42, .45, .03), .015, 5)
    c.b('sand', -.4, .1, 0, .34, .34, .18, .01); c.cyl('sand', -.4, .1, .18, .1, .14, 8, .07); c.done()
    c = P("Statue")
    for x in (-.12, .12): c.limb('x', 'bronze_d', (x, 0, .1), (x, 0, 1.0), .11, .1, 8); c.b('bronze_d', x, -.05, 0, .16, .34, .12, .02)
    c.loft("x", 'bronze', T((0, 0, .72)), [(0, .42, .3), (.45, .33, .23), (.95, .34, .24), (1.12, .38, .26), (1.18, .2, .16)], 10)
    c.cyl('bronze', 0, 0, 1.86, .07, .12, 8); c.ball('bronze', 0, 0, 2.08, .14, .15, .17, 10, 6)
    c.cyl('bronze_d', 0, 0, 2.18, .21, .03, 10); c.cyl('bronze_d', 0, 0, 2.21, .13, .26, 10)
    c.limb('x', 'bronze', (-.36, 0, 1.8), (-.46, -.06, 1.22), .09, .08, 8); c.b('bronze_d', -.5, -.14, 1.0, .08, .26, .34, .01)
    c.limb('x', 'bronze', (.36, 0, 1.8), (.56, -.45, 2.36), .09, .07, 8); c.ball('bronze', .58, -.5, 2.41, .07, .07, .07, 6, 4)
    c.done()
    c = P("Rock"); c.ball('stone', 0, 0, .2, .65, .5, .38, 7, 5); c.ball('stone_d', .35, .2, .15, .38, .32, .28, 6, 4); c.ball('stone', -.3, -.15, .1, .3, .28, .22, 6, 4); c.done()
    c = P("RockSmall"); c.ball('stone_d', 0, 0, .1, .3, .24, .2, 6, 4); c.ball('stone', .18, .1, .08, .16, .14, .12, 6, 4); c.done()
    c = P("Reeds")
    import random; rnd = random.Random(5)
    for i in range(11):
        x, y = rnd.uniform(-.45, .45), rnd.uniform(-.45, .45); h = rnd.uniform(.9, 1.5); dx, dy = rnd.uniform(-.15, .15), rnd.uniform(-.15, .15)
        c.limb('x', ('green_d', 'olive', 'green')[i % 3], (x, y, 0), (x + dx, y + dy, h), .025, .012, 5, .1)
        if i % 3 == 0: c.limb('x', 'wood_d', (x + dx * .8, y + dy * .8, h * .8), (x + dx * .95, y + dy * .95, h * .95), .035, .035, 6, .3)
    c.done()
    c = P("LilyPad"); c.cyl('green', 0, 0, 0, .38, .02, 10); c.ball('pink', .1, .05, .02, .07, .07, .05, 6, 3); c.ball('yellow', .1, .05, .05, .02, .02, .02, 4, 3); c.done()
    c = P("Duck"); c.ball('wood_l', 0, 0, .1, .12, .2, .09, 8, 5); c.ball('green_d', 0, -.17, .24, .07, .07, .07, 8, 5); c.b('orange', 0, -.25, .22, .05, .07, .02, .005)
    c.b('wood_d', 0, .17, .14, .08, .1, .04, .01, R(-.4, 3, 'X')); c.done()
    c = P("FootBridge"); L, Wb, rise = 9.0, 1.9, .55; n = 12

    def hz(t): return rise * (1 - (t / (L / 2)) ** 2)
    for i in range(n):
        t0, t1 = -L / 2 + L * i / n, -L / 2 + L * (i + 1) / n; z0, z1 = hz(t0), hz(t1); ang = math.atan2(z1 - z0, t1 - t0)
        c.b('wood', 0, (t0 + t1) / 2, (z0 + z1) / 2 - .06, Wb, (t1 - t0) + .04, .12, .01, R(ang, 3, 'X'))
    for x in (-Wb / 2 + .05, Wb / 2 - .05):
        for i in range(n + 1):
            t = -L / 2 + L * i / n
            if i % 2 == 0: c.b('wood_d', x, t, hz(t), .09, .09, .95, .01)
        for i in range(n):
            t0, t1 = -L / 2 + L * i / n, -L / 2 + L * (i + 1) / n; c.rod('wood_d', (x, t0, hz(t0) + .92), (x, t1, hz(t1) + .92), .04, 6)
    c.done()
    c = P("Bush"); c.ball('green', 0, 0, .45, .75, .68, .5, 9, 6); c.ball('green_l', .32, -.2, .66, .42, .42, .36, 8, 5); c.ball('green_d', -.38, .22, .4, .46, .46, .36, 8, 5); c.done()
    c = P("PineTree"); c.limb('x', 'wood_d', (0, 0, 0), (0, 0, 1.3), .16, .12, 7)
    for z, r, top in ((1.0, 1.45, 2.6), (2.0, 1.1, 3.5), (2.9, .75, 4.6)): c.loft("x", 'green_d', T((0, 0, z)), [(0, r, r), (top - z, .05, .05)], 9)
    c.done()
    c = P("TreeBig"); c.limb('x', 'wood_d', (0, 0, 0), (.08, 0, 2.6), .24, .15, 8); c.limb('x', 'wood_d', (.05, 0, 2.0), (1.0, .3, 3.0), .1, .06, 6)
    c.ball('green_l', 0, 0, 3.6, 1.8, 1.7, 1.4, 10, 6); c.ball('green', .9, -.5, 4.2, 1.1, 1.0, .9, 9, 5); c.ball('olive', -1.0, .4, 3.3, 1.0, 1.0, .8, 9, 5); c.done()
    c = P("TreeAutumn"); c.limb('x', 'wood_d', (0, 0, 0), (-.05, 0, 2.0), .17, .11, 7)
    c.ball('orange', 0, 0, 2.7, 1.2, 1.15, 1.0, 9, 6); c.ball('yellow', .5, -.3, 3.25, .8, .75, .65, 8, 5); c.ball('red', -.6, .35, 2.5, .7, .7, .55, 8, 5); c.done()

    # ---------------------------------------------------------------- fences and gates
    c = P("FenceIron")
    for z in (.15, 1.68): c.b('black', 0, 0, z, 2.0, .04, .05, .005)
    for i in range(14):
        x = -1 + (i + .5) * 2 / 14; c.b('black', x, 0, .04, .025, .025, 1.78, .002); c.b('gold', x, 0, 1.82, .05, .05, .09, .0, None, .15)
    for x in (-1, 1): c.b('black', x, 0, 0, .09, .09, 1.95, .01); c.b('gold', x, 0, 1.95, .12, .12, .06, .01)
    c.done()
    c = P("FencePicket")
    for z in (.25, .72): c.b('white', 0, .035, z, 2.0, .03, .07, .005)
    for i in range(11):
        x = -1 + (i + .5) * 2 / 11; c.b('white', x, 0, .02, .1, .025, .88, .004); c.b('white', x, 0, .9, .1, .025, .1, .0, None, .15)
    for x in (-1, 1): c.b('white', x, .01, 0, .09, .09, 1.05, .01)
    c.done()
    c = P("FenceWood")
    for z in (.3, 1.55): c.b('wood_d', 0, .05, z, 2.0, .05, .1, .005)
    for i in range(13): c.b(('wood', 'wood_l')[i % 2], -1 + (i + .5) * 2 / 13, 0, .02, .15, .03, 1.85, .004)
    for x in (-1, 1): c.b('wood_d', x, .02, 0, .1, .1, 1.95, .01)
    c.done()
    gw = 1.16
    c = P("GateIron")
    for x in (.04, gw - .04): c.b('black', x, 0, .02, .06, .05, 1.88, .005)
    for z in (.12, .9, 1.7): c.b('black', gw / 2, 0, z, gw, .04, .05, .005)
    for i in range(7):
        x = .1 + i * (gw - .2) / 6; c.b('black', x, 0, .05, .025, .025, 1.8, .002); c.b('gold', x, 0, 1.85, .05, .05, .08, .0, None, .15)
    c.ring("x", 'gold', (gw / 2, -.03, 1.3), .22, .22, .02, .015, 12, 'xz'); c.done()
    c = P("GatePicket")
    for x in (.04, gw - .04): c.b('white', x, 0, .02, .06, .05, .95, .005)
    for z in (.25, .72): c.b('white', gw / 2, .03, z, gw, .03, .07, .005)
    for i in range(6): c.b('white', .14 + i * (gw - .28) / 5, 0, .02, .1, .025, .98, .004)
    c.rod('white', (.06, .03, .28), (gw - .06, .03, .74), .02, 5); c.done()
    c = P("GateWood")
    for i in range(8): c.b(('wood', 'wood_l')[i % 2], .075 + i * (gw - .15) / 7, 0, .02, .145, .03, 1.85, .004)
    for z in (.3, 1.55): c.b('wood_d', gw / 2, .04, z, gw, .05, .1, .005)
    c.rod('wood_d', (.08, .04, .35), (gw - .08, .04, 1.5), .03, 5); c.b('black', gw - .12, -.04, 1.0, .05, .05, .2, .005); c.done()

    # ---------------------------------------------------------------- bank
    c = P("BankCounter"); c.b('wood_d', 0, 0, 0, 3.0, .7, 1.05, .02); c.b('stone', 0, 0, 1.05, 3.1, .82, .05, .01)
    c.b('wood', 0, -.355, .1, 2.9, .01, .85, .0); c.b('sky', 0, .05, 1.1, 3.0, .03, .95, .005)
    for x in (-1.5, -.5, .5, 1.5): c.b('gold', x, .05, 1.1, .06, .06, 1.0, .005)
    for x in (-1, 0, 1): c.b('black', x, .05, 1.1, .4, .05, .06, .0)
    c.done()
    c = P("ATM"); c.b('grey_d', 0, 0, 0, .8, .6, 1.75, .03); c.b('blue', 0, -.3, .95, .8, .05, .78, .01)
    c.b('sky', 0, -.34, 1.28, .38, .02, .26, .0, R(.2, 3, 'X')); c.b('grey_l', 0, -.38, .98, .34, .16, .05, .01); c.b('black', 0, -.33, .82, .34, .03, .05, .0)
    c.b('white', 0, -.33, 1.62, .6, .01, .1, .0); c.done()
    c = P("VaultDoor"); disc(c, 'steel', 0, -.22, 1.25, 1.18, .44, 18); disc(c, 'grey_l', 0, -.24, 1.25, .9, .02, 18)
    c.ring("x", 'gold', (0, -.29, 1.25), .38, .38, .03, .03, 12, 'xz')
    for k in range(3): a = k * math.pi / 3; c.rod('gold', (-.38 * math.cos(a), -.29, 1.25 - .38 * math.sin(a)), (.38 * math.cos(a), -.29, 1.25 + .38 * math.sin(a)), .025, 5)
    for k in range(10): a = k * math.pi / 5; c.cyl('grey', 1.0 * math.cos(a), -.25, 1.25 + 1.0 * math.sin(a) - .04, .05, .08, 6)
    c.b('grey_d', 1.22, 0, .45, .22, .3, 1.6, .02); c.done()
    c = P("SafeDeposit"); c.b('steel', 0, 0, 0, 3.0, .5, 2.2, .01)
    for i in range(10):
        for j in range(7):
            c.b('grey_l', -1.35 + .3 * i, -.252, .08 + .3 * j, .26, .01, .26, .003); c.b('black', -1.25 + .3 * i, -.26, .2 + .3 * j, .03, .01, .03, .0)
    c.done()
    c = P("GoldBars")
    for layer, cnt in enumerate((4, 3, 2, 1)):
        for i in range(cnt): c.b('gold', (i - (cnt - 1) / 2) * .26, 0, layer * .09, .24, .4, .09, .01, None, .8)
    c.b('gold_l', 0, 0, .36, .1, .2, .01, 0); c.done()
    c = P("CashCart"); c.b('grey_d', 0, 0, .15, .9, .6, .05, .01); c.b('grey_d', 0, 0, .75, .9, .6, .05, .01)
    for x in (-.42, .42):
        for y in (-.27, .27): c.b('grey', x, y, .05, .04, .04, 1.0, .005); c.cyl('black', x, y, 0, .05, .08, 6)
    for i in range(3):
        for j in range(2): c.b(('green_l', 'mint')[(i + j) % 2], -.28 + i * .28, -.13 + j * .26, .8, .24, .2, .12, .01)
    c.b('rust', 0, 0, .2, .5, .4, .35, .06); c.b('white', 0, -.2, .3, .15, .01, .15, 0); c.done()
    c = P("Stanchion"); c.cyl('gold', 0, 0, 0, .16, .03, 10); c.cyl('gold', 0, 0, .03, .03, .95, 8); c.ball('gold', 0, 0, .98, .05, .05, .05, 6, 4)
    for i in range(6):
        t0, t1 = i / 6, (i + 1) / 6; z = lambda t: .92 - .25 * (1 - (2 * t - 1) ** 2)
        c.rod('red_d', (.03 + 1.5 * t0, 0, z(t0)), (.03 + 1.5 * t1, 0, z(t1)), .02, 5)
    c.done()
    c = P("Flagpole"); c.cyl('grey_l', 0, 0, 0, .3, .15, 10); c.cyl('grey_l', 0, 0, .15, .06, 7.0, 8, .04); c.ball('gold', 0, 0, 7.2, .09, .09, .09, 6, 4)
    c.b('blue', .75, 0, 6.0, 1.4, .02, .9, .0); c.b('yellow', .75, -.012, 6.3, .5, .01, .3, .0); c.done()
    c = P("Safe"); c.b('grey_d', 0, 0, 0, .7, .7, .8, .03); disc(c, 'grey_l', -.1, -.36, .45, .1, .02, 10); c.b('gold', .2, -.37, .4, .04, .03, .14, .0); c.done()


if __name__ == "__main__":                       # hd_props.py loads this file for street() alone
    raise SystemExit("Run props_glb.py -- street instead: this script on its own writes the old one-FBX-per-set files.")
    clean(); P.ALL = []; street()
    col = bpy.data.collections.new("PRP_Street"); bpy.context.scene.collection.children.link(col)
    cols, sp = 9, 6.5
    for i, o in enumerate(P.ALL): col.objects.link(o); o.location = ((i % cols) * sp, -(i // cols) * sp, 0)
    try:
        cam = studio(); sc = bpy.context.scene; sc.eevee.taa_render_samples = 8
        for o in bpy.data.objects:
            if o.name == "PreviewFloor": o.scale = (30, 30, 1)
            if o.type == 'LIGHT': o.hide_render = True
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.7, .2, -.5); bpy.data.collections["_Preview"].objects.link(sun)
        rows = (len(P.ALL) - 1) // cols + 1; cx, cy = (cols - 1) * sp / 2, -(rows - 1) * sp / 2; cam.data.lens = 50; w = max(cols * sp, rows * sp * 1.5); cam.data.clip_end = 500
        shoot(cam, SRC + r"\Previews\PRP_Street.png", 0, (1800, 1000), w * 1.1, 0, w * .62, (cx, cy))
    except Exception as e:
        print("preview skipped:", e)
    bpy.ops.wm.save_as_mainfile(filepath=SRC + r"\Props\PRP_Street.blend")
    runpy.run_path(os.path.join(HERE, "export_to_unity.py"))["export_to_unity"]()
    print("PRP_Street", len(P.ALL), sum(len(o.data.polygons) for o in P.ALL), sorted([(len(o.data.polygons), o.name) for o in P.ALL])[-4:])
