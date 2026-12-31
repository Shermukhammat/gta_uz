"""Pictures of what the driver sees:   python3 look.py <Assets> <out folder> [-q] <id> [<id> ...]
Ahead, left and right like the camera of the game (62 degrees), and one from above the seats. Uses <id>_cabin.fbx when it is there."""
import bpy,sys,os,json,math
from mathutils import Vector,Matrix
from PIL import Image
R=sys.argv[1]+'/Cars/Models/';out=sys.argv[2];ids=[a for a in sys.argv[3:] if a[0]!='-'];big='-b' in sys.argv;W,H=(1100,int(os.environ.get("HH","488"))) if big else (720,320)
def mat(alb,msk,paint,glow=0,back=False):
    m=bpy.data.materials.new('m');m.use_nodes=True;t=m.node_tree;L=t.links;n=t.nodes;b=n['Principled BSDF'];a=n.new('ShaderNodeTexImage');a.image=bpy.data.images.load(alb);k=n.new('ShaderNodeTexImage');k.image=bpy.data.images.load(msk);k.image.colorspace_settings.name='Non-Color';k.image.alpha_mode='CHANNEL_PACKED'
    s=n.new('ShaderNodeSeparateColor');L.new(k.outputs[0],s.inputs[0]);x=n.new('ShaderNodeMix');x.data_type='RGBA';x.blend_type='MULTIPLY';L.new(s.outputs[0],x.inputs[0]);L.new(a.outputs[0],x.inputs[6]);x.inputs[7].default_value=(*paint,1)
    v=n.new('ShaderNodeVertexColor');v.layer_name='Col';vs=n.new('ShaderNodeSeparateColor');L.new(v.outputs[0],vs.inputs[0]);y=n.new('ShaderNodeMix');y.data_type='RGBA';y.blend_type='MULTIPLY';y.inputs[0].default_value=1;L.new(x.outputs[2],y.inputs[6]);L.new(vs.outputs[0],y.inputs[7])
    L.new(y.outputs[2],b.inputs['Base Color']);L.new(s.outputs[1],b.inputs['Metallic']);r=n.new('ShaderNodeMath');r.operation='SUBTRACT';r.inputs[0].default_value=1;L.new(k.outputs[1],r.inputs[1]);L.new(r.outputs[0],b.inputs['Roughness'])
    if glow: L.new(a.outputs[0],b.inputs['Emission Color']);g=n.new('ShaderNodeMath');g.operation='MULTIPLY';g.inputs[1].default_value=glow;L.new(s.outputs[2],g.inputs[0]);L.new(g.outputs[0],b.inputs['Emission Strength'])
    g=n.new('ShaderNodeNewGeometry');tr=n.new('ShaderNodeBsdfDiffuse' if back else 'ShaderNodeBsdfTransparent');tr.inputs[0].default_value=(.035,.036,.04,1) if back else (1,1,1,1);mx=n.new('ShaderNodeMixShader');L.new(g.outputs['Backfacing'],mx.inputs[0]);L.new(b.outputs[0],mx.inputs[1]);L.new(tr.outputs[0],mx.inputs[2]);L.new(mx.outputs[0],n['Material Output'].inputs[0]);return m
