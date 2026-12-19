R = Matrix.Rotation
def hider():
    c = Char("CHR_Hider"); Z = Matrix()
    # hoodie body
    c.loft("Chest", 'teal', Z, [(.98,.215,.165),(1.10,.222,.168),(1.18,.222,.16),(1.235,.19,.14),(1.27,.12,.10)], 10, 2.5)
    c.loft("Spine", 'teal', Z, [(.80,.212,.17),(.90,.215,.172),(1.0,.215,.166)], 10, 2.5)
    c.loft("Spine", 'teal_dark', Z, [(.755,.195,.155),(.765,.218,.175),(.805,.218,.175),(.815,.205,.16)], 10, 2.5)
    c.loft("Hips", 'brown', Z, [(.66,.13,.11),(.70,.185,.145),(.80,.19,.15)], 10, 2.5)
    c.box("Spine", 'teal_dark', (0,-.172,.885), (.23,.035,.12), .012, taper=.78)          # front pocket
    c.both(lambda S,x: c.limb("Chest", 'cream', (.05*x,-.150,1.235), (.055*x,-.178,1.07), .010, .010, 6))   # hood strings
    # backpack
    c.box("Chest", 'mustard', (0,.200,1.03), (.27,.13,.33), .03, taper=.88)
    c.box("Chest", 'brown', (0,.268,.965), (.19,.045,.14), .015); c.box("Chest", 'brown', (0,.200,1.185), (.25,.14,.05), .015)
    c.both(lambda S,x: c.box("Chest", 'brown', (.135*x,-.160,1.11), (.042,.022,.21), .006, R(.12,3,'X')))
    c.both(lambda S,x: c.box("Chest", 'brown', (.135*x,.0,1.232), (.042,.30,.022), .006))
    # head: hood with the face showing
    c.loft("Neck", 'teal_dark', Z, [(1.21,.15,.13),(1.27,.165,.145),(1.33,.14,.125)], 10)
    c.blob("Head", 'teal', (0,.035,1.555), (.245,.225,.25), 12, 8, 2.3, 2.3)
    c.blob("Head", 'skin', (0,-.075,1.535), (.185,.155,.185), 12, 8, 2.4, 2.4)
    c.ring("Head", 'teal_dark', (0,-.135,1.54), .205, .205, .022, .035, 14)
    c.both(lambda S,x: c.blob("Head", 'teal', (.15*x,.03,1.765), (.062,.035,.062), 8, 5))                # ears on the hood
    c.both(lambda S,x: c.blob("Head", 'pink', (.15*x,.005,1.765), (.036,.02,.036), 8, 5))
    c.both(lambda S,x: c.blob("Head", 'white', (.078*x,-.218,1.555), (.050,.022,.060), 10, 6))
    c.both(lambda S,x: c.blob("Head", 'black', (.078*x+.012,-.236,1.552), (.026,.012,.034), 8, 5))         # glancing sideways
    c.both(lambda S,x: c.box("Head", 'hair', (.08*x,-.222,1.643), (.07,.02,.017), .005, R(.28*x,3,'Y')))    # worried brows
    c.blob("Head", 'skin', (0,-.238,1.495), (.02,.018,.018), 6, 4); c.blob("Head", 'red_dark', (0,-.222,1.437), (.022,.012,.016), 8, 4)
    def side(S,x):
        a = lambda v: sd(v,x)
        c.blob("UpperArm."+S, 'teal', a(SH)-Vector((.012*x,0,.012)), (.078,.085,.078), 8, 6); c.limb("UpperArm."+S, 'teal', a(SH), a(EL), .078, .070)
        c.blob("LowerArm."+S, 'teal', a(EL), (.071,.071,.071), 8, 5); c.limb("LowerArm."+S, 'teal', a(EL), a(EL.lerp(WR,.82)), .070, .066)
        c.limb("LowerArm."+S, 'teal_dark', a(EL.lerp(WR,.80)), a(EL.lerp(WR,.96)), .071, .064); hand(c,'skin',S,x,1.12)
        c.blob("UpperLeg."+S, 'brown', a(HIP), (.095,.1,.09), 8, 5); c.limb("UpperLeg."+S, 'brown', a(HIP), a(KN), .095, .080)
        c.blob("LowerLeg."+S, 'brown', a(KN), (.081,.081,.081), 8, 5); c.limb("LowerLeg."+S, 'brown', a(KN), a(AN+Vector((0,0,.05))), .079, .072)
        c.limb("LowerLeg."+S, 'cream', a(AN+Vector((0,0,.055))), a(AN+Vector((0,0,-.01))), .060, .060)
        c.box("Foot."+S, 'white', (.115*x,-.037,.0225), (.134,.262,.045), .014)
        c.blob("Foot."+S, 'mustard', (.115*x,-.035,.065), (.073,.134,.068), 10, 6, 2.5, 2.4); c.box("Foot."+S, 'white', (.115*x,-.085,.118), (.06,.07,.016), .005, R(.45,3,'X'))
    c.both(side); return c.finish()

