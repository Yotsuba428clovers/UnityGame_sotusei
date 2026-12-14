import maya.cmds as c, json, os
out={'scene':c.file(q=True,sn=True),'modified':c.file(q=True,modified=True),'workspace':c.workspace(q=True,rd=True),'control':{},'choices':[],'relevantFiles':[],'roots':c.ls(assemblies=True,l=True)}
ctl='textureVariant_C0_ctl'
if c.objExists(ctl):
 for a in c.listAttr(ctl,ud=True) or []:
  p=ctl+'.'+a
  try: out['control'][a]={'type':c.getAttr(p,type=True),'value':c.getAttr(p),'enum':c.attributeQuery(a,node=ctl,listEnum=True),'outputs':c.listConnections(p,s=False,d=True,p=True)}
  except: pass
for n in c.ls(type='choice') or []:
 row={'node':n,'selector':None,'inputs':[],'outputs':[]}
 try: row['selector']=c.getAttr(n+'.selector')
 except: pass
 try: row['inputs']=c.listAttr(n+'.input',m=True) or []
 except: pass
 for attr in ['selector']+[f'input[{i}]' for i in range(12)]:
  p=n+'.'+attr
  if not c.objExists(p): continue
  try:
   row.setdefault('incoming',{})[attr]=c.listConnections(p,s=True,d=False,p=True) or []
   if attr.startswith('input[') and not row['incoming'][attr]: row.setdefault('values',{})[attr]=c.getAttr(p)
  except: pass
 try: row['outputs']=c.listConnections(n+'.output',s=False,d=True,p=True) or []
 except: pass
 out['choices'].append(row)
for n in c.ls(type='file') or []:
 try:
  path=c.getAttr(n+'.fileTextureName')
  if any(k in n.lower() or k in path.lower() for k in ['cloth','hair','attachment','ice','flame','thander','window']):
   out['relevantFiles'].append({'node':n,'path':path,'exists':os.path.exists(path),'out':c.listConnections(n+'.outColor',s=False,d=True,p=True) or []})
 except: pass
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_graph.json','w',encoding='utf-8') as f: json.dump(out,f,ensure_ascii=False,indent=2)