os.makedirs(out,exist_ok=True)
for id_ in ids:
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=R+id_+'.fbx');J=json.load(open(R+id_+'.json'));P=lambda q:Vector((-q['x'],-q['z'],q['y']));new=os.path.exists(R+id_+'_cabin.fbx')
    want=['Body_LOD0','Glass','Door_LOD0','DoorGlass']+[f'Wheel_{q}_LOD0' for q in('FL','FR','RL','RR')]+([] if new else['Interior','SteeringWheel'])
    for o in list(bpy.data.objects):
        if o.type=='MESH' and o.name not in want: bpy.data.objects.remove(o)
    old=set(bpy.data.objects)
    if new: bpy.ops.import_scene.fbx(filepath=R+id_+'_cabin.fbx')
    body=mat(R+id_+'_albedo.png',R+id_+'_mask.png',(.05,.17,.36),0,True);pre=(id_+'_') if os.path.exists(R+id_+'_cabin_albedo.png') else '';cab=mat(R+pre+'cabin_albedo.png',R+pre+'cabin_mask.png',(.05,.17,.36),1.6);gl=bpy.data.materials.new('g');gl.use_nodes=True;n=gl.node_tree.nodes;t=n.new('ShaderNodeBsdfTransparent');t.inputs[0].default_value=(.82,.84,.84,1);gl.node_tree.links.new(t.outputs[0],n['Material Output'].inputs[0])
    for o in bpy.data.objects:
        if o.type!='MESH':continue
        c=o.name in('Interior','SteeringWheel') or o not in old and new;o.data.materials.clear();o.data.materials.append(cab if c else gl if 'Glass' in o.name else body)
        if o.name in('Door_LOD0','DoorGlass') and o.location.length<1e-4 and J.get('hasDoor'): o.location=P(J['doorPivot'])
        if o.name=='SteeringWheel': o.location=P(J['wheelHub']);bpy.context.view_layer.update();o.matrix_world=Matrix.Translation(o.location)@Matrix.Rotation(math.radians(J['wheelTilt']),4,'X')@o.matrix_world.to_3x3().to_4x4()
        if o.name.startswith('Needle') and J['needles'][int(o.name[6:])]['kind']=='digits':      # the figures that CabinGauges puts there, here 64
            q=J['needles'][int(o.name[6:])];h=q['size']/2;w=q['size']*.65;V=[];U=[]
            for i,c in enumerate((10,6,4)): x=(i-1.5)*w;a,b=(4+c*26)/1024,(30+c*26)/1024;V+=[(-x,0,-h),(-x,0,h),(-x-w,0,h),(-x-w,0,-h)];U+=[(b,1-44/1024),(b,1-4/1024),(a,1-4/1024),(a,1-44/1024)]
            me=bpy.data.meshes.new('d');me.from_pydata(V,[],[(3,2,1,0),(7,6,5,4),(11,10,9,8)]);l=me.uv_layers.new(name='UV');l.data.foreach_set('uv',[k for f in range(3) for v in(0,1,2,3) for k in U[f*4+v]]);me.color_attributes.new('Col','BYTE_COLOR','CORNER').data.foreach_set('color_srgb',[1,0,8/255,1]*12);me.materials.append(mat(R+'cabin_albedo.png',R+'cabin_mask.png',(1,1,1),1.6));o.data=me;o.matrix_world=Matrix.Translation(P(q['at']))@Matrix.Rotation(math.radians(q['tilt']),4,'X')
        elif o.name.startswith('Needle'): q=J['needles'][int(o.name[6:])];o.matrix_world=Matrix.Translation(P(q['at']))@Matrix.Rotation(math.radians(q['tilt']),4,'X')@Matrix.Rotation(math.radians(q['zero']+(q['full']-q['zero'])*.3),4,'Y')@o.matrix_world.to_3x3().to_4x4()
    s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=10 if big else 7;s.cycles.use_denoising=True;s.cycles.max_bounces=4;s.render.resolution_x=W;s.render.resolution_y=H;s.view_settings.view_transform='Standard'
    bpy.ops.mesh.primitive_plane_add(size=400);p=bpy.context.object;pm=bpy.data.materials.new('p');pm.use_nodes=True;pm.node_tree.nodes['Principled BSDF'].inputs[0].default_value=(.16,.16,.165,1);p.data.materials.append(pm)
    w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.7,.95,1);w.node_tree.nodes['Background'].inputs[1].default_value=1.2;l=bpy.data.lights.new('s','SUN');l.energy=3;lo=bpy.data.objects.new('s',l);lo.rotation_euler=(.75,.25,-.6);s.collection.objects.link(lo)
    E=P(J['driverEye']);f=bpy.data.lights.new('f','POINT');f.energy=5;f.shadow_soft_size=.3;fo=bpy.data.objects.new('f',f);fo.location=E+Vector((-.35,.1,.0));s.collection.objects.link(fo)
    cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);s.collection.objects.link(co);s.camera=co;cam.clip_start=.06;cam.sensor_fit='VERTICAL';V=[(E,0,4,62),(E,-70,8,62),(E,70,8,62),(E+Vector((-.33,.62,.10)),0,24,70)];V=V if 'VIEW' not in os.environ else [(P(dict(x=a,y=b,z=c)),y,d,q) for a,b,c,y,d,q in json.loads(os.environ['VIEW'])];im=Image.new('RGB',(W*2,H*((len(V)+1)//2)))
    for i,(at,yaw,down,fov) in enumerate(V):
        d=Vector((-math.sin(math.radians(yaw)),-math.cos(math.radians(yaw)),0))*math.cos(math.radians(down))+Vector((0,0,-math.sin(math.radians(down))));cam.angle=math.radians(fov);co.location=at;co.rotation_euler=d.to_track_quat('-Z','Y').to_euler();s.render.filepath=f'/tmp/cab_{id_}{i}.png';bpy.ops.render.render(write_still=True);im.paste(Image.open(s.render.filepath).convert('RGB'),(i%2*W,i//2*H));os.remove(s.render.filepath)
    im.save(f'{out}/{id_}.jpg',quality=90)
