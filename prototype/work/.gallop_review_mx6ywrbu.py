import maya.cmds as c
import maya.api.OpenMaya as om
from maya.api.OpenMayaAnim import MFnAnimCurve
import math, json, traceback
from pathlib import Path

report={}
status=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work/.gallop_review_mx6ywrbu.json')
work=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work')
P=12.;speed=8.5;stride=P*speed
mesh='tripo_node_3caf2e8aShape'
legs=[('L_Front',.45),('R_Front',2.70),('R_Hind',7.60),('L_Hind',9.05)]
curves={}
bindings={}
def pos(n):return om.MVector(c.xform(n,q=True,ws=True,t=True))
def points():
    s=om.MSelectionList();s.add(mesh)
    return om.MFnMesh(s.getDagPath(0)).getPoints(om.MSpace.kWorld)
def near(x,limit,label):
    if abs(x)>limit:raise ValueError('%s: %.6f (limit %.4f)'%(label,x,limit))
def tangents(rows):
    rows=[tuple(r) for r in rows];out=[]
    for i,r in enumerate(rows):
        t,v=r[:2];prev=rows[i-1];nxt=rows[(i+1)%len(rows)]
        dl=(v-prev[1])/((t-prev[0])%P);dr=(nxt[1]-v)/((nxt[0]-t)%P)
        slope=(2*dl*dr/(dl+dr) if dl*dr>0 else 0) if len(r)==2 else r[2]
        out.append((t,v,slope))
    return out
def eval_table(rows,t):
    t=t%P
    for i,(a,y,m) in enumerate(rows):
        b,z,n=rows[(i+1)%len(rows)]
        if b<=a:b+=P
        x=t if t>=a else t+P
        if a<=x<=b:
            d=b-a;u=(x-a)/d;u2=u*u;u3=u2*u
            v=(2*u3-3*u2+1)*y+(u3-2*u2+u)*d*m+(-2*u3+3*u2)*z+(u3-u2)*d*n
            deriv=((6*u2-6*u)*y+(-6*u2+6*u)*z)/d+(3*u2-4*u+1)*m+(3*u2-2*u)*n
            return v,deriv
def animate(plug,rows,phase=0):
    rows=tangents(rows)
    times=sorted(set([0.,P]+[(phase+r[0])%P for r in rows]))
    angle=c.getAttr(plug,type=True)=='doubleAngle'
    for t in times:
        v,m=eval_table(rows,t-phase)
        c.setKeyframe(plug,t=1+t,v=v)
        a=math.degrees(math.atan(m))
        c.keyTangent(plug,e=True,t=(1+t,1+t),lock=False,itt='fixed',ott='fixed',ia=a,oa=a)
    ac=(c.listConnections(plug,s=True,d=False,type='animCurve') or [])[0]
    for ch in ('preInfinity','postInfinity'):c.setAttr(ac+'.'+ch,MFnAnimCurve.kCycle)
    curves[plug]=(rows,phase)
    return ac
def wave(plug,amplitude,peak,offset=0,second=False):
    # Four smooth quarter turns make a compact editable periodic FK curve.
    f=2 if second else 1
    rows=[(i*P/(4*f),offset+amplitude*math.cos(i*math.pi/2),-amplitude*math.sin(i*math.pi/2)*2*math.pi*f/P) for i in range(4*f)]
    animate(plug,rows,peak)
def shifted(n,attr,rows,t):animate(n+'.'+attr,rows,t)
PASS=1
from collections import defaultdict
def prepare():
    original=c.file(q=True,sn=True)
    assert Path(original).stem.startswith('wolf_run_cycle') and c.objExists('WOLF_RIG')
    layer='Run_ForwardTravel';c.setAttr(layer+'.mute',True)
    root=c.animLayer(q=True,root=True)
    c.animLayer(layer,e=True,selected=False,preferred=False);c.animLayer(root,e=True,selected=True,preferred=True)
    controls=c.sets('WOLF_Animation_Controls',q=True)
    for ctrl in controls:
        if ctrl=='Global_CTRL':continue
        for a in c.listAttr(ctrl,k=True) or []:
            plug=ctrl+'.'+a
            ac=c.listConnections(plug,s=True,d=False,type='animCurve') or []
            if ac:
                c.cutKey(ac,clear=True)
                if c.getAttr(plug,settable=True):c.setAttr(plug,0)
                else:c.setKeyframe(plug,t=1,v=0)
    c.currentTime(1)
    return original
