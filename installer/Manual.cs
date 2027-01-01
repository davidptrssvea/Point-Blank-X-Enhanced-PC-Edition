#if MANUAL
using System;
using System.IO;
using System.Windows.Forms;

internal sealed partial class Setup {
    [STAThread] static int Main(string[] args){
        bool check=args.Length>0 && args[0].Equals("--check",StringComparison.OrdinalIgnoreCase);
        var result=new Diagnostic(check);
        try{
            int index=check?1:0;
            if(args.Length>index+1)throw new Problem("Usage: Build.cmd [--check] [original game folder]");
            string input;
            if(args.Length>index)input=args[index];
            else using(var dialog=new OpenFileDialog{Title="Choose the original A63 executable",Filter="Point Blank X|"+Game+".exe;"+Other+".exe"}){
                if(dialog.ShowDialog()!=DialogResult.OK)return 0;
                input=dialog.FileName;
            }
            string source=RequireOriginal(input);
            string package=Full(AppDomain.CurrentDomain.BaseDirectory);
            if(!check){
                CheckPath(package);
                if(Within(package,source) || Within(source,package))throw new Problem("Use separate folders for the extracted mod and the original game.");
                foreach(string name in new[]{"PC","PointBlankX.exe","PointBlankX.Direct.exe"}){
                    var path=Path.Combine(package,name);
                    if(File.Exists(path) || Directory.Exists(path))
                        throw new Problem("Preserving the existing installation. Extract the mod ZIP to a fresh folder.");
                }
            }
            int last=-1;
            Action<int,string> progress=(n,text)=>{
                if(n/10!=last || (!check && n>=75)){last=n/10;Console.WriteLine(text);}
            };
            var files=VerifyOriginal(source,progress,result);
            if(check)result.outcome=result.Verified();
            else {
                string name=".pbx-stage-"+Guid.NewGuid().ToString("N");
                string stage=Path.Combine(package,name);
                Directory.CreateDirectory(stage);
                try{
                    Build(package,name,source,files,progress,result);
                    result.Phase("Finishing the manual build");
                    string launcher="PointBlankX.exe",direct="PointBlankX.Direct.exe";
                    File.Move(Path.Combine(stage,launcher),Path.Combine(package,launcher));
                    try{
                        File.Move(Path.Combine(stage,direct),Path.Combine(package,direct));
                        try{Directory.Move(Path.Combine(stage,"PC"),Path.Combine(package,"PC"));}
                        catch{File.Move(Path.Combine(package,direct),Path.Combine(stage,direct));throw;}
                    }catch{File.Move(Path.Combine(package,launcher),Path.Combine(stage,launcher));throw;}
                    result.outcome="Ready. Open PointBlankX.exe or use PointBlankX.Direct.exe for a cabinet.";
                }finally{
                    try{Clean(stage,stage);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }
            Console.WriteLine(result.TextReport());
            return 0;
        }catch(Exception e){
            result.Fail(e);
            Console.Error.WriteLine(result.TextReport());
            return 1;
        }
    }
}
#endif
