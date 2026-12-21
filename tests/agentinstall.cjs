// Exercise AgentInstall.cmd's Claude Code step with a fake `claude` CLI. Never touches a real client profile.
const fs=require('node:fs'),p=require('node:path'),cp=require('node:child_process'),assert=require('node:assert/strict');
const base=fs.mkdtempSync(p.join(process.cwd(),'test-agentinstall-'));
const repo=p.join(base,'repo'),fake=p.join(base,'fakebin'),local=p.join(base,'사용자 local & data'),state=p.join(base,'claude.json');
for(const dir of [p.join(repo,'build'),fake,local])fs.mkdirSync(dir,{recursive:true});
// Stub only the build and the network/profile setup. Run the real registration logic.
fs.copyFileSync('AgentInstall.cmd',p.join(repo,'AgentInstall.cmd'));
fs.writeFileSync(p.join(repo,'Build.cmd'),'@exit /b 0\r\n');
const stub=p.join(base,'Stub.cs');
fs.writeFileSync(stub,'class P{static int Main(){System.Console.WriteLine("SERVER_READY");return 0;}}');
cp.execFileSync(p.join(process.env.SystemRoot,'Microsoft.NET','Framework64','v4.0.30319','csc.exe'),
 ['/nologo','/out:'+p.join(repo,'build','Register.exe'),stub],{stdio:'inherit'});
cp.execFileSync(p.join(process.env.SystemRoot,'Microsoft.NET','Framework64','v4.0.30319','csc.exe'),
 ['/nologo','/codepage:65001','/out:'+p.join(repo,'build','ClaudeRegistration.exe'),p.resolve('src','ClaudeRegistration.cs')],{stdio:'inherit'});
