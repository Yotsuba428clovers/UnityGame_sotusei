const { fs,raw,blocks,objs,tr,root }=require('./storm-parse.cjs');
const path=require('path'), crypto=require('crypto');
const guid=p=>fs.readFileSync(p+'.meta','utf8').match(/^guid: ([0-9a-f]+)/m)[1];
const gid=()=>crypto.randomUUID().replace(/-/g,'');
const materials='Assets/materials/BattleScenery/',scene='Assets/Scenes/StormCourt.unity';
function asset(template,output,edits){
 let s=fs.readFileSync(template,'utf8');for(const [a,b] of edits)s=s.replace(a,b);
 fs.writeFileSync(output,s); fs.writeFileSync(output+'.meta',fs.readFileSync(template+'.meta','utf8').replace(/guid: [0-9a-f]{32}/,'guid: '+gid()));return guid(output)
}
const skyg=asset(materials+'Sky Terrace HDRI.mat',materials+'Tempest Sky.mat',[
 ['m_Name: Sky Terrace HDRI','m_Name: Tempest Sky'],['_Exposure: 1','_Exposure: 0.7'],['_Rotation: 0','_Rotation: 195'],[/_Tint: .*/, '_Tint: {r: 0.34, g: 0.26, b: 0.52, a: 0.5}']]);
const stonemat=asset('Assets/TempleField/MeadowMaterials/SolarAtlas.mat',materials+'Storm Masonry.mat',[
 ['m_Name: SolarAtlas','m_Name: Storm Masonry'],[/(    - _BaseColor: ).*/,'$1{r: 0.43, g: 0.54, b: 0.70, a: 1}'],[/(    - _Color: ).*/,'$1{r: 0.43, g: 0.54, b: 0.70, a: 1}']]);
