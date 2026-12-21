// Exercise AgentInstall.cmd's Claude Code step with a fake `claude` CLI. Never touches a real client profile.
const fs=require('node:fs'),p=require('node:path'),cp=require('node:child_process'),assert=require('node:assert/strict');
const base=fs.mkdtempSync(p.join(process.cwd(),'test-agentinstall-'));
const repo=p.join(base,'repo'),fake=p.join(base,'fakebin'),local=p.join(base,'local'),state=p.join(base,'claude.json');
for(const dir of [p.join(repo,'build'),fake,local])fs.mkdirSync(dir,{recursive:true});
// Only the batch logic is under test: Build.cmd and Register.exe are stubs.
fs.copyFileSync('AgentInstall.cmd',p.join(repo,'AgentInstall.cmd'));
fs.writeFileSync(p.join(repo,'Build.cmd'),'@exit /b 0\r\n');
const stub=p.join(base,'Stub.cs');
fs.writeFileSync(stub,'class P{static int Main(){System.Console.WriteLine("SERVER_READY");return 0;}}');
cp.execFileSync(p.join(process.env.SystemRoot,'Microsoft.NET','Framework64','v4.0.30319','csc.exe'),
 ['/nologo','/out:'+p.join(repo,'build','Register.exe'),stub],{stdio:'inherit'});
fs.writeFileSync(p.join(fake,'claude.cmd'),'@node "%~dp0claude.cjs" %*\r\n');
fs.writeFileSync(p.join(fake,'claude.cjs'),`
const fs=require('node:fs'),file=process.env.FAKE_CLAUDE_STATE,a=process.argv.slice(2).join(' ');
const s=fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):null;
const log=x=>fs.appendFileSync(file+'.log',x+'\\n');log(a);
if(a==='mcp get office-share'){
 if(!s){console.error('No MCP server named "office-share".');process.exit(1);}
 const scope=s.scope==='user'?'User config (available in all your projects)':'Project config (shared via .mcp.json)';
 console.log('office-share:\\n  Scope: '+scope+'\\n  Status: \\u2714 Connected\\n  Type: stdio\\n  Command: '+s.command+(s.args?'\\n  Args: '+s.args:'')+'\\n');
}else if(a==='mcp remove office-share -s user'){
 if(!s||s.scope!=='user')process.exit(1);fs.unlinkSync(file);
}else if(a.startsWith('mcp add --transport stdio --scope user office-share -- ')){
 if(s)process.exit(1);fs.writeFileSync(file,JSON.stringify({scope:'user',command:process.argv.at(-1)}));
}else process.exit(2);
`);
const server=p.join(local,'OfficeShare','Agent-2.0.0','OfficeShare.exe');
const previous=p.join(local,'OfficeShare','Agent-1.1.0','OfficeShare.exe');
const run=(start,expected)=>{
 for(const f of [state,state+'.log'])fs.rmSync(f,{force:true});
 if(start)fs.writeFileSync(state,JSON.stringify(start));
 // NoDefaultCurrentDirectoryInExePath=1 is how agent shells run; bare `call Build.cmd` failed there.
 const r=cp.spawnSync(process.env.ComSpec,['/d','/c',p.join(repo,'AgentInstall.cmd'),'claude-code'],{cwd:repo,encoding:'utf8',timeout:60000,
  env:{...process.env,NoDefaultCurrentDirectoryInExePath:'1',LOCALAPPDATA:local,FAKE_CLAUDE_STATE:state,
   PATH:fake+';'+process.env.PATH}});
 assert.equal(r.status,expected,r.stdout+r.stderr);
 return {out:r.stdout,state:fs.existsSync(state)?JSON.parse(fs.readFileSync(state,'utf8')):null,
  calls:fs.existsSync(state+'.log')?fs.readFileSync(state+'.log','utf8').trim().split('\n'):[]};
};
let r=run(null,0);
assert.match(r.out,/SERVER_READY/);assert.match(r.out,/REGISTERED claude-code/);
assert.deepEqual(r.state,{scope:'user',command:server});
r=run({scope:'user',command:server},0);
assert.match(r.out,/REGISTERED claude-code/);assert(!r.calls.some(c=>c.startsWith('mcp add')||c.startsWith('mcp remove')));
r=run({scope:'user',command:previous},0);
assert.match(r.out,/CLAUDE_PREVIOUS_REPLACED/);assert.match(r.out,/REGISTERED claude-code/);
assert.deepEqual(r.state,{scope:'user',command:server});
for(const keep of [{scope:'user',command:'C:\\custom\\OfficeShare.exe'},{scope:'project',command:previous},
  {scope:'user',command:previous,args:'--debug'},{scope:'user',command:previous+'.bak'}]){
 r=run(keep,7);
 assert.match(r.out,/CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED/);assert.deepEqual(r.state,keep);
 assert(!r.calls.some(c=>c.startsWith('mcp add')||c.startsWith('mcp remove')));
}
console.log('PASS AgentInstall claude-code: NoDefaultCurrentDirectoryInExePath, fresh, idempotent, 1.1.0 upgrade, conflict refusal.');
