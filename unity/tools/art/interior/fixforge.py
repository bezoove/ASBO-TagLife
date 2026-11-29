"""
Fixture forge: the household fittings and furniture for every interior, modelled in Blender (bpy) as real shapes
(bevelled, lathed, lofted, subdivided) instead of boxes, then written out as tiny .bytes meshes the game reads
straight into its building meshes (one draw per material per house, as before).

    python3 -I fixforge.py <out dir: unity/Assets/Resources/Fixtures>

Frame (Blender): metres, origin on the floor at the item's centre, front towards +Y, up +Z.
Written for Unity: (x, z, y), winding flipped. No UVs: the game projects its scanned surfaces in metres, the same as
everything else built in code, so fabric, wood and tiles match the room around them.
Each mesh keeps its parts by *slot* (ceramic, chrome, fabric, ...); the game picks the material for each slot per
household (their sofa colour, their bedding, their era).
"""
import bpy, bmesh, math, struct, sys, os
from mathutils import Vector, Matrix

OUT = sys.argv[-1] if len(sys.argv) > 1 and not sys.argv[-1].endswith('.py') else 'out'
os.makedirs(OUT, exist_ok=True)


# ---------------------------------------------------------------------------------------------------------- scene helpers
def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)


def obj_from_bm(bm, slot, name='part'):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    o['slot'] = slot
    return o


def rbox(slot, cx, cy, z0, w, d, h, bev=0.02, seg=3, sub=0, smooth=True):
    """A rounded box: centre (cx, cy), from z0 up h, w along x, d along y."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((cx + v.co.x * w, cy + v.co.y * d, z0 + (v.co.z + 0.5) * h))
    o = obj_from_bm(bm, slot)
    if bev > 0:
        m = o.modifiers.new('b', 'BEVEL'); m.width = min(bev, w * 0.49, d * 0.49, h * 0.49); m.segments = seg; m.limit_method = 'NONE'
    if sub: s = o.modifiers.new('s', 'SUBSURF'); s.levels = sub; s.render_levels = sub
    o['smooth'] = smooth
    return o


def lathe(slot, prof, seg=24, cx=0.0, cy=0.0, sx=1.0, sy=1.0, z=0.0, smooth=True, cap_top=False):
    """Spin a profile [(r, z), ...] round the vertical; sx/sy squash it to an ellipse."""
    bm = bmesh.new(); rings = []
    for (r, h) in prof:
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            ring.append(bm.verts.new((cx + math.cos(a) * r * sx, cy + math.sin(a) * r * sy, z + h)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(seg):
            a, b = rings[k][i], rings[k][(i + 1) % seg]; c, d = rings[k + 1][(i + 1) % seg], rings[k + 1][i]
            if a.co == d.co and b.co == c.co: continue
            bm.faces.new((a, b, c, d))
    if prof[0][0] > 1e-4: bm.faces.new(list(reversed(rings[0])))
    if cap_top and prof[-1][0] > 1e-4: bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj_from_bm(bm, slot); o['smooth'] = smooth
    return o


def loft(slot, sections, seg=24, smooth=True, cap0=True, cap1=False):
    """Rings of points: sections = [(cx, cy, z, rx, ry, squareness), ...] -> a smooth skin (superellipse rings)."""
    bm = bmesh.new(); rings = []
    for (cx, cy, z, rx, ry, sq) in sections:
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; c, s = math.cos(a), math.sin(a)
            e = 2.0 / max(0.2, sq)  # superellipse: sq 1 = ellipse, higher = squarer
            x = math.copysign(abs(c) ** e, c) * rx; y = math.copysign(abs(s) ** e, s) * ry
            ring.append(bm.verts.new((cx + x, cy + y, z)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(seg):
            bm.faces.new((rings[k][i], rings[k][(i + 1) % seg], rings[k + 1][(i + 1) % seg], rings[k + 1][i]))
    if cap0: bm.faces.new(list(reversed(rings[0])))
    if cap1: bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj_from_bm(bm, slot); o['smooth'] = smooth
    return o


def tube(slot, pts, r, seg=8):
    """A pipe along a polyline (taps, rails, frames)."""
    bm = bmesh.new(); rings = []
    P = [Vector(p) for p in pts]
    for k, p in enumerate(P):
        t = (P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        u = t.cross(up).normalized(); v = t.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * i / seg) + v * math.sin(2 * math.pi * i / seg)) * r) for i in range(seg)])
    for k in range(len(rings) - 1):
        for i in range(seg): bm.faces.new((rings[k][i], rings[k][(i + 1) % seg], rings[k + 1][(i + 1) % seg], rings[k + 1][i]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj_from_bm(bm, slot); o['smooth'] = True
    return o


def cyl(slot, cx, cy, z0, r, h, seg=16, axis='Z', smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=h)
    rot = {'Z': Matrix.Identity(4), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
    bmesh.ops.transform(bm, matrix=rot, verts=bm.verts)
    off = Vector((cx, cy, z0 + h / 2)) if axis == 'Z' else Vector((cx, cy, z0))
    for v in bm.verts: v.co += off
    o = obj_from_bm(bm, slot); o['smooth'] = smooth
    return o


def hollow_top(o, inset, depth, slot=None):
    """Sink a cavity into the top face (bath, basin, sink, tray): inset then push down."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me)
    top = max(bm.faces, key=lambda f: f.calc_center_median().z * 100 + f.calc_area())
    r = bmesh.ops.inset_region(bm, faces=[top], thickness=inset, depth=0)
    bmesh.ops.translate(bm, vec=(0, 0, -depth), verts=list({v for f in [top] for v in f.verts}))
    bm.to_mesh(me); bm.free()


# ---------------------------------------------------------------------------------------------------------- export
PREVIEW = os.environ.get('FIX_PREVIEW')
# triangle budgets: these get baked into every house in the scene, so they're kept lean (phones, and the download size)
BUDGET = {'basin': 500, 'bath': 500, 'sofa_arm': 260, 'sofa_base': 220, 'sofa_seat': 200, 'sofa_back': 200, 'throw_cushion': 160,
          'pillow': 160, 'bed_duvet': 500, 'office_chair': 700, 'tv_crt': 600, 'cooker': 700, 'radiator': 500, 'chair': 400, 'plant': 300,
          'drinks_fridge': 1200, 'cafe_table': 300, 'hanger_top': 160, 'trainers': 240, 'laundry_basket': 200, 'chiller': 700, 'fire_kit': 900, 'hospital_bed': 900, 'shower': 400, 'washer': 450, 'stool': 200, 'lamp_standard': 200, 'lamp_table': 200, 'sofa_feet': 60, 'bed_base': 200, 'bed_mattress': 160, 'fridge': 300}
