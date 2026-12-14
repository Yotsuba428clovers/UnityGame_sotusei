import maya.cmds as c,json
ctl='textureVariant_C0_ctl'
for n in [ctl,'pasted__'+ctl]:
 p=n+'.textureVariant'
 if c.objExists(p): c.setAttr(p,keyable=True)
if c.objExists(ctl+'.textureVariant'): c.setAttr(ctl+'.textureVariant',0)
c.select(ctl,r=True)
c.refresh(force=True)
c.file(save=True,type='mayaBinary',force=True)
report={'scene':c.file(q=True,sn=True),'selected':c.ls(sl=True,l=True),'variant':c.getAttr(ctl+'.textureVariant'),'enum':c.attributeQuery('textureVariant',node=ctl,listEnum=True),'keyable':c.getAttr(ctl+'.textureVariant',keyable=True),'modified':c.file(q=True,modified=True)}
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_finish_report.json','w',encoding='utf-8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
