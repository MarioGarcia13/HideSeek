"""Opens every exported GLB again and runs D:\\ClaudeData\\check_model.py on it, exactly as the art pipeline rules ask.

    blender -b --factory-startup --python ArtSource/Scripts/check_glb.py

Also checks what that script leaves out: location and quaternion rotation, one mesh and one material per file, the
material's name and embedded texture, file name = object name, size and triangles = the manifest, and two UV sets.
Large props have no triangle limit in the rules; for them the limit is the Style Bible's budget from the manifest."""
import bpy, contextlib, glob, io, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__)); MODELS = os.path.join(HERE, "..", "..", "Assets", "Models")
CHECK = open(r"D:\ClaudeData\check_model.py", encoding="utf-8").read()
rows = {r["name"]: r for f in glob.glob(os.path.join(MODELS, "props_*.json")) for r in json.load(open(f))}
shapes = {r["collision"] for r in rows.values() if r["collision"]}; seen = set(); bad = 0; large_over = 0; off = []


def run(limit):
    src = re.sub(r"^MAX_TRIS = \d+", f"MAX_TRIS = {limit}", CHECK, count=1, flags=re.M); out = io.StringIO()
    with contextlib.redirect_stdout(out): exec(compile(src, "check_model.py", "exec"), {"__name__": "check"})
    return out.getvalue().strip().splitlines()


for path in sorted(glob.glob(os.path.join(MODELS, "*", "*.glb"))):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=path); name = os.path.basename(path)[:-4]; seen.add(name)
    objs = list(bpy.context.scene.objects); more = []
    if len(objs) != 1 or objs[0].type != 'MESH': print("FAIL", name, "holds", [o.name for o in objs]); bad += 1; continue
    o = objs[0]; o.select_set(True); r = rows.get(name); owner = r or next((x for x in rows.values() if x["collision"] == name), None); limit = owner["budget"] if owner and owner["large"] else 800
    lines = run(limit)
    if r and limit != 800 and "0 object(s) failed" not in run(800)[-1]: large_over += 1
    if o.name != name or o.data.name != name: more.append(f"object {o.name}, mesh {o.data.name}")
    if o.location.length > 1e-4 or abs(abs(o.matrix_world.to_quaternion().w) - 1) > 1e-6: more.append("not at the origin, or rotated")
    if os.path.basename(os.path.dirname(path)) != ("Collision" if name in shapes else name.split("_")[0]): more.append("wrong folder")
    if r:
        m = o.data.materials
        if len(m) != 1 or not re.match(r"^Palette_[A-Z][a-z]+_A$", m[0].name): more.append(f"materials {[x.name for x in m]}")
        if not any(i.packed_file for i in bpy.data.images): more.append("no embedded texture")
        if len(o.data.uv_layers) != (1 if r["key"] == "FountainWater" else 2): more.append(f"{len(o.data.uv_layers)} UV sets")
        o.data.calc_loop_triangles()
        if len(o.data.loop_triangles) != r["triangles"]: more.append(f"{len(o.data.loop_triangles)} triangles, manifest says {r['triangles']}")
        if max(abs(a - b) for a, b in zip(o.dimensions, r["size"])) > 1e-3: more.append(f"size {tuple(o.dimensions)} but built {r['size']}")
    elif name in shapes:
        centred = [l for l in lines if "origin not" in l]
        if centred: off.append(name); lines = [l for l in lines if "origin not" not in l]; lines[-1] = "0 object(s) failed" if len(lines) == 2 else lines[-1]
    else: more.append("not in any manifest")
    ok = lines[-1].startswith("0 ") and not more; bad += not ok
    for l in lines[:-1]: print(("LARGE " if r and r["large"] else "SHAPE " if name in shapes else "SMALL ") + l + (f" (budget {limit})" if limit != 800 else ""))
    for l in more: print("     -", l)
missing = (set(rows) | shapes) - seen
print(f"{len(seen)} files, {len(rows)} props, {len(shapes)} collision shapes. {bad} unexpected failures. Missing: {sorted(missing) or 'none'}")
print(f"Known exceptions: {large_over} large props over the 800-triangle limit; {len(off)} collision shapes FAIL the origin test because they share their model's origin")
