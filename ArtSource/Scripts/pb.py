import runpy
OUT = r"C:\Users\mario\AppData\Local\Temp\claude\s\979127444152\blender\out"
for set_name, fn, cols, sp in (("PRP_Medical", medical, 7, 2.6), ("PRP_Office", office, 8, 3.2), ("PRP_Outdoor", outdoor, 5, 9)):
    clean(); P.ALL = []; fn(); col = bpy.data.collections.new(set_name); bpy.context.scene.collection.children.link(col)
    for i, o in enumerate(P.ALL): col.objects.link(o); o.location = ((i % cols) * sp, -(i // cols) * sp, 0)
    if set_name == "PRP_Outdoor": next(o for o in P.ALL if o.name.endswith("FountainWater")).location = next(o for o in P.ALL if o.name.endswith("Fountain")).location
    cam = studio(); sc = bpy.context.scene; sc.eevee.taa_render_samples = 16
    for o in bpy.data.objects:
        if o.name == "PreviewFloor": o.scale = (20, 20, 1)
        if o.type == 'LIGHT': o.hide_render = True
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.7, .2, -.5); bpy.data.collections["_Preview"].objects.link(sun)
    rows = (len(P.ALL) - 1) // cols + 1; cx, cy = (cols - 1) * sp / 2, -(rows - 1) * sp / 2; cam.data.lens = 50; w = max(cols * sp, rows * sp * 1.5); cam.data.clip_end = 500
    shoot(cam, SRC + r"\Previews\%s.png" % set_name, 0, (1600, 900), w * 1.15, 0, w * .62, (cx, cy))
    bpy.ops.wm.save_as_mainfile(filepath=SRC + r"\Props\%s.blend" % set_name)
    runpy.run_path(SRC + r"\Scripts\export_to_unity.py")["export_to_unity"]()
    print(set_name, len(P.ALL), sum(len(o.data.polygons) for o in P.ALL), sorted([(len(o.data.polygons), o.name) for o in P.ALL])[-4:])
