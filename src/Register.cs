using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Security.Cryptography;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Run as the intended Windows user. No elevation, login, policy changes or background services.
class Register {
 static readonly UTF8Encoding Utf = new UTF8Encoding(false,true);
 static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength=8000000 };
 static string Env(string name,string fallback){string v=Environment.GetEnvironmentVariable(name);return String.IsNullOrWhiteSpace(v)?fallback:v;}
 static string Home=Env("USERPROFILE",Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
 static string Base=Path.Combine(Env("LOCALAPPDATA",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),"OfficeShare");
 static string CodeHome=Env("CODEX_HOME",Path.Combine(Home,".codex"));
 static string Desktop=Path.Combine(Env("APPDATA",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),"Claude","claude_desktop_config.json");
 static string Bin=AppDomain.CurrentDomain.BaseDirectory;
 static string Source=Path.Combine(Bin,"OfficeShare.exe");
 static string Stage="start";
 static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
 static string Read(string file){return File.ReadAllText(file,Utf);}
 static string PickRoot(){
  string root=Environment.GetEnvironmentVariable("OFFICESHARE_ROOT");
  if(String.IsNullOrWhiteSpace(root)){
   var previous=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(string version in new[]{"Agent-2.1.0","2.1.0","Agent-2.0.0","2.0.0","Agent-1.1.0","1.1.0","1.0.0"}){
    string cfg=Path.Combine(Base,version,"share.txt");
    if(File.Exists(cfg))previous.Add(Read(cfg).Trim().TrimEnd('\\'));
   }
   if(previous.Count!=1)return null;
   root=previous.First();
  }
  root=root.Trim().TrimEnd('\\');
  Require(Regex.IsMatch(root,@"^\\\\[\p{L}0-9_-][\p{L}0-9_.-]*\\[^\\/:*?""<>|\x00-\x1f]+$") &&
   !root.EndsWith(".")&&!root.EndsWith("$"),"일반 UNC 공유 루트가 필요합니다.");
  return root;
 }
 static void WriteNew(string path,byte[] data){
  using(var f=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   f.Write(data,0,data.Length);f.Flush(true);
  }
 }
 static string Digest(string file){
  using(var f=File.OpenRead(file))using(var h=SHA256.Create())
   return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
 }
 // Git stores LF. Early 2.0 installs hashed raw checkout bytes, including
 // PowerShell's final CRLF. Never normalize the executable or share address.
 static string ReadSource(string name){
  string raw=Utf.GetString(File.ReadAllBytes(Path.Combine(Bin,"..","src",name)));
  if(raw.StartsWith("\uFEFF",StringComparison.Ordinal))raw=raw.Substring(1);
  return raw.Replace("\r\n","\n");
 }
 static string SourceHash(string text){
  using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Utf.GetBytes(text))).Replace("-","");
 }
 static bool MatchesSource(string lf,string recorded){
  if(SourceHash(lf)==recorded)return true;
  string last=lf.EndsWith("\n",StringComparison.Ordinal)?lf.Substring(0,lf.Length-1)+"\r\n":lf;
  foreach(string variant in new[]{lf,lf.Replace("\n","\r\n"),last})
   if(SourceHash(variant)==recorded||SourceHash("\uFEFF"+variant)==recorded)return true;
  return false;
 }
 static void VerifyInstall(string manifest,string[] sources,string exe){
  var lines=Read(manifest).Split('\n');
  Require(lines.Length==2&&lines[1]==Digest(exe),"설치된 실행 파일 또는 설치 기록이 다릅니다. 덮어쓰지 않았습니다.");
  var recorded=lines[0].Split(':');
  Require(recorded.Length==sources.Length,"설치 기록 형식이 다릅니다. 덮어쓰지 않았습니다.");
  for(int i=0;i<sources.Length;i++)
   Require(MatchesSource(sources[i],recorded[i]),"기존 설치본과 소스가 다릅니다. 덮어쓰지 않았습니다.");
  Console.WriteLine("INSTALL_REUSED");
 }
 static void Plain(string path){
  if(File.Exists(path)||Directory.Exists(path))
   Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"연결된 설정 파일 또는 폴더는 수정하지 않습니다.");
 }
 static void SaveConfig(string path,string old,string next){
  if(old==next){Console.WriteLine("CONFIG_ALREADY_REGISTERED");return;}
  string dir=Path.GetDirectoryName(path);Plain(dir);Directory.CreateDirectory(dir);Plain(path);
  if(old==null){WriteNew(path,Utf.GetBytes(next));}
  else{
   var bytes=File.ReadAllBytes(path);
   Require(Read(path)==old,"설정이 변경되었습니다. 다시 확인하세요.");
   string id=Guid.NewGuid().ToString("N");
   string work=path+".officeshare-"+id+".tmp";
   string backup=path+".officeshare-"+id+".bak";
   WriteNew(work,Utf.GetBytes(next));
   Require(bytes.SequenceEqual(File.ReadAllBytes(path)),"설정 충돌. 등록 중단.");
   File.Replace(work,path,backup);
   Require(File.ReadAllBytes(backup).SequenceEqual(bytes),"설정 백업을 확인하세요.");
   Console.WriteLine("BACKUP "+backup);
  }
  Require(Read(path)==next,"등록 결과를 확인할 수 없습니다.");
  Console.WriteLine("CONFIG_REGISTERED");
 }
 static string[] Previous(){return new[]{"Agent-2.0.0","Agent-1.1.0"}.Select(v=>Path.Combine(Base,v,"OfficeShare.exe")).ToArray();}
 static string Toml(string old,string exe){
  var s=old??"";
  string block="[mcp_servers.office-share]\r\ncommand = "+Json.Serialize(exe)+"\r\n";
  foreach(string prior in Previous()){
   string previous=Json.Serialize(prior);
   string oldPattern=@"(?m)^\[mcp_servers\.office-share\]\r?\ncommand = "+Regex.Escape(previous)+@"(?=\r?$)";
   if(Regex.IsMatch(s,oldPattern)){
    Require(Regex.Matches(s,oldPattern).Count==1,"기존 항목이 중복되었습니다.");
    s=Regex.Replace(s,oldPattern,m=>m.Value.Replace(previous,Json.Serialize(exe)));
   }
  }
  if((s.Replace("\r\n","\n")+"\n").Contains(block.Replace("\r\n","\n"))){
   Require(!Regex.IsMatch(s,@"(?m)^\s*enabled\s*=\s*false\s*(?:#.*)?$",RegexOptions.None) ||
    !Regex.IsMatch(s,@"(?ms)^\[mcp_servers\.office-share\][^\[]*?^\s*enabled\s*=\s*false\b"),"기존 비활성화 설정을 유지했습니다.");
   return s;
  }
  Require(!Regex.IsMatch(s,@"(?im)^\s*[^#\r\n]*office[-_]share\b") &&
          !Regex.IsMatch(s,@"(?im)^\s*mcp_servers\s*="),
          "기존 MCP 설정과 충돌합니다. 기존 항목을 덮어쓰지 않았습니다.");
  return s+(s.Length==0?"":"\r\n\r\n")+block;
 }
 static string ClaudeJson(string old,string exe){
  var top=Json.Deserialize<Map>(old??"{}");
  Require(top!=null,"Claude 설정이 비어 있습니다.");
  if(!top.ContainsKey("mcpServers"))top["mcpServers"]=new Map();
  var servers=top["mcpServers"] as Map;
  Require(servers!=null,"Claude MCP 설정 형식을 확인하세요.");
  if(servers.ContainsKey("office-share")){
   var current=servers["office-share"] as Map;
   if(current!=null&&current.ContainsKey("command")&&Previous().Contains(current["command"] as string,StringComparer.OrdinalIgnoreCase)){
    current["command"]=exe;
    return Json.Serialize(top);
   }
   Require(current!=null && current.ContainsKey("command") && Object.Equals(current["command"],exe),
           "이미 다른 office-share 설정이 있습니다. 자동 교체를 중지했습니다.");
   return old;
  }
  servers.Add("office-share",new{command=exe,args=new string[0]});
  string data=Json.Serialize(top);
  Require(Json.Deserialize<Map>(data).ContainsKey("mcpServers"),"JSON 검증 실패");
  return data;
 }
 static void Verify(string exe,string root){

  var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Utf};
  if(root!=null)info.EnvironmentVariables["OFFICESHARE_ROOT"]=root;
  else info.EnvironmentVariables.Remove("OFFICESHARE_ROOT");
  using(var p=Process.Start(info)){
   var reader=p.StandardOutput.ReadToEndAsync();
   p.StandardError.ReadToEndAsync();
   p.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""initialize"",""params"":{""protocolVersion"":""2025-06-18"",""capabilities"":{},""clientInfo"":{""name"":""install-check"",""version"":""1""}},""id"":1}");
   p.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""notifications/initialized""}");
   p.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""tools/list"",""id"":2}");
   p.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""tools/call"",""params"":{""name"":""share_status"",""arguments"":{}},""id"":3}");
   p.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""tools/call"",""params"":{""name"":""share_index_status"",""arguments"":{}},""id"":4}");
   p.StandardInput.Close();
   if(!p.WaitForExit(35000)){try{p.Kill();}catch{}throw new IOException("공유폴더 확인 시간 초과");}
   var lines=reader.Result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
   Require(p.ExitCode==0&&lines.Length==4,"MCP 시작 실패. 실행 정책과 공유 주소를 확인하세요.");
   Require(lines[0].Contains("protocolVersion")&&lines[0].Contains("2.1.0")&&lines[1].Contains("share_publish")&&lines[1].Contains("share_preview")&&lines[1].Contains("share_index_refresh")&&lines[1].Contains("share_count"),"도구 조회 실패");
   var result=Json.Deserialize<Map>(lines[2])["result"] as Map;
   Require(result!=null && false.Equals(result["isError"]),"현재 Windows 계정으로 공유폴더를 읽을 수 없습니다.");
   Require(false.Equals(((Map)Json.Deserialize<Map>(lines[3])["result"])["isError"]),"로컬 SQLite 색인 확인 실패");
   var data=(Map)((System.Collections.IList)result["content"])[0];
   Require(true.Equals(Json.Deserialize<Map>((string)data["text"])["readable"]),"공유 목록 확인 실패");
  }
 }
 static Map Ask(Process server,int id,string name){
  server.StandardInput.WriteLine(Json.Serialize(new{jsonrpc="2.0",id,method="tools/call",@params=new{name,arguments=new{}}}));
  var response=server.StandardOutput.ReadLine();
  Require(response!=null,"MCP가 종료되었습니다.");
  var result=(Map)Json.Deserialize<Map>(response)["result"];
  Require(false.Equals(result["isError"]),"색인 도구 호출 실패. 기존 연결과 서버 상태를 확인하세요.");
  var data=(Map)((System.Collections.IList)result["content"])[0];
  return Json.Deserialize<Map>((string)data["text"]);
 }
 static void Warm(string exe){
  Stage="index";
  var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Utf};
  info.EnvironmentVariables.Remove("OFFICESHARE_ROOT");
  using(var server=Process.Start(info)){
   server.StandardError.ReadToEndAsync();
   try{
    server.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""initialize"",""params"":{""protocolVersion"":""2025-06-18"",""capabilities"":{},""clientInfo"":{""name"":""index-check"",""version"":""2""}},""id"":1}");
    Require(server.StandardOutput.ReadLine()!=null,"MCP 응답이 없습니다.");
    server.StandardInput.WriteLine(@"{""jsonrpc"":""2.0"",""method"":""notifications/initialized""}");
    int n=1;var timer=Stopwatch.StartNew();
    var state=Ask(server,++n,"share_index_status");
    if(true.Equals(state["stale"])||true.Equals(state["partial"]))state=Ask(server,++n,"share_index_refresh");
    Console.WriteLine("공유폴더 목록을 확인하고 있습니다. 파일 본문은 읽지 않습니다.");
    while(true.Equals(state["running"])){
     Console.WriteLine("INDEXING | folders {0} | entries {1}",state["local_scanned_folders"],state["local_scanned_entries"]);
     Require(timer.Elapsed.TotalMinutes<30,"색인 대기 한도 초과. 등록한 앱에서 상태를 확인하세요.");
     System.Threading.Thread.Sleep(2000);
     state=Ask(server,++n,"share_index_status");
    }
    Require(true.Equals(state["ready"])&&String.IsNullOrEmpty((string)state["last_error"]),"색인이 완료되지 않았습니다. 앱에서 share_index_status를 확인하세요.");
    var t=Stopwatch.StartNew();var counts=Ask(server,++n,"share_count");
    Require(false.Equals(counts["pending"]),"색인 갱신 대기 중");
    Console.WriteLine("INDEX_{0} | files {1} | folders {2} | errors {3} | scan {4} ms | count {5} ms",
      true.Equals(counts["partial"])?"PARTIAL":"READY",counts["files"],counts["folders"],counts["errors"],state["duration_ms"],t.ElapsedMilliseconds);
   }finally{server.StandardInput.Close();server.WaitForExit(4000);}
  }
 }
 static int Run(string target){
  bool warm=target=="codex-warm";if(warm)target="codex";
  Require(target=="codex"||target=="claude-desktop"||target=="claude-code","클라이언트를 지정하세요. codex | claude-code | claude-desktop");
  string folder=Path.Combine(Base,"Agent-2.1.0");
  string exe=Path.Combine(folder,"OfficeShare.exe"),cfg=Path.Combine(folder,"share.txt");
  string hashes=Path.Combine(folder,"install.sha256");
  var sources=new[]{"OfficeShare.cs","IndexDb.cs","ShareIndex.cs","PdfPreview.cs"}.Select(ReadSource).ToArray();
  Require(Path.IsPathRooted(Base)&&!Base.StartsWith(@"\\"),"사용자별 로컬 설치 위치가 필요합니다.");
  Stage="discover";
  string root=PickRoot();
  if(root==null){Console.Error.WriteLine("NEED_SHARE_ROOT: 기존 주소가 없거나 여러 개입니다. OFFICESHARE_ROOT에 사용할 UNC 공유 루트를 지정하세요.");return 2;}
  Stage="preflight";
  string file=null,old=null,next=null;
  if(target!="claude-code"){
   file=target=="codex"?Path.Combine(CodeHome,"config.toml"):Desktop;
   Require(Path.IsPathRooted(file)&&!file.StartsWith(@"\\"),"로컬 사용자 설정 경로가 필요합니다.");
   Plain(file);Plain(Path.GetDirectoryName(file));
   if(File.Exists(file))old=Read(file);
   next=target=="codex"?Toml(old,exe):ClaudeJson(old,exe);
  }
  Stage="read-check";
  Verify(Source,root);
  Console.WriteLine("SHARE_READ_OK");
  Stage="install";
  Plain(Base);Plain(folder);
  if(Directory.Exists(folder)){
   Plain(exe);Plain(hashes);Plain(cfg);
   Require(File.Exists(exe)&&File.Exists(cfg)&&File.Exists(hashes),"설치 파일이 누락되었습니다. 덮어쓰지 않았습니다.");
   Require(Read(cfg)==root,"기존 공유 주소가 다릅니다. 덮어쓰지 않았습니다.");
   VerifyInstall(hashes,sources,exe);
  }else{
   Directory.CreateDirectory(folder);
   File.Copy(Source,exe,false);
   Require(Digest(exe)==Digest(Source),"설치본 검증 실패");
   WriteNew(cfg,Utf.GetBytes(root));
   string code=String.Join(":",sources.Select(SourceHash));
   WriteNew(hashes,Utf.GetBytes(code+"\n"+Digest(exe)));
  }
  Stage="installed-check";
  Verify(exe,null);
  if(target!="claude-code"){
   Stage="config";
   SaveConfig(file,old,next);
   Console.WriteLine("REGISTERED "+target+" | MCP_STDIO_OK | SHARE_READ_OK | Restart client to load");
  }else{
   Console.WriteLine("SERVER_READY | Claude Code CLI registration follows");
  }
  if(warm)Warm(exe);
  return 0;
 }
 static int Main(string[] args){
  Console.InputEncoding=new UTF8Encoding(false);
  Console.OutputEncoding=new UTF8Encoding(false);
  try{
#if TEST_REGISTER
   Home=Path.Combine(Environment.CurrentDirectory,"fixture-home");
   Base=Path.Combine(Home,"OfficeShare");CodeHome=Path.Combine(Home,"codex");Desktop=Path.Combine(Home,"Claude","claude_desktop_config.json");
#endif
   return Run(args.Length==1?args[0]:"");
  }catch(UnauthorizedAccessException){Console.Error.WriteLine("ACCESS_DENIED "+Stage+" | 일반 사용자 계정의 설정 또는 설치 경로에 접근할 권한이 없습니다.");return 5;}
  catch(InvalidOperationException ex){Console.Error.WriteLine("STOP "+Stage+" | "+ex.Message);return 3;}
  catch(Exception ex){Console.Error.WriteLine("STOP "+Stage+" | "+ex.GetType().Name);return 4;}
 }
}
