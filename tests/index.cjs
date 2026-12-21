const cp=require("node:child_process"),fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict"),rl=require("node:readline");
const {performance}=require('node:perf_hooks');
const p=cp.spawn(path.resolve("build","Fixture.exe"),[],{windowsHide:true});
const lines=rl.createInterface({input:p.stdout})[Symbol.asyncIterator]();
let id=0;
async function call(name,args={},bad=false){
 p.stdin.write(JSON.stringify({jsonrpc:"2.0",method:"tools/call",id:++id,params:{name:"share_"+name,arguments:args}})+"\n");
 const response=JSON.parse((await lines.next()).value);assert.equal(response.id,id);
 const r=response.result,v=JSON.parse(r.content[0].text);assert.equal(r.isError,bad,JSON.stringify(v).slice(0,500));
 return v;
}
async function wait(){
 for(let i=0;i<300;i++){
  const status=await call("index_status");if(!status.running)return status;
  await new Promise(done=>setTimeout(done,50));
 }
 throw Error('Timeout waiting for fixture');
}
async function refresh(args={}){
 await call("index_refresh",args);
 const s=await wait();assert.equal(s.last_error,"");assert(s.ready);assert.equal(s.errors,0);return s;
}
(async()=>{
 try{
  const {Root,Local}=JSON.parse((await rl.createInterface({input:p.stderr})[Symbol.asyncIterator]().next()).value);
  const folder=path.join(Root,"예산");
  fs.mkdirSync(folder);fs.mkdirSync(path.join(folder,"자료"));fs.mkdirSync(path.join(Root,"예산안"));
  fs.writeFileSync(path.join(Root,"일정.txt"),"일정");
  fs.writeFileSync(path.join(Root,"예산안","결산.xlsx"),"xyz");
  for(let i=0;i<211;i++)fs.writeFileSync(path.join(folder,"자료","정산 "+i+".XLSX"),"abc");
  let s=await refresh();assert.equal(s.changed,216);
  let total=await call("count");assert.equal(total.files,213);assert.equal(total.folders,3);
  assert.equal(total.rows.reduce((n,g)=>n+g.files,0),total.files);
  assert.equal(total.rows.find(g=>g.group==="예산").files,211);
  let subset=await call("count",{path:"예산"});assert.equal(subset.files,211);assert.equal(subset.folders,1);
  let a=await call("find",{extension:"xlsx",path:"예산/자료"});assert.equal(a.rows.length,100);assert.equal(a.next_offset,100);
  let b=await call("find",{extension:".XLSX",path:"예산",offset:100});assert.equal(b.next_offset,200);
  let c=await call("find",{query:"정산",offset:200});assert.equal(c.next_offset,null);
  assert.equal(new Set([...a.rows,...b.rows,...c.rows].map(x=>x.path)).size,211);
  assert.equal((await call("find",{query:"예산안",in_path:true})).files,1);
  assert.equal((await call("find",{query:"' OR 1=1 --"})).files,0);
  assert.equal((await call("find",{query:"%"})).files,0);
  assert.equal((await call("find",{since:"2099-01-01"})).files,0);
  await call("count",{path:"../private"},true);await call("find",{limit:1000,query:"xxx"},true);
  const changed=path.join(folder,"자료","정산 3.XLSX");
  fs.writeFileSync(changed,"changed");fs.utimesSync(changed,new Date(),new Date("2030-01-01"));
  fs.renameSync(path.join(folder,"자료","정산 4.XLSX"),path.join(folder,"신규.txt"));
  fs.writeFileSync(path.join(Root,"outside.txt"),"outside");
  // Windows can report directory timestamp updates on a later enumeration.
  // Verify the exact file changes independently of those directory updates.
  s=await refresh({path:"예산"});assert(s.changed>=2);assert.equal(s.removed_from_index,1);
  assert.equal((await call("find",{query:"정산 3.XLSX"})).rows[0].bytes,7);
  assert.equal((await call("find",{query:"정산 4.XLSX"})).files,0);
  assert.equal((await call("find",{query:"신규.txt"})).rows[0].path,"예산\\신규.txt");
  assert.equal((await call("count",{path:"예산"})).files,211);
  assert.equal((await call("find",{recent:true,limit:1})).rows[0].path,"예산\\자료\\정산 3.XLSX");
  assert.equal((await call("find",{query:"outside"})).files,0);
  s=await refresh();assert(s.changed>=1);assert.equal(s.removed_from_index,0);
  assert.equal((await call("find",{query:"outside"})).files,1);
  assert.equal((await call("count")).files,214);
  assert.equal((await refresh()).changed,0);
  await call("save_text",{path:"추가.txt",text:"보고",version:"NEW"});
  assert.equal((await call("find",{query:"추가"})).files,1);
  await call("mkdir",{path:"신규폴더"});assert.equal((await call("count")).folders,4);
  await refresh();const previous=await call("count");
  await call("index_refresh",{path:"없는폴더"});s=await wait();assert(s.last_error);
  assert.equal((await call("count")).files,previous.files);
  fs.symlinkSync(path.dirname(Root),path.join(Root,"junction"),"junction");s=await refresh();assert(s.skipped>=1);
  await call("index_refresh");await call("index_cancel");s=await wait();
  assert.equal((await call("count")).files,previous.files);
  console.log("PASS counts, scopes, paging, formats, recent, added/changed/moved metadata, snapshot reuse, link exclusion, cancellation");
  if(!process.argv.includes("--bench"))return;
  // Only metadata is synthesized. Never touch the real database or share.
  const {DatabaseSync}=require("node:sqlite");
  const dir=path.join(path.dirname(Local),"Index");
  const db=new DatabaseSync(path.join(dir,fs.readdirSync(dir).find(f=>f.endsWith(".db"))));
  db.exec('BEGIN');
  const ins=db.prepare("INSERT INTO items VALUES(?,?,?,?,?,?,?)");
  const ts=BigInt(Date.now())*10000n+621355968000000000n;
  for(let i=0;i<100000;i++){
   const name=(i%21?"회의자료":"정산보고서")+" "+i+(i%3?".xlsx":".pdf");
   const rel="시험자료\\"+(2023+i%4)+"년도\\프로젝트 "+(i%150)+"\\"+name;
   ins.run(rel,name.toUpperCase(),rel.toUpperCase(),path.extname(name).toUpperCase(),0,512,ts+BigInt(i));
  }
  db.exec("COMMIT");db.close();
  assert.equal((await call("count")).files,100000+previous.files);
  for(const [name,args] of [["count",{}],["find",{query:"정산보고서"}],["find",{extension:"xlsx"}],["find",{recent:true}]]){
   let times=[];
   for(let i=0;i<11;i++){let t=performance.now();let v=await call(name,args);assert(v.files>0);if(i)times.push(performance.now()-t)}
   times.sort((a,b)=>a-b);
   console.log(name,JSON.stringify(args),"ms median",((times[4]+times[5])/2).toFixed(1),"max",times[9].toFixed(1));
  }
 }finally{p.stdin.end()}
})().catch(e=>{console.error(e);process.exitCode=1});