COL = {'ceramic': (0.95, 0.95, 0.93), 'chrome': (0.75, 0.77, 0.8), 'seat': (0.98, 0.98, 0.98), 'panel': (0.92, 0.92, 0.92), 'glass': (0.6, 0.75, 0.8),
       'fabric': (0.35, 0.4, 0.55), 'cushion': (0.45, 0.5, 0.65), 'leg': (0.2, 0.15, 0.1), 'frame': (0.45, 0.32, 0.2), 'sheet': (0.95, 0.95, 0.95),
       'duvet': (0.55, 0.65, 0.8), 'pillow': (0.97, 0.97, 0.95), 'plastic': (0.12, 0.12, 0.13), 'screen': (0.03, 0.04, 0.05), 'white': (0.93, 0.93, 0.95),
       'trim': (0.5, 0.5, 0.52), 'hob': (0.05, 0.05, 0.05), 'wood': (0.5, 0.35, 0.2), 'metal': (0.25, 0.25, 0.27), 'shade': (0.9, 0.85, 0.7),
       'pot': (0.7, 0.4, 0.25), 'leaf': (0.2, 0.5, 0.2), 'label': (0.8, 0.3, 0.2), 'cap': (0.9, 0.9, 0.9), 'strip': (1, 1, 0.9), 'glow': (1, 1, 0.8), 'steel': (0.6, 0.62, 0.65), 'dark': (0.1, 0.1, 0.1), 'helmet': (0.95, 0.85, 0.1), 'tunic': (0.15, 0.15, 0.12), 'hivis': (0.9, 0.95, 0.3), 'boot': (0.05, 0.05, 0.05), 'blanket': (0.4, 0.55, 0.8), 'body': (0.7, 0.1, 0.1), 'goods': (0.9, 0.5, 0.2), 'bag': (0.05, 0.05, 0.06), 'card': (0.65, 0.5, 0.33), 'shoe': (0.95, 0.95, 0.95), 'sole': (0.2, 0.2, 0.2), 'paper': (0.9, 0.9, 0.85), 'plastic2': (0.85, 0.85, 0.9), 'oil': (0.8, 0.6, 0.1), 'food': (0.8, 0.55, 0.25), 'can': (0.7, 0.1, 0.1), 'menu': (0.15, 0.15, 0.2), 'top': (0.9, 0.9, 0.88), 'fabric2': (0.3, 0.3, 0.35), 'lens': (0.05, 0.05, 0.08), 'clear': (0.8, 0.85, 0.9), 'frame': (0.1, 0.1, 0.1), 'gold': (0.9, 0.7, 0.2), 'strap': (0.15, 0.15, 0.15)}


def preview(name):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'OBJECT'; sc.display.shading.show_shadows = True
    sc.render.resolution_x = 360; sc.render.resolution_y = 360; sc.render.filepath = os.path.join(OUT, '_pv_' + name + '.png')
    mn = Vector((9, 9, 9)); mx = Vector((-9, -9, -9))
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        o.color = (*COL.get(o.get('slot', ''), (0.7, 0.7, 0.7)), 1)
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    ctr = (mn + mx) / 2; r = max((mx - mn).length, 0.3)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); bpy.context.collection.objects.link(cam); sc.camera = cam
    cam.location = ctr + Vector((0.75, 1.3, 0.75)).normalized() * r * 1.5
    cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def export(name, tri_budget=None):
    """Join everything, apply modifiers, triangulate, group by slot, write <name>.bytes."""
    budget = tri_budget or BUDGET.get(name)
    if budget:
        dg0 = bpy.context.evaluated_depsgraph_get(); tot = 0
        for o in bpy.data.objects:
            if o.type == 'MESH': me = o.evaluated_get(dg0).to_mesh(); tot += sum(len(p.vertices) - 2 for p in me.polygons); o.evaluated_get(dg0).to_mesh_clear()
        if tot > budget:
            r = budget / tot
            for o in bpy.data.objects:
                if o.type == 'MESH': d = o.modifiers.new('dec', 'DECIMATE'); d.ratio = max(0.08, r)
    if PREVIEW: preview(name)
    dg = bpy.context.evaluated_depsgraph_get()
    slots = {}  # slot -> list of (verts, normals, tris)
    V, Nn, groups = [], [], {}
    for o in list(bpy.data.objects):
        if o.type != 'MESH': continue
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces)
        smooth = bool(o.get('smooth', True)); slot = o.get('slot', 'body')
        if tri_budget is None: pass
        bm.normal_update()
        g = groups.setdefault(slot, [])
        mw = o.matrix_world
        for f in bm.faces:
            idx = []
            for v in f.verts:
                p = mw @ v.co
                n = (mw.to_3x3() @ (v.normal if smooth else f.normal)).normalized()
                V.append((p.x, p.z, p.y)); Nn.append((n.x, n.z, n.y)); idx.append(len(V) - 1)
            g.append((idx[0], idx[2], idx[1]))  # flipped for Unity
        bm.free(); ev.to_mesh_clear()
    # weld identical (pos, normal) pairs
    key = {}; remap = []; V2, N2 = [], []
    for i, (p, n) in enumerate(zip(V, Nn)):
        k = (round(p[0], 4), round(p[1], 4), round(p[2], 4), round(n[0], 2), round(n[1], 2), round(n[2], 2))
        j = key.get(k)
        if j is None: j = len(V2); key[k] = j; V2.append(p); N2.append(n)
        remap.append(j)
    with open(os.path.join(OUT, name + '.bytes'), 'wb') as fh:
        fh.write(b'FIX1'); fh.write(struct.pack('<I', len(V2)))
        for p in V2: fh.write(struct.pack('<3f', *p))
        for n in N2: fh.write(struct.pack('<3f', *n))
        fh.write(struct.pack('<I', len(groups)))
        tot = 0
        for slot, tris in groups.items():
            b = slot.encode(); fh.write(struct.pack('<B', len(b))); fh.write(b)
            fh.write(struct.pack('<I', len(tris) * 3))
            for t in tris: fh.write(struct.pack('<3H' if len(V2) < 65535 else '<3I', *(remap[i] for i in t)))
            tot += len(tris)
    print(f'{name}: {len(V2)} verts, {tot} tris, slots {list(groups)}')
    clear()


# ---------------------------------------------------------------------------------------------------------- the pieces
def toilet():
    # close-coupled pan: a lofted bowl, wider at the rim, a foot that narrows to the floor, the trap bulge at the back
    S = []
    for z, rx, ry, cy, sq in [(0.0, 0.13, 0.17, 0.02, 1.6), (0.12, 0.12, 0.17, 0.03, 1.5), (0.26, 0.15, 0.22, 0.06, 1.2),
                              (0.36, 0.18, 0.26, 0.08, 1.05), (0.395, 0.185, 0.265, 0.08, 1.0), (0.40, 0.18, 0.26, 0.08, 1.0)]:
        S.append((0.0, cy, z, rx, ry, sq))
    pan = loft('ceramic', S, seg=18, cap1=True)
    s = pan.modifiers.new('s', 'SUBSURF'); s.levels = 1
    hollow_top(pan, 0.035, 0.16)
    # the back of the pan running into the wall: a block the cistern sits on
    rbox('ceramic', 0.0, -0.17, 0.0, 0.2, 0.16, 0.4, bev=0.05, seg=4)
    # seat ring and lid (lid up against the cistern)
    ring = lathe('seat', [(0.125, 0.0), (0.175, 0.0), (0.185, 0.012), (0.175, 0.024), (0.125, 0.024), (0.12, 0.012), (0.125, 0.0)],
                 seg=20, cy=0.085, sx=1.0, sy=1.42, z=0.402)
    lathe('seat', [(0.0, 0.0), (0.18, 0.0), (0.188, 0.01), (0.18, 0.02), (0.0, 0.024)], seg=20, cy=0.08, sx=1.0, sy=1.42, z=0.426)  # lid down
    # cistern: a soft-edged box, lid slightly proud, chrome lever on the left
    rbox('ceramic', 0.0, -0.205, 0.40, 0.4, 0.17, 0.37, bev=0.03, seg=4)
    rbox('ceramic', 0.0, -0.205, 0.765, 0.42, 0.19, 0.03, bev=0.012, seg=3)
    tube('chrome', [(-0.14, -0.115, 0.72), (-0.14, -0.105, 0.72), (-0.08, -0.105, 0.72)], 0.008)
    cyl('chrome', -0.14, -0.115, 0.712, 0.016, 0.016, seg=12, axis='Z')
    export('toilet')


