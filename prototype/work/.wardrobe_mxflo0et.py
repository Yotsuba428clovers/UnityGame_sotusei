import maya.cmds as c,json,traceback,os
from pathlib import Path
d={}
try:
 n='textureVariant_C0_ctl'
 d.update(scene=c.file(q=True,sn=True),workspace=c.workspace(q=True,rd=True),modified=c.file(q=True,modified=True),selection=c.ls(sl=True,long=True),assemblies=c.ls(assemblies=True),materials=c.ls(mat=True),fileNodes=[],shadingGroups=[],meshes=[],nodes={})
 if c.objExists(n):
  d['control']={'name':n,'type':c.nodeType(n),'attrs':{}}
  for a in c.listAttr(n,ud=True) or []:
   p=n+'.'+a
   try:d['control']['attrs'][a]={'type':c.getAttr(p,type=True),'value':c.getAttr(p),'enum':c.attributeQuery(a,node=n,listEnum=True),'inputs':c.listConnections(p,s=True,d=False,plugs=True),'outputs':c.listConnections(p,s=False,d=True,plugs=True)}
   except Exception as e:d['control']['attrs'][a]={'error':str(e)}
  d['control']['allkeys']=[a for a in c.listAttr(n,k=True) or []]
 for f in c.ls(type='file'):
  try:d['fileNodes'].append({'node':f,'path':c.getAttr(f+'.fileTextureName'),'colorSpace':c.getAttr(f+'.colorSpace') if c.attributeQuery('colorSpace',node=f,exists=True) else None,'uv':c.listConnections(f+'.uvCoord',s=True,d=False,p=True),'out':c.listConnections(f+'.outColor',s=False,d=True,p=True),'alpha':c.listConnections(f+'.outAlpha',s=False,d=True,p=True)})
  except:pass
 for sg in c.ls(type='shadingEngine'):
  try:d['shadingGroups'].append({'node':sg,'surface':c.listConnections(sg+'.surfaceShader',s=True,d=False,p=True),'members':c.sets(sg,q=True) or []})
  except:pass
 for mesh in c.ls(type='mesh',ni=True):
  tr=(c.listRelatives(mesh,p=True) or [None])[0]
  d['meshes'].append({'shape':mesh,'transform':tr,'parent':(c.listRelatives(tr,p=True) or [None])[0],'bbox':c.exactWorldBoundingBox(mesh),'shaders':c.listConnections(mesh,type='shadingEngine')})
 targets=['textureVariant_C0_ctl','textureVariant_C0','C0_body_mat','C0_body','C0']
 for n in targets:
  if c.objExists(n):
   d['nodes'][n]={'type':c.nodeType(n),'in':c.listConnections(n,s=True,d=False,p=True),'out':c.listConnections(n,s=False,d=True,p=True)}
 d['dynamicTypes']={t:c.ls(type=t) for t in ['choice','blendColors','layeredTexture','aiImage','aiSwitch','file','shadingEngine']}
except:d['error']=traceback.format_exc()
Path('C:/Users/G2320/UnityGame_sotusei/prototype/work/.wardrobe_mxflo0et.json').write_text(json.dumps(d,indent=2),encoding='utf8')