def body():
    animate('Body_CTRL.ty',[(0,-5.8),(1.5,-5.1),(3.8,-8.4),(5.2,-9.1),(6.9,-6.3),(8.3,-4.8),(9.7,-7.3),(11,-6.4)])
    animate('Body_CTRL.rx',[(0,-3),(1.8,1.2),(4.7,7.6),(6.5,4.5),(8.4,-2),(10.2,-7.6),(11.4,-5.5)])
    wave('Body_CTRL.rz',1.7,3.0);wave('Body_CTRL.ry',1.4,3.6)
    animate('Pelvis_CTRL.tz',[(0,-3),(2.3,-4.5),(4.3,-3.4),(6,1.2),(7.6,4.4),(9,3.4),(10.8,.6)])
    animate('Pelvis_CTRL.ty',[(0,-.5),(2,-1.1),(4.3,1),(6.8,3.5),(8.8,1.5),(10.5,-1.5)])
    animate('Pelvis_CTRL.rx',[(0,-9),(2.1,-14),(4.2,-5),(6.8,19),(8.2,21),(10.2,11)])
    wave('Pelvis_CTRL.ry',3,9)
    animate('Chest_CTRL.tz',[(0,2.0),(2.4,2.9),(4.4,.5),(6.8,-2.4),(8,-2),(10.6,.8)])
    animate('Chest_CTRL.ty',[(0,1),(2,-.4),(4.8,-2),(7,.6),(9,2),(10.5,1.3)])
    animate('Chest_CTRL.rx',[(0,-3),(2.5,4),(4.7,6),(7,-3),(9.3,-8),(11,-5)])
    wave('Chest_CTRL.ry',2.7,2)
    animate('Neck_CTRL.rx',[(0,5),(2,1),(4.5,-6),(6,-7),(8,2),(10,9)])
    animate('Head_CTRL.rx',[(0,.5),(2.2,-2),(4.7,-3),(6.8,1.5),(9.7,2.2)])
    wave('Head_CTRL.ry',1.3,10)
    for i,n in enumerate(['Base','Mid','Bend','Upper','Tip']):
        wave('Tail_'+n+'_CTRL.rx',[8,6,4.5,3.1,2.3][i],(5.5+i*.55)%P,[-9,-9,-17,-9,-4][i])
        wave('Tail_'+n+'_CTRL.ry',[3,2.6,2.1,1.5,1][i],(9+i*.55)%P)
