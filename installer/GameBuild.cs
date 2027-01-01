using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Collections.Generic;

internal sealed partial class Setup {
    const string CecilHash="7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6";
    static string Framework{
        get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Microsoft.NET\Framework\v4.0.30319");}
    }
    static void Compile(string package,string arguments,Diagnostic result){
        string compiler=Path.Combine(Framework,"csc.exe");
        if(!File.Exists(compiler))throw new Problem("The .NET Framework C# compiler is missing. Repair .NET Framework 4.8 and retry.");
        var start=new ProcessStartInfo(compiler,"/nologo /optimize+ /codepage:65001 "+arguments){
            WorkingDirectory=package,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var child=Process.Start(start)){
            var error=child.StandardError.ReadToEndAsync();
            string output=child.StandardOutput.ReadToEnd();
            child.WaitForExit();
            if(child.ExitCode!=0)throw new Problem(result.CompilerFailure(child.ExitCode,output+"\n"+error.Result));
        }
    }
    static void CopyOriginal(string source,string pc,List<Entry> files,Action<int,string> report,Diagnostic result){
        result.Phase("Copying the game files");
        int count=0;
        using(var sha=new SHA256CryptoServiceProvider()){
            foreach(var item in files){
                string dest=Path.Combine(pc,item.Path);
                string issue=null;
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if(Linked(source,item.Path))issue="LINK";
                    else {
                        File.Copy(Path.Combine(source,item.Path),dest,false);
                        // Never compile against a runtime file swapped since verification.
                        if(!item.Media)using(var copy=File.OpenRead(dest)){
                            if(Hex(sha.ComputeHash(copy))!=item.Hash)issue="HASH_MISMATCH";
                        }
                    }
                }catch(IOException e){issue=FileIssue(e);}
                 catch(UnauthorizedAccessException){issue="DENIED";}
                if(issue!=null){
                    result.RecordFile(issue,item.Path);
                    throw new Problem(result.FileSummary());
                }
                if(++count%15==0)report(40+34*count/files.Count,"Copying verified game files…");
            }
        }
        foreach(string name in new[]{"Main","Backup"})Directory.CreateDirectory(Path.Combine(pc,"Save",name));
    }
    // Load the bundled patch library in its own application domain. Unloading it
    // releases the DLL before the staging directory is moved or cleaned up.
    static void Patch(string package,string managed,Diagnostic result){
        result.Phase("Checking the patch tools");
        string tools=Path.Combine(package,"tools");
        using(var sha=new SHA256CryptoServiceProvider())
        using(var stream=File.OpenRead(Path.Combine(tools,"Mono.Cecil.dll"))){
            if(Hex(sha.ComputeHash(stream))!=CecilHash)
                throw new Problem("The patch tool does not match Mono.Cecil 0.10.4. Download a fresh copy of the package.");
            result.Phase("Applying the A63 game patch");
            var domain=AppDomain.CreateDomain("A63 patch",null,new AppDomainSetup{ApplicationBase=tools});
            try{
                // Exchange strings only. A typed proxy could bind by assembly name
                // and fail when a browser appends "(1)" to the downloaded EXE.
                domain.SetData("ManagedFolder",managed);
                domain.CreateInstanceFrom(typeof(Setup).Assembly.Location,typeof(PatchRunner).FullName);
                string issue=(string)domain.GetData("PatchResult");
                if(issue==null)throw new InvalidDataException();
                if(issue.Length!=0)throw new Problem(issue);
            }finally{AppDomain.Unload(domain);}
        }
    }
    public sealed class PatchRunner {
        public PatchRunner(){
            var domain=AppDomain.CurrentDomain;
            string issue="";
            try{GamePatch.Apply((string)domain.GetData("ManagedFolder"));}
            catch(Problem e){issue=e.Message;}
            domain.SetData("PatchResult",issue);
        }
    }
    static void Build(string package,string output,string source,List<Entry> files,Action<int,string> report,Diagnostic result){
        // output is empty for guided setup, or a generated staging name for the manual ZIP.
        string pc=Path.Combine(output,"PC");
        string data=Path.Combine(pc,Game+"_Data");
        string managed=Path.Combine(data,"Managed");
        CopyOriginal(source,Path.Combine(package,pc),files,report,result);
        File.Copy(Path.Combine(package,"Setting.ini"),Path.Combine(package,data,"Setting.ini"),false);

        report(76,"Preparing controls, display and in-game scores…");
        result.Phase("Compiling the desktop controls");
        string helper="/noconfig /nostdlib /target:library /out:"+managed+@"\PbxDesktop.dll";
        foreach(string library in new[]{"mscorlib","UnityEngine","UnityEngine.UI","Assembly-CSharp"})
            helper+=" /reference:"+managed+"\\"+library+".dll";
        Compile(package,helper+" RawPair.cs Gamepad.cs GameHud.cs Desktop.cs ScoreEvents.cs",result);
        report(83,"Applying the A63 game patch…");
        Patch(package,Path.Combine(package,managed),result);
        report(90,"Building the launcher and Direct Start…");
        string common=@"/target:winexe /nowarn:0649 /win32icon:launcher\pbx.ico /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.Security.dll launcher\League.cs launcher\Cabinet.cs launcher\ScoreFeed.cs";
#if FRIEND
        common+=@" /define:ARCADE_LEAGUE launcher\LeaguePreset.cs";
#endif
        result.Phase("Compiling Direct Start");
        Compile(package,"/out:"+Path.Combine(output,"PointBlankX.Direct.exe")+" /define:CABINET "+common,result);
        result.Phase("Compiling the launcher");
        foreach(string library in new[]{"WindowsBase","PresentationCore","PresentationFramework"})
            common+=" /r:\""+Path.Combine(Framework,"WPF",library+".dll")+"\"";
        Compile(package,"/out:"+Path.Combine(output,"PointBlankX.exe")+" "+common+
            @" /r:System.Xaml.dll /resource:launcher\Home.xaml,home.xaml launcher\Arcade.cs launcher\TargetArt.cs launcher\Scores.cs",result);
    }
}