def basin():
    # pedestal basin: a lathed bowl squashed to a rounded oblong, a tapering column, two pillar taps
    bowl = rbox('ceramic', 0.0, 0.0, 0.70, 0.56, 0.44, 0.16, bev=0.06, seg=5)
    hollow_top(bowl, 0.05, 0.12)
    lathe('ceramic', [(0.0, 0.0), (0.12, 0.0), (0.11, 0.05), (0.08, 0.3), (0.075, 0.6), (0.1, 0.7), (0.0, 0.7)], seg=20, cy=-0.05, sx=1.0, sy=0.8)
    for x in (-0.15, 0.15):
        lathe('chrome', [(0.0, 0.0), (0.022, 0.0), (0.016, 0.02), (0.013, 0.07), (0.02, 0.08), (0.03, 0.095), (0.0, 0.105)], seg=12, cx=x, cy=-0.16, z=0.86)
        tube('chrome', [(x, -0.16, 0.92), (x, -0.12, 0.93), (x, -0.1, 0.915)], 0.007)
    cyl('chrome', 0.0, 0.02, 0.749, 0.022, 0.004, seg=12)  # plug
    export('basin')


def bath():
    # a 1.7 m acrylic bath: rolled rim, sloped back end inside, bath panel along the front, mixer on the wall end
    tub = rbox('ceramic', 0.0, 0.0, 0.0, 0.72, 1.7, 0.56, bev=0.04, seg=4)
    hollow_top(tub, 0.07, 0.42)
    rbox('panel', 0.355, 0.0, 0.02, 0.025, 1.66, 0.5, bev=0.008, seg=2)  # front panel (side +x faces the room)
    lathe('chrome', [(0.0, 0.0), (0.03, 0.0), (0.028, 0.03), (0.0, 0.035)], seg=12, cy=-0.8, z=0.56)
    tube('chrome', [(0.0, -0.8, 0.59), (0.0, -0.78, 0.66), (0.0, -0.7, 0.68), (0.0, -0.66, 0.64)], 0.012)
    for x in (-0.12, 0.12): lathe('chrome', [(0.0, 0.0), (0.022, 0.0), (0.03, 0.03), (0.02, 0.06), (0.0, 0.065)], seg=10, cx=x, cy=-0.8, z=0.56)
    cyl('chrome', 0.0, -0.66, 0.143, 0.025, 0.004, seg=12)
    export('bath')


def shower():
    tray = rbox('ceramic', 0.0, 0.0, 0.0, 0.9, 0.9, 0.08, bev=0.015, seg=2)
    hollow_top(tray, 0.04, 0.03)
    cyl('chrome', 0.0, 0.0, 0.05, 0.04, 0.004, seg=16)
    # a glass corner: two panes in thin chrome frames, the riser rail and head on the back wall
    rbox('glass', 0.0, 0.445, 0.08, 0.9, 0.008, 1.85, bev=0.0)
    rbox('glass', 0.445, 0.0, 0.08, 0.008, 0.9, 1.85, bev=0.0)
    for (a, b) in [((0.45, 0.45, 0.08), (0.45, 0.45, 1.93)), ((-0.45, 0.45, 0.08), (-0.45, 0.45, 1.93)), ((0.45, -0.45, 0.08), (0.45, -0.45, 1.93)),
                   ((-0.45, 0.45, 1.93), (0.45, 0.45, 1.93)), ((0.45, -0.45, 1.93), (0.45, 0.45, 1.93))]:
        tube('chrome', [a, b], 0.012, seg=6)
    tube('chrome', [(0.0, -0.43, 1.0), (0.0, -0.43, 1.95)], 0.012)
    tube('chrome', [(0.0, -0.43, 1.85), (0.0, -0.36, 1.86)], 0.01)
    lathe('chrome', [(0.0, 0.0), (0.05, 0.0), (0.05, 0.01), (0.012, 0.04)], seg=16, cy=-0.33, z=1.83)
    rbox('chrome', 0.0, -0.44, 1.05, 0.12, 0.04, 0.06, bev=0.01)
    export('shower')


def sofa_parts():
    # sofas are built to any width from parts: an arm (left; the game mirrors it), a 1 m run of base, seat and back cushion
    rbox('fabric', 0.0, 0.0, 0.1, 0.18, 0.86, 0.52, bev=0.07, seg=4, sub=1)
    rbox('fabric', 0.0, 0.0, 0.58, 0.2, 0.88, 0.06, bev=0.03, seg=3)
    export('sofa_arm')
    rbox('fabric', 0.0, 0.0, 0.1, 1.0, 0.86, 0.26, bev=0.03, seg=2)
    rbox('fabric', 0.0, -0.36, 0.36, 1.0, 0.16, 0.42, bev=0.06, seg=3, sub=1)
    export('sofa_base')
    rbox('cushion', 0.0, 0.07, 0.36, 0.98, 0.64, 0.14, bev=0.06, seg=4, sub=1)
    export('sofa_seat')
    c = rbox('cushion', 0.0, -0.22, 0.48, 0.96, 0.17, 0.42, bev=0.075, seg=4, sub=1); c.rotation_euler = (math.radians(-10), 0, 0)
    export('sofa_back')
    for x in (-0.45, 0.45):
        for y in (-0.36, 0.36): lathe('leg', [(0.0, 0.0), (0.016, 0.0), (0.024, 0.1), (0.0, 0.1)], seg=8, cx=x, cy=y)
    export('sofa_feet')
    # a throw cushion, plumped, a bit squashed
    p = rbox('cushion', 0.0, 0.0, 0.0, 0.42, 0.13, 0.4, bev=0.06, seg=3, sub=1); p.scale = (1, 1, 1)
    export('throw_cushion')


def bed_parts():
    # 1 m wide pieces (the game stretches them to single, double, king): base, mattress, duvet, and a pillow
    rbox('frame', 0.0, 0.0, 0.08, 1.0, 2.0, 0.22, bev=0.02, seg=2)
    rbox('frame', 0.0, -0.98, 0.08, 1.04, 0.06, 0.98, bev=0.02, seg=2)  # headboard
    for x in (-0.47, 0.47):
        for y in (-0.95, 0.95): rbox('frame', x, y, 0.0, 0.05, 0.05, 0.1, bev=0.008, seg=1)
    export('bed_base')
    rbox('sheet', 0.0, 0.0, 0.30, 0.98, 1.96, 0.2, bev=0.06, seg=4)
    export('bed_mattress')
    # the duvet: a thick soft slab over the bottom two-thirds, turned back at the top, hanging down the sides
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=14, y_segments=18, size=0.5)
    for v in bm.verts:
        x, y = v.co.x * 2, v.co.y * 2  # -1..1
        X = x * 0.56; Y = -0.3 + (y + 1) * 0.68
        edge = max(0.0, abs(x) - 0.82) / 0.18
        z = 0.52 + 0.04 * math.cos(x * 1.4) + 0.012 * math.sin(y * 9 + x * 3) - 0.3 * edge ** 1.6
        X = X * (1 - 0.06 * edge)
        v.co = Vector((X, Y, z))
    o = obj_from_bm(bm, 'duvet'); o['smooth'] = True
    sol = o.modifiers.new('t', 'SOLIDIFY'); sol.thickness = 0.06; sol.offset = -1
    rbox('duvet', 0.0, -0.3, 0.5, 1.1, 0.12, 0.08, bev=0.035, seg=3)  # the turned-back fold
    export('bed_duvet')
    p = rbox('pillow', 0.0, 0.0, 0.0, 0.62, 0.38, 0.13, bev=0.06, seg=3, sub=1)
    export('pillow')


