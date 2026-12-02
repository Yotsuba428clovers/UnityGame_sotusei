import json, math, traceback
from pathlib import Path
import maya.cmds as c
import maya.api.OpenMaya as om
from maya.api.OpenMayaAnim import MFnAnimCurve

reports={}
output_dir=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work')
status=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work/.slime_move_mx5kqn80.json')
frames_dir=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work/.slime_move_mx5kqn80_frames')
G='Slime_Global_CTRL'
T='Slime_SquashStretch_CTRL'
B='Slime_Belly_CTRL'
mesh='tripo_node_4c7715d9Shape'
P=24
stride=60.
apex=30.
source=c.file(q=True,sn=True)

def curve_for(plug):
    ns=c.listConnections(plug,s=True,d=False,type='animCurve') or []
    assert len(ns)==1,(plug,ns)
    return ns[0]
def add_keys(plug,table):
    for f,v in table:
        c.setKeyframe(plug,t=f,v=v,itt='auto',ott='auto')
    ac=curve_for(plug)
    mode='cycleRelative' if plug==G+'.tz' else 'cycle'
    enum_value=MFnAnimCurve.kCycleRelative if mode=='cycleRelative' else MFnAnimCurve.kCycle
    for a in ('preInfinity','postInfinity'):
        c.setAttr(ac+'.'+a,enum_value)
        assert c.getAttr(ac+'.'+a)==enum_value
    # Put the seam at a held or turning pose with the same incoming and outgoing speed.
    for f in (1,25): c.keyTangent(ac,e=True,t=(f,f),itt='flat',ott='flat')
    return ac
def dag(n):
    sl=om.MSelectionList();sl.add(n);return sl.getDagPath(0)
def verts():
    return om.MFnMesh(dag(mesh)).getPoints(om.MSpace.kWorld)
def near(actual,expected,tol,label):
    if abs(actual-expected)>tol: raise ValueError('%s: %g vs %g'%(label,actual,expected))
def path_for(stem,ext):
    p=output_dir/(stem+ext);i=2
    while p.exists():
        p=output_dir/('%s_v%02d%s'%(stem,i,ext));i+=1
    return p