const parts=raw.substring(0,raw.indexOf('--- !u!'));let out=parts,free=2200000000;
const node=(name,at=[0,0,0],scale=[1,1,1],yaw=0)=>({name,at,scale,yaw,id:free++,tid:free++,items:[],kids:[]});
const add=(p,c)=>(p.kids.push(c),c);
const generated=node('Storm Court');
const court=add(generated,node('The fractured crossing')),decor=add(generated,node('Conductor pylons')),horizon=add(generated,node('Floating sanctuary'));
const player=add(court,node('Player start',[0,.12,-6]));
function object(name){const o=objs.find(o=>o.name===name && (!root(o).parent||blocks.get(blocks.get(root(o).parent).go)?.name!==name));if(!o)throw Error(name);return o;}
const oldroot=root(object('Meadow Ruins'));
function under(t,par){while(t){if(t.id===par)return true;t=tr.get(t.parent)}return false}
for(const b of blocks.values()){
 if(b.type===1 && under(root(b),oldroot.id))continue;
 if(b.go && under(root(blocks.get(b.go)),oldroot.id))continue;
 let s=b.s;
 if(b.type===104)s=s.replace(/m_FogColor: .*/,'m_FogColor: {r: 0.24, g: 0.28, b: 0.43, a: 1}').replace('m_LinearFogStart: 48','m_LinearFogStart: 20').replace('m_LinearFogEnd: 230','m_LinearFogEnd: 112').replace(/m_AmbientSkyColor: .*/,'m_AmbientSkyColor: {r: 0.46, g: 0.55, b: 0.8, a: 1}').replace(/m_AmbientEquatorColor: .*/,'m_AmbientEquatorColor: {r: 0.36, g: 0.38, b: 0.56, a: 1}').replace(/m_AmbientGroundColor: .*/,'m_AmbientGroundColor: {r: 0.23, g: 0.25, b: 0.36, a: 1}').replace(/(m_SkyboxMaterial: \{fileID: 2100000, guid: )[0-9a-f]+/,'$1'+skyg)
 if(b.type===108)s=s.replace(/m_Color: .*/,'m_Color: {r: 0.72, g: 0.81, b: 1, a: 1}').replace(/m_Intensity: .*/,'m_Intensity: 1.25')
 if(b.type===114)s=s.replace(/playerStart: \{fileID: \d+\}/,'playerStart: {fileID: '+player.tid+'}');
 out+=s;
}
if(!out.includes('guid: '+skyg))throw Error('Sky reference');
const mat=(id)=>'{fileID: 2100000, guid: '+id+', type: 2}';
function importMesh(p,name,at,scale=[1,1,1],yaw=0,material=null,collision=true){
 const copy=(o,dst)=>{
  const original=root(o);
  if(o.comps.some(id=>blocks.get(id).type===64) && (name==='Paving4'||name==='StarPaving4'))dst.layer=6;
  for(const id of o.comps.slice(1)){
   const b=blocks.get(id);
   if(!collision && [64,65,136].includes(b.type))continue;
   let s=b.s;
   if(material && b.type===23)s=s.replace(/(  m_Materials:\n)(?:  - \{fileID: [^\n]+\}\n)+/,v=>v.replace(/\{fileID: [^\n]+\}/g,mat(material)));
   dst.items.push({id:free++,s});
  }
  for(const t of tr.values())if(t.parent===original.id){
   const child=blocks.get(t.go),n=add(dst,node(child.name));n.transform=t.s;copy(child,n);
  }
 };
 let o=object(name),n=add(p,node(name,at,scale,yaw));copy(o,n);return n;
}
const renderer=Array.from(blocks.values()).find(b=>b.type===23),filter=Array.from(blocks.values()).find(b=>b.type===33),box=Array.from(blocks.values()).find(b=>b.type===65);
const cube='{fileID: 10202, guid: 0000000000000000e000000000000000, type: 0}';
const taper='{fileID: 4300000, guid: '+guid(materials+'Faceted Taper.asset')+', type: 2}';
const slate=guid(materials+'Floating Slate.mat'), blue=guid(materials+'Citadel Blue.mat'), glow=guid(materials+'Citadel Beacon.mat');
function shape(p,name,at,size,mesh,material,collider=false){
 const n=add(p,node(name,at,size));
 n.items.push({id:free++,s:filter.s.replace(/m_Mesh: .*/,'m_Mesh: '+mesh)},{id:free++,s:renderer.s.replace(/(  m_Materials:\n)(?:  - [^\n]+\n)+/,'$1  - '+mat(material)+'\n')});
 if(collider)n.items.push({id:free++,s:box.s.replace(/m_Size: .*/,'m_Size: {x: 1, y: 1, z: 1}').replace(/m_Center: .*/,'m_Center: {x: 0, y: 0, z: 0}')});
 return n;
}
const ground=shape(court,'Rampart foundation',[0,-1.2,0],[36,2.32,36],cube,slate,true);ground.layer=6;
for(let x=-16;x<=16;x+=4)for(let z=-16;z<=16;z+=4)importMesh(court,(Math.abs(x)===0||Math.abs(z)===0)?'StarPaving4':'Paving4',[x,0,z],[1,1,1],0,stonemat);
for(const side of [-1,1]){
 for(let i=-16;i<=16;i+=4){
  importMesh(court,'Parapet4',[i,0,side*17.8],[1,1,1],side===1?0:180,stonemat);
  importMesh(court,'Parapet4',[side*17.8,0,i],[1,1,1],side*90,stonemat);
 }
 for(const [x,z,sx,sz] of [[0,side*18.05,36.6,.35],[side*18.05,0,.35,36.6]]){const n=shape(court,'Boundary',[x,1.2,z],[sx,4,sz],cube,slate,true);n.items.splice(0,2);}
 for(const z of [-9,0,9]){
  const p=add(decor,node('Conductor',[side*4.8,0,z]));
  shape(p,'Basalt footing',[0,.30,0],[2.1,.6,2.1],cube,slate,true);
  shape(p,'Blue plinth',[0,.86,0],[1.52,.52,1.52],cube,blue,true);
  shape(p,'Capstone',[0,1.2,0],[1.8,.18,1.8],cube,slate,true);
  const low=shape(p,'Suspended crystal heel',[0,2.52,0],[.58,.9,.58],taper,glow);low.quat=[1,0,0,0];
  shape(p,'Suspended crystal crown',[0,2.52,0],[.58,1.45,.58],taper,glow);
 }
 for(const z of [-12,-3,6,15])importMesh(decor,'Arcade6',[side*15,0,z],[1.22,1.42,1],90,stonemat);
 importMesh(decor,'RuinedHeliographArch',[side*9.25,0,15.6],[.78,.82,.78],side*8,stonemat);
 for(const z of [-13,-4,5,14])importMesh(decor,'TempleColumn',[side*16.8,0,z],[.88,1.15,.88],side*36);
}
for(const [x,z,sz] of [[0,47,1.8],[-39,35,.85],[45,26,1],[-44,-28,.88],[14,-56,.9],[47,-17,.65]]){
 const isl=add(horizon,node('Storm islet',[x,-.3,z],[sz,sz,sz]));
 const crag=shape(isl,'Hanging slate',[0,0,0],[7,10,7],taper,slate);crag.quat=[1,0,0,0];
 shape(isl,'Terrace coping',[0,.08,0],[10,.65,8],cube,blue);
 importMesh(isl,'SolarReliquary',[0,.40,0],[.75,.75,.75],0,stonemat,false);
 importMesh(isl,'TempleColumn',[-3.7,.4,-2.8],[.75,.83,.75],0,null,false);
 importMesh(isl,'TempleColumn',[3.7,.4,-2.8],[.75,.83,.75],0,null,false);
 shape(isl,'Spire',[0,6.8,0],[.74,5.2,.74],taper,glow);
}
function vec(a){return '{'+a.map((v,i)=>['x','y','z','w'][i]+': '+Number(v.toFixed(7))).join(', ')+'}'}
const base=object('Player start'),baseTr=root(base);
function writeNode(n,parent=0){
 let comps=[n.tid,...n.items.map(i=>i.id)];
 out+=base.s.replace(/&\d+/,'&'+n.id).replace(/  m_Component:\n(?:  - component: [^\n]+\n)+/,'  m_Component:\n'+comps.map(i=>'  - component: {fileID: '+i+'}\n').join('')).replace(/m_Name: .*/,'m_Name: '+n.name).replace(/m_Layer: \d+/,'m_Layer: '+(n.layer||0));
 let t=n.transform||baseTr.s;
 if(!n.transform){const a=n.yaw*Math.PI/360;t=t.replace(/m_LocalRotation: .*/,'m_LocalRotation: '+vec(n.quat||[0,Math.sin(a),0,Math.cos(a)])).replace(/m_LocalPosition: .*/,'m_LocalPosition: '+vec(n.at)).replace(/m_LocalScale: .*/,'m_LocalScale: '+vec(n.scale))}
 out+=t.replace(/&\d+/,'&'+n.tid).replace(/m_GameObject: \{fileID: \d+\}/,'m_GameObject: {fileID: '+n.id+'}').replace(/m_Father: \{fileID: \d+\}/,'m_Father: {fileID: '+parent+'}').replace(/  m_Children:(?: \[\])?\n(?:  - \{fileID: \d+\}\n)*/,n.kids.length?'  m_Children:\n'+n.kids.map(k=>'  - {fileID: '+k.tid+'}\n').join(''):'  m_Children: []\n').replace(/m_RootOrder: -?\d+/,'m_RootOrder: '+(parent?-1:5));
 for(const item of n.items) out+=item.s.replace(/&\d+/,'&'+item.id).replace(/m_GameObject: \{fileID: \d+\}/,'m_GameObject: {fileID: '+n.id+'}');
 for(const kid of n.kids)writeNode(kid,n.tid);
}
writeNode(generated);
const ids=new Set([...out.matchAll(/^--- !u!\d+ &(\d+)/gm)].map(m=>m[1]));
for(const m of out.matchAll(/\{fileID: (\d+)\}/g))if(m[1]!=='0'&&!ids.has(m[1]))throw Error('Unresolved reference '+m[1]);
fs.writeFileSync(scene,out);
const sg=gid();fs.writeFileSync(scene+'.meta',fs.readFileSync('Assets/Scenes/battleScene.unity.meta','utf8').replace(/guid: [0-9a-f]+/,'guid: '+sg));
const bs='ProjectSettings/EditorBuildSettings.asset';
fs.writeFileSync(bs,fs.readFileSync(bs,'utf8').replace('  m_configObjects:','  - enabled: 1\n    path: '+scene+'\n    guid: '+sg+'\n  m_configObjects:'));
console.log(ids.size+' scene objects/components validated, '+out.length+' bytes, GUID '+sg);