def tellies():
    # a tube telly: deep tapered back, curved screen in a bezel, on a little stand with a video underneath
    rbox('plastic', 0.0, 0.0, 0.0, 0.62, 0.42, 0.5, bev=0.04, seg=3)
    back = loft('plastic', [(0.0, 0.0, 0.0, 0.29, 0.23, 1.8), (0.0, 0.0, 0.12, 0.22, 0.18, 1.6), (0.0, 0.0, 0.22, 0.12, 0.1, 1.4)], seg=20, cap0=False, cap1=True)
    back.rotation_euler = (math.radians(90), 0, 0); back.location = (0, -0.2, 0.25)
    scr = rbox('screen', 0.0, 0.205, 0.07, 0.5, 0.02, 0.37, bev=0.03, seg=3, sub=1)
    for i in range(3): cyl('chrome', 0.2 + i * 0.03, 0.21, 0.035, 0.008, 0.01, seg=8, axis='Y')
    export('tv_crt')
    rbox('plastic', 0.0, 0.0, 0.0, 0.36, 0.22, 0.02, bev=0.006, seg=2)
    rbox('plastic', 0.0, -0.02, 0.02, 0.06, 0.04, 0.14, bev=0.01, seg=2)
    rbox('plastic', 0.0, 0.0, 0.14, 1.1, 0.05, 0.64, bev=0.008, seg=2)
    rbox('screen', 0.0, 0.026, 0.155, 1.08, 0.002, 0.61, bev=0.0)
    export('tv_flat')


def appliances():
    # fridge-freezer: two doors with recessed grip handles, rounded top, little feet
    rbox('white', 0.0, 0.0, 0.03, 0.6, 0.62, 1.72, bev=0.02, seg=3)
    rbox('white', 0.0, 0.322, 0.66, 0.594, 0.03, 1.06, bev=0.01, seg=2)
    rbox('white', 0.0, 0.322, 0.04, 0.594, 0.03, 0.6, bev=0.01, seg=2)
    rbox('trim', 0.0, 0.336, 0.645, 0.6, 0.004, 0.012, bev=0.0)
    rbox('chrome', 0.26, 0.345, 1.0, 0.025, 0.02, 0.32, bev=0.008, seg=2)
    rbox('chrome', 0.26, 0.345, 0.45, 0.025, 0.02, 0.14, bev=0.008, seg=2)
    export('fridge')
    # washing machine: porthole door with chrome ring and glass, the soap drawer, a dial
    rbox('white', 0.0, 0.0, 0.0, 0.6, 0.58, 0.85, bev=0.02, seg=3)
    ring = lathe('chrome', [(0.16, 0.0), (0.2, 0.0), (0.205, 0.02), (0.17, 0.035), (0.15, 0.03)], seg=28, z=0.0)
    ring.rotation_euler = (math.radians(-90), 0, 0); ring.location = (0, 0.29, 0.42)
    g = lathe('glass', [(0.0, 0.0), (0.15, 0.0), (0.12, 0.05), (0.0, 0.06)], seg=24); g.rotation_euler = (math.radians(-90), 0, 0); g.location = (0, 0.3, 0.42)
    rbox('trim', -0.17, 0.29, 0.72, 0.2, 0.02, 0.08, bev=0.006, seg=1)
    cyl('trim', 0.18, 0.29, 0.76, 0.035, 0.03, seg=16, axis='Y')
    export('washer')
    # freestanding cooker: oven door with window and handle bar, grill, four rings on a black hob, knobs along the top
    rbox('white', 0.0, 0.0, 0.0, 0.6, 0.6, 0.9, bev=0.015, seg=2)
    rbox('hob', 0.0, 0.0, 0.9, 0.6, 0.6, 0.015, bev=0.004, seg=1)
    for x in (-0.14, 0.14):
        for y in (-0.13, 0.15):
            lathe('trim', [(0.0, 0.0), (0.085, 0.0), (0.085, 0.006), (0.06, 0.009), (0.0, 0.01)], seg=20, cx=x, cy=y, z=0.915)
    rbox('glass', 0.0, 0.302, 0.17, 0.42, 0.006, 0.3, bev=0.02, seg=2)
    tube('chrome', [(-0.24, 0.31, 0.56), (-0.24, 0.35, 0.56), (0.24, 0.35, 0.56), (0.24, 0.31, 0.56)], 0.01)
    rbox('glass', 0.0, 0.302, 0.62, 0.46, 0.006, 0.12, bev=0.01, seg=1)
    for i in range(5): cyl('trim', -0.2 + i * 0.1, 0.31, 0.83, 0.02, 0.025, seg=12, axis='Y')
    export('cooker')
    # double-panel radiator 0.6 x 1 m with the convector ribs, valves either end
    rbox('white', 0.0, 0.0, 0.15, 1.0, 0.025, 0.55, bev=0.01, seg=2)
    rbox('white', 0.0, -0.05, 0.15, 1.0, 0.025, 0.55, bev=0.01, seg=2)
    for i in range(28): rbox('white', -0.48 + i * 0.0355, 0.0145, 0.17, 0.012, 0.004, 0.51, bev=0.0)
    rbox('white', 0.0, -0.025, 0.69, 1.0, 0.07, 0.012, bev=0.004)
    for x in (-0.54, 0.54): lathe('chrome', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.05), (0.02, 0.06), (0.02, 0.1), (0.0, 0.1)], seg=10, cx=x, cy=-0.03, z=0.06)
    export('radiator')


def chairs():
    # dining chair: tapered legs, a padded seat, curved back rail and spindles
    for x in (-0.18, 0.18):
        for y in (-0.18, 0.18): lathe('wood', [(0.0, 0.0), (0.014, 0.0), (0.02, 0.4), (0.0, 0.42)], seg=8, cx=x, cy=y)
    rbox('wood', 0.0, 0.0, 0.4, 0.44, 0.42, 0.035, bev=0.012, seg=2)
    rbox('cushion', 0.0, 0.01, 0.435, 0.4, 0.38, 0.035, bev=0.015, seg=3)
    for x in (-0.18, 0.18): tube('wood', [(x, -0.19, 0.42), (x, -0.215, 0.7), (x, -0.23, 0.9)], 0.016, seg=8)
    rbox('wood', 0.0, -0.23, 0.78, 0.4, 0.03, 0.13, bev=0.012, seg=2)
    for x in (-0.09, 0.0, 0.09): tube('wood', [(x, -0.2, 0.47), (x, -0.22, 0.78)], 0.008, seg=6)
    export('chair')
    # office chair: five-star base on casters, gas strut, moulded seat and mesh back
    for i in range(5):
        a = 2 * math.pi * i / 5; ex, ey = math.cos(a) * 0.3, math.sin(a) * 0.3
        tube('plastic', [(0, 0, 0.09), (ex, ey, 0.07)], 0.018, seg=6)
        cyl('plastic', ex, ey, 0.0, 0.03, 0.025, seg=10, axis='X')
    lathe('chrome', [(0.0, 0.0), (0.028, 0.0), (0.028, 0.06), (0.018, 0.07), (0.018, 0.33), (0.0, 0.33)], seg=12, z=0.09)
    rbox('cushion', 0.0, 0.02, 0.42, 0.48, 0.46, 0.08, bev=0.035, seg=3, sub=1)
    c = rbox('cushion', 0.0, -0.24, 0.52, 0.44, 0.06, 0.52, bev=0.03, seg=3, sub=1); c.rotation_euler = (math.radians(-8), 0, 0)
    for x in (-0.25, 0.25):
        tube('plastic', [(x, 0.0, 0.45), (x, 0.02, 0.6), (x, 0.12, 0.62)], 0.014, seg=6)
    export('office_chair')
    # armchair-sized wingback? (sofa parts make the armchair); a bar / kitchen stool
    lathe('cushion', [(0.0, 0.0), (0.17, 0.0), (0.18, 0.04), (0.16, 0.07), (0.0, 0.07)], seg=20, z=0.68)
    for i in range(4):
        a = 2 * math.pi * i / 4 + math.pi / 4
        tube('chrome', [(math.cos(a) * 0.12, math.sin(a) * 0.12, 0.68), (math.cos(a) * 0.2, math.sin(a) * 0.2, 0.0)], 0.011, seg=6)
    lathe('chrome', [(0.15, 0.0), (0.16, 0.0), (0.16, 0.012), (0.15, 0.012)], seg=20, z=0.25)
    export('stool')


