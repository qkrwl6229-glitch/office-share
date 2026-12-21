using System;
using System.IO;
using System.Runtime.InteropServices;

// Windows ships SQLite. Bind every user value, including Korean paths, as UTF-16.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
static class NativeIndex {
 const string Lib="winsqlite3.dll";
 const CallingConvention CC=CallingConvention.Cdecl;
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]
 internal static extern int sqlite3_open16(string file,out IntPtr db);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_close_v2(IntPtr db);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_busy_timeout(IntPtr db,int ms);
 [DllImport(Lib,CallingConvention=CC)] internal static extern IntPtr sqlite3_errmsg16(IntPtr db);
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]
 internal static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int len,out IntPtr stmt,IntPtr tail);
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]
 internal static extern int sqlite3_bind_text16(IntPtr stmt,int n,string text,int bytes,IntPtr copy);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_bind_int64(IntPtr stmt,int n,long value);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_step(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_reset(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CC)] internal static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CC)] internal static extern IntPtr sqlite3_column_text16(IntPtr stmt,int n);
 [DllImport(Lib,CallingConvention=CC)] internal static extern long sqlite3_column_int64(IntPtr stmt,int n);
}
sealed class IndexDb:IDisposable {
 internal IntPtr db;
 internal void Check(int code){
  if(code!=0)throw new IOException("로컬 색인 오류 "+code+" "+(db==IntPtr.Zero?"":Marshal.PtrToStringUni(NativeIndex.sqlite3_errmsg16(db))));
 }
 public IndexDb(string file){
  try{
   Check(NativeIndex.sqlite3_open16(file,out db));Check(NativeIndex.sqlite3_busy_timeout(db,3000));
   Exec("PRAGMA trusted_schema=OFF");Exec("PRAGMA temp_store=MEMORY");
   Exec("PRAGMA journal_mode=WAL");
   Exec("CREATE TABLE IF NOT EXISTS items(path TEXT PRIMARY KEY, name TEXT NOT NULL, folded TEXT NOT NULL, ext TEXT, dir INTEGER, bytes INTEGER, ticks INTEGER) WITHOUT ROWID");
   Exec("CREATE TABLE IF NOT EXISTS meta(k TEXT PRIMARY KEY,v TEXT)");
   Exec("CREATE INDEX IF NOT EXISTS recent ON items(ticks DESC,path)");
   Exec("CREATE INDEX IF NOT EXISTS suffix ON items(ext,ticks DESC,path)");
  }catch{Dispose();throw;}
 }
 public void Dispose(){if(db!=IntPtr.Zero){NativeIndex.sqlite3_close_v2(db);db=IntPtr.Zero;}}
 public Query Prepare(string sql,params object[] args){return new Query(this,sql,args);}
 public void Exec(string sql,params object[] args){using(var s=Prepare(sql,args))while(s.Next()){}}
 public string Get(string k){
  using(var s=Prepare("SELECT v FROM meta WHERE k=?",k))return s.Next()?s.Text(0):"";
 }
 public void Set(string k,object v){Exec("INSERT OR REPLACE INTO meta(k,v) VALUES(?,?)",k,v.ToString());}
 public long Number(string k){long n;return Int64.TryParse(Get(k),out n)?n:0L;}
 internal sealed class Query:IDisposable{
  IntPtr q;IndexDb owner;
  public Query(IndexDb d,string sql,object[] args){
   owner=d;try{d.Check(NativeIndex.sqlite3_prepare16_v2(d.db,sql,-1,out q,IntPtr.Zero));Bind(args);}
   catch{Dispose();throw;}
  }
  public void Bind(params object[] args){
   owner.Check(NativeIndex.sqlite3_reset(q));
   for(int i=0;i<args.Length;i++){
    var value=args[i] as string;
    if(value!=null)owner.Check(NativeIndex.sqlite3_bind_text16(q,i+1,value,value.Length*2,new IntPtr(-1)));
    else owner.Check(NativeIndex.sqlite3_bind_int64(q,i+1,Convert.ToInt64(args[i])));
   }
  }
  public bool Next(){
   int result=NativeIndex.sqlite3_step(q);if(result==100)return true;
   if(result!=101)owner.Check(result);return false;
  }
  public string Text(int i){return Marshal.PtrToStringUni(NativeIndex.sqlite3_column_text16(q,i))??"";}
  public long Num(int i){return NativeIndex.sqlite3_column_int64(q,i);}
  public void Dispose(){if(q!=IntPtr.Zero){NativeIndex.sqlite3_finalize(q);q=IntPtr.Zero;}}
 }
}
