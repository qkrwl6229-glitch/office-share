using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.IO.Compression;

class Setup {
 static int Main(string[] args) {
  Console.OutputEncoding=new UTF8Encoding(false);
  try {
   string project=Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
   string exe=Path.Combine(project,"build","OfficeShare.exe");
   string bundle=Path.Combine(project,"build","OfficeShare.mcpb");
   using(var file=new FileStream(bundle,FileMode.Create,FileAccess.ReadWrite,FileShare.None))
   using(var zip=new ZipArchive(file,ZipArchiveMode.Create)) {
    zip.CreateEntryFromFile(Path.Combine(project,"claude","manifest.json"),"manifest.json");
    zip.CreateEntryFromFile(exe,"server/OfficeShare.exe");
   }
   Console.WriteLine("Claude Desktop 확장 파일 생성 완료\n"+bundle);
   if(args.Length==1 && args[0]=="--bundle-only")return 0;
   Console.WriteLine("Claude Desktop만 사용한다면 위 파일을 더블클릭하고 앱에서 공유 주소를 입력하세요.");
   Console.WriteLine("\nCodex 또는 Claude Code용 로컬 서버도 설치하려면 Windows 공유 주소를 입력하세요.");
   Console.WriteLine(@"예시  \\server\share    |    비밀번호 입력 금지    |    빈칸으로 Enter 시 종료");
   var root=(Console.ReadLine()??"").Trim().TrimEnd('\\');
   if(root=="")return 0;
   if(!System.Text.RegularExpressions.Regex.IsMatch(root,@"^\\\\[\p{L}0-9_-][\p{L}0-9_.-]*\\[^\\/:*?""<>|]+$"))
    throw new IOException("공유 이름까지만 입력하세요.");
   var proc=new ProcessStartInfo(exe,"--check"){UseShellExecute=false};
   proc.EnvironmentVariables["OFFICESHARE_ROOT"]=root;
   using(var child=Process.Start(proc)){child.WaitForExit();if(child.ExitCode!=0)throw new IOException("현재 계정으로 공유폴더 목록을 읽을 수 없습니다.");}
   string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OfficeShare","2.1.0");
   string installed=Path.Combine(dir,"OfficeShare.exe"), config=Path.Combine(dir,"share.txt");
   Console.WriteLine("\n목록 확인 성공. 설치 위치는 "+dir);
   if(Directory.Exists(dir)){
    if(!File.Exists(installed)||!File.Exists(config)||File.ReadAllText(config).Trim()!=root||
      !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(exe),File.ReadAllBytes(installed)))
     throw new IOException("설치 위치에 다른 버전이나 설정이 있습니다. 변경하지 않았습니다. 담당자에게 문의하세요.");
   }else{
    Console.Write("이 PC에 실행 파일과 공유 주소를 저장하시겠습니까? [Y/N] ");
    if(!String.Equals(Console.ReadLine(),"Y",StringComparison.OrdinalIgnoreCase))return 0;
    Directory.CreateDirectory(dir);
    File.Copy(exe,installed,false);
    using(var stream=File.Open(config,FileMode.CreateNew,FileAccess.Write))
    using(var w=new StreamWriter(stream,new UTF8Encoding(false)))w.WriteLine(root);
   }
   Console.WriteLine("\n설치 확인 완료. 사용할 앱 한 곳당 한 번만 등록하세요.");
   Console.WriteLine("Codex 데스크톱 설정 > MCP 서버 > 추가 > STDIO   이름  office-share   명령");
   Console.WriteLine(installed);
   Console.WriteLine("\nClaude Code 또는 Codex CLI에서 사용할 경우 아래에서 해당하는 명령을 실행하세요.");
   Console.WriteLine("claude mcp add --transport stdio --scope user office-share -- \""+installed+"\"");
   Console.WriteLine("codex mcp add office-share -- \""+installed+"\"");
   return 0;
  }catch(Exception e){ Console.Error.WriteLine(e.Message);return 1;}
 }
}