def lamps_and_bits():
    # standard lamp: weighted base, stem, pleated drum shade
    lathe('metal', [(0.0, 0.0), (0.14, 0.0), (0.14, 0.015), (0.06, 0.04), (0.012, 0.05), (0.012, 1.4), (0.0, 1.4)], seg=16)
    lathe('shade', [(0.17, 1.32), (0.19, 1.32), (0.13, 1.58), (0.11, 1.58)], seg=24)
    export('lamp_standard')
    lathe('ceramic', [(0.0, 0.0), (0.07, 0.0), (0.08, 0.04), (0.09, 0.14), (0.05, 0.24), (0.012, 0.26), (0.012, 0.3), (0.0, 0.3)], seg=16)
    lathe('shade', [(0.1, 0.28), (0.115, 0.28), (0.075, 0.44), (0.065, 0.44)], seg=20)
    export('lamp_table')
    # a kettle and a microwave for the worktop, a toaster
    lathe('plastic', [(0.0, 0.0), (0.085, 0.0), (0.095, 0.02), (0.09, 0.2), (0.07, 0.25), (0.0, 0.26)], seg=18)
    tube('plastic', [(0.0, -0.09, 0.05), (0.0, -0.15, 0.08), (0.0, -0.15, 0.2), (0.0, -0.07, 0.24)], 0.016, seg=8)
    tube('plastic', [(0.0, 0.09, 0.17), (0.0, 0.13, 0.22)], 0.012, seg=8)
    export('kettle')
    rbox('white', 0.0, 0.0, 0.0, 0.48, 0.36, 0.28, bev=0.015, seg=2)
    rbox('glass', -0.06, 0.181, 0.04, 0.3, 0.004, 0.2, bev=0.01)
    rbox('trim', 0.17, 0.181, 0.04, 0.1, 0.004, 0.2, bev=0.005)
    export('microwave')
    # a wall clock and a mirror frame are drawn in code; a house plant: a pot and a cluster of leaf blades
    lathe('pot', [(0.0, 0.0), (0.1, 0.0), (0.135, 0.22), (0.14, 0.25), (0.125, 0.25), (0.12, 0.23), (0.0, 0.23)], seg=18)
    import random; rnd = random.Random(7)
    for i in range(14):
        a = rnd.uniform(0, 2 * math.pi); t = rnd.uniform(0.25, 0.75); L = rnd.uniform(0.35, 0.6)
        base = Vector((math.cos(a) * 0.03, math.sin(a) * 0.03, 0.23)); tip = base + Vector((math.cos(a) * L * t, math.sin(a) * L * t, L))
        mid = (base + tip) / 2 + Vector((math.cos(a) * 0.08, math.sin(a) * 0.08, 0.05))
        bm = bmesh.new(); w = 0.035
        side = Vector((-math.sin(a), math.cos(a), 0)) * w
        vs = [bm.verts.new(base - side * 0.3), bm.verts.new(base + side * 0.3), bm.verts.new(mid + side), bm.verts.new(mid - side), bm.verts.new(tip)]
        bm.faces.new((vs[0], vs[1], vs[2], vs[3])); bm.faces.new((vs[3], vs[2], vs[4]))
        o = obj_from_bm(bm, 'leaf'); o['smooth'] = False
        sol = o.modifiers.new('t', 'SOLIDIFY'); sol.thickness = 0.004
    export('plant')


def shop_goods():
    # stock for the shelves, each 1 unit tall at its own proportions; the game scales and colours them ('label')
    rbox('label', 0.0, 0.0, 0.0, 0.7, 0.26, 1.0, bev=0.012, seg=1)                     # cereal / soap powder box
    export('goods_box')
    lathe('metal', [(0.0, 0.0), (0.42, 0.0), (0.46, 0.03), (0.46, 0.06), (0.0, 0.06)], seg=9)
    lathe('label', [(0.47, 0.06), (0.47, 0.94), (0.0, 0.94)], seg=9)
    lathe('metal', [(0.47, 0.94), (0.46, 0.97), (0.42, 1.0), (0.0, 1.0)], seg=9)
    export('goods_tin')
    lathe('label', [(0.0, 0.0), (0.3, 0.0), (0.32, 0.03), (0.32, 0.55), (0.25, 0.7), (0.11, 0.8), (0.1, 0.88)], seg=9)
    lathe('cap', [(0.1, 0.88), (0.115, 0.88), (0.115, 1.0), (0.0, 1.0)], seg=8)
    export('goods_bottle')
    lathe('glass', [(0.0, 0.0), (0.4, 0.0), (0.44, 0.06), (0.44, 0.7), (0.38, 0.8), (0.38, 0.84)], seg=9)
    lathe('label', [(0.445, 0.2), (0.445, 0.6)], seg=9)
    lathe('cap', [(0.4, 0.84), (0.41, 0.84), (0.41, 1.0), (0.0, 1.0)], seg=9)
    export('goods_jar')
    p = rbox('label', 0.0, 0.0, 0.0, 0.8, 0.3, 1.0, bev=0.1, seg=2)            # crisps packet: puffy
    export('goods_packet')
    rbox('label', 0.0, 0.0, 0.0, 0.62, 0.36, 0.86, bev=0.08, seg=3)
    tube('label', [(0.0, -0.1, 0.62), (0.0, -0.1, 0.84), (0.0, 0.08, 0.9), (0.0, 0.16, 0.86)], 0.06, seg=8)
    lathe('cap', [(0.0, 0.86), (0.1, 0.86), (0.1, 1.0), (0.0, 1.0)], seg=8, cy=0.14)
    export('goods_jug')