def main():
    assert Path(source).stem=='slime_rig' and c.currentUnit(q=True,time=True)=='film'
    assert not c.ls(type='animCurve') and c.objExists('Slime_BodyShapes')
    saved=path_for('slime_move_cycle','.mb')
    rest=verts()
    floor0=min(p.y for p in rest)
    keys={
        G+'.ty':[(1,0),(7,0),(8,apex*11/36),(10,apex*.75),(13,apex),(16,apex*.75),(18,apex*11/36),(19,0),(25,0)],
        G+'.tz':[(1,0),(7,0),(19,stride),(25,stride)],
        T+'.ty':[(1,3),(2,1),(4,-13),(5,-22),(6,-13),(7,7),(8,23),(10,17),(13,-2),(15,0),(18,14),(19,9),(20,-15),(21,-26),(22,-17),(24,1),(25,3)],
        T+'.tz':[(1,0),(3,-4),(5,-8),(6,-5),(8,10),(10,14),(13,7),(16,0),(18,-4),(19,-2),(21,11),(22,9),(24,2),(25,0)],
        B+'.tz':[(1,-1),(4,-.5),(6,-5),(8,-7),(10,1),(12,6),(15,3),(18,-2),(20,-7),(22,5),(23,6),(25,-1)],
        T+'.tx':[(1,0),(5,-2),(8,1),(11,3),(15,1),(19,-1),(21,-3),(23,-1),(25,0)],
        B+'.tx':[(1,0),(6,1.3),(9,-1.7),(13,-.4),(16,1.6),(20,1.1),(22,2.2),(25,0)]}
    auto=c.autoKeyframe(q=True,state=True)
    assert c.undoInfo(q=True,state=True)
    c.autoKeyframe(state=False)
    c.undoInfo(openChunk=True,chunkName='AnimateSlimeHopCycle')
    try:
        for plug,table in keys.items():
            assert c.getAttr(plug,settable=True) and not c.listConnections(plug,s=True,d=False)
            add_keys(plug,table)
        for f,types in [(7,('flat','linear')),(19,('linear','flat'))]:
            for plug in [G+'.tz',G+'.ty']:
                c.keyTangent(curve_for(plug),e=True,t=(f,f),itt=types[0],ott=types[1])
        c.playbackOptions(animationStartTime=1,animationEndTime=25,minTime=1,maxTime=24,by=1,loop='continuous',playbackSpeed=1)
        # Check the actual deformed surface on and between frames as well as the extrapolated cycle.
        summaries={}
        baseline={}
        for k in range(49):
            f=1+.5*k
            c.currentTime(f)
            pts=verts();bot=min(p.y for p in pts);top=max(p.y for p in pts)
            z=c.getAttr(G+'.tz')
            near(bot-floor0,c.getAttr(G+'.ty'),.015,'floor follows root')
            if bot<floor0-.012: raise ValueError('floor penetration at %.1f'%f)
            if f<=7 or f>=19:
                near(z,0 if f<=7 else stride,.001,'planted root')
                near(bot,floor0,.012,'ground contact')
            elif bot<.1: raise ValueError('flight lost at %.1f'%f)
            if f in (1,5,7,8,13,19,21,24,25):
                summaries[str(f)]=[bot,top-bot,z]
            if f in (1,5,8,13,19,21,24):
                baseline[f]=[(p.x,p.y,p.z) for p in pts]
        for f,data in baseline.items():
            c.currentTime(f+P);points=verts()
            e=max(max(abs(p.x-x),abs(p.y-y),abs(p.z-z-stride)) for p,(x,y,z) in zip(points,data))
            reports.setdefault('repeat_check',{})[str(f)]={'e':e,'time':c.currentTime(q=True),'z':c.getAttr(G+'.tz'),'ty':c.getAttr(G+'.ty'),'tzCurve':[c.keyframe(curve_for(G+'.tz'),q=True,timeChange=True),c.keyframe(curve_for(G+'.tz'),q=True,valueChange=True),c.getAttr(curve_for(G+'.tz')+'.postInfinity')], 'sample':[list(points[100])[:3],data[100]],'pose':c.getAttr(T+'.ty')}
        for f,rec in reports['repeat_check'].items():near(rec['e'],0,.02,'cycle mesh repeat at '+f)
        near(summaries['13.0'][0]-floor0,apex,.01,'apex')
        assert summaries['21.0'][1] < summaries['5.0'][1] < summaries['1.0'][1] < summaries['8.0'][1]
        c.currentTime(1)
        # Keep the user's viewing direction and frame the start and finish together.
        camera='persp';m=c.xform(camera,q=True,ws=True,m=True)
        target=(0,56,30);distance=max(c.getAttr('perspShape.centerOfInterest'),315.)
        c.xform(camera,ws=True,t=[target[i]+m[8+i]*distance for i in range(3)])
        c.setAttr('perspShape.centerOfInterest',distance)
        c.select([G,T,B],r=True)
        reports.update(poses=summaries,keys=sum(len(v) for v in keys.values()),curves=len(keys),first=1,last_unique=24,matching_pose=25,stride=stride,peak=apex)
    except Exception:
        c.undoInfo(closeChunk=True);c.undo()
        raise
    else: c.undoInfo(closeChunk=True)
    finally: c.autoKeyframe(state=auto)
    try:
        c.file(rename=saved.as_posix())
        result=c.file(save=True,type='mayaBinary')
    except Exception:
        c.file(rename=source);raise
    reports['scene']=result;reports['bytes']=saved.stat().st_size;reports['ok']=True
    status.write_text(json.dumps(reports),encoding='utf8')

