# Low-poly props for the maps. Front is -Y, origin at the bottom centre (wall pieces: back centre; ceiling pieces: top).
PPAL = {'white':'F4F2EC','cream':'E9DFC8','grey':'8E969F','grey_l':'C4C9CE','grey_d':'4A5058','black':'24262C','steel':'AEB8C0','wood':'A9744A',
 'wood_d':'6E4A30','wood_l':'CFA06E','teal':'3AA6A0','teal_d':'226F70','mint':'A9DCCB','blue':'3D74B8','blue_d':'274A7C','sky':'8CC4E8',
 'red':'C93A32','red_d':'8A2A28','orange':'EE8A35','yellow':'F0C043','green':'5E9E4B','green_d':'3B6E38','green_l':'93C25E','olive':'6B7444',
 'olive_d':'474E2E','pink':'E79AA0','purple':'7C62A8','skin':'E8B08A','lamp':'FFF6C0','gold':'D2A43A','stone':'B7B1A4','stone_d':'8C867B',
 'sand':'E6CF95','sign_green':'1F7A4A','paper':'F1EEE4','bronze':'8C6A3C','bronze_d':'5E4526','gold_l':'F2D06B','navy':'2A3552','rust':'94512E',
 'concrete':'B9B5AC','lens':'2E3036','brick':'B4553A'}