def shop_fittings():
    # a gondola shelf bay 1 m wide x 1.8 m: back panel, uprights, five shelves with price strips, kick plate (shelves +y side)
    rbox('frame', 0.0, -0.18, 0.0, 1.0, 0.03, 1.8, bev=0.0)
    for x in (-0.49, 0.49): rbox('frame', x, -0.15, 0.0, 0.03, 0.06, 1.85, bev=0.0)
    rbox('frame', 0.0, 0.02, 0.0, 1.0, 0.42, 0.14, bev=0.006, seg=1)
    for i in range(5):
        z = 0.14 + i * 0.34
        rbox('frame', 0.0, 0.0, z, 0.98, 0.38, 0.02, bev=0.0)
        rbox('strip', 0.0, 0.195, z - 0.025, 0.98, 0.012, 0.045, bev=0.0)
    export('gondola')
    # open-front multideck chiller: curved canopy with a lit header, four shelves, a deep well, side panels
    rbox('white', -0.62, 0.0, 0.0, 0.05, 0.85, 2.0, bev=0.02, seg=2); rbox('white', 0.62, 0.0, 0.0, 0.05, 0.85, 2.0, bev=0.02, seg=2)
    rbox('white', 0.0, -0.4, 0.0, 1.26, 0.06, 2.0, bev=0.01)
    rbox('white', 0.0, 0.05, 0.0, 1.26, 0.75, 0.5, bev=0.02, seg=2)
    rbox('glow', 0.0, 0.18, 1.88, 1.2, 0.5, 0.12, bev=0.03, seg=2)
    rbox('white', 0.0, 0.0, 1.98, 1.28, 0.86, 0.04, bev=0.02, seg=2)
    for i in range(4): rbox('metal', 0.0, -0.06 + i * 0.03, 0.62 + i * 0.32, 1.18, 0.5 - i * 0.06, 0.015, bev=0.003)
    rbox('glass', 0.0, 0.43, 0.5, 1.2, 0.006, 0.12, bev=0.0)
    export('chiller')
    # a till on the counter: the base drawer, a tilted screen, a little receipt printer, the card machine
    rbox('plastic', 0.0, 0.0, 0.0, 0.4, 0.38, 0.1, bev=0.012, seg=2)
    s = rbox('plastic', 0.0, -0.08, 0.1, 0.32, 0.03, 0.24, bev=0.01, seg=2); s.rotation_euler = (math.radians(-15), 0, 0)
    sc = rbox('screen', 0.0, -0.064, 0.115, 0.29, 0.004, 0.21, bev=0.0); sc.rotation_euler = (math.radians(-15), 0, 0)
    rbox('plastic', 0.14, 0.08, 0.1, 0.1, 0.14, 0.08, bev=0.012, seg=2)
    rbox('plastic', -0.26, 0.05, 0.0, 0.08, 0.16, 0.04, bev=0.01, seg=2)
    k = rbox('screen', -0.26, 0.09, 0.04, 0.06, 0.05, 0.003, bev=0.0)
    export('till')
    # a coat hanger with a top on it (clothes rails): shoulders, body, sleeves, all a single soft shape
    rbox('label', 0.0, 0.0, -0.72, 0.38, 0.05, 0.66, bev=0.02, seg=2)
    for sx in (-1, 1):
        sl = rbox('label', 0.0, 0.0, -0.3, 0.12, 0.05, 0.3, bev=0.02, seg=2); sl.rotation_euler = (0, math.radians(sx * 35), 0); sl.location = (sx * 0.24, 0, -0.05)
    rbox('label', 0.0, 0.0, -0.1, 0.42, 0.05, 0.08, bev=0.02, seg=2)
    tube('metal', [(-0.2, 0.0, 0.0), (0.0, 0.0, 0.08), (0.2, 0.0, 0.0)], 0.004, seg=4)
    tube('metal', [(0.0, 0.0, 0.08), (0.0, 0.0, 0.13), (0.03, 0.0, 0.15)], 0.003, seg=4)
    export('hanger_top')


def services():
    # a steel locker, single door 0.4 x 1.85 (front +y): louvres, a handle, a name card
    rbox('steel', 0.0, 0.0, 0.05, 0.4, 0.45, 1.8, bev=0.006, seg=1)
    rbox('steel', 0.0, 0.226, 0.08, 0.37, 0.012, 1.74, bev=0.004, seg=1)
    for i in range(5): rbox('dark', 0.0, 0.233, 1.5 + i * 0.03, 0.22, 0.004, 0.012, bev=0.0)
    rbox('dark', 0.15, 0.24, 0.95, 0.02, 0.02, 0.12, bev=0.004)
    rbox('white', 0.0, 0.233, 1.3, 0.12, 0.003, 0.05, bev=0.0)
    rbox('dark', 0.0, 0.0, 0.0, 0.38, 0.43, 0.05, bev=0.0)
    export('locker')
    # a fire kit peg: helmet on the shelf, tunic on its hook, leggings rolled down over the boots
    lathe('helmet', [(0.0, 0.0), (0.16, 0.0), (0.17, 0.02), (0.15, 0.05), (0.15, 0.1), (0.12, 0.17), (0.06, 0.21), (0.0, 0.22)], seg=20, z=1.88)
    lathe('dark', [(0.15, 0.0), (0.2, 0.0), (0.2, 0.012), (0.15, 0.012)], seg=20, z=1.88, sy=1.2)
    rbox('dark', 0.0, -0.05, 1.86, 0.5, 0.3, 0.02, bev=0.004)
    t = rbox('tunic', 0.0, 0.05, 0.85, 0.5, 0.22, 0.85, bev=0.08, seg=3, sub=1)
    rbox('hivis', 0.0, 0.162, 1.05, 0.5, 0.01, 0.05, bev=0.0); rbox('hivis', 0.0, 0.162, 0.95, 0.5, 0.01, 0.05, bev=0.0)
    for x in (-0.1, 0.1):
        lathe('boot', [(0.0, 0.0), (0.07, 0.0), (0.07, 0.06), (0.06, 0.3), (0.0, 0.3)], seg=12, cx=x, cy=0.05, sx=1.0, sy=1.6)
        lathe('tunic', [(0.075, 0.24), (0.085, 0.3), (0.075, 0.4), (0.0, 0.4)], seg=12, cx=x, cy=0.05, sx=1.0, sy=1.3)
    export('fire_kit')
    # a hospital bed: wheeled frame, raised back section, mattress, rails, a blanket
    for x in (-0.42, 0.42):
        for y in (-0.92, 0.92): cyl('dark', x, y, 0.0, 0.06, 0.04, seg=12, axis='X'); tube('steel', [(x, y, 0.06), (x, y, 0.42)], 0.02, seg=6)
    rbox('steel', 0.0, 0.0, 0.42, 0.9, 2.0, 0.06, bev=0.01)
    rbox('sheet', 0.0, 0.25, 0.48, 0.86, 1.5, 0.14, bev=0.05, seg=3)
    b = rbox('sheet', 0.0, -0.75, 0.48, 0.86, 0.6, 0.14, bev=0.05, seg=3); b.rotation_euler = (math.radians(30), 0, 0); b.location = (0, -0.1, 0.12)
    rbox('blanket', 0.0, 0.35, 0.6, 0.9, 1.25, 0.05, bev=0.02, seg=2)
    for x in (-0.47, 0.47): tube('steel', [(x, -0.5, 0.75), (x, 0.5, 0.75)], 0.012, seg=6); tube('steel', [(x, -0.5, 0.48), (x, -0.5, 0.75)], 0.012, seg=6); tube('steel', [(x, 0.5, 0.48), (x, 0.5, 0.75)], 0.012, seg=6)
    rbox('steel', 0.0, 1.0, 0.42, 0.9, 0.04, 0.5, bev=0.015, seg=2); rbox('steel', 0.0, -1.0, 0.42, 0.9, 0.04, 0.6, bev=0.015, seg=2)
    lathe('pillow', [(0.0, 0.0), (0.28, 0.0), (0.3, 0.05), (0.26, 0.1), (0.0, 0.11)], seg=16, cy=-0.6, sy=0.6, z=0.82)
    export('hospital_bed')
    # a vending machine: lit glass front with spiral rows, keypad, the drop tray
    rbox('body', 0.0, 0.0, 0.0, 0.9, 0.8, 1.85, bev=0.02, seg=2)
    rbox('glass', -0.1, 0.402, 0.55, 0.6, 0.004, 1.2, bev=0.0)
    for r in range(5):
        for c in range(5): rbox('goods', -0.34 + c * 0.12, 0.3, 0.62 + r * 0.23, 0.08, 0.12, 0.12, bev=0.0)
        rbox('steel', -0.1, 0.25, 0.6 + r * 0.23, 0.6, 0.3, 0.008, bev=0.0)
    rbox('dark', 0.32, 0.402, 1.0, 0.16, 0.006, 0.3, bev=0.01)
    rbox('dark', -0.1, 0.4, 0.12, 0.5, 0.03, 0.2, bev=0.01)
    export('vending')
    # a computer monitor, a keyboard, a desk phone
    rbox('plastic', 0.0, 0.0, 0.0, 0.22, 0.18, 0.015, bev=0.006, seg=2)
    rbox('plastic', 0.0, -0.03, 0.015, 0.05, 0.03, 0.16, bev=0.008, seg=2)
    rbox('plastic', 0.0, 0.0, 0.11, 0.56, 0.035, 0.34, bev=0.008, seg=2)
    rbox('screen', 0.0, 0.0185, 0.125, 0.54, 0.002, 0.31, bev=0.0)
    k = rbox('plastic', 0.0, 0.28, 0.0, 0.44, 0.14, 0.02, bev=0.005, seg=1)
    export('monitor')


