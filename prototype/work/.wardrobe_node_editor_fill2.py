import maya.cmds as c,json
report={'scene':c.file(q=True,sn=True),'variant':c.getAttr('textureVariant_C0_ctl.textureVariant') if c.objExists('textureVariant_C0_ctl.textureVariant') else None,'editorExists':False,'nodesAdded':[],'error':None}
ed='nodeEditorPanel1NodeEditorEd'
try:
 report['editorExists']=bool(c.nodeEditor(ed,q=True,exists=True))
 report['activeTab']=c.nodeEditor(ed,q=True,activeTab=True)
 nodes=['textureVariant_C0_ctl','textureVariantPaths','cloth_textureVariant_choice','hair_textureVariant_choice','attachment_textureVariant_choice','ice_cloth_tex','file12','ice_attachment_tex','cloth','hair','attachment']
 for n in nodes:
  if c.objExists(n):
   c.nodeEditor(ed,e=True,addNode=n)
   report['nodesAdded'].append(n)
 c.nodeEditor(ed,e=True,layout=True)
 c.nodeEditor(ed,e=True,frameAll=True)
 report['allNodes']=c.nodeEditor(ed,q=True,allNodes=True)
 c.file(save=True,force=True)
 report['saved']=True
except Exception as e:
 report['error']=repr(e); report['saved']=False
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_node_editor_fill2_report.json','w',encoding='utf-8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
