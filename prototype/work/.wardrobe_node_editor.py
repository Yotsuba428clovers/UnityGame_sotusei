import maya.cmds as c,json
report={'scene':c.file(q=True,sn=True),'variantBefore':c.getAttr('textureVariant_C0_ctl.textureVariant') if c.objExists('textureVariant_C0_ctl.textureVariant') else None,'editor':None,'nodes':[],'error':None}
try:
 before=set(c.lsUI(windows=True) or [])
 c.NodeEditorWindow()
 windows=c.lsUI(windows=True) or []
 editors=[e for e in (c.lsUI(editors=True) or []) if 'nodeEditor' in e.lower()]
 report['windowsNew']=[w for w in windows if w not in before]
 report['editors']=editors
 if not editors: raise RuntimeError('Node Editor control not found after opening its window')
 ed=editors[-1]
 report['editor']=ed
 nodes=['textureVariant_C0_ctl','textureVariantPaths','cloth_textureVariant_choice','hair_textureVariant_choice','attachment_textureVariant_choice','ice_cloth_tex','file12','ice_attachment_tex','cloth','hair','attachment']
 for n in nodes:
  if c.objExists(n):
   c.nodeEditor(ed,e=True,addNode=n)
   report['nodes'].append(n)
 c.nodeEditor(ed,e=True,frameAll=True)
 # Preserve the live variant value; only save the graph view in the existing working copy.
 report['variantAfter']=c.getAttr('textureVariant_C0_ctl.textureVariant')
 c.file(save=True,force=True)
 report['saved']=True
except Exception as e:
 report['error']=repr(e)
 report['saved']=False
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_node_editor_report.json','w',encoding='utf-8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