def seeker():
    c = Char("CHR_Seeker"); Z = Matrix()
    c.loft("Chest", 'red', Z, [(.98,.225,.165),(1.10,.248,.178),(1.19,.245,.168),(1.245,.20,.145),(1.275,.12,.10)], 10, 2.7)
    c.loft("Spine", 'red', Z, [(.83,.205,.16),(.90,.210,.163),(1.0,.228,.166)], 10, 2.7)
    c.loft("Hips", 'navy', Z, [(.66,.13,.11),(.70,.185,.145),(.80,.195,.152)], 10, 2.6)
    c.loft("Hips", 'black', Z, [(.785,.205,.163),(.79,.212,.17),(.84,.212,.17),(.845,.205,.163)], 10, 2.6)
    c.box("Hips", 'mustard', (0,-.176,.815), (.075,.022,.055), .007)
    c.box("Hips", 'grey', (.19,-.06,.80), (.055,.09,.09), .012)                                   # belt pouch
    c.box("Chest", 'red_dark', (0,-.172,1.06), (.018,.02,.32), .004)                               # zip
    c.box("Chest", 'mustard', (.115,-.182,1.135), (.07,.016,.07), .012)                            # badge
    c.box("Chest", 'cream', (0,.178,1.10), (.26,.016,.05), .005); c.box("Chest", 'cream', (0,.172,.99), (.26,.016,.05), .005)
    c.loft("Neck", 'skin', Z, [(1.22,.075,.075),(1.36,.075,.075)], 8); c.loft("Chest", 'red_dark', Z, [(1.23,.135,.115),(1.27,.14,.12),(1.315,.115,.10)], 10)
    c.blob("Head", 'skin', (0,0,1.54), (.205,.195,.225), 12, 8, 2.6, 2.5)
    c.both(lambda S,x: c.blob("Head", 'skin', (.208*x,.005,1.53), (.028,.04,.052), 6, 5))
    # hair
    c.blob("Head", 'hair', (0,.045,1.63), (.222,.185,.155), 12, 7, 2.5, 2.4); c.blob("Head", 'hair', (0,.085,1.53), (.205,.14,.16), 10, 6, 2.5, 2.4)
    for sx, sy, a, t in ((-.12,-.07,-.35,.5),(0,-.085,0,.55),(.12,-.07,.35,.5),(-.07,.03,-.2,.15),(.07,.03,.2,.15)):
        M = Matrix.Translation((sx,sy,1.725)) @ R(a,4,'Y') @ R(t,4,'X'); c.loft("Head", 'hair', M, [(-.04,.055,.055),(.02,.045,.045),(.085,.008,.008)], 6)
    # head torch
    c.ring("Head", 'black', (0,.022,1.655), .234, .226, .008, .022, 14, 'xy'); c.limb("Head", 'grey', (0,-.190,1.655), (0,-.250,1.655), .052, .058, 10, .1)
    c.limb("Head", 'lamp', (0,-.250,1.655), (0,-.262,1.655), .045, .042, 10, .1)
    # face: narrowed eyes, heavy brows, grin
    c.both(lambda S,x: c.blob("Head", 'white', (.080*x,-.180,1.545), (.050,.022,.040), 10, 6))
    c.both(lambda S,x: c.blob("Head", 'black', (.072*x,-.199,1.541), (.021,.011,.025), 8, 5))
    c.both(lambda S,x: c.box("Head", 'hair', (.082*x,-.196,1.588), (.105,.030,.027), .007, R(-.30*x,3,'Y')))
    c.blob("Head", 'skin', (0,-.205,1.495), (.026,.026,.028), 6, 4)
    c.box("Head", 'red_dark', (0,-.186,1.422), (.115,.022,.036), .009); c.box("Head", 'white', (0,-.195,1.429), (.095,.014,.014), .003)
    def side(S,x):
        a = lambda v: sd(v,x)
        c.blob("UpperArm."+S, 'red', a(SH)-Vector((.012*x,0,.012)), (.085,.092,.085), 8, 6); c.limb("UpperArm."+S, 'red', a(SH), a(EL), .084, .072)
        c.blob("LowerArm."+S, 'red', a(EL), (.073,.073,.073), 8, 5); c.limb("LowerArm."+S, 'red', a(EL), a(EL.lerp(WR,.7)), .072, .066)
        c.limb("UpperArm."+S, 'cream', a(SH.lerp(EL,.45)), a(SH.lerp(EL,.62)), .084, .082, 8, .1)
        c.limb("LowerArm."+S, 'black', a(EL.lerp(WR,.68)), a(EL.lerp(WR,.97)), .078, .070); hand(c,'orange',S,x,1.25)
        c.blob("UpperLeg."+S, 'navy', a(HIP), (.097,.102,.09), 8, 5); c.limb("UpperLeg."+S, 'navy', a(HIP), a(KN), .097, .080)
        c.blob("LowerLeg."+S, 'navy', a(KN), (.081,.081,.081), 8, 5); c.box("LowerLeg."+S, 'grey', (.11*x,-.092,.42), (.10,.03,.12), .012)
        c.limb("LowerLeg."+S, 'navy', a(KN), a(AN+Vector((0,0,.13))), .079, .070); c.limb("LowerLeg."+S, 'black', a(AN+Vector((0,0,.14))), a(AN), .082, .074)
        c.box("Foot."+S, 'grey', (.115*x,-.037,.0225), (.146,.276,.045), .014); c.blob("Foot."+S, 'black', (.115*x,-.035,.07), (.080,.142,.074), 10, 6, 2.6, 2.4)
    c.both(side); return c.finish()
