"""Puts the hinge line of the driver's door where a real one is: 3.5 cm inside the skin, at the front edge of the door.
   python3 hinges.py <Assets> <id> [<id> ...]      writes "doorHinge" into Cars/Models/<id>.json (read by CarAssembler)
The door meshes are made around "doorPivot", which some models have too far outside (it was measured with the mirror)."""
import bpy,sys,json,numpy as np
A=sys.argv[1]+'/Cars/Models/'
for i in sys.argv[2:]:
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=A+i+'.fbx');J=json.load(open(A+i+'.json'));pv=J['doorPivot'];o=bpy.data.objects['Door_LOD0']
    if o.location.length<1e-4:o.location=(-pv['x'],-pv['z'],pv['y'])
    bpy.context.view_layer.update();o.data.calc_loop_triangles();v=np.array([o.matrix_world@q.co for q in o.data.vertices]);v=np.c_[-v[:,0],v[:,2],-v[:,1]]      # Unity axes
    t=v[np.array([q.vertices for q in o.data.loop_triangles])];n=12;w=np.array([(a/n,b/n,1-(a+b)/n) for a in range(n+1) for b in range(n+1-a)]);v=np.einsum('kj,tjc->tkc',w,t).reshape(-1,3)      # points all over the surface
    m=(v[:,1]>.45)&(v[:,1]<.80);z=v[m,2].max();x=v[m&(v[:,2]>z-.05),0].min();J['doorHinge']=dict(x=round(float(x+.035),4),y=pv['y'],z=round(float(z-.004),4));json.dump(J,open(A+i+'.json','w'))
    print('hinge',i,'was',round(pv['x'],3),round(pv['z'],3),'now',J['doorHinge']['x'],J['doorHinge']['z'])
