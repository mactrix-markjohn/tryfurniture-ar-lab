"""Render the repository's furniture models in a studio and an example apartment."""
import math
from pathlib import Path
import bpy
from mathutils import Vector

design = Path(__file__).resolve().parent
models = design.parent / 'models'

def mat(name, color, rough=.6):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    node = m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value = (*color, 1)
    node.inputs['Roughness'].default_value = rough
    return m

def box(name, location, dims, material, bevel=.01):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    item = bpy.context.object
    item.name, item.dimensions = name, dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    item.data.materials.append(material)
    if bevel:
        modifier = item.modifiers.new('Soft edges', 'BEVEL')
        modifier.width, modifier.segments = bevel, 3
        item.modifiers.new('Face normals', 'WEIGHTED_NORMAL')
    return item

def model(name, location=(0,0,0), rotation=0):
    bpy.ops.import_scene.gltf(filepath=str(models / f'{name}.glb'))
    selected = list(bpy.context.selected_objects)
    world_points = [obj.matrix_world @ Vector(p) for obj in selected if obj.type=='MESH' for p in obj.bound_box]
    low = [min(p[i] for p in world_points) for i in range(3)]
    high = [max(p[i] for p in world_points) for i in range(3)]
    pivot = bpy.data.objects.new(name.title(), None)
    bpy.context.collection.objects.link(pivot)
    for obj in selected:
        if obj.parent in selected:
            continue
        old = obj.matrix_world.copy()
        obj.parent = pivot
        obj.matrix_world = old
        obj.location -= Vector(((low[0]+high[0])/2,(low[1]+high[1])/2,low[2]))
    pivot.rotation_euler.z = rotation
    pivot.location = location
    return high[0]-low[0], high[2]-low[2]

def aim(obj, point):
    obj.rotation_euler = (Vector(point)-obj.location).to_track_quat('-Z','Y').to_euler()

def light(name, where, target, power, size, color=(1,1,1)):
    bpy.ops.object.light_add(type='AREA', location=where)
    obj = bpy.context.object
    obj.name = name
    obj.data.energy, obj.data.shape, obj.data.size, obj.data.color = power, 'DISK', size, color
    aim(obj,target)

def camera(where, target, lens=40, ortho=None):
    bpy.ops.object.camera_add(location=where)
    cam=bpy.context.object
    aim(cam,target)
    cam.data.lens=lens
    if ortho:
        cam.data.type, cam.data.ortho_scale = 'ORTHO', ortho
    bpy.context.scene.camera=cam

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = 12
    s.cycles.use_denoising = True
    s.render.image_settings.file_format = 'WEBP'
    s.render.image_settings.quality = 88
    s.world=bpy.data.worlds.new('Ambient')
    s.world.use_nodes=True
    s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.68,.76,.88,1)
    s.world.node_tree.nodes.get('Background').inputs[1].default_value=.3
    s.view_settings.view_transform='AgX'

def render(name, w, h):
    s=bpy.context.scene
    s.render.resolution_x,s.render.resolution_y,s.render.resolution_percentage=w,h,100
    s.render.filepath=str(design / 'assets' / (name+'.webp'))
    bpy.ops.render.render(write_still=True)

for name in ['sofa','armchair','table','lounge']:
    reset()
    width,height=model(name)
    box('Backdrop',(0,0,-.13),(200,200,.24),mat('Limestone',(.73,.68,.58)),0)
    light('Key',(-3,-4,6),(0,0,0),780,5,(1,.88,.76))
    light('Fill',(4,-1,3),(0,0,0),330,4)
    light('Rim',(1,4,4),(0,0,0),540,3)
    scale=max(width,height*1.28)*1.60
    camera((3,-5,2.55),(0,0,height*.45),ortho=scale)
    render(name,930,680)
    if name=='armchair':
        for angle,loc in [('front',(0,-5,1.8)),('left',(-5,0,1.8)),('back',(0,5,1.8)),('right',(5,0,1.8))]:
            camera(loc,(0,0,height*.48),ortho=scale)
            render(angle,520,470)

reset()
plaster=mat('Warm plaster',(.66,.59,.45))
floor=mat('Oak boards',(.32,.21,.115))
dark=mat('Coffee oak',(.12,.065,.035))
olive=mat('Olive wool',(.19,.23,.135))
rug=mat('Natural wool',(.55,.47,.34))
cream=mat('Ceramic',(.68,.64,.52))
bronze=mat('Bronze',(.19,.125,.07),.33)
leaves=mat('Olive leaves',(.13,.23,.08))
black=mat('Window sash',(.13,.11,.075))
for i in range(27):
    m=mat('Oak board '+str(i),(.30 + (i%5)*.011,.18+(i%3)*.009,.085 + (i%4)*.005))
    box('Floor board',(i*.26-3.38,0,-.075),(.256,8,.14),m,.001)
