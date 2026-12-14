import maya.cmds as c, json, os
report={'sceneBefore':c.file(q=True,sn=True),'modifiedBefore':c.file(q=True,modified=True),'connections':[],'verification':[],'warnings':[],'savedAs':None}
sets=[
 {'prefix':'','ctl':'textureVariant_C0_ctl','files':{'cloth':'ice_cloth_tex','hair':'file12','attachment':'ice_attachment_tex'}},
 {'prefix':'pasted__','ctl':'pasted__textureVariant_C0_ctl','files':{'cloth':'pasted__ice_cloth_tex','hair':'pasted__file14','attachment':'pasted__ice_attachment_tex'}}
]
variants=['Default','flame','thander','window']
try:
 for s in sets:
  if not c.objExists(s['ctl']):
   report['warnings'].append('Control not found: '+s['ctl']); continue
  attr=s['ctl']+'.textureVariant'
  if not c.objExists(attr):
   report['warnings'].append('Attribute not found: '+attr); continue
  # Keep the same four numeric values while making the UI label clear.
  c.addAttr(attr,e=True,enumName='Default:Flame:Thunder:Window')
  for kind,fileNode in s['files'].items():
   choice=s['prefix']+kind+'_textureVariant_choice'
   if not (c.objExists(choice) and c.objExists(fileNode)):
    report['warnings'].append('Missing switch node or active texture: '+choice+' -> '+fileNode); continue
   dst=fileNode+'.fileTextureName'; src=choice+'.output'
   previous=c.listConnections(dst,s=True,d=False,p=True) or []
   if previous != [src]:
    c.connectAttr(src,dst,force=True)
   report['connections'].append({'from':src,'to':dst,'previous':previous})
 # Exercise each enum option on both installed controls, verify that their active material texture path follows the matching SourceImages map.
 for s in sets:
  if not c.objExists(s['ctl']+'.textureVariant'): continue
  for idx,label in enumerate(variants):
   c.setAttr(s['ctl']+'.textureVariant',idx)
   c.dgdirty(allPlugs=True); c.refresh(force=True)
   row={'control':s['ctl'],'index':idx,'variant':label,'textures':{},'ok':True}
   for kind,fileNode in s['files'].items():
    choice=s['prefix']+kind+'_textureVariant_choice'
    if not (c.objExists(choice) and c.objExists(fileNode)): continue
    actual=c.getAttr(fileNode+'.fileTextureName')
    expected=c.getAttr('textureVariantPaths.'+kind+'_'+label) if not s['prefix'] else c.getAttr('pasted__textureVariantPaths.'+kind+'_'+label)
    good=os.path.isfile(actual) and os.path.normcase(os.path.normpath(actual))==os.path.normcase(os.path.normpath(expected))
    row['textures'][kind]={'path':actual,'exists':os.path.isfile(actual),'expected':expected,'ok':good}
    row['ok']=row['ok'] and good
   report['verification'].append(row)
 # Return both visible controls to the saved default look.
 for s in sets:
  if c.objExists(s['ctl']+'.textureVariant'): c.setAttr(s['ctl']+'.textureVariant',0)
 c.refresh(force=True)
 out=r'C:\Users\G2320\UnityGame_sotusei\prototype\work\main_chara_wardrobe.mb'
 base,ext=os.path.splitext(out); i=1
 while os.path.exists(out):
  out=base+'_'+str(i).zfill(2)+ext; i+=1
 c.file(rename=out); c.file(save=True,type='mayaBinary',force=True)
 report['savedAs']=out
 report['sceneAfter']=c.file(q=True,sn=True)
 report['modifiedAfter']=c.file(q=True,modified=True)
except Exception as e:
 report['error']=repr(e)
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_fix_report.json','w',encoding='utf-8') as f: json.dump(report,f,ensure_ascii=False,indent=2)
