const cp=require("node:child_process"),fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict"),rl=require("node:readline");
const p=cp.spawn(path.resolve("build","Fixture.exe"),[],{windowsHide:true});
const lines=rl.createInterface({input:p.stdout})[Symbol.asyncIterator]();
let id=0,checks=0;
async function rpc(method,params={}){p.stdin.write(JSON.stringify({jsonrpc:"2.0",method,id:++id,params})+"\n");let r=JSON.parse((await lines.next()).value);assert.equal(r.id,id);return r.result}
async function call(name,args={},bad=false){let r=await rpc("tools/call",{name:"share_"+name,arguments:args});let value=JSON.parse(r.content[0].text);assert.equal(r.isError,bad,JSON.stringify({name,value}));checks++;return value}
(async()=>{
try{
const {Root,Local,ws:workspace}=JSON.parse((await rl.createInterface({input:p.stderr})[Symbol.asyncIterator]().next()).value);
const init=await rpc("initialize",{protocolVersion:"2025-06-18"});assert.equal(init.protocolVersion,"2025-06-18");
p.stdin.write('{"jsonrpc":"2.0","method":"notifications/initialized"}\n');
let tools=(await rpc("tools/list")).tools;assert.equal(tools.length,15);assert(!tools.some(t=>/delete|remove|move|rename/.test(t.name))); console.log("MCP", tools.map(t=>t.name).join(", "));
await call("status");
const localDraft=await call("prepare",{path:"서류.txt"});
fs.writeFileSync(localDraft.local_file,"Claude Code");
await call("publish",{path:"서류.txt",version:"NEW",slot:localDraft.slot});
let localCopy=await call("checkout",{path:"서류.txt"});
assert.equal(fs.readFileSync(localCopy.local_file,"utf8"),"Claude Code");
const zlib=require("node:zlib");
function archive(file,parts){
 let index=[],data=[],pos=0;
 for(let [n,t] of Object.entries(parts)){
  let s=Buffer.from(t),name=Buffer.from(n),h=Buffer.alloc(30);h.writeUInt32LE(0x04034b50);h.writeUInt16LE(20,4);h.writeUInt32LE(zlib.crc32(s),14);h.writeUInt32LE(s.length,18);h.writeUInt32LE(s.length,22);h.writeUInt16LE(name.length,26);
  let c=Buffer.alloc(46);c.writeUInt32LE(0x02014b50);c.writeUInt16LE(20,4);h.copy(c,6,4,30);c.writeUInt32LE(pos,42);
  data.push(h,name,s);index.push(c,name);pos+=h.length+name.length+s.length;
 }
 let end=Buffer.alloc(22);end.writeUInt32LE(0x06054b50);end.writeUInt16LE(index.length/2,8);end.writeUInt16LE(index.length/2,10);end.writeUInt32LE(Buffer.concat(index).length,12);end.writeUInt32LE(pos,16);
 fs.writeFileSync(path.join(Root,file),Buffer.concat([...data,...index,end]));
}
for (let [ext,part] of [["hwpx","Contents/section0.xml"],["docx","word/document.xml"],["pptx","ppt/slides/slide1.xml"]]){
 archive("example."+ext,{[part]:"<doc><p><t>문서 본문</t></p></doc>"});
 assert.match((await call("preview",{path:"example."+ext})).preview,/문서 본문/);
}
archive("example.xlsx",{"xl/sharedStrings.xml":"<sst><si><t>예산</t></si></sst>","xl/worksheets/sheet1.xml":'<row><c r="A1" t="s"><v>0</v></c><c r="B1"><v>33</v></c></row>'});
assert.match((await call("preview",{path:"example.xlsx"})).preview,/A1 예산\s+B1 33/);
archive("bad.docx",{"word/document.xml":'<!DOCTYPE doc><doc><p><t>invalid</t></p></doc>'});
await call("preview",{path:"bad.docx"},true);
await call("mkdir",{path:"한글 폴더"});const target="한글 폴더/사업비 #1.txt";
let v1=await call("save_text",{path:target,text:"테스트 원본 ✓",version:"NEW",bom:true});
let a=await call("read_text",{path:target});assert.equal(a.text,"테스트 원본 ✓");assert.equal(a.bom,true);
let result=await call("find",{query:"사업비"});
if(result.pending){
 for(let i=0;i<300&&(await call("index_status")).running;i++)await new Promise(done=>setTimeout(done,50));
 result=await call("find",{query:"사업비"});
}
assert.equal(result.pending,false);assert.equal(result.rows.length,1);
let v2=await call("save_text",{path:target,version:v1.version,text:"수정했어요",bom:true});
assert.equal(fs.readFileSync(v2.backup,"utf8"),"\ufeff테스트 원본 ✓");assert.equal((await call("read_text",{path:target})).text,"수정했어요");
await call("save_text",{path:target,version:v1.version,text:"충돌"},true);
await call("save_text",{path:target,version:"NEW",text:"충돌"},true);
await call("save_text",{path:target,version:v2.version,text:" "},true);
assert.equal((await call("save_text",{path:target,version:v2.version,text:"수정했어요",bom:true})).unchanged,true);
for(let path of ["..\\other.txt","C:\\windows\\abc.txt","\\\\outside\\a\\z.txt","a:stream.txt","NUL.txt",".. /z.txt","file.ps1","a.txt.","a\\b.txt","x.exe","~$z.txt"])await call("save_text",{path,version:"NEW",text:"no"},true);
await call("delete",{path:target},true);await call("rename",{path:target},true);
let file="한글 폴더/새 문서.xlsx";
let draft=await call("prepare",{path:file,workspace});let bytes=Buffer.from([0,1,255,3,4]);fs.writeFileSync(draft.local_file,bytes);
let saved=await call("publish",{path:file,workspace,slot:draft.slot,version:"NEW"});
let out=await call("checkout",{path:file,workspace});assert.equal(out.version,saved.version);assert.deepEqual(fs.readFileSync(out.local_file),bytes);
fs.writeFileSync(out.local_file,Buffer.from([255,0]));let b=await call("publish",{path:file,workspace,slot:out.slot,version:out.version});
assert.deepEqual(fs.readFileSync(b.backup),bytes);assert.deepEqual(fs.readFileSync(path.join(Root,file)),Buffer.from([255,0]));
await call("publish",{path:file,workspace,slot:"../test",version:b.version},true);
await call("checkout",{path:file,workspace:"C:\\Windows"},true);
let outside=path.dirname(Root);fs.symlinkSync(outside,path.join(Root,"junction"),"junction");
await call("save_text",{path:"junction/z.txt",version:"NEW",text:"no"},true);
fs.linkSync(path.join(Root,file),path.join(Root,"hard.xlsx"));await call("checkout",{path:"hard.xlsx",workspace},true);
for(let i=0;i<105;i++)fs.writeFileSync(path.join(Root,i+".txt"),"a");
let page=await call("list");assert.equal(page.next_offset,100);assert((await call("list",{offset:100})).rows.length>=5);
fs.renameSync(Local,Local+"-ok");fs.writeFileSync(Local,"prevent backup");
await call("save_text",{path:target,version:v2.version,text:"never"},true);assert.equal((await call("read_text",{path:target})).text,"수정했어요");
console.log("PASS",checks,"tool calls. Backups, conflict, unknown tools, hardlinks, junctions, paging, file transfers, backup failure.");
}finally{p.stdin.end()}
})().catch(e=>{console.error(e);process.exitCode=1});