def clutter():
    # the stuff on floors: a bin bag (tied at the top), a cardboard box with flaps, a pair of trainers, a stack of magazines
    loft('bag', [(0.0, 0.0, 0.0, 0.16, 0.14, 1.0), (0.0, 0.0, 0.06, 0.24, 0.21, 1.0), (0.0, 0.0, 0.25, 0.25, 0.22, 1.0), (0.0, 0.0, 0.4, 0.16, 0.14, 1.0),
                 (0.0, 0.0, 0.47, 0.04, 0.04, 1.0), (0.0, 0.0, 0.5, 0.06, 0.03, 1.0), (0.0, 0.0, 0.56, 0.02, 0.02, 1.0)], seg=12, cap1=True)
    export('binbag')
    rbox('card', 0.0, 0.0, 0.0, 0.5, 0.4, 0.34, bev=0.006, seg=1)
    for (x, y, rx, ry, w, d) in [(0.0, 0.2, -50, 0, 0.5, 0.2), (0.0, -0.2, 50, 0, 0.5, 0.2)]:
        f = rbox('card', 0.0, 0.0, 0.0, w, d, 0.004, bev=0.0); f.rotation_euler = (math.radians(rx), 0, 0); f.location = (x, y, 0.34)
    export('cardbox')
    for x in (-0.07, 0.07):
        loft('shoe', [(x, -0.13, 0.0, 0.045, 0.02, 1.4), (x, -0.08, 0.0, 0.05, 0.05, 1.4), (x, 0.05, 0.0, 0.05, 0.05, 1.4), (x, 0.12, 0.0, 0.04, 0.02, 1.4)], seg=10, cap1=True)
    for o in bpy.data.objects:
        if o.get('slot') == 'shoe': o.rotation_euler = (math.radians(-90), 0, 0); o.scale = (1, 1, 1.0)
    for x in (-0.07, 0.07): rbox('sole', x, 0.0, 0.0, 0.1, 0.28, 0.03, bev=0.012, seg=2); rbox('shoe', x, 0.02, 0.03, 0.09, 0.22, 0.07, bev=0.025, seg=2)
    for o in list(bpy.data.objects):
        if o.get('slot') == 'shoe' and o.type == 'MESH' and len(o.data.vertices) < 60 and abs(o.rotation_euler.x) > 0.1: bpy.data.objects.remove(o, do_unlink=True)
    export('trainers')
    for i in range(5):
        m = rbox('paper', 0.0, 0.0, i * 0.008, 0.21, 0.29, 0.007, bev=0.0); m.rotation_euler = (0, 0, math.radians((i * 37) % 13 - 6))
    export('magazines')
    # a laundry basket and a wall clock
    lathe('plastic2', [(0.0, 0.0), (0.2, 0.0), (0.24, 0.5), (0.22, 0.5), (0.18, 0.02), (0.0, 0.02)], seg=16, sy=0.75)
    export('laundry_basket')


def takeaway():
    # a twin-pan chip fryer range: stainless cabinet, two wells with baskets hooked up, a hood over it
    rbox('steel', 0.0, 0.0, 0.0, 0.8, 0.7, 0.9, bev=0.01, seg=1)
    for x in (-0.2, 0.2):
        well = rbox('steel', x, 0.0, 0.9, 0.34, 0.5, 0.02, bev=0.0); hollow_top(well, 0.02, 0.25)
        rbox('oil', x, 0.0, 0.73, 0.3, 0.46, 0.01, bev=0.0)
        for (a, b) in [((x - 0.12, 0.2, 1.02), (x + 0.12, 0.2, 1.02))]: tube('chrome', [a, b], 0.006, seg=4)
        rbox('chrome', x, 0.1, 0.95, 0.24, 0.2, 0.14, bev=0.0)
        tube('dark', [(x, 0.2, 1.0), (x, 0.42, 1.05)], 0.012, seg=6)
    for i in range(4): cyl('dark', -0.3 + i * 0.2, 0.355, 0.75, 0.02, 0.02, seg=10, axis='Y')
    rbox('steel', 0.0, -0.05, 1.75, 0.9, 0.8, 0.35, bev=0.01, seg=1)
    export('fryer')
    # a heated display (pies, sausages): glass curved front on a steel base, lit
    rbox('steel', 0.0, 0.0, 0.0, 0.8, 0.5, 0.2, bev=0.01, seg=1)
    g = lathe('glass', [(0.25, 0.0), (0.25, 0.04), (0.2, 0.22), (0.05, 0.3), (0.0, 0.3)], seg=16, sx=1.6, sy=1.0, z=0.2)
    rbox('food', 0.0, 0.0, 0.22, 0.7, 0.38, 0.04, bev=0.015, seg=2)
    for i in range(5): rbox('food', -0.28 + i * 0.14, 0.0, 0.26, 0.1, 0.12, 0.04, bev=0.02, seg=2)
    export('hot_cabinet')
    # an upright drinks fridge with a glass door: lit top panel, shelves of cans and bottles
    rbox('body', 0.0, 0.0, 0.0, 0.6, 0.6, 1.9, bev=0.015, seg=1)
    rbox('glow', 0.0, 0.301, 1.72, 0.56, 0.004, 0.14, bev=0.0)
    rbox('glass', 0.0, 0.31, 0.1, 0.56, 0.012, 1.58, bev=0.0)
    rbox('chrome', 0.25, 0.33, 0.7, 0.02, 0.02, 0.5, bev=0.005)
    for r in range(5):
        rbox('steel', 0.0, 0.02, 0.15 + r * 0.31, 0.54, 0.5, 0.01, bev=0.0)
        for c in range(6):
            if (r + c) % 2: lathe('can', [(0.0, 0.0), (0.033, 0.0), (0.033, 0.12), (0.028, 0.125), (0.0, 0.125)], seg=8, cx=-0.22 + c * 0.088, cy=0.18, z=0.16 + r * 0.31)
            else: lathe('can', [(0.0, 0.0), (0.035, 0.0), (0.035, 0.15), (0.015, 0.21), (0.013, 0.25), (0.0, 0.25)], seg=8, cx=-0.22 + c * 0.088, cy=0.18, z=0.16 + r * 0.31)
    export('drinks_fridge')
    # a lit menu board for the wall above the counter
    rbox('dark', 0.0, 0.0, 0.0, 1.6, 0.06, 0.7, bev=0.01, seg=1)
    rbox('menu', 0.0, 0.031, 0.04, 1.52, 0.002, 0.62, bev=0.0)
    for r in range(6):
        for c in range(2): rbox('glow', -0.62 + c * 0.76, 0.034, 0.08 + r * 0.095, 0.5 - (r * 37 % 5) * 0.04, 0.002, 0.03, bev=0.0)
    export('menu_board')
    # cafe table: round top on a pedestal with a cross foot
    lathe('top', [(0.0, 0.72), (0.34, 0.72), (0.35, 0.735), (0.34, 0.75), (0.0, 0.75)], seg=24)
    lathe('dark', [(0.03, 0.0), (0.03, 0.72), (0.0, 0.72)], seg=10)
    for a in (0, 90): f = rbox('dark', 0.0, 0.0, 0.0, 0.6, 0.06, 0.03, bev=0.005); f.rotation_euler = (0, 0, math.radians(a))
    export('cafe_table')