fs.writeFileSync(p.join(fake,'claude.cmd'),'@"%FAKE_NODE%" "%~dp0claude.cjs" %*\r\n');
function fakeCLI(){
 const fs=require('node:fs'),file=process.env.FAKE_CLAUDE_STATE,a=process.argv.slice(2).join(' ');
 const s=fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):null;
 const mode=process.env.FAKE_MODE;
 const log=file+'.log';
 const history=fs.existsSync(log)?fs.readFileSync(log,'utf8'):'';
 fs.appendFileSync(log,a+'\n');
 const save=value=>fs.writeFileSync(file,JSON.stringify(value));
 if(a==='mcp get office-share'){
  if(mode==='error'){console.error('CLI could not read profile');process.exit(1);}
  // Real CLI wording: a hint always follows the name.
  if(!s){
   const name=mode==='other-name'?'office-share-old':'office-share';
   const hint=mode==='others'?' Configured servers: other-server':' Run `claude mcp add` to add one.';
   console.error('No MCP server named "'+name+'".'+hint);process.exit(1);
  }
  if(mode==='race'&&history){s.command+='-other';save(s);}
  const scope={user:'User config (available in all your projects)',project:'Project config (shared via .mcp.json)',local:'Local config'}[s.scope];
  console.log('office-share:\n  Scope: '+scope+'\n  Status: ✔ Connected\n  Type: '+(s.type||'stdio')+'\n  Command: '+s.command+
   (s.args?'\n  Args: '+s.args:'')+(s.env?'\n  Environment:\n    TEST: true':'')+(s.extra||'')+
   '\n\nTo remove this server, run: claude mcp remove "office-share" -s user');
 }else if(a==='mcp remove office-share -s user'){
  if(!s||s.scope!=='user'||mode==='remove-failure')process.exit(1);
  fs.unlinkSync(file);
  if(mode==='remove-after')process.exit(1);
 }else if(a.startsWith('mcp add --transport stdio --scope user office-share -- ')){
  if(s)process.exit(1);
  const command=process.argv.at(-1),upgrade=command.includes('Agent-2.1.0');
  if(mode==='both-fail'||(mode==='fail'&&upgrade))process.exit(1);
  if(mode==='empty'&&upgrade)process.exit(0);
  if(mode==='concurrent'&&upgrade){save({scope:'user',command:'custom.exe'});process.exit(1);}
  save({scope:'user',command});
  if(mode==='late-error'&&upgrade)process.exit(1);
 }else process.exit(2);
}
fs.writeFileSync(p.join(fake,'claude.cjs'),'('+fakeCLI.toString()+')();');
const server=p.join(local,'OfficeShare','Agent-2.1.0','OfficeShare.exe');
const previous=p.join(local,'OfficeShare','Agent-1.1.0','OfficeShare.exe');
const old20={scope:'user',command:p.join(local,'OfficeShare','Agent-2.0.0','OfficeShare.exe')};
const old={scope:'user',command:previous},current={scope:'user',command:server};
const run=(start,expected,mode='')=>{
 for(const f of [state,state+'.log'])fs.rmSync(f,{force:true});
 if(start)fs.writeFileSync(state,JSON.stringify(start));
 // Only the fake CLI and Windows tools are on PATH, never the user's CLI.
 const env={...process.env,NoDefaultCurrentDirectoryInExePath:'1',LOCALAPPDATA:local,FAKE_CLAUDE_STATE:state,
  CLAUDE_CONFIG_DIR:local,FAKE_MODE:mode,FAKE_NODE:process.execPath};
 for(const k of Object.keys(env))if(k.toLowerCase()==='path')delete env[k];
 env.PATH=fake+';'+p.join(process.env.SystemRoot,'System32');
 const r=cp.spawnSync(process.env.ComSpec,['/d','/c','.\\AgentInstall.cmd','claude-code'],{cwd:repo,encoding:'utf8',timeout:60000,env});
 const out=r.stdout+r.stderr;
 assert.equal(r.status,expected,mode+' '+out);
 if(expected!==0)assert.doesNotMatch(out,/REGISTERED claude-code|CLAUDE_PREVIOUS_REPLACED/);
 return {out,state:fs.existsSync(state)?JSON.parse(fs.readFileSync(state,'utf8')):null,
  calls:fs.readFileSync(state+'.log','utf8').trim().split('\n')};
};
const untouched=r=>assert(!r.calls.some(c=>/^mcp (remove|add) /.test(c)));
let r=run(null,0);
assert.match(r.out,/SERVER_READY/);assert.match(r.out,/REGISTERED claude-code/);
assert.deepEqual(r.state,current);
r=run(null,0,'late-error');assert.deepEqual(r.state,current);
r=run(current,0);
assert.match(r.out,/REGISTERED claude-code/);untouched(r);
r=run(old,0);
assert.match(r.out,/CLAUDE_PREVIOUS_REPLACED/);assert.match(r.out,/REGISTERED claude-code/);
assert.deepEqual(r.state,current);
r=run(old20,0,'others');assert.deepEqual(r.state,current);assert.match(r.out,/CLAUDE_PREVIOUS_REPLACED Agent-2\.0\.0/);
r=run(old20,7,'fail');assert.deepEqual(r.state,old20);assert.match(r.out,/CLAUDE_PREVIOUS_RESTORED Agent-2\.0\.0/);
for(const item of [old,old20,current]){
 for(const overrides of [{scope:'project'},{scope:'local'},{type:'http'},{args:'--debug'},{env:true},
   {command:'C:\\custom\\OfficeShare.exe'},{command:item.command+'.bak'},{command:item.command+'-custom.exe'},
   {command:'helper.exe',args:server},{extra:'\n  Command: other.exe'}]){
  const keep={...item,...overrides};
  r=run(keep,7);
  assert.match(r.out,/CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED/);assert.deepEqual(r.state,keep);
  untouched(r);
 }
}
untouched(run(old,7,'race'));untouched(run(null,7,'error'));
for(const mode of ['fail','remove-after','remove-failure','empty']){
 r=run(old,7,mode);
 assert.deepEqual(r.state,old);assert.match(r.out,/CLAUDE_PREVIOUS_RESTORED/);
}
r=run(old,8,'both-fail');assert.match(r.out,/CLAUDE_RECOVERY_UNVERIFIED/);assert.equal(r.state,null);
r=run(old,8,'concurrent');assert.equal(r.state.command,'custom.exe');
assert.equal(r.calls.filter(c=>c.startsWith('mcp remove')).length,1);
r=run(old,0,'late-error');assert.deepEqual(r.state,current);
// Other servers configured: the CLI lists them after the name.
r=run(null,0,'others');assert.match(r.out,/REGISTERED claude-code/);assert.deepEqual(r.state,current);
r=run(old,0,'others');assert.match(r.out,/CLAUDE_PREVIOUS_REPLACED/);assert.deepEqual(r.state,current);
// A message about a different name is not proof that office-share is absent.
r=run(null,7,'other-name');assert.match(r.out,/CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED/);untouched(r);
console.log('PASS Claude Code: fresh, repeat, upgrade, 30 conflicts, failed probes, races and rollback.');
