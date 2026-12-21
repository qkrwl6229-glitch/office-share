using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Keep CLI output in memory. It may include environment values.
static class ClaudeRegistration {
 enum State { Absent, Old11, Old20, Current, Unverified }
 static readonly string Base=Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA")??"", "OfficeShare");
 static readonly string Old11=Path.Combine(Base,"Agent-1.1.0","OfficeShare.exe");
 static readonly string Old20=Path.Combine(Base,"Agent-2.0.0","OfficeShare.exe");
 static readonly string Current=Path.Combine(Base,"Agent-2.1.0","OfficeShare.exe");
 static readonly StringComparer Same=StringComparer.OrdinalIgnoreCase;
 static int Cli(string args,string path,out string output){
  output="";
  try{
   // Use cmd for both native claude.exe and npm's claude.cmd. Only fixed
   // arguments enter the command line. Expand the quoted path once.
   var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),
    "/d /v:off /c claude mcp "+args){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
    StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
   };
   info.EnvironmentVariables["NoDefaultCurrentDirectoryInExePath"]="1";
   info.EnvironmentVariables["NO_COLOR"]="1";
   if(path!=null)info.EnvironmentVariables["OFFICESHARE_MCP_EXE"]=path;
   using(var p=Process.Start(info)){
    var stdout=p.StandardOutput.ReadToEndAsync();
    var stderr=p.StandardError.ReadToEndAsync();
    if(!p.WaitForExit(60000)){try{p.Kill();}catch{}return -1;}
    if(!stdout.Wait(3000)||!stderr.Wait(3000))return -1;
    output=(stdout.Result+"\n"+stderr.Result).Trim();
    return p.ExitCode;
   }
  }catch(Exception){return -1;}
 }
 static State Probe(){
  string output;
  int rc=Cli("get office-share",null,out output);
  if(rc!=0){
   // Never treat a CLI failure or an unfamiliar message as a missing registration.
   // The real CLI adds one hint after the name, e.g. `Run \`claude mcp add\` to add one.`
   // or `Configured servers: a, b`. Accept a single line only; the exact quoted name
   // keeps office-share-old and similar names out.
   if(rc==1&&Regex.IsMatch(output,
    "^No MCP server (?:named|found with name:?|found for) [\"']?office-share[\"']?(?:\\.(?: [^\\r\\n]*)?)?$",RegexOptions.IgnoreCase))
    return State.Absent;
   return State.Unverified;
  }
  bool user=false,stdio=false,header=false;
  string command=null;
  foreach(string raw in output.Split('\n')){
   string line=raw.Trim();
   if(line==""||line.StartsWith("Status: ",StringComparison.Ordinal)||
      line.StartsWith("To remove this server, run:",StringComparison.Ordinal))continue;
   if(!header&&line=="office-share:"){header=true;continue;}
   if(!user&&Regex.IsMatch(line,@"^Scope:\s+User config(?: \(available in all your projects\))?$")){user=true;continue;}
   if(!stdio&&line=="Type: stdio"){stdio=true;continue;}
   if(command==null&&line.StartsWith("Command: ",StringComparison.Ordinal)){
    command=line.Substring("Command: ".Length);
    continue;
   }
   // Reject arguments, environment, duplicate fields and unrecognized formats.
   return State.Unverified;
  }
  if(!header||!user||!stdio)return State.Unverified;
  if(Same.Equals(command,Current))return State.Current;
  if(Same.Equals(command,Old11))return State.Old11;
  if(Same.Equals(command,Old20))return State.Old20;
  return State.Unverified;
 }
 static bool Add(string path){
  string ignored;
  return Cli("add --transport stdio --scope user office-share -- \"%OFFICESHARE_MCP_EXE%\"",path,out ignored)==0;
 }
 static int Conflict(){
  Console.Error.WriteLine("CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED");
  return 7;
 }
 static string PriorPath(State initial){return initial==State.Old20?Old20:Old11;}
 static string PriorName(State initial){return initial==State.Old20?"Agent-2.0.0":"Agent-1.1.0";}
 static int Recover(State initial){
  // A failed command may still have changed state. Never remove a new or
  // unrecognized registration during recovery, even if another client raced us.
  State state=Probe();
  if(state==State.Absent){
   Add(PriorPath(initial));
   state=Probe();
  }
  if(state==initial){
   Console.Error.WriteLine("CLAUDE_PREVIOUS_RESTORED "+PriorName(initial));
   return 7;
  }
  Console.Error.WriteLine("CLAUDE_RECOVERY_UNVERIFIED | Check claude mcp get office-share");
  return 8;
 }
 static int Register(){
  State initial=Probe();
  if(initial==State.Current)return 0;
  if(initial==State.Unverified)return Conflict();
  if(initial==State.Absent){
   bool created=Add(Current);
   if(Probe()!=State.Current)return Conflict();
   if(!created)Console.Error.WriteLine("CLAUDE_ADD_EXIT_NONZERO_BUT_VERIFIED");
   return 0;
  }

  // Recheck before removal and again before adding. On failure restore only
  // the previously verified plain user registration.
  if(Probe()!=initial)return Conflict();
  string ignored;
  if(Cli("remove office-share -s user",null,out ignored)!=0||Probe()!=State.Absent)return Recover(initial);
  bool added=Add(Current);
  if(Probe()!=State.Current)return Recover(initial);
  if(!added)Console.Error.WriteLine("CLAUDE_ADD_EXIT_NONZERO_BUT_VERIFIED");
  Console.WriteLine("CLAUDE_PREVIOUS_REPLACED "+PriorName(initial));
  return 0;
 }
 static int Main(){
  if(!Path.IsPathRooted(Base)||Base.Contains("\""))return Conflict();
  using(var guard=new Mutex(false,@"Local\OfficeShare-ClaudeRegistration")){
   try{if(!guard.WaitOne(0))return Conflict();}catch(AbandonedMutexException){}
   try{return Register();}finally{guard.ReleaseMutex();}
  }
 }
}