def preview():
    # A temporary tracking camera repeats its view after one stride. Stage only the playblast.
    pan=next(p for p in c.getPanel(type='modelPanel') if c.modelPanel(p,q=True,camera=True)=='persp')
    oldcam=c.modelPanel(pan,q=True,camera=True)
    flags=['nurbsCurves','joints','ikHandles','grid','headsUpDisplay','selectionHiliteDisplay','locators','cameras']
    settings={k:c.modelEditor(pan,q=True,**{k:True}) for k in flags}
    origtime=c.currentTime(q=True);oldsel=c.ls(sl=True,long=True) or []
    auto=c.autoKeyframe(q=True,state=True)
    c.autoKeyframe(state=False)
    c.undoInfo(openChunk=True,chunkName='TemporarySlimePlaybackStage')
    try:
        camera,cs=c.camera(n='Slime_Playblast_TMP',orthographic=True)
        c.setAttr(cs+'.orthographicWidth',219)
        # Build an orthonormal camera frame looking toward the character.
        direction=om.MVector(.71,.32,.63).normal()
        side=(om.MVector(0,1,0)^direction).normal();up=(direction^side).normal()
        target=om.MVector(0,58,0)
        eye=target+direction*360
        m=list(side)+[0]+list(up)+[0]+list(direction)+[0]+list(eye)+[1]
        c.xform(camera,ws=True,m=m)
        for f,z in [(1,eye.z),(25,eye.z+stride)]: c.setKeyframe(camera+'.tz',t=f,v=z,itt='linear',ott='linear')
        # Ground and contact shadow, both temporary. The soft shadow follows horizontal travel.
        ground=c.polyPlane(n='Slime_Floor_TMP',w=2600,h=2600,sx=1,sy=1,ch=False)[0]
        c.setAttr(ground+'.ty',-.22)
        def shader(n):
            sh=c.shadingNode('surfaceShader',asShader=True,n=n)
            sg=c.sets(renderable=True,noSurfaceShader=True,empty=True,n=n+'SG')
            c.connectAttr(sh+'.outColor',sg+'.surfaceShader')
            return sh,sg
        sh,sg=shader('Slime_Ground_TMP')
        base=(.145,.19,.225)
        c.setAttr(sh+'.outColor',*base,type='double3');c.sets(ground,e=True,forceElement=sg)
        def polygon_mesh(name,vertices,polygons,parent=None):
            tr=c.createNode('transform',n=name,**({'p':parent} if parent else {}))
            fn=om.MFnMesh()
            fn.create(vertices,[len(face) for face in polygons],[v for face in polygons for v in face],parent=dag(tr).node())
            return tr
        verts=[];polys=[]
        def quad(tri):
            i=len(verts);verts.extend(tri);polys.append([i,i+1,i+2,i+3])
        for grid_idx in range(-14,18):
            a=grid_idx*20
            quad([(a-.105,-.20,-340),(a-.105,-.20,340),(a+.105,-.20,340),(a+.105,-.20,-340)])
            quad([(-340,-.195,a-.105),(-340,-.195,a+.105),(340,-.195,a+.105),(340,-.195,a-.105)])
        grid=polygon_mesh('Slime_Grid_TMP',verts,polys)
        gs,gsg=shader('Slime_GridLines_TMP');c.setAttr(gs+'.outColor',.125,.169,.20,type='double3');c.sets(grid,e=True,forceElement=gsg)
        # Concentric polygon bands give the viewport shadow a feathered edge without transparency sorting.
        nv=80;nr=32;vertices=[(0,0,0)];faces=[]
        for row in range(1,nr+1):
            r=float(row)/nr
            for col in range(nv):
                theta=2*math.pi*col/nv
                vertices.append((r*55*math.cos(theta),0,r*49*math.sin(theta)))
            for col in range(nv):
                nextcol=(col+1)%nv
                outer=1+(row-1)*nv
                if row==1:faces.append([0,outer+nextcol,outer+col])
                else:
                    inner=outer-nv;faces.append([inner+col,inner+nextcol,outer+nextcol,outer+col])
        shadow=polygon_mesh('Slime_ContactShadow_TMP',vertices,faces)
        c.setAttr(shadow+'.ty',-.13);c.connectAttr(G+'.tz',shadow+'.tz')
        for row in range(nr):
            r=(row+.5)/nr;strength=(1-r*r)**2
            color=tuple(v*(1-.62*strength) for v in base)
            ssh,ssg=shader('Slime_ShadowBand%02d_TMP'%row)
            c.setAttr(ssh+'.outColor',*color,type='double3')
            c.sets('%s.f[%d:%d]'%(shadow,row*nv,(row+1)*nv-1),e=True,forceElement=ssg)
        for f,v in [(1,1),(7,1),(13,.68),(19,1),(25,1)]:
            for ch in ('.sx','.sz'):c.setKeyframe(shadow+ch,t=f,v=v,itt='auto',ott='auto')
        c.select(clear=True)
        c.lookThru(pan,camera)
        c.modelEditor(pan,e=True,**{k:False for k in flags});c.setFocus(pan)
        frames_dir.mkdir(exist_ok=True)
        c.currentTime(1);c.refresh(force=True)
        preview_path=c.playblast(format='image',compression='png',filename=(frames_dir/'hop').as_posix(),startTime=1,endTime=24,framePadding=4,forceOverwrite=True,showOrnaments=False,viewer=False,percent=100,quality=100,widthHeight=(640,480),offScreen=True)
        files=sorted(frames_dir.glob('hop.*.png'));assert len(files)==24,(preview_path,len(files))
        reports['preview_frames']=len(files)
    finally:
        c.lookThru(pan,oldcam);c.modelEditor(pan,e=True,**settings)
        c.undoInfo(closeChunk=True);c.undo()
        c.autoKeyframe(state=auto);c.currentTime(origtime)
        if oldsel:c.select(oldsel,r=True)
        # Some panel edits are UI state and survive undo.
        if c.modelPanel(pan,q=True,camera=True)!=oldcam:c.lookThru(pan,oldcam)
        c.modelEditor(pan,e=True,**settings)
    assert not c.objExists('Slime_Playblast_TMP') and len(c.ls(type='animCurve'))==reports['curves']
try:
    prior=json.loads(status.read_text(encoding='utf8'))
    assert prior.get('ok') and c.file(q=True,sn=True)==prior['scene'] and len(c.ls(type='animCurve'))==7
    reports.update(prior);reports.pop('preview_error',None);reports.pop('preview_frames',None)
    try: preview()
    except: reports['preview_error']=traceback.format_exc()
    if 'preview_error' not in reports:
        c.currentTime(1)
        c.select(T,r=True)
        assert len(c.ls(type='mesh',ni=True))==1 and not c.objExists('Slime_ContactShadow_TMP') and len(c.ls(type='animCurve'))==7
        c.file(save=True,type='mayaBinary')
except: reports['error']=traceback.format_exc()
status.write_text(json.dumps(reports,indent=1),encoding='utf8')