def legs_anim():
    for label,phase in legs:
        f='Front' in label;lead=label in ('R_Front','L_Hind');side=label[0]
        n=label+'_Paw_IK_CTRL';pole=label+'_Pole_CTRL';suf='FBXASC046'+side
        foot=('frontHorselink' if f else 'rearFoot')+suf
        top=('frontUpr' if f else 'rearUpr')+suf
        j1,j2,j3=[label+'_'+x+'_DRV' for x in ('Upper','Bend','End')]
        length=(pos(j1)-pos(j2)).length()+(pos(j2)-pos(j3)).length()
        duration=(3.85 if lead else 3.65) if f else (3.05 if lead else 3.25)
        reach=(17.5 if lead else 12.0) if f else (22.5 if lead else 16.0)
        reach+=0.0
        release=reach-speed*duration
        if f:
            z=[(0,reach,-speed),(duration,release,-speed),(duration+.95,release-4.6,0),(6.45,-14 if lead else -17),(7.9,-5),(9.15,7 if lead else 5),(10.8,reach+4.3,0)]
            lift=[(0,0),(duration,0),(duration+.85,3.2),(5.8,10.2),(7.6,15.1),(9.1,13.6),(10.5,7.6),(11.35,2.6)]
            rot=[(0,0),(duration-1,0),(duration,27),(5.2,77),(6.75,104),(8.1,65),(9.45,17),(10.8,-7),(11.6,-3.5)]
            net=[(0,-9),(1.2,-5),(2.6,14),(duration,36),(5.4,42),(7.2,22),(8.5,-15),(10,-26),(11.3,-15)]
        else:
            z=[(0,reach,-speed),(duration,release,-speed),(4.25,release-7.2),(5.45,-24.8 if lead else -27.0,0),(6.85,-19),(8.0,-3.3),(9.4,16.5 if lead else 14.2),(10.8,reach+4.0,0)]
            lift=[(0,0),(duration,0),(4.25,5.5),(5.55,12.8),(6.9,16.7),(8.3,17.5),(9.65,12),(10.85,6),(11.45,2.2)]
            rot=[(0,0),(duration-.9,0),(duration,30),(4.4,73),(5.5,111),(6.6,113),(7.8,75),(9.1,32),(10.5,-5),(11.3,-7)]
            net=[(0,-16),(1.25,3),(2.4,25),(duration,46),(4.6,61),(5.65,64),(6.95,27),(8.2,-24),(9.8,-37),(11,-28)]
        rotT=tangents(rot);netT=tangents(net);liftT=tangents(lift);zT=tangents(z)
        rollpeak=27 if f else 30
        maxroll=math.radians(rollpeak)
        pivotZ=10.0 if f else 12.2
        pivotY=-2.8 if f else -3.1
        def roll(q):
            angle=eval_table(rotT,q)[0]
            if q<=duration:a=math.radians(max(0,angle))
            elif q<duration+1.65:
                u=(q-duration)/1.65;a=maxroll*(1-u*u*(3-2*u))
            else:a=0
            return pivotY*(1-math.cos(a))+pivotZ*math.sin(a),pivotZ*(1-math.cos(a))-pivotY*math.sin(a)
        def value(q,ch):
            q=q%P;dy,dz=roll(q)
            if ch=='ty':return eval_table(liftT,q)[0]+dy
            if ch=='tz':return eval_table(zT,q)[0]+dz
            return eval_table(netT,q)[0]-eval_table(rotT,q)[0]
        sample=sorted(set([0,duration,duration-.95]+[i*.5 for i in range(24)]+[row[0] for row in rot+net+z+lift]))
        for ch in ('tz','ty','pasternPitch' if f else 'hockPitch'):
            rows=[]
            for q in sample:
                slope=(value(q+.002,ch)-value(q-.002,ch))/.004
                rows.append((q,value(q,ch),slope))
            shifted(n,ch,rows,phase)
        shifted(n,'rx',rot,phase)
        shifted(n,'toeCurl',[(0,0),(duration,0),(5.6,4),(7.4,7 if f else 4),(9.5,0)],phase)
        shifted(n,'tx',[(0,0),(duration,0),(6.8,1.1 if side=='L' else -1.1),(9.6,.7 if side=='L' else -.7)],phase)
        shifted(pole,'tz',[(0,2),(duration,-3),(6,-7 if f else 4),(8.9,-1 if f else 8),(10.8,4)],phase)
        if f:
            sh=side+'_Shoulder_CTRL'
            shifted(sh,'tz',[(0,4.4),(1.6,2.2),(duration,-2.0),(6.0,-3.5),(8.4,-.2),(10.2,4.8)],phase)
            shifted(sh,'ty',[(0,.0),(1.6,-1.9),(duration,-.3),(6.6,1.6),(9,.9)],phase)
        bindings[label]=(n,foot,label+'_IKH',top,length,phase,duration,pivotY,pivotZ)
def reach_fit():
    old=curves['Body_CTRL.ty'][0];need=[]
    for j in range(96):
        q=j/8;c.currentTime(1+q);gap=0
        for label,(n,foot,handle,upper,length,*_) in bindings.items():
            v=pos(upper)-pos(handle);used=length-.38;rest=used**2-v.x*v.x-v.z*v.z
            if rest<0:raise ValueError('horizontal reach %s %.2f: %.2f %.2f'%(label,q,v.z,length))
            gap=max(gap,v.y-math.sqrt(rest))
        need.append(gap)
    offs=[max([0]+[g+.12-1.8*min(abs(k/2-j/8),P-abs(k/2-j/8))**1.35 for j,g in enumerate(need) if g>0]) for k in range(24)]
    if max(offs)>.01:
        c.cutKey('Body_CTRL.ty',clear=True)
        animate('Body_CTRL.ty',[(i/2,eval_table(old,i/2)[0]-offs[i]) for i in range(24)])
    report['extra_lowering']=round(max(offs),3)