def accessories():
    # worn things, modelled round the head/neck/wrist they sit on (origin where they attach, front +Y, up +Z)
    # a baseball cap: a dome over the crown (origin on the head's crown line) and a curved peak
    lathe('fabric', [(0.0, 0.11), (0.05, 0.105), (0.085, 0.085), (0.1, 0.05), (0.104, 0.0), (0.098, 0.0), (0.094, 0.05), (0.08, 0.08), (0.045, 0.1), (0.0, 0.105)], seg=20, sy=1.12)
    bm = bmesh.new(); vs = []
    for i in range(9):
        a = math.radians(-60 + i * 15); vs.append((math.sin(a) * 0.1, 0.1 + math.cos(a) * 0.075 - 0.075 + 0.01))
    ring_in = [bm.verts.new((x, y * 1.12 + 0.0, 0.005)) for (x, y) in [(math.sin(math.radians(-60 + i * 15)) * 0.1, math.cos(math.radians(-60 + i * 15)) * 0.1) for i in range(9)]]
    ring_out = [bm.verts.new((v.co.x * 1.0, v.co.y + 0.075 * (1 - abs(v.co.x) / 0.1) + 0.02, -0.01 - 0.01 * (1 - abs(v.co.x) / 0.1))) for v in ring_in]
    for i in range(8): bm.faces.new((ring_in[i], ring_in[i + 1], ring_out[i + 1], ring_out[i]))
    o = obj_from_bm(bm, 'fabric2'); o['smooth'] = True; so = o.modifiers.new('t', 'SOLIDIFY'); so.thickness = 0.006
    export('acc_cap')
    # a beanie: a snug rounded hat with a turned-up band
    lathe('fabric', [(0.0, 0.125), (0.05, 0.12), (0.088, 0.095), (0.104, 0.05), (0.106, 0.02), (0.0, 0.02)], seg=20, sy=1.12)
    lathe('fabric2', [(0.108, -0.015), (0.112, 0.0), (0.112, 0.03), (0.106, 0.035), (0.102, -0.015)], seg=20, sy=1.12)
    export('acc_beanie')
    # sunglasses and reading glasses: two lenses, a bridge, arms back to the ears (origin at the bridge)
    for gl, slot in (('acc_shades', 'lens'), ('acc_glasses', 'clear')):
        for x in (-0.033, 0.033):
            rbox(slot, x, 0.0, -0.02, 0.05, 0.004, 0.036 if gl == 'acc_shades' else 0.032, bev=0.014, seg=3)
            lathe('frame', [(0.024, -0.002), (0.028, -0.002), (0.028, 0.002), (0.024, 0.002)], seg=14, cx=x, sx=1.0, sy=1.0).rotation_euler = (math.radians(90), 0, 0)
        tube('frame', [(-0.009, 0.0, 0.003), (0.0, 0.003, 0.006), (0.009, 0.0, 0.003)], 0.002, seg=4)
        for sx in (-1, 1): tube('frame', [(sx * 0.06, 0.0, 0.0), (sx * 0.068, -0.05, 0.0), (sx * 0.07, -0.1, -0.012)], 0.0022, seg=4)
        export(gl)
    # a gold chain round the neck, hanging lower at the front (origin at the neck's base)
    pts = []
    for i in range(33):
        a = 2 * math.pi * i / 32; x = math.sin(a) * 0.072; y = math.cos(a) * 0.07; z = -0.02 - 0.05 * max(0.0, math.cos(a)) ** 2
        pts.append((x, y, z))
    tube('gold', pts, 0.0035, seg=6)
    export('acc_chain')
    # a watch: a strap ring round the wrist and the face on top (origin at the wrist, the arm along Y)
    lathe('strap', [(0.03, -0.011), (0.034, -0.011), (0.034, 0.011), (0.03, 0.011)], seg=16, sx=1.0, sy=0.8).rotation_euler = (math.radians(90), 0, 0)
    cyl('gold', 0.0, 0.0, 0.03, 0.018, 0.008, seg=16)
    cyl('lens', 0.0, 0.0, 0.0375, 0.015, 0.002, seg=16)
    export('acc_watch')
    # headphones round the neck: the band behind, the cups resting on the collarbones
    pts = [(math.cos(math.radians(a)) * 0.085, -math.sin(math.radians(a)) * 0.06 - 0.01, 0.0) for a in range(-10, 191, 10)]
    tube('plastic', pts, 0.008, seg=6)
    for sx in (-1, 1):
        c = cyl('plastic', sx * 0.09, 0.02, -0.03, 0.035, 0.03, seg=16, axis='X'); c.rotation_euler = (0, 0, math.radians(sx * 20))
        cyl('fabric', sx * 0.075, 0.025, -0.03, 0.03, 0.012, seg=16, axis='X')
    export('acc_headphones')
    # a bum bag worn across the chest: a soft pouch with a zip line and the strap
    rbox('fabric', 0.0, 0.0, -0.06, 0.24, 0.07, 0.12, bev=0.03, seg=3)
    rbox('gold', 0.0, 0.036, 0.0, 0.2, 0.004, 0.006, bev=0.0)
    # the strap: a band right round the torso from the pouch's ends (the back of it sits inside the body)
    pts = [(math.sin(math.radians(a)) * 0.19, -0.16 + math.cos(math.radians(a)) * 0.16, 0.0) for a in range(0, 361, 15)]
    tube('strap', pts, 0.008, seg=5)
    export('acc_bumbag')
    # stud earrings (both ears)
    for x in (-0.078, 0.078): lathe('gold', [(0.0, 0.0), (0.006, 0.0), (0.006, 0.004), (0.0, 0.006)], seg=10, cx=x)
    export('acc_studs')


if __name__ == '__main__':
    clear()
    for f in (toilet, basin, bath, shower, sofa_parts, bed_parts, tellies, appliances, chairs, lamps_and_bits, shop_goods, shop_fittings, services, clutter, takeaway, accessories):
        f()
