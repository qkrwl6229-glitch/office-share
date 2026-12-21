// Local-only fixtures. No company paths or PDF files are used.
const cp=require('node:child_process'),fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),rl=require('node:readline');
function pdf(streams,extra=[]){
 let objects=['<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Count '+streams.length+' /Kids ['+streams.map((_,i)=>(4+2*i)+' 0 R').join(' ')+'] >>','<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'];
 for(const s of streams)objects.push('<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> '+(extra.length?'/XObject << /Scan '+(4+2*streams.length)+' 0 R >>':'')+' >> /Contents '+(objects.length+2)+' 0 R >>','<< /Length '+s.length+' >>\nstream\n'+s+'\nendstream');
 objects.push(...extra);
 let doc='%PDF-1.4\n',xref='xref\n0 '+(objects.length+1)+'\n0000000000 65535 f \n';
 objects.forEach((s,i)=>{xref+=String(doc.length).padStart(10,'0')+' 00000 n \n';doc+=(i+1)+' 0 obj\n'+s+'\nendobj\n'});
 const end=doc.length;doc+=xref+'trailer\n<< /Size '+(objects.length+1)+' /Root 1 0 R >>\nstartxref\n'+end+'\n%%EOF\n';
 return Buffer.from(doc,'latin1');
}
const page=s=>'BT /F1 30 Tf 45 600 Td ('+s+') Tj ET';
const child=cp.spawn(path.resolve('build/Fixture.exe'),[],{windowsHide:true});
const lines=rl.createInterface({input:child.stdout})[Symbol.asyncIterator]();
let id=0;
function send(method,params={}){
 child.stdin.write(JSON.stringify({jsonrpc:'2.0',method,params,id:++id})+'\n');return id;
}
async function reply(expected){
 const r=JSON.parse((await lines.next()).value);assert.equal(r.id,expected);return r.result;
}
function preview(file,offset=0){
 return send('tools/call',{name:'share_preview',arguments:{path:file,offset}});
}
async function read(file,offset=0,bad=false){
 const r=await reply(preview(file,offset));
 const v=JSON.parse(r.content[0].text);
 assert.equal(r.isError,bad,JSON.stringify(v).slice(0,180));return v;
}
const watchdog=setTimeout(()=>{child.kill();throw Error('PDF test timeout');},50000);
(async()=>{
 try{
  const {Root}=JSON.parse((await rl.createInterface({input:child.stderr})[Symbol.asyncIterator]().next()).value);
  const init=await reply(send('initialize'));
  assert.equal(init.serverInfo.version,'2.1.0');assert.match(init.instructions,/PDF/);
  const def=(await reply(send('tools/list'))).tools.find(t=>t.name==='share_preview');
  assert(def.annotations.readOnlyHint);assert.match(def.description,/PDF/);
  const put=(name,data)=>fs.writeFileSync(path.join(Root,name),data);
  put('한쪽.PDF',pdf([page('Office Share 2026')]));
  let a=await read('한쪽.PDF');assert.equal(a.pdf_text,true);assert.match(a.preview,/Office Share 2026/);assert.equal(a.next_offset,null);
  assert.equal((await read('한쪽.PDF',4)).preview,a.preview.slice(4));
  await read('한쪽.PDF',-1,true);await read('한쪽.PDF',500001,true);
  await read('../한쪽.PDF',0,true);
  put('blank.pdf',pdf(['']));put('tiny.pdf',pdf([page('1')]));
  for(const name of ['blank.pdf','tiny.pdf']){
   const blank=await read(name);assert.equal(blank.pdf_text,false);assert.match(blank.notice,/share_checkout.*local_file/);assert.equal(blank.next_offset,null);
  }
  put('broken.pdf','%PDF-1.4\nbroken\n%%EOF');
  const start=Date.now();await read('broken.pdf',0,true);assert(Date.now()-start<22000);
  assert.deepEqual(await reply(send('ping')),{});
  put('large.pdf','%PDF-1.4');fs.truncateSync(path.join(Root,'large.pdf'),64*1024*1024+1);
  assert.match((await read('large.pdf',0,true)).error,/64MiB/);
  put('link.pdf',Buffer.from('test'));fs.linkSync(path.join(Root,'link.pdf'),path.join(Root,'hard.pdf'));
  assert.match((await read('hard.pdf',0,true)).error,/단일/);
  const pages=Array.from({length:64},(_,i)=>Array.from({length:12},(_,j)=>
   'BT /F1 9 Tf 30 '+(770-j*15)+' Td (PAGE'+String(i+1).padStart(2,'0')+' '+('DATA '.repeat(9))+') Tj ET').join('\n'));
  put('64.pdf',pdf(pages));
  const first=await read('64.pdf');assert.equal(first.preview.length,24000);assert.equal(first.next_offset,24000);
  const second=await read('64.pdf',first.next_offset);assert.equal(second.next_offset,null);
  assert.equal((await read('64.pdf',23980)).preview.slice(0,40),first.preview.slice(-20)+second.preview.slice(0,20));
  assert.match(first.preview,/PAGE01/);assert.match(second.preview,/PAGE64/);
  put('stall.pdf','%PDF-test-stall');
  const stalled=preview('stall.pdf');
  // The response to ping must arrive before the child process timeout.
  assert.deepEqual(await reply(send('ping')),{});
  const failure=await reply(stalled);assert(failure.isError);assert.match(failure.content[0].text,/시간 초과/);
  assert.equal((await read('한쪽.PDF')).pdf_text,true);
  console.log('PASS Windows PDF IFilter: 1/64 pages, paging, empty, tiny, corrupt, paths, 64 MiB, MTA worker timeout, concurrent ping and recovery.');
 }finally{child.stdin.end();clearTimeout(watchdog);}
})().catch(e=>{console.error(e);process.exitCode=1;});
