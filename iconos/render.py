# Dibuja el logo y los iconos de los ajustes. Uso: blender -b --factory-startup --python-exit-code 1 -P iconos/render.py
import bpy, math, os
AQUI = os.path.dirname(os.path.abspath(__file__))
AZUL, VERDE, NARANJA, ROJO, BLANCO, NEGRO, GRIS = '0A84FF', '30D158', 'FF9F0A', 'FF453A', 'F4F6F8', '1B212A', '8D99A8'

def material(hexa, emite=0.0):
    m = bpy.data.materials.get(hexa) or bpy.data.materials.new(hexa)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    c = [(int(hexa[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)] + [1]
    b.inputs['Base Color'].default_value = c
    b.inputs['Roughness'].default_value = 0.28
    b.inputs['Coat Weight'].default_value = 0.6
    b.inputs['Coat Roughness'].default_value = 0.08
    b.inputs['Emission Color'].default_value = c
    b.inputs['Emission Strength'].default_value = 0.12
    return m

def listo(o, hexa, bisel=0.0):
    o.data.materials.append(material(hexa))
    if bisel:
        b = o.modifiers.new('b', 'BEVEL'); b.width = bisel; b.segments = 8; b.limit_method = 'ANGLE'
    for p in o.data.polygons: p.use_smooth = True
    return o

# x: derecha, z: arriba, y: hacia el fondo
def caja(x, z, an, al, hexa, y=0.0, fondo=0.5, r=0.2, giro=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = bpy.context.object; o.scale = (an, fondo, al); o.rotation_euler[1] = giro
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return listo(o, hexa, min(r, an / 2.01, al / 2.01, fondo / 2.01))

# Un cuadrado con las esquinas muy redondas y los cantos suaves
def placa(x, z, an, al, hexa, y=0.0, fondo=0.5, r=0.5, canto=0.12):
    v = []
    for cx, cz, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for k in range(17):
            a = math.radians(a0 + 90 * k / 16)
            v.append((cx * (an / 2 - r) + r * math.cos(a), cz * (al / 2 - r) + r * math.sin(a)))
    n = len(v); m = bpy.data.meshes.new('p')
    m.from_pydata([(a, -fondo / 2, b) for a, b in v] + [(a, fondo / 2, b) for a, b in v], [], [list(range(n)), list(range(2 * n - 1, n - 1, -1))] + [[i, i + n, (i + 1) % n + n, (i + 1) % n] for i in range(n)])
    o = bpy.data.objects.new('p', m); bpy.context.collection.objects.link(o); o.location = (x, y, z)
    return listo(o, hexa, canto)

def bola(x, z, r, hexa, y=0.0, plana=1.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=r, location=(x, y, z))
    o = bpy.context.object; o.scale[1] = plana
    return listo(o, hexa)

def tubo(x, z, r, hexa, y=0.0, fondo=0.4, canto=0.08):
    bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=r, depth=fondo, location=(x, y, z), rotation=(math.pi / 2, 0, 0))
    return listo(bpy.context.object, hexa, canto)

def aro(x, z, r, grueso, hexa, y=0.0):
    bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=grueso, major_segments=96, minor_segments=32, location=(x, y, z), rotation=(math.pi / 2, 0, 0))
    return listo(bpy.context.object, hexa)

def logo():
    placa(0, 0, 3.9, 3.9, NEGRO, y=0.5, fondo=0.7, r=1.0, canto=0.2)
    for x, al, c in ((-0.95, 1.25, AZUL), (0, 2.1, VERDE), (0.95, 1.65, NARANJA)):
        caja(x, -0.62 + al / 2, 0.66, al, c, y=-0.15, fondo=0.66, r=0.32)
    caja(0, -1.18, 2.7, 0.42, BLANCO, y=-0.15, fondo=0.5, r=0.2)

def general():
    for i in range(8):
        a = i * math.pi / 4
        caja(1.45 * math.sin(a), 1.45 * math.cos(a), 0.72, 0.8, GRIS, giro=a, fondo=0.6, r=0.16)
    aro(0, 0, 1.08, 0.42, GRIS)
    bola(0, 0, 0.55, AZUL)

def barra():
    placa(0, 0.25, 3.7, 2.7, NEGRO, y=0.3, fondo=0.4, r=0.45)
    placa(0, 0.32, 3.3, 2.2, AZUL, y=0.05, fondo=0.25, r=0.3, canto=0.06)
    caja(0, -0.95, 3.9, 0.8, BLANCO, y=-0.35, fondo=0.55, r=0.26)
    for x, c in ((-1.3, ROJO), (-0.65, NARANJA), (0, VERDE)): bola(x, -0.95, 0.23, c, y=-0.62)
    caja(1.15, -0.95, 0.9, 0.24, GRIS, y=-0.6, fondo=0.2, r=0.1)

def tiempo():
    bola(0.75, 0.75, 1.0, NARANJA, y=0.6)
    for i in range(10):
        a = i * math.pi / 5
        caja(0.75 + 1.4 * math.sin(a), 0.75 + 1.4 * math.cos(a), 0.2, 0.42, NARANJA, y=0.6, giro=a, fondo=0.2, r=0.1)
    for x, z, r in ((-0.95, -0.7, 0.72), (-0.15, -0.25, 1.0), (0.85, -0.65, 0.78)): bola(x, z, r, BLANCO, y=-0.6, plana=0.8)
    caja(-0.05, -1.0, 2.9, 0.86, BLANCO, y=-0.6, fondo=1.0, r=0.42)

def calendario():
    placa(0, -0.1, 3.3, 3.2, BLANCO, y=0.2, fondo=0.5, r=0.5)
    placa(0, 1.05, 3.3, 1.0, ROJO, y=0.05, fondo=0.65, r=0.42)
    for x in (-0.85, 0.85): caja(x, 1.6, 0.3, 0.8, GRIS, y=-0.2, fondo=0.3, r=0.14)
    for f in range(2):
        for c in range(3):
            hoy = (f, c) == (1, 1)
            caja(-0.95 + c * 0.95, 0.0 - f * 0.95, 0.6, 0.6, AZUL if hoy else GRIS, y=-0.1, fondo=0.35 if hoy else 0.2, r=0.14)

def luz(donde, fuerza, tam):
    d = bpy.data.lights.new('l', 'AREA'); d.energy = fuerza; d.size = tam
    o = bpy.data.objects.new('l', d); bpy.context.collection.objects.link(o); o.location = donde
    o.rotation_euler = (-o.location).to_track_quat('-Z', 'Y').to_euler()

for dibujo, lado in ((logo, 512), (general, 96), (barra, 96), (tiempo, 96), (calendario, 96)):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    dibujo()
    luz((-4, -6, 7), 700, 4); luz((6, -5, 1), 220, 5); luz((0, 5, 6), 500, 3)
    e = bpy.context.scene
    d = bpy.data.cameras.new('c'); d.type = 'ORTHO'; d.ortho_scale = 5.0 if dibujo is tiempo else 4.4
    c = bpy.data.objects.new('c', d); e.collection.objects.link(c); e.camera = c
    if dibujo is tiempo:
        for o in e.objects:
            if o.type == 'MESH': o.location.z -= 0.45
    c.location = (-1.6, -10, 2.2) if dibujo is not logo else (0, -10, 0)
    c.rotation_euler = (-c.location).to_track_quat('-Z', 'Y').to_euler()
    e.world = e.world or bpy.data.worlds.new('w'); e.world.color = (0.35, 0.37, 0.4)
    e.render.engine = 'CYCLES'; e.cycles.samples = 96; e.cycles.use_denoising = True
    e.render.film_transparent = True; e.view_settings.view_transform = 'Standard'
    e.render.resolution_x = e.render.resolution_y = lado * (1 if dibujo is logo else 2); e.render.resolution_percentage = 100
    e.render.image_settings.file_format = 'PNG'; e.render.image_settings.color_mode = 'RGBA'
    e.render.filepath = os.path.join(AQUI, dibujo.__name__ + '.png')
    bpy.ops.render.render(write_still=True)