def travel():
    layer='Run_ForwardTravel'
    ac=c.animLayer(layer,q=True,animCurves=True)[0]
    c.cutKey(ac,clear=True)
    for f,v in [(1,0),(1+P,stride)]:
        c.setKeyframe('Global_CTRL',at='translateZ',animLayer=layer,t=f,v=v,itt='linear',ott='linear')
    ac=c.animLayer(layer,q=True,animCurves=True)[0]
    for a in ['preInfinity','postInfinity']:c.setAttr(ac+'.'+a,MFnAnimCurve.kCycleRelative)
    c.playbackOptions(minTime=1,maxTime=P,animationStartTime=1,animationEndTime=P+1,loop='continuous',playbackSpeed=1)
def verify():
    worst=0.;slip=0.;floor=1e5;lowest=[];contact=defaultdict(list);poses=[]
    c.setAttr('Run_ForwardTravel.mute',False)
    for k in range(49):
        t=k/4;c.currentTime(1+t);wp={}
        for label,(n,foot,h,upper,length,phase,duration,py,pz) in bindings.items():
            worst=max(worst,(pos(n)-pos(foot)).length())
            u=(t-phase)%P
            if u<=duration:
                a=math.radians(c.getAttr(n+'.rx'))
                fixed=pos(foot)+om.MVector(0,py*math.cos(a)-pz*math.sin(a),py*math.sin(a)+pz*math.cos(a))
                contact[(label,math.floor((t-phase)/P))].append(fixed)
            wp[label]=[round(pos(foot).z-c.getAttr('Global_CTRL.tz'),2),round(pos(foot).y,2)]
        if k%2==0:
            pts=points();v=min(p.y for p in pts);floor=min(floor,v);lowest.append([t,round(v,3)])
        if k%4==0:poses.append([t,wp])
    for items in contact.values():slip=max(slip,max((p-items[0]).length() for p in items))
    report.update(ik_cm=worst,contact_cm=slip,min_y=floor,ground=lowest,poses=poses)
    c.setAttr('Run_ForwardTravel.mute',True);c.currentTime(1);a=points();c.currentTime(P+1);b=points()
    report['seam_cm']=max((x-y).length() for x,y in zip(a,b))
    c.currentTime(1)
def record():
    panel=next(p for p in c.getPanel(type='modelPanel') if c.modelPanel(p,q=True,camera=True)=='persp')
    fs=['nurbsCurves','joints','ikHandles','grid','headsUpDisplay','selectionHiliteDisplay','locators','cameras']
    flags={s:c.modelEditor(panel,q=True,**{s:True}) for s in fs}
    oldsel=c.ls(sl=True) or [];curr=c.currentTime(q=True)
    cam=None
    try:
        cam,shape=c.camera(n='WolfCompareTmp',orthographic=True)
        c.setAttr(shape+'.orthographicWidth',154)
        normal=om.MVector(1,.104,.147).normal();right=(om.MVector(0,1,0)^normal).normal();up=(normal^right).normal()
        eye=om.MVector(0,35,-2)+normal*270
        c.xform(cam,ws=True,m=list(right)+[0]+list(up)+[0]+list(normal)+[0]+list(eye)+[1])
        c.lookThru(panel,cam);c.modelEditor(panel,e=True,**{s:False for s in fs});c.select(clear=True);c.setFocus(panel)
        folder=Path('C:/Users/G2320/UnityGame_sotusei/prototype/work/.gallop_review_mx6ywrbu_p%d'%PASS);folder.mkdir(exist_ok=True)
        c.currentTime(1);c.refresh(force=True)
        c.playblast(format='image',compression='png',filename=(folder/'run').as_posix(),startTime=1,endTime=P,forceOverwrite=True,framePadding=4,viewer=False,showOrnaments=False,offScreen=True,percent=100,widthHeight=(720,432))
    finally:
        c.lookThru(panel,'persp');c.modelEditor(panel,e=True,**flags)
        if cam and c.objExists(cam):c.delete(cam)
        c.currentTime(curr)
        if oldsel:c.select(oldsel,r=True)
def run():
    auto=c.autoKeyframe(q=True,state=True);c.autoKeyframe(state=False)
    c.undoInfo(openChunk=True,chunkName='RebuildReferenceGallop')
    try:
        original=prepare();body();legs_anim();reach_fit();travel();verify();record()
        c.select('Body_CTRL',r=True);c.currentTime(1)
    except:
        c.undoInfo(closeChunk=True);c.undo();raise
    else:c.undoInfo(closeChunk=True)
    finally:c.autoKeyframe(state=auto)
    report['pass']=PASS
try:run()
except:report['error']=traceback.format_exc()
status.write_text(json.dumps(report,indent=2),encoding='utf8')

