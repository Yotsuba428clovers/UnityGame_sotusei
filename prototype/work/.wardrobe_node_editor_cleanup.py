import maya.cmds as c,json
ed='nodeEditorPanel1NodeEditorEd'
report={'editor':ed,'removedFromView':[],'activeTab':None,'renamed':False,'error':None}
try:
 for n in ['curveShape4','curveShape1','curveShape3','curveShape2']:
  try:
   c.nodeEditor(ed,e=True,removeNode=n); report['removedFromView'].append(n)
  except Exception as x: report.setdefault('removeErrors',[]).append(n+': '+repr(x))
 report['activeTab']=c.nodeEditor(ed,q=True,activeTab=True)
 c.nodeEditor(ed,e=True,renameTab=(report['activeTab'],'Wardrobe Texture Switch'))
 report['renamed']=True
 c.nodeEditor(ed,e=True,layout=True); c.nodeEditor(ed,e=True,frameAll=True)
 c.file(save=True,force=True); report['saved']=True
except Exception as e: report['error']=repr(e); report['saved']=False
with open(r'C:\Users\G2320\UnityGame_sotusei\prototype\work\.wardrobe_node_editor_cleanup_report.json','w',encoding='utf-8') as f:json.dump(report,f,ensure_ascii=False,indent=2)