box('Back wall',(0,2.5,1.65),(7,.16,3.3),plaster)
box('Right wall',(3.37,0,1.65),(.18,5,3.3),plaster)
for y,z,dims in [(-1.78,1.65,(.17,1.44,3.3)), (1.72,1.65,(.17,1.56,3.3)), (0,.25,(.17,2.2,.5)), (0,3.07,(.17,2.2,.46))]:
    box('Window wall',(-3.39,y,z),dims,plaster)
for y in [-1.05,-.35,.35,1.05]:
    box('Mullion',(-3.38,y,1.71),(.12,.034,2.44),black)
for z in [.52,1.7,2.91]:
    box('Window rail',(-3.38,0,z),(.13,2.15,.035),black)
box('Back skirting',(0,2.39,.065),(6.7,.03,.12),cream)
box('Rug',(0,.11,.011),(3.72,2.58,.021),rug,.012)
for i in range(18):
    box('Wool rib',(0,-1.12+i*.145,.022),(3.65,.012,.005),cream,.002)
model('sofa',(0,1.62,.025))
model('table',(.07,.06,.025))
model('armchair',(1.84,.37,.022),-.43)
box('Side table',(-1.70,1.45,.37),(.61,.54,.085),dark,.025)
for x in [-1.89,-1.5]:
    for y in [1.26,1.64]:
        box('End table leg',(x,y,.18),(.045,.045,.36),dark)
box('Art frame',(0,2.389,1.91),(1.43,.05,.87),dark,.01)
box('Artwork',(0,2.355,1.91),(1.36,.018,.80),cream,.004)
for x,z,dx,dz,m in [(-.26,1.88,.33,.39,olive),(.09,1.86,.36,.23,bronze),(.24,2.08,.38,.15,rug)]:
    box('Art print',(x,2.342,z),(dx,.004,dz),m,.012)
box('Window bench',(-2.59,-1.47,.31),(1.04,.49,.10),dark,.018)
box('Planter',(-2.50,1.6,.25),(.40,.42,.50),cream,.045)
def stem(start,end,radius):
    start,end=Vector(start),Vector(end)
    delta=end-start
    bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=radius,depth=delta.length,location=(start+end)/2)
    obj=bpy.context.object
    obj.rotation_euler=delta.to_track_quat('Z','Y').to_euler()
    obj.data.materials.append(dark)

for branch in range(7):
    theta=branch*2.399
    start=Vector((-2.50,1.6,.47))
    end=start+Vector((math.cos(theta)*(.23+(branch%3)*.11), math.sin(theta)*.30, .68+(branch%4)*.16))
    stem(start,end,.008)
    for i in range(6):
        center=start.lerp(end,.36+i*.117)
        angle=theta+(i%2*2-1)*.78
        leaf_tip=center+Vector((.12*math.cos(angle),.12*math.sin(angle),.04))
        stem(center,leaf_tip,.004)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=6,location=leaf_tip)
        leaf=bpy.context.object
        leaf.scale=(.094,.034,.01)
        leaf.rotation_euler=(.24,-.18,angle)
        leaf.data.materials.append(leaves)
light('Window',(-3.21,-.23,2.38),(.9,.65,.2),680,2.3,(1,.86,.71))
light('Bounced light',(1,-2,2.85),(0,1,.6),260,5,(.82,.90,1))
bpy.ops.object.light_add(type='SUN', location=(-4,-1,5))
sun=bpy.context.object
sun.data.energy=1.50
sun.data.angle=.14
aim(sun,(2,1,0))
camera((1.0,-5.45,2.22),(-.16,.88,.99),42)
render('room-wide',1440,900)
camera((2.60,-4.0,1.87),(.73,.75,.58),30)
render('room-phone',740,1280)
camera((2.22,-4.18,2.77),(0,.42,.60),42)
render('room-angle',1150,820)
camera((3.0,-2.48,1.58),(1.24,.74,.49),34)
render('room-selected',740,1280)
chair = bpy.data.objects.get('Armchair')
for obj in chair.children_recursive:
    obj.hide_render=True
camera((2.60,-4.0,1.87),(.73,.75,.58),30)
render('room-removed',740,1280)
for name in ['Sofa','Table']:
    for obj in bpy.data.objects[name].children_recursive:
        obj.hide_render=True
render('room-empty',740,1280)
