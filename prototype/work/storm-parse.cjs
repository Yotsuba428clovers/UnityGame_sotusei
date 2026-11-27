const fs=require("fs"), raw=fs.readFileSync("Assets/Scenes/battleScene.unity","utf8").replace(/\r/g,"")
const blocks=new Map, objs=[], tr=new Map;
for(const m of raw.matchAll(/^--- !u!(\d+) &(\d+)[^\n]*\n([\s\S]*?)(?=^--- !u!|(?![\s\S]))/gm)){
 const id=+m[2], type=+m[1], s=m[0], refs=(rg)=>[...s.matchAll(rg)].map(x=>+x[1]);
 const b={id,type,s,name:s.match(/^  m_Name: (.*)$/m)?.[1],go:refs(/  m_GameObject: \{fileID: (\d+)\}/g)[0],comps:refs(/  - component: \{fileID: (\d+)\}/g), parent:refs(/  m_Father: \{fileID: (\d+)\}/g)[0]};
 blocks.set(id,b);if(type===1)objs.push(b);if(type===4||type===224)tr.set(id,b);
}
const root=o=>blocks.get(o.comps[0]);
function tree(t,d=0){const o=blocks.get(t.go);console.log(" ".repeat(d)+o.name+" "+o.comps.map(x=>blocks.get(x).type).join("/"),t.s.match(/m_LocalPosition: .*/)[0],t.s.match(/m_LocalScale: .*/)[0]); for(const c of tr.values())if(c.parent===t.id)tree(c,d+1)}
if(require.main===module){console.log("ROOTS",objs.filter(o=>!root(o).parent).map(o=>o.name));for(const name of ["Arcade6","RuinedHeliographArch","Paving4","TempleColumn","WayBanner","BrokenPillar","SolarReliquary","LimestoneBluff","SunStele","Stairs8","PilgrimWall","DistantGrove","Parapet4","ProcessionArch"]){const o=objs.find(o=>o.name===name);if(o)tree(root(o))}}
module.exports={fs,raw,blocks,objs,tr,root};