PGLOW = {'lamp': 1.0}  # cells that glow in the toon shader (street lights, lamp posts, car lights): alpha = 1 - glow
PKEYS = list(PPAL); PTEX = ART + r"\Textures\T_Props_Palette.png"
def uv_of(c):
    i = PKEYS.index(c); return ((i % 8 + .5) / 8, (i // 8 + .5) / 8)
def palette():
    img = bpy.data.images.get("T_Props_Palette")
    if img: return img
    n = 64; img = bpy.data.images.new("T_Props_Palette", n, n); px = []
    for y in range(n):
        for x in range(n):
            i = (y // 8) * 8 + x // 8; h = PPAL[PKEYS[i]] if i < len(PKEYS) else 'FF00FF'; px += [int(h[k:k+2], 16) / 255 for k in (0, 2, 4)] + [1.0 - (PGLOW.get(PKEYS[i], 0.0) if i < len(PKEYS) else 0.0)]
    img.pixels = px; img.filepath_raw = PTEX; img.file_format = 'PNG'; img.save(); return img
def material():
    m = bpy.data.materials.get("M_Props")
    if m: return m
    m = bpy.data.materials.new("M_Props"); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .75
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = palette(); t.interpolation = 'Closest'; nt.links.new(t.outputs['Color'], b.inputs['Base Color']); return m
R = Matrix.Rotation; UP = Matrix()
class P(Char):
    ALL = []
    def b(s, col, x, y, z, sx, sy, sz, bev=.012, rot=None, taper=1.0): s.box("x", col, (x, y, z + sz / 2), (sx, sy, sz), min(bev, min(sx, sy, sz) * .3), rot, taper)   # z = bottom
    def cyl(s, col, x, y, z, r, h, n=10, r2=None): s.loft("x", col, Matrix.Translation((x, y, z)), [(0, r, r), (h, r if r2 is None else r2, r if r2 is None else r2)], n)
    def rod(s, col, a, b, r=.02, n=6): s.limb("x", col, a, b, r, r, n, .1)
    def ball(s, col, x, y, z, rx, ry=None, rz=None, n=8, m=5): s.blob("x", col, (x, y, z), (rx, ry or rx, rz or rx), n, m)
    def legs(s, col, w, d, h, r=.025):
        for x in (-1, 1):
            for y in (-1, 1): s.b(col, x * w, y * d, 0, r * 2, r * 2, h, .004)
    def done(s):
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:]); me = bpy.data.meshes.new("PRP_" + s.name); s.bm.to_mesh(me); s.bm.free(); me.materials.append(material())
        o = bpy.data.objects.new("PRP_" + s.name, me); P.ALL.append(o); return o

# ------------------------------------------------------------------ medical
def medical():
    c = P("DentalChair"); c.b('grey_d',0,.1,0,.6,.9,.08); c.cyl('steel',0,.1,.08,.1,.35); c.b('teal',0,0,.42,.6,.62,.14,.04); c.b('teal',0,-.62,.34,.5,.72,.12,.04,R(.18,3,'X'))
    c.b('teal',0,.52,.50,.58,.95,.14,.04,R(.62,3,'X')); c.b('teal_d',0,1.0,.92,.3,.26,.12,.04,R(.62,3,'X'))
    for x in (-.36,.36): c.b('grey_l',x,.12,.62,.08,.5,.06)
    c.rod('steel',(.55,.5,0),(.55,.5,1.75),.035); c.rod('steel',(.55,.5,1.75),(.1,.15,1.95),.025); c.b('white',.05,.1,1.85,.34,.22,.1,.03); c.b('lamp',.05,.1,1.835,.24,.14,.02)
    c.rod('steel',(-.55,.3,0),(-.55,.3,.85),.035); c.b('white',-.55,.1,.85,.4,.5,.05); c.cyl('sky',-.62,.25,.9,.06,.1,8); c.rod('red',(-.5,-.05,.92),(-.5,.1,.92),.012); c.rod('grey',(-.44,-.05,.92),(-.44,.1,.92),.012); c.done()
    c = P("ExamTable"); c.b('cream',0,0,0,.62,1.5,.62); c.b('wood_l',0,-.76,.1,.5,.02,.2); c.b('wood_l',0,-.76,.34,.5,.02,.2); c.b('mint',0,-.12,.62,.7,1.25,.1,.03); c.b('mint',0,.68,.68,.7,.6,.1,.03,R(.5,3,'X')); c.b('white',0,-.12,.715,.5,1.2,.015,.004); c.done()
    c = P("ChiroTable"); c.b('grey_d',0,0,0,.5,1.3,.1); c.b('grey_l',0,0,.1,.3,.9,.38); c.b('blue_d',0,-.45,.48,.6,.85,.12,.03); c.b('blue_d',0,.3,.48,.6,.5,.12,.03)
    for x in (-.14,.14): c.b('blue_d',x,.78,.48,.12,.36,.12,.03)
    for x in (-.4,.4): c.b('blue_d',x,.55,.36,.16,.4,.08,.02)
    c.done()
    c = P("SurgeryTable"); c.b('grey_d',0,0,0,.6,.8,.1); c.cyl('steel',0,0,.1,.14,.65); c.b('steel',0,0,.75,.62,2.0,.06); c.b('teal',0,0,.81,.56,1.94,.09,.03); c.b('white',0,.78,.9,.4,.28,.08,.03)
    for x in (-.45,.45): c.b('teal_d',x,.35,.82,.35,.14,.05)
    c.done()
    c = P("SurgeryLamp"); c.cyl('grey_l',0,0,-.06,.14,.06); c.rod('white',(0,0,-.05),(0,0,-.45),.035); c.rod('white',(0,0,-.45),(.45,0,-.55),.03); c.rod('white',(0,0,-.45),(-.4,.2,-.5),.03)
    for x,y,z in ((.45,0,-.72),(-.4,.2,-.66)):
        c.cyl('white',x,y,z,.3,.12,10,.16); c.cyl('lamp',x,y,z-.012,.24,.012,10)
    c.done()
    c = P("IVStand")
    for a in range(4): c.rod('steel',(0,0,.06),(.26*math.cos(a*math.pi/2),.26*math.sin(a*math.pi/2),.03),.018)
    c.rod('steel',(0,0,.05),(0,0,1.9),.016); c.rod('steel',(-.16,0,1.88),(.16,0,1.88),.012); c.b('sky',.14,0,1.55,.12,.05,.26,.02); c.rod('red',(.14,0,1.55),(.02,0,1.0),.007); c.done()
    c = P("HospitalBed"); c.b('grey',0,0,.3,.9,1.95,.1)
    for x in (-.38,.38):
        for y in (-.85,.85): c.cyl('grey_d',x,y,0,.05,.3,6)
    c.b('white',0,-.1,.4,.84,1.8,.16,.04); c.b('sky',0,-.35,.46,.88,1.25,.13,.04); c.b('white',0,.72,.55,.6,.34,.12,.04); c.b('cream',0,.99,.2,.92,.05,.85); c.b('cream',0,-.99,.2,.92,.05,.5)
    for x in (-.46,.46): c.rod('steel',(x,-.3,.72),(x,.5,.72),.018); c.rod('steel',(x,-.3,.4),(x,-.3,.72),.014); c.rod('steel',(x,.5,.4),(x,.5,.72),.014)
    c.done()
    c = P("MedCabinet"); c.b('white',0,0,0,1.0,.42,1.9); c.b('grey_d',0,-.2,.95,.9,.03,.85); c.b('teal',-.24,-.222,.1,.44,.02,.72); c.b('teal',.24,-.222,.1,.44,.02,.72)
    for z in (1.0,1.4):
        for i,k in enumerate(('red','sky','yellow','white','orange','mint')): c.cyl(k,-.36+i*.145,-.225,z,.045,.16+.05*(i%2),6)
        c.b('white',0,-.22,z-.03,.9,.06,.03)
    c.b('red',0,-.222,1.83,.16,.02,.05); c.done()
    c = P("SinkCounter"); c.b('cream',0,0,0,1.8,.58,.82); c.b('grey_l',0,0,.82,1.86,.64,.06)
    for x in (-.6,0,.6): c.b('white',x,-.3,.1,.54,.02,.64); c.b('steel',x,-.32,.62,.2,.02,.02)
    c.b('steel',-.4,-.02,.872,.55,.4,.02); c.b('grey_d',-.4,-.02,.885,.45,.3,.012); c.rod('steel',(-.4,.22,.88),(-.4,.22,1.12),.02); c.rod('steel',(-.4,.22,1.12),(-.4,.04,1.12),.018); c.cyl('teal',.1,.1,.88,.05,.18,7); c.b('white',.55,.05,.88,.26,.18,.1); c.b('cream',0,.2,1.55,1.8,.3,.6); c.b('white',-.45,.045,1.58,.84,.02,.54); c.b('white',.45,.045,1.58,.84,.02,.54); c.done()
    c = P("XrayScreen"); c.b('grey_d',0,-.03,0,1.1,.06,.7); c.b('sky',-.26,-.065,.06,.46,.02,.58); c.b('sky',.26,-.065,.06,.46,.02,.58)
    for z in range(5): c.b('white',-.26,-.08,.12+z*.1,.12,.01,.06); c.b('white',-.26,-.08,.14+z*.1,.34,.01,.018)
    for x in range(5): c.b('white',.1+x*.08,-.08,.38,.055,.01,.1); c.b('white',.1+x*.08,-.08,.25,.055,.01,.1)
    c.done()
    c = P("Skeleton"); c.cyl('grey_d',0,0,0,.24,.05); c.rod('steel',(0,.08,.05),(0,.08,1.5),.018); c.ball('white',0,0,1.62,.12,.14,.14); c.b('white',0,-.06,1.46,.12,.1,.07)
    for x in (-.045,.045): c.ball('black',x,-.125,1.63,.03,.02,.032,6,4)
    for i in range(6): c.b('white',0,0,.95+i*.085,.06,.06,.06)
    for i,w in enumerate((.3,.34,.34,.3,.24)): c.b('white',0,-.01,1.38-i*.07,w,.16,.028)
    c.b('white',0,0,.86,.28,.14,.11)
    for x in (-1,1): c.rod('white',(x*.2,0,1.4),(x*.25,0,1.1),.022); c.rod('white',(x*.25,0,1.1),(x*.25,-.06,.82),.018); c.b('white',x*.25,-.06,.7,.06,.04,.12); c.rod('white',(x*.09,0,.88),(x*.1,0,.48),.028); c.rod('white',(x*.1,0,.48),(x*.1,0,.1),.022); c.b('white',x*.1,-.05,.05,.07,.2,.05)
    c.done()
    c = P("BigTooth"); c.cyl('wood_d',0,0,0,.42,.1); c.loft("x",'white',UP,[(.55,.30,.26),(.75,.40,.34),(1.05,.42,.36),(1.25,.34,.30),(1.3,.2,.18)],10,2.6)
    for x in (-.17,.17): c.loft("x",'white',Matrix.Translation((x,0,0)),[(.1,.06,.07),(.35,.11,.13),(.62,.16,.2)],8)
    for x in (-.13,.13): c.ball('black',x,-.35,.98,.045,.03,.06)
    c.b('red',0,-.365,.8,.16,.03,.035); c.done()
    c = P("EyeChart"); c.b('grey_d',0,-.015,0,.62,.03,.95); c.b('white',0,-.035,.03,.56,.02,.89)
    for r,(n,k) in enumerate(((1,.2),(2,.13),(3,.1),(4,.07),(5,.05))):
        for i in range(n): c.b('black',(i-(n-1)/2)*k*1.5,-.048,.72-r*.15,k*.8,.008,k*.8 if k>.06 else .04)
    c.done()
    c = P("Braces"); c.b('pink',0,-.02,0,1.1,.04,.6,.015)                          # orthodontist's wall sign: a smile with braces
    for j in range(2):
        for i in range(6): c.b('white',-.4+i*.16,-.05,.06+j*.25,.14,.05,.22,.03); c.b('steel',-.4+i*.16,-.085,.14+j*.25,.05,.02,.05)
        c.b('steel',0,-.09,.16+j*.25,.95,.012,.014)
    c.done()
    c = P("ScreenDivider")
    for i,x in enumerate((-.62,0,.62)): c.b('steel',x,0,.04,.6,.03,1.75); c.b('mint',x,-.004,.2,.54,.036,1.5); c.b('grey_d',x,0,0,.06,.36,.04)
    c.done()

# ------------------------------------------------------------------ offices
def books(c, x0, x1, y, z, seed):
    import random; g = random.Random(seed); x = x0
    while x < x1 - .06:
        w = g.uniform(.035,.07); c.b(g.choice(('red_d','blue_d','green_d','wood_d','gold','teal_d','cream')), x+w/2, y, z, w-.005, .2, g.uniform(.22,.3), .003); x += w
def office():
    c = P("Desk"); c.b('wood',0,0,.72,1.6,.75,.05); c.b('wood_d',0,-.3,.28,1.5,.03,.44); c.b('wood_d',-.74,0,0,.06,.7,.72); c.b('wood_d',.55,0,0,.44,.7,.72)
    for z in (.1,.3,.5): c.b('wood_l',.55,.355,z,.38,.02,.17)
    c.b('black',-.1,-.05,.77,.26,.18,.02); c.b('black',-.1,-.08,.79,.05,.04,.12); c.b('black',-.1,-.1,.88,.6,.04,.36); c.b('sky',-.1,-.078,.9,.55,.01,.31); c.b('grey_l',-.1,.16,.77,.42,.14,.02); c.b('white',.45,.05,.77,.22,.3,.03,.004); c.cyl('red',.65,-.2,.77,.04,.1,7); c.done()
    c = P("OfficeChair")
    for a in range(5): c.rod('grey_d',(0,0,.08),(.28*math.cos(a*1.2566),.28*math.sin(a*1.2566),.04),.022)
    c.cyl('steel',0,0,.08,.03,.34,6); c.b('blue_d',0,0,.42,.5,.5,.09,.03); c.b('blue_d',0,.25,.56,.46,.07,.56,.03); c.rod('grey_d',(0,.2,.44),(0,.27,.7),.025); c.done()
    c = P("WaitingChairs"); c.b('grey_d',0,.02,.36,1.75,.06,.05)
    for x in (-.75,.75): c.b('grey_d',x,0,0,.05,.5,.38)
    for x in (-.6,0,.6): c.b('teal',x,-.02,.41,.52,.5,.06,.02); c.b('teal',x,.24,.46,.52,.06,.46,.02)
    c.done()
    c = P("Sofa"); c.b('orange',0,0,.1,1.8,.8,.32,.05); c.b('orange',0,.32,.4,1.8,.2,.45,.05)
    for x in (-.86,.86): c.b('orange',x,0,.1,.16,.82,.52,.05)
    for x in (-.4,.4): c.b('yellow',x,-.06,.41,.74,.6,.1,.03)
    c.legs('wood_d',.8,.3,.1); c.done()
    c = P("CoffeeTable"); c.b('wood_l',0,0,.36,1.0,.55,.05); c.legs('wood_d',.42,.2,.36); c.b('sky',-.2,.05,.41,.22,.3,.015,.004); c.b('red',-.12,-.02,.425,.22,.3,.015,.004,R(.4,3,'Z')); c.cyl('mint',.3,0,.41,.07,.12,8); c.done()
    c = P("Bookshelf"); c.b('wood_d',0,.14,0,1.2,.04,2.1)
    for x in (-.58,.58): c.b('wood',x,0,0,.04,.32,2.1)
    for i in range(6): c.b('wood',0,0,i*.41,1.16,.32,.04); (books(c,-.54,.54 if i%2 else .25,0,i*.41+.04,i) if i<5 else None)
    c.done()
    c = P("FilingCabinet"); c.b('grey',0,0,0,.46,.6,1.3)
    for z in (.05,.46,.87): c.b('grey_l',0,-.3,z,.4,.03,.37); c.b('grey_d',0,-.325,z+.24,.14,.02,.03)
    c.done()
    c = P("Reception"); c.b('wood_l',0,-.3,0,2.8,.12,1.1); c.b('white',0,-.3,1.1,2.95,.34,.05); c.b('teal',0,-.37,.35,2.8,.02,.16); c.b('wood',0,.1,.7,2.7,.7,.05)
    for x in (-1.36,1.36): c.b('wood_l',x,.1,0,.1,.75,1.1)
    c.b('black',.5,.0,.75,.24,.18,.02); c.b('black',.5,-.02,.77,.05,.04,.1); c.b('black',.5,-.04,.84,.55,.04,.34); c.b('sky',.5,-.018,.86,.5,.01,.29); c.b('white',-.5,.1,.75,.3,.3,.06); c.ball('gold',-1.0,-.3,1.17,.06,.06,.05); c.done()
    c = P("Plant"); c.cyl('white',0,0,0,.2,.42,8,.26); c.cyl('wood_d',0,0,.4,.22,.03,8)
    for i in range(9):
        a = i*2.4; h = .75+.5*((i*7)%5)/5; r = .16+.16*((i*3)%4)/4; c.limb("x",('green','green_d','green_l')[i%3],(.03*math.cos(a),.03*math.sin(a),.42),(r*math.cos(a),r*math.sin(a),h),.02,.075,5,.9,.35)
    c.done()
    c = P("Whiteboard"); c.b('grey',0,-.015,0,1.8,.03,1.1); c.b('white',0,-.032,.04,1.72,.01,1.02); c.b('blue',-.4,-.04,.75,.7,.006,.025); c.b('red',-.5,-.04,.6,.5,.006,.025); c.b('black',-.42,-.04,.45,.66,.006,.025); c.ring("x",'green',(.45,-.04,.5),.22,.22,.015,.004); c.b('grey',0,-.06,-.03,1.0,.08,.03); c.done()
    c = P("ConferenceTable"); c.b('wood',0,0,.7,3.2,1.2,.07,.03)
    for x in (-1.0,1.0): c.b('wood_d',x,0,.04,.12,.7,.66); c.b('wood_d',x,0,0,.3,.9,.05)
    for x in (-1.0,0,1.0):
        for y in (-.35,.35): c.b('white',x,y,.77,.22,.3,.01,.003)
    c.done()
    for n,(a,b_,k) in {"Painting_A":('sky','green','yellow'),"Painting_B":('orange','purple','cream'),"Painting_C":('teal_d','gold','red')}.items():
        c = P(n); c.b('wood_d',0,-.02,0,1.1,.04,.75); c.b(a,0,-.045,.05,1.0,.015,.65,.003); c.b(b_,-.1,-.055,.05,.8,.015,.26,.003); c.ball(k,.25,-.055,.5,.11,.012,.11); c.done()
    c = P("Diploma"); c.b('wood_d',0,-.015,0,.6,.03,.45); c.b('cream',0,-.034,.04,.52,.01,.37); c.b('black',0,-.042,.28,.34,.004,.03); c.b('grey',0,-.042,.2,.4,.004,.015); c.ball('red',.16,-.04,.1,.035,.01,.035); c.done()
    c = P("Toilet"); c.b('white',0,.28,.38,.46,.2,.42,.03); c.loft("x",'white',Matrix.Translation((0,-.05,0)),[(0,.14,.2),(.2,.13,.18),(.38,.2,.28),(.42,.2,.28)],10); c.loft("x",'grey_l',Matrix.Translation((0,-.05,.42)),[(0,.21,.29),(.04,.21,.29)],10); c.b('steel',.15,.17,.72,.08,.02,.03); c.done()
    c = P("BathSink"); c.b('white',0,-.22,.78,.6,.44,.12,.03); c.b('grey_l',0,-.24,.89,.44,.3,.015); c.cyl('white',0,-.12,0,.08,.78,8); c.rod('steel',(0,-.04,.9),(0,-.04,1.06),.018); c.rod('steel',(0,-.04,1.06),(0,-.18,1.04),.016); c.b('grey_d',0,-.015,1.25,.56,.03,.8); c.b('sky',0,-.034,1.28,.5,.01,.74); c.done()
    c = P("WaterCooler"); c.b('white',0,0,0,.34,.34,1.0); c.b('grey_d',0,-.165,.62,.22,.03,.22); c.cyl('sky',0,0,1.0,.14,.4,10); c.b('red',-.05,-.18,.8,.04,.03,.03); c.b('blue',.05,-.18,.8,.04,.03,.03); c.done()
    c = P("JusticeScales"); c.b('wood_d',0,0,0,.7,.4,.9); c.b('wood',0,0,.9,.76,.46,.04); c.cyl('gold',0,0,.94,.14,.05); c.rod('gold',(0,0,.98),(0,0,1.6),.022); c.rod('gold',(-.32,0,1.52),(.32,0,1.52),.018); c.ball('gold',0,0,1.63,.04)
    for x in (-.32,.32): c.rod('gold',(x,0,1.52),(x,0,1.25),.006); c.cyl('gold',x,0,1.2,.08,.05,8,.13)
    c.done()
    c = P("StorageShelf")
    for x in (-.7,.7):
        for y in (-.2,.2): c.b('steel',x,y,0,.04,.04,2.0,.004)
    for i,z in enumerate((.12,.7,1.3,1.9)):
        c.b('grey',0,0,z,1.44,.46,.04)
        if i<3: c.b('wood_l',-.42,0,z+.04,.42,.36,.32); c.b(('teal','white','red')[i],.08,0,z+.04,.36,.34,.24); c.b('wood_l',.48,0,z+.04,.36,.36,.38-.04*i)
    c.done()
    c = P("BoxStack"); c.b('wood_l',0,0,0,.8,.7,.6); c.b('cream',0,-.005,.28,.82,.71,.06); c.b('wood_l',-.1,.05,.6,.6,.55,.5,.012,R(.25,3,'Z')); c.b('wood_l',.75,-.05,0,.55,.55,.5,.012,R(-.2,3,'Z')); c.done()
    c = P("Lockers")
    for i in range(4): c.b('blue',-.6+i*.4,0,.06,.39,.45,1.84); c.b('blue_d',-.6+i*.4,-.228,.12,.33,.012,1.72); c.b('steel',-.48+i*.4,-.24,.9,.03,.02,.14); [c.b('black',-.6+i*.4,-.237,1.55+k*.07,.2,.008,.025,.002) for k in range(3)]
    c.b('grey_d',0,0,0,1.6,.42,.06); c.done()
    c = P("ToyTable"); c.cyl('yellow',0,0,.4,.45,.05,10); c.legs('red',.25,.25,.4); c.b('blue',-.1,.05,.45,.14,.14,.14); c.b('red',.1,-.1,.45,.14,.14,.14); c.b('green',0,0,.59,.14,.14,.14,.012,R(.4,3,'Z'))
    for a in range(3): c.cyl(('blue','green','orange')[a],.72*math.cos(a*2.1),.72*math.sin(a*2.1),0,.16,.28,8)
    c.done()

# ------------------------------------------------------------------ outdoors
def car(name, body, dark, roof=None, taxi=False, van=False):
    c = P(name); X = R(math.pi/2,4,'Z')                                # length along Y, front at -Y
    c.b(dark,0,0,.28,1.78,4.5,.2,.05); c.b(body,0,0,.42,1.86,4.7,.42,.12)
    h = 1.15 if van else .62; y0, L = (.25, 3.6) if van else (.25, 2.5)
    c.b('sky',0,y0,.8,1.66,L,h,.1,None,.86 if not van else .94); c.b(roof or body,0,y0,.8+h-.06,1.50 if not van else 1.6,L*(.84 if not van else .93),.1,.04)
    for x in (-.80,.80): c.b(body,x*(1.0),y0+.1,.8,.07,.12,h,.01)
    if van: c.b(body,0,.95,.82,1.69,2.1,h-.06,.06); c.b('red',-.85,.9,1.3,.02,.5,.14); c.b('red',-.85,.9,1.12,.02,.14,.5); c.b('red',.85,.9,1.3,.02,.5,.14); c.b('red',.85,.9,1.12,.02,.14,.5); c.b('red',-.3,-.9,1.98,.3,.16,.12); c.b('blue',.3,-.9,1.98,.3,.16,.12)
    if taxi: c.b('white',0,.25,1.46,.5,.2,.16,.03); c.b('black',0,.25,1.5,.4,.21,.05)
    for x in (-.62,.62): c.b('lamp',x,-2.345,.56,.36,.04,.16); c.b('red',x,2.345,.56,.36,.04,.14)
    c.b('grey_d',0,-2.36,.36,1.0,.05,.14); c.b('white',0,2.36,.42,.42,.03,.12)
    for x in (-.86,.86):
        for y in (-1.45,1.45):
            M = Matrix.Translation((x,y,.34)) @ R(math.pi/2,4,'Y'); c.loft("x",'black',M,[(-.12,.34,.34),(.12,.34,.34)],12); c.loft("x",'grey_l',M,[(-.135,.18,.18),(.135,.18,.18)],8)
    c.done()
def outdoor():
    car("Car_Red",'red','red_d'); car("Car_Blue",'blue','blue_d'); car("Car_White",'white','grey'); car("Car_Taxi",'yellow','grey_d',taxi=True); car("Ambulance",'white','red',van=True)
    c = P("Tank")                                                      # length along Y, gun towards -Y
    for x in (-1.45,1.45):
        M = Matrix.Translation((x,0,0)) @ Matrix(((0,0,1,0),(1,0,0,0),(0,1,0,0),(0,0,0,1)))
        pr = [(-3.0,.75),(-2.5,.15),(2.5,.15),(3.1,.8),(2.8,1.15),(-2.7,1.15)]; V_ = [M @ Vector((y,z,t)) for t in (-.33,.33) for (y,z) in pr]; n = len(pr)
        c._add(V_, [tuple(range(n-1,-1,-1)), tuple(range(n,2*n))] + [(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)], "x", 'black')
        for y in (-2.1,-1.25,-.4,.45,1.3,2.1): c.loft("x",'olive_d',Matrix.Translation((x,y,.5)) @ R(math.pi/2,4,'Y'),[(-.36,.36,.36),(.36,.36,.36)],10); c.loft("x",'grey_d',Matrix.Translation((x,y,.5)) @ R(math.pi/2,4,'Y'),[(-.38,.14,.14),(.38,.14,.14)],8)
        for k in range(12): c.b('grey_d',x,-2.5+k*.45,1.15,.68,.18,.04)
    c.b('olive',0,0,.5,2.3,5.8,.75,.12); c.b('olive',0,.15,1.18,3.3,5.0,.28,.08); c.b('olive_d',0,-2.75,.75,2.2,.9,.5,.08,R(-.5,3,'X'))
    c.loft("x",'olive',Matrix.Translation((0,.3,1.44)),[(0,1.15,1.35),(.5,1.0,1.15),(.68,.75,.85)],8,2.6); c.b('olive_d',0,1.75,1.5,1.4,.6,.45,.06)
    c.limb("x",'olive_d',(0,-.8,1.75),(0,-4.6,1.95),.14,.10,10,.1); c.limb("x",'olive_d',(0,-4.5,1.945),(0,-4.95,1.97),.17,.17,10,.1); c.b('olive_d',0,-.95,1.52,.6,.4,.46,.08)
    c.cyl('olive_d',-.4,.5,2.1,.36,.1,10); c.cyl('black',.45,.35,2.1,.22,.12,8); c.rod('grey_d',(.45,.1,2.3),(.45,-.75,2.34),.035); c.rod('grey_d',(-.8,1.4,1.9),(-.8,1.5,3.4),.012)
    for x in (-.85,.85): c.b('lamp',x,-2.95,1.15,.2,.12,.16)
    for x in (-1,1):                                                    # white star on each side of the turret
        for k in range(5): c.b('white',x*1.05,.3+.13*math.cos(k*1.2566+1.57),1.72+.13*math.sin(k*1.2566+1.57),.06,.1,.1,.01,R(k*1.2566,3,'X'))
    c.done()
    c = P("Fountain"); n = 16                                           # stone ring, then tiers with a tooth on top
    def ringwall(col, r0, r1, z0, z1):
        V_, F = [], []
        for k in range(n):
            a = 2*math.pi*(k+.5)/n; q = (k+1) % n
            for r,z in ((r0,z0),(r1,z0),(r1,z1),(r0,z1)): V_.append(Vector((r*math.cos(a), r*math.sin(a), z)))
            for j in range(4): F.append((k*4+j, k*4+(j+1)%4, q*4+(j+1)%4, q*4+j))
        c._add(V_, F, "x", col)
    ringwall('stone',5.6,6.1,0,.55); ringwall('stone_d',5.5,6.2,.55,.65); c.cyl('stone_d',0,0,0,1.5,.35,12); c.cyl('stone',0,0,.35,.6,1.2,10,.45); c.cyl('stone_d',0,0,1.5,1.2,.25,12,2.0); c.cyl('sky',0,0,1.76,1.85,.03,12); c.cyl('stone',0,0,1.78,.3,.7,8); c.cyl('stone_d',0,0,2.45,.55,.14,10,.8)
    c.loft("x",'white',Matrix.Translation((0,0,2.4)),[(.55,.36,.32),(.8,.5,.42),(1.15,.52,.44),(1.4,.42,.36),(1.46,.25,.22)],10,2.6)
    for x in (-.2,.2): c.loft("x",'white',Matrix.Translation((x,0,2.5)),[(.05,.07,.08),(.3,.13,.16),(.6,.2,.25)],8)
    c.done()
    c = P("FountainWater"); c.cyl('sky',0,0,.36,5.62,.04,16)
    for a in range(10):                                                 # jets arching from the rim towards the middle
        t = a*math.pi/5; pts = [(4.9-2.9*q/8, .38+1.35*(1-(q/4-1)**2)) for q in range(9)]
        for (r0,z0),(r1,z1) in zip(pts, pts[1:]): c.limb("x",'sky',(r0*math.cos(t),r0*math.sin(t),z0),(r1*math.cos(t),r1*math.sin(t),z1),.045,.045,5,.02)
    c.done()
    W, H, T = 2.2, 2.5, .07
    c = P("Potty"); c.b('blue',-W/2+T/2,0,0,T,W,H); c.b('blue',W/2-T/2,0,0,T,W,H); c.b('blue',0,W/2-T/2,0,W-2*T,T,H)
    for x in (-1,1): c.b('blue_d',x*.81,-W/2+T/2,0,.46,T,H)                        # 1.16 m doorway
    c.b('blue_d',0,-W/2+T/2,2.36,1.2,T,.14); c.b('white',0,0,H,W+.12,W+.12,.1,.03); c.b('white',0,0,H+.1,W-.2,W-.2,.12,.05,None,.8); c.cyl('grey_d',.55,.55,H+.1,.06,.4,6)
    c.b('grey_d',0,.8,0,W-.16,.44,.42); c.cyl('black',0,.78,.42,.17,.015,10); c.ring("x",'white',(0,.78,.435),.2,.2,.04,.012,10,'xy'); c.cyl('white',-.94,.5,.8,.06,.12,8)
    for x in (-1,1): [c.b('blue_d',x*(W/2),-.75+k*.375,.2,.03,.08,2.0) for k in range(5)]
    c.done()
    c = P("Bench"); c.b('wood',0,-.12,.42,1.8,.14,.05); c.b('wood',0,.06,.42,1.8,.14,.05); c.b('wood',0,.22,.6,1.8,.04,.14); c.b('wood',0,.25,.8,1.8,.04,.14)
    for x in (-.7,.7): c.b('grey_d',x,0,0,.07,.42,.42); c.b('grey_d',x,.24,.4,.07,.05,.55)
    c.done()
    c = P("LampPost"); c.cyl('grey_d',0,0,0,.16,.3,8,.1); c.cyl('grey_d',0,0,.3,.06,3.4,8,.05); c.b('grey_d',0,0,3.7,.34,.34,.05); c.b('lamp',0,0,3.75,.26,.26,.36,.02); c.b('grey_d',0,0,4.1,.4,.4,.08,.02,None,.6); c.done()
    c = P("Tree"); c.limb("x",'wood_d',(0,0,0),(.05,0,1.9),.17,.11,7,.1); c.ball('green',0,0,2.6,1.15,1.1,.95,9,6); c.ball('green_l',.45,-.3,3.2,.8,.75,.65,8,5); c.ball('green_d',-.6,.35,2.35,.7,.7,.55,8,5); c.done()
    c = P("Hedge"); c.b('green_d',0,0,0,2.0,.7,1.0,.1); c.b('green',0,0,.12,1.94,.76,.8,.1); c.done()
    c = P("Planter"); c.b('stone',0,0,0,2.0,.7,.5,.03); c.b('wood_d',0,0,.46,1.8,.5,.05)
    for i in range(9): c.ball(('green','green_l','green_d')[i%3],-.8+i*.2,.06*(-1)**i,.6,.16,.16,.17,6,4); (c.ball(('red','yellow','pink')[i%3],-.8+i*.2,-.1*(-1)**i,.78,.06,.06,.05,6,4))
    c.done()
    c = P("ParkingStop"); c.b('yellow',0,0,0,1.8,.16,.12,.03); c.done()
