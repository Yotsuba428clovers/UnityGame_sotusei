import maya.cmds as c,json,os
names=['textureVariantPaths','pasted__textureVariantPaths','cloth','hair','attachment','skin','ice_cloth_tex','ice_attachment_tex','file12','pasted__cloth','pasted__hair','pasted__attachment','pasted__skin','pasted__ice_cloth_tex','pasted__ice_attachment_tex','pasted__file14','pasted__file13']
out={}
for n in names:
 if not c.objExists(n): continue
 row={'type':c.nodeType(n),'attrs':{},'connections':{}}
 for a in c.listAttr(n) or []:
  if a.startswith(('cloth_','hair_','attachment_','skin_')) or a in ['color','xBaseColorMap','fileTextureName']:
   p=n+'.'+a
   try: row['attrs'][a]={'value':c.getAttr(p),'type':c.getAttr(p,type=True),'in':c.listConnections(p,s=True,d=False,p=True),'out':c.listConnections(p,s=False,d=True,p=True)}
   except: pass
 for p in c.listConnections(n,s=True,d=False,p=True) or []: row['connections'].setdefault('incoming',[]).append(p)
 for p in c.listConnections(n,s=False,d=True,p=True) or []: row['connections'].setdefault('outgoing',[]).append(p)
 out[n]=row
out['shadingGroups']={}
for sg in c.ls(type='shadingEngine') or []:
 surf=c.listConnections(sg+'.surfaceShader',s=True,d=False,p=True) or []
 if any(x in ' '.join(surf+[sg]) for x in ['cloth','hair','attachment','skin']):
  out['shadingGroups'][sg]={'surface':surf,'members':c.sets(sg,q=True) or []}
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_active.json','w',encoding='utf-8') as f: json.dump(out,f,ensure_ascii=False,indent=2)
