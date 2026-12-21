using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class OfficeShare {
 static readonly object Gate=new object();
 static readonly ManualResetEvent Idle=new ManualResetEvent(true);
 static volatile bool StopScan;
 static volatile string Failure="";
 static int Visited,Seen;
 static DateTime RetryAt=DateTime.MinValue;
 static Timer maintenance;
 const int Interval=30;
 static string DbName(){
  string dir=Path.Combine(Path.GetDirectoryName(Local),"Index");
  Directory.CreateDirectory(dir);Check(dir);
  string key;
  using(var stream=new MemoryStream(Utf.GetBytes(Root.ToUpperInvariant())))key=Hash(stream);
  string path=Path.Combine(dir,key+".db");
  foreach(var suffix in new[]{"","-wal","-shm",".lock"})try{Check(path+suffix);}catch(FileNotFoundException){}
  return path;
 }
 static string When(long ticks){return ticks<=0?null:new DateTime(ticks,DateTimeKind.Utc).ToString("o");}
 static string Scope(D a){
  string path=Str(a,"path").Replace('/','\\');
  if(path!=""){foreach(string part in path.Split('\\'))Part(part);}
  return path;
 }
 static bool Due(IndexDb db){
  return db.Number("full")<DateTime.UtcNow.AddMinutes(-Interval).Ticks || db.Number("dirty")!=0;
 }
 static bool Active(){
  if(!Idle.WaitOne(0))return true;
  try{using(var f=File.Open(DbName()+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))return false;}
  catch(IOException){return true;}
 }
 static object Status(IndexDb db){
  bool ready=db.Number("full")>0;
  return new{ready,running=Active(),local_scanned_folders=Visited,local_scanned_entries=Seen,
   full_utc=When(db.Number("full")),updated_utc=When(db.Number("updated")),last_scope=db.Get("scope"),
   stale=Due(db)||Failure!="",partial=db.Number("errors")>0,errors=db.Number("errors"),
   skipped=db.Number("skipped"),changed=db.Number("changed"),removed_from_index=db.Number("removed"),
   duration_ms=db.Number("duration"),last_error=Failure,refresh_minutes=Interval};
 }
 static object Refresh(string path,bool force){
  lock(Gate){
   if(maintenance==null)maintenance=new Timer(delegate(object ignored){
    try{Refresh("",false);}catch(Exception ex){Failure=ex.GetType().Name;}
   },null,60000,60000);
   using(var db=new IndexDb(DbName())){
    if(!Idle.WaitOne(0)||(!force&&(!Due(db)||DateTime.UtcNow<RetryAt)))return Status(db);
    if(db.Number("full")==0||db.Number("errors")!=0)path="";
    FileStream guard;
    try{guard=File.Open(DbName()+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
    catch(IOException){return Status(db);}
    StopScan=false;Failure="";Visited=0;Seen=0;Idle.Reset();
    var thread=new Thread(delegate(){
     try{BuildIndex(path);}
     catch(OperationCanceledException){Failure="cancelled";}
     catch(Exception ex){Failure=ex.GetType().Name+": "+ex.Message;}
     finally{
      lock(Gate){
       RetryAt=DateTime.UtcNow.AddSeconds(Failure==""?3:120);
       guard.Dispose();Idle.Set();
      }
     }
    });
    thread.IsBackground=true;thread.Start();
    return Status(db);
   }
  }
 }
 sealed class Item{
  public string PathName,Name;public bool IsDir;public long Bytes,Ticks;
 }
 static void BuildIndex(string path){
  var timer=Stopwatch.StartNew();
  var started=DateTime.UtcNow.Ticks;
  string root=Safe(Root,path);
  var layer=new List<string>{root};
  int errors=0,skipped=0;
  // Keep the old snapshot available while the network is being read.
  using(var db=new IndexDb(DbName())){
   db.Exec("CREATE TEMP TABLE incoming AS SELECT * FROM items WHERE 0");
   db.Exec("BEGIN");
   using(var add=db.Prepare("INSERT INTO incoming VALUES(?,?,?,?,?,?,?)")){
    while(layer.Count>0){
     if(StopScan)throw new OperationCanceledException();
     var children=new List<string>();
     // Bound each batch, including on trees with many sibling directories.
     for(int j=0;j<layer.Count;j+=128){
      if(StopScan)throw new OperationCanceledException();
      var batch=new ConcurrentBag<List<Item>>();
      Parallel.ForEach(layer.GetRange(j,Math.Min(128,layer.Count-j)),new ParallelOptions{MaxDegreeOfParallelism=4},delegate(string dir){
       if(StopScan)return;
       var rows=new List<Item>();
       try{
        if(dir!=Root)Check(dir);
        foreach(var f in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
         if(StopScan)return;
         try{
          var attrs=f.Attributes;
          if((attrs&(FileAttributes.ReparsePoint|FileAttributes.System))!=0){Interlocked.Increment(ref skipped);continue;}
          bool sub=(attrs&FileAttributes.Directory)!=0;
          rows.Add(new Item{PathName=Rel(f.FullName),Name=f.Name,IsDir=sub,Bytes=sub?0:((FileInfo)f).Length,Ticks=f.LastWriteTimeUtc.Ticks});
         }catch(IOException){Interlocked.Increment(ref errors);}
          catch(UnauthorizedAccessException){Interlocked.Increment(ref errors);}
          catch(ArgumentException){Interlocked.Increment(ref errors);}
        }
       }catch(Exception ex){
        if(dir==root||!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException))throw;
        Interlocked.Increment(ref errors);
       }
       batch.Add(rows);Interlocked.Increment(ref Visited);Interlocked.Add(ref Seen,rows.Count);
      });
      foreach(var group in batch)foreach(var row in group){
       if(StopScan)throw new OperationCanceledException();
       if(row.IsDir)children.Add(Path.Combine(Root,row.PathName));
       add.Bind(row.PathName,row.Name.ToUpperInvariant(),row.PathName.ToUpperInvariant(),
        row.IsDir?"":Path.GetExtension(row.Name).ToUpperInvariant(),row.IsDir?1:0,row.Bytes,row.Ticks);
       add.Next();
      }
     }
     layer=children;
    }
   }
   if(StopScan)throw new OperationCanceledException();
   db.Exec("CREATE UNIQUE INDEX temp.incoming_path ON incoming(path)");
   db.Exec("COMMIT");
   db.Exec("BEGIN IMMEDIATE");
   // Change only local index rows that differ from the fresh metadata.
   string prefix=path==""?"":path.ToUpperInvariant()+"\\";
   db.Exec("DELETE FROM items WHERE instr(folded,?)=1 AND NOT EXISTS (SELECT 1 FROM incoming i WHERE i.path=items.path)",prefix);
   long removed=Changes(db);
   db.Exec("INSERT OR REPLACE INTO items SELECT i.* FROM incoming i LEFT JOIN items o ON i.path=o.path "+
     "WHERE o.path IS NULL OR o.bytes<>i.bytes OR o.dir<>i.dir OR o.ticks<>i.ticks");
   long changed=Changes(db);
   if(StopScan)throw new OperationCanceledException();
   if(path==""){
    db.Set("full",DateTime.UtcNow.Ticks);
    if(db.Number("dirty")<=started)db.Set("dirty",0);
   }
   db.Set("errors",errors);db.Set("skipped",skipped);db.Set("updated",DateTime.UtcNow.Ticks);
   db.Set("scope",path);db.Set("changed",changed);db.Set("removed",removed);db.Set("duration",timer.ElapsedMilliseconds);
   db.Exec("COMMIT");
  }
 }
 static long Changes(IndexDb db){using(var s=db.Prepare("SELECT changes()")){s.Next();return s.Num(0);}}
 static void Touch(string path){
  try{
   string file=DbName();if(!File.Exists(file))return;
   using(var db=new IndexDb(file)){
    if(db.Number("full")==0)return;
    string p=Rel(path);bool sub=Directory.Exists(path);var f=new FileInfo(path);
    db.Exec("BEGIN IMMEDIATE");
    db.Exec("INSERT OR REPLACE INTO items VALUES(?,?,?,?,?,?,?)",p,Path.GetFileName(p).ToUpperInvariant(),p.ToUpperInvariant(),
     sub?"":Path.GetExtension(p).ToUpperInvariant(),sub?1:0,sub?0:f.Length,File.GetLastWriteTimeUtc(path).Ticks);
    db.Set("dirty",DateTime.UtcNow.Ticks);
    db.Exec("COMMIT");
   }
  }catch(Exception){Failure="저장 성공 후 색인 갱신 필요";} // Never retry a successful share write.
 }
 static int Offset(D a,string key,int fallback,int max){
  if(!a.ContainsKey(key))return fallback;
  int n;Require(a[key] is int && Int32.TryParse(a[key].ToString(),out n),"정수 입력 필요");
  n=(int)a[key];Require(n>=0&&n<=max,key+" 범위 초과");return n;
 }
 static object Lookup(D a,bool count){
  string path=Scope(a);
  string query=Str(a,"query").Trim().ToUpperInvariant(),extension=Str(a,"extension").Trim().TrimStart('.').ToUpperInvariant();
  bool inPath=a.ContainsKey("in_path")&&true.Equals(a["in_path"]);
  bool recent=a.ContainsKey("recent")&&true.Equals(a["recent"]);
  int limit=Offset(a,"limit",100,100),skip=Offset(a,"offset",0,Int32.MaxValue);
  Require(limit>0,"limit은 1~100");
  Require(query.Length<=512&&extension.Length<=64,"검색어 길이 초과");
  string date=Str(a,"since");DateTimeOffset after;
  var sql=new System.Text.StringBuilder(" WHERE 1=1");var args=new List<object>();
  string prefix=path==""?"":path.ToUpperInvariant()+"\\";
  if(prefix!=""){sql.Append(" AND instr(folded,?)=1");args.Add(prefix);}
  if(query!=""){sql.Append(inPath?" AND instr(folded,?)>0":" AND instr(name,?)>0");args.Add(query);}
  if(extension!=""){sql.Append(" AND ext=? AND dir=0");args.Add("."+extension);}
  if(date!=""){
   Require(DateTimeOffset.TryParse(date,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out after),"since 날짜 확인 필요");
   sql.Append(" AND ticks>=?");args.Add(after.UtcTicks);
  }
  if((recent||date!="")&&!count)sql.Append(" AND dir=0");
  Require(count||query!=""||extension!=""||recent||date!="","검색어, 확장자, 날짜 또는 recent 필요");
  // Reject disconnected roots/scopes. All document access still goes through Safe().
  string target=Safe(Root,path);
  using(var it=Directory.EnumerateFileSystemEntries(target).GetEnumerator())it.MoveNext();
  Refresh("",false);
  Idle.WaitOne(120);
  using(var db=new IndexDb(DbName())){
   db.Exec("BEGIN");
   var status=Status(db);
   if(db.Number("full")==0)return new{pending=true,index=status,notice="아직 완료된 색인이 없습니다. share_index_status를 확인하세요."};
   if(path!=""){
    using(var check=db.Prepare("SELECT 1 FROM items WHERE folded=? AND dir=1",path.ToUpperInvariant()))
     Require(check.Next(),"색인에 없는 폴더입니다. 전체 갱신이 필요합니다.");
   }
   string where=sql.ToString();
   long files,dirs,bytes;
   using(var s=db.Prepare("SELECT count(*)-coalesce(sum(dir),0),coalesce(sum(dir),0),coalesce(sum(bytes),0) FROM items"+where,args.ToArray())){
    s.Next();files=s.Num(0);dirs=s.Num(1);bytes=s.Num(2);
   }
   var rows=new List<object>();bool more=false;
   if(count){
    // Each folder is included in its own group. Direct files form one empty-name group.
    var param=new List<object>{prefix};param.AddRange(args);param.Add(limit+1);param.Add(skip);
    string groups="WITH subset AS (SELECT substr(path,length(?)+1) AS r,dir,bytes FROM items"+where+
      ") SELECT CASE WHEN instr(r,'\\')>0 THEN substr(r,1,instr(r,'\\')-1) WHEN dir=1 THEN r ELSE '' END AS grp,"+
      "count(*)-sum(dir),sum(dir),sum(bytes) FROM subset GROUP BY grp ORDER BY grp LIMIT ? OFFSET ?";
    using(var s=db.Prepare(groups,param.ToArray())){
     while(s.Next()){
      if(rows.Count==limit){more=true;break;}
      rows.Add(new{group=s.Text(0),files=s.Num(1),folders=s.Num(2),bytes=s.Num(3)});
     }
    }
   }else{
    args.Add(limit+1);args.Add(skip);
    using(var s=db.Prepare("SELECT path,dir,bytes,ticks FROM items"+where+
      (recent?" ORDER BY ticks DESC,path":" ORDER BY path")+" LIMIT ? OFFSET ?",args.ToArray())){
     while(s.Next()){
      if(rows.Count==limit){more=true;break;}
      bool sub=s.Num(1)!=0;
      rows.Add(new{path=s.Text(0),folder=sub,bytes=sub?(long?)null:s.Num(2),utc=When(s.Num(3))});
     }
    }
   }
   return new{pending=false,files,folders=dirs,bytes,rows,next_offset=more?(long?)((long)skip+rows.Count):null,
    partial=db.Number("errors")!=0,errors=db.Number("errors"),index=status};
  }
 }
 static object IndexAction(string tool,D a){
  if(tool=="share_index_refresh")return Refresh(Scope(a),true);
  if(tool=="share_index_cancel"){lock(Gate){StopScan=true;}}
  using(var db=new IndexDb(DbName()))return Status(db);
 }
}
