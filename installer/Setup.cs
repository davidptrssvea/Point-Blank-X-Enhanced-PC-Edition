using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

[assembly: AssemblyProduct("Point Blank X Windows Setup")]
[assembly: AssemblyVersion("0.3.5.0")]

internal sealed partial class Setup : Form {
    const string Game="PBX100-2-NA-MPR0-A63";
#if FRIEND
    const string Edition="Arcade League";
#else
    const string Edition="PC Preview";
#endif
    static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
    static readonly Color ink=C("10111F"),panel=C("1B1A32"),field=C("2A2B48"),muted=C("C4C5DE"),accent=C("FFD061"),mint=C("6CE2C8");
    readonly float zoom;
    readonly TextBox source,destination;
    readonly Label notice,verification;
    readonly Button install,cancel,checkFiles,viewReport,copyReport;
    readonly CheckBox desktop,direct,portable;
    readonly Panel progress;
    readonly List<Control> locks=new List<Control>();
    bool busy,done;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    int S(int n){return (int)Math.Round(zoom*n);}
    Rectangle R(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}
    Font Face(int size,bool bold=false){return new Font("Segoe UI",size*zoom,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Label TextAt(string text,int x,int y,int w,int height,int size,Color color,bool bold=false){
        var c=new Label{Bounds=R(x,y,w,height),Font=Face(size,bold),Text=text,UseMnemonic=false,
            ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent};
        Controls.Add(c);return c;
    }
    Button ButtonAt(string text,int x,int y,int w,int h,EventHandler click,bool primary=false){
        var b=new Button{Bounds=R(x,y,w,h),Text=text,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,
            BackColor=primary?accent:field,ForeColor=primary?ink:Color.White,Font=Face(15,true)};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(b.BackColor,.16f);
        b.Click+=click;Controls.Add(b);return b;
    }
    CheckBox Option(string label,int x,int w,bool value){
        var c=new CheckBox{Bounds=R(x,468,w,32),Font=Face(14),Text="  "+label,ForeColor=Color.White,Checked=value};
        Controls.Add(c);locks.Add(c);return c;
    }
    TextBox PathField(int y,bool input){
        var box=new Panel{Bounds=R(35,y,511,42),BackColor=field};
        var t=new TextBox{Bounds=R(12,10,488,24),Font=Face(15),BorderStyle=BorderStyle.None,ForeColor=Color.White,BackColor=field,
            AccessibleName=input?"Original game folder":"Install location"};
        box.Controls.Add(t);Controls.Add(box);locks.Add(t);
        var b=ButtonAt("Browse…",557,y,128,42,delegate{
            if(input){
                using(var d=new OpenFileDialog{Title="Choose the original A63 game executable",Filter="Point Blank X|"+Game+".exe;"+Other+".exe|All executables|*.exe",CheckFileExists=true}){
                    if(Directory.Exists(t.Text))d.InitialDirectory=t.Text;
                    if(d.ShowDialog(this)==DialogResult.OK)t.Text=Path.GetFileName(d.FileName).Equals(Game+".exe",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(d.FileName):d.FileName;
                }
            }else{
                using(var d=new FolderBrowserDialog{Description="Choose a parent folder or an existing Point Blank X setup folder",ShowNewFolderButton=true}){
                    if(Directory.Exists(t.Text))d.SelectedPath=t.Text;
                    if(d.ShowDialog(this)==DialogResult.OK)t.Text=InstallFolder(d.SelectedPath);
                }
            }
        });
        locks.Add(b);
        foreach(Control target in new Control[]{box,t}){
            target.AllowDrop=true;
            target.DragEnter+=delegate(object o,DragEventArgs e){if(!busy&&!done&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            target.DragDrop+=delegate(object o,DragEventArgs e){
                if(busy||done)return;
                string[] paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths==null||paths.Length!=1)return;
                string path=paths[0];
                if(File.Exists(path) && (!input || Path.GetFileName(path).Equals(Game+".exe",StringComparison.OrdinalIgnoreCase)))path=Path.GetDirectoryName(path);
                t.Text=input?path:InstallFolder(path);
            };
        }
        t.TextChanged+=delegate{ValidateFields();};
        return t;
    }
    const string Other="PBX100-2-NA-MPR0-A64";
    static string SourceFolder(string path){
        path=path.Trim().Trim('"');
        if(path.Length==0 || path.Length==Path.GetPathRoot(path).Length)return path;
        path=path.TrimEnd('\\');
        string leaf=Path.GetFileName(path);
        if(String.Equals(leaf,Other+".exe",StringComparison.OrdinalIgnoreCase) ||
           String.Equals(leaf,Other+"_Data",StringComparison.OrdinalIgnoreCase))
            throw new Problem("A64 detected. This release requires A63. Renaming A64 files will not work.");
        if(File.Exists(path) || String.Equals(leaf,Game+"_Data",StringComparison.OrdinalIgnoreCase))
            return Path.GetDirectoryName(path);
        return path;
    }
    static string RequireOriginal(string input){
        string src=Full(SourceFolder(input));
        if(!Directory.Exists(src))throw new Problem("Source folder not found or inaccessible. Choose the extracted game folder.");
        bool exe=File.Exists(Path.Combine(src,Game+".exe"));
        bool data=Directory.Exists(Path.Combine(src,Game+"_Data"));
        if((!exe || !data) && (File.Exists(Path.Combine(src,Other+".exe")) || Directory.Exists(Path.Combine(src,Other+"_Data"))))
            throw new Problem("A64 detected. This release requires A63. Renaming A64 files will not work.");
        if(!exe && !data)throw new Problem("No A63 game found. Extract the archive and select the folder with the EXE and matching _Data folder.");
        if(!exe)throw new Problem("Missing "+Game+".exe. Keep it beside the matching _Data folder.");
        if(!data)throw new Problem("Missing "+Game+"_Data. Extract the complete folder beside the EXE.");
        return src;
    }
    static string InstallFolder(string folder){
        return String.Equals(Path.GetFileName(folder),"Point Blank X",StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(folder,"pbx-setup.txt"))
            ?folder:Path.Combine(folder,"Point Blank X");
    }
    void ValidateFields(){
        if(source==null || install==null || busy || done)return;
        SetDiagnostic(null);
        progress.Width=0;
        install.Enabled=false;
        checkFiles.Enabled=source.Text.Trim().Length>0;
        bool ready=false;
        try{
            if(checkFiles.Enabled){RequireOriginal(source.Text);ready=true;}
            verification.Text=ready?"A63 folder selected":"Required";
            verification.ForeColor=ready?mint:accent;
            install.Text=File.Exists(Path.Combine(destination.Text,"pbx-setup.txt"))?"Update":"Install";
            notice.Text=ready?"Check files scans the original game without installing. Setup also checks every file before copying.":
                "Choose the original game folder or drop the A63 executable in the first field.";
            notice.ForeColor=muted;
            install.Enabled=ready && destination.Text.Trim().Length>0;
        }catch(Exception e){
            var result=new Diagnostic(true);
            notice.Text=result.Fail(e);
            notice.ForeColor=C("FFADAF");
            verification.Text="Check folder";verification.ForeColor=accent;
            SetDiagnostic(result);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.ScaleTransform(zoom,zoom);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var fill=new SolidBrush(panel))g.FillRectangle(fill,18,91,684,357);
        using(var line=new Pen(C("393958"))){
            g.DrawRectangle(line,18,91,684,357);
            g.DrawLine(line,35,236,685,236);g.DrawLine(line,35,348,685,348);
        }
        int x=30;
        foreach(Color color in new[]{C("FF633F"),C("FF993E"),accent}){
            using(var fill=new SolidBrush(color))g.FillPolygon(fill,new[]{
                new Point(x,30),new Point(x+10,30),new Point(x+22,47),
                new Point(x+10,64),new Point(x,64),new Point(x+12,47)});
            x+=15;
        }
    }
    Setup(){
        using(var g=CreateGraphics())zoom=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Height-72)/626f,(Screen.PrimaryScreen.WorkingArea.Width-36)/720f));
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=ink;ForeColor=Color.White;
        ClientSize=new Size(S(720),S(626));Text="Point Blank X  ·  Windows Setup";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        TextAt("POINT BLANK X",97,12,390,41,27,Color.White,true);
        TextAt("W I N D O W S    /    S E T U P",99,49,370,23,12,accent,true);
        TextAt(Edition+"    /    0.3.5",409,28,277,31,15,muted,true).TextAlign=ContentAlignment.MiddleRight;
        TextAt("01    Original game files",33,103,360,27,18,Color.White,true);
        checkFiles=ButtonAt("Check files",557,99,128,34,InstallClick);
        verification=TextAt("Required",331,103,208,27,14,accent,true);verification.TextAlign=ContentAlignment.MiddleRight;
        TextAt("Select your extracted A63 game folder. You need both items below.",34,132,650,23,14,muted);
        TextAt(Game+".exe     +     "+Game+"_Data",34,154,654,23,14,accent,true);
        source=PathField(182,true);
        TextAt("02    Install location",33,246,605,27,18,Color.White,true);
        TextAt("Choose a writable folder with 2.5 GB free. Setup builds a separate PC copy.",34,273,654,23,14,muted);
        destination=PathField(298,false);
        destination.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Sveakungen Arcade","Point Blank X");
        TextAt("03    Play your way",33,359,620,27,18,Color.White,true);
        TextAt("PointBlankX.exe opens settings, private leagues and high scores.",34,387,650,23,14,muted);
        TextAt("PointBlankX.Direct.exe starts the game directly on an arcade cabinet.",34,410,650,23,14,muted);
        desktop=Option("Desktop shortcut",34,189,true);direct=Option("Direct Start shortcut",244,216,false);
        portable=Option("Portable  ·  no shortcuts",476,222,false);
        portable.CheckedChanged+=delegate{desktop.Enabled=direct.Enabled=!portable.Checked;};
        notice=TextAt("",33,503,654,42,14,muted);
        var line=new Panel{Bounds=R(35,552,650,4),BackColor=field};
        progress=new Panel{Bounds=R(0,0,0,4),BackColor=accent};line.Controls.Add(progress);Controls.Add(line);
        cancel=ButtonAt("Close",35,571,115,41,delegate{Close();});
        viewReport=ButtonAt("View report",161,571,111,41,delegate{ShowDiagnostic();});
        copyReport=ButtonAt("Copy diagnostic report",282,571,196,41,delegate{CopyDiagnostic(copyReport);});
        copyReport.Font=Face(14,true);
        install=ButtonAt("Install",488,571,197,41,InstallClick,true);
        AcceptButton=install;CancelButton=cancel;
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        ValidateFields();
    }

    const string Marker="pbx-setup.txt";
    static string Full(string path){
        if(String.IsNullOrWhiteSpace(path))throw new Problem("Choose a folder first.");
        var result=Path.GetFullPath(path.Trim().Trim('"'));
        if(result.Length<=Path.GetPathRoot(result).Length || result.StartsWith(@"\\"))
            throw new Problem("Use a folder on a local drive.");
        return result.TrimEnd('\\');
    }
    static bool Within(string path,string folder){
        return (path+"\\").StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase);
    }
    static void CheckPath(string folder){
        for(var item=new DirectoryInfo(folder);item!=null;item=item.Parent)
            if(item.Exists && (item.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new Problem("Choose a location without folder links.");
    }
    static void Clean(string dir,string root){
        string path=Full(dir);
        if(!Directory.Exists(path) || !Within(path,root) || !Path.GetFileName(root).StartsWith(".pbx-stage-"))return;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
        foreach(var file in Directory.GetFiles(path))
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)File.Delete(file);
        foreach(var child in Directory.GetDirectories(path))Clean(child,root);
        Directory.Delete(path,false);
    }
    static void Unpack(string stage){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            foreach(var item in zip.Entries){
                if(!item.FullName.StartsWith("PointBlankX/",StringComparison.Ordinal)||item.FullName.Contains("..")||item.FullName.Contains(":"))
                    throw new InvalidDataException("Unexpected setup payload.");
                var dest=Full(Path.Combine(stage,item.FullName.Substring("PointBlankX/".Length)));
                if(!Within(dest,stage))throw new InvalidDataException("Invalid package path.");
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                item.ExtractToFile(dest,false);
            }
        }
    }
    static void Build(string stage,string source,Action<int,string> report,Diagnostic result){
        result.Phase("Starting Windows PowerShell");
        string powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        if(!File.Exists(powershell))throw new Problem("Windows PowerShell 5.1 is missing. Restore it before running setup.");
        if(!result.checkOnly && !File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Microsoft.NET\Framework\v4.0.30319\csc.exe")))
            throw new Problem("The .NET Framework C# compiler is missing. Repair .NET Framework 4.8 and retry.");
        string flags="-NoLogo -NoProfile -NonInteractive -STA -File \""+Path.Combine(stage,"Build.ps1")+"\" -Source \""+source+"\" -SetupProgress";
        if(result.checkOnly)flags+=" -CheckOnly";
        var cmd=new ProcessStartInfo(powershell,flags){
            WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
        };
        using(var child=Process.Start(cmd)){
            var error=child.StandardError.ReadToEndAsync();
            string line;
            while((line=child.StandardOutput.ReadLine())!=null)result.Output(line,report);
            child.WaitForExit();
            if(child.ExitCode!=0)throw new Problem(result.BuildFailure(child.ExitCode,error.Result));
            if(result.errors>0)throw new Problem(result.FileSummary());
            if(result.scanned!=648)throw new Problem("The file check did not finish. Extract a fresh copy of the complete package.");
        }
    }
    static void CheckOriginal(string input,Action<int,string> report,Diagnostic result){
        string source=RequireOriginal(input);
        result.Phase("Opening the verification tools");
        string stage=Path.Combine(Path.GetTempPath(),".pbx-stage-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(stage))throw new Problem("Could not create the temporary verification folder.");
        Directory.CreateDirectory(stage);
        try{
            Unpack(stage);
            Build(stage,source,report,result);
        }finally{
            try{Clean(stage,stage);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static void UpdateExisting(string stage,string target){
        var files=new List<string>{"PointBlankX.exe","PointBlankX.Direct.exe",Marker};
        foreach(string name in new[]{"Assembly-CSharp.dll","PbxDesktop.dll"})files.Add(Path.Combine("PC",Game+"_Data","Managed",name));
        foreach(string name in Directory.GetFiles(stage,"*",SearchOption.AllDirectories)){
            var rel=name.Substring(stage.Length+1);
            if(!rel.StartsWith(@"PC\",StringComparison.OrdinalIgnoreCase) && !files.Contains(rel))files.Add(rel);
        }
        foreach(string rel in files){
            var dest=Path.Combine(target,rel);
            CheckPath(Path.GetDirectoryName(dest));
            if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new Problem("The current installation contains linked files.");
        }
        string backup=Path.Combine(target,"Backups",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        CheckPath(backup);
        var changed=new List<string>();
        try{
            foreach(var rel in files){
                var dst=Path.Combine(target,rel);var original=Path.Combine(backup,rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if(File.Exists(dst)){
                    Directory.CreateDirectory(Path.GetDirectoryName(original));
                    File.Replace(Path.Combine(stage,rel),dst,original);
                }else File.Move(Path.Combine(stage,rel),dst);
                changed.Add(rel);
            }
        }catch{
            changed.Reverse();
            foreach(var rel in changed){
                var dst=Path.Combine(target,rel);var original=Path.Combine(backup,rel);
                if(File.Exists(original))File.Replace(original,dst,null);
                else File.Move(dst,Path.Combine(stage,rel));
            }
            throw;
        }
    }
    static void Install(string source,string target,Action<int,string> report,Diagnostic result){
        source=RequireOriginal(source);result.Phase("Selecting the install location");target=Full(target);
        if(Within(target,source)||Within(source,target))throw new Problem("Choose a separate install location outside the original game folder.");
        CheckPath(target);
        result.Phase("Checking the install location");
        bool existing=Directory.Exists(target);
        if(existing && Directory.EnumerateFileSystemEntries(target).Any()){
            if(!File.Exists(Path.Combine(target,Marker))||File.ReadAllText(Path.Combine(target,Marker))!=Edition||
                !File.Exists(Path.Combine(target,"PC",Game+".exe"))||!File.Exists(Path.Combine(target,"PointBlankX.exe"))||
                Directory.Exists(Path.Combine(target,"league","online")))
                throw new Problem("Choose a new folder or a previous setup installation of the same edition.");
            foreach(string name in new[]{"PointBlankX","PointBlankX.Direct",Game})
                foreach(var proc in Process.GetProcessesByName(name)){
                    using(proc)if(Within(proc.MainModule.FileName,target))throw new Problem("Close the game and launcher before updating this installation.");
                }
        }else existing=false;
        long free=new DriveInfo(Path.GetPathRoot(target)).AvailableFreeSpace;
        result.details.Add("Free space on target drive: "+(free/1073741824d).ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+" GiB");
        if(free<2684354560L)throw new Problem("Setup needs 2.5 GB of free disk space.");
        result.Phase("Preparing the temporary installation folder");
        string parent=Path.GetDirectoryName(target);
        string stage=Path.Combine(parent,".pbx-stage-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(stage))throw new Problem("Cannot create the temporary build folder.");
        Directory.CreateDirectory(stage);
        try{
            report(3,"Checking the original A63 game files…");
            Unpack(stage);
            Build(stage,source,report,result);
            result.Phase("Validating the completed build");
            foreach(string file in new[]{"PointBlankX.exe","PointBlankX.Direct.exe",Path.Combine("PC",Game+".exe"),Path.Combine("PC",Game+"_Data","Managed","PbxDesktop.dll")})
                if(!File.Exists(Path.Combine(stage,file)))throw new Problem("The build is incomplete.");
            File.WriteAllText(Path.Combine(stage,Marker),Edition);
            report(95,"Finishing installation…");
            result.Phase(existing?"Updating the installed files":"Installing the completed build");
            if(existing)UpdateExisting(stage,target);
            else {
                if(Directory.Exists(target))Directory.Delete(target,false);
                Directory.Move(stage,target);
            }
        }finally{
            try{Clean(stage,stage);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static void Link(string folder,string title,string target,string program){
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,title+".lnk");
        if(File.Exists(file))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);
        link.TargetPath=Path.Combine(target,program);link.WorkingDirectory=target;
        link.IconLocation=Path.Combine(target,program)+",0";
        link.Description=title;link.Save();
    }
    void Report(int percent,string text){
        if(InvokeRequired){BeginInvoke(new Action<int,string>(Report),percent,text);return;}
        progress.Width=S(650)*percent/100;notice.ForeColor=muted;notice.Text=text;
    }
    async void InstallClick(object sender,EventArgs args){
        if(busy)return;
        bool checking=sender==checkFiles;
        var result=new Diagnostic(checking);
        try{
            string target=destination.Text;
            if(done){
                result.Phase("Opening the installed game");
                string exe=direct.Checked&&!portable.Checked?"PointBlankX.Direct.exe":"PointBlankX.exe";
                Process.Start(new ProcessStartInfo(Path.Combine(Full(target),exe)){WorkingDirectory=Full(target),UseShellExecute=false});
                Close();return;
            }
            string input=source.Text.Trim().Trim('"');
            busy=true;install.Enabled=cancel.Enabled=checkFiles.Enabled=false;
            SetDiagnostic(null);
            foreach(var item in locks)item.Enabled=false;
            verification.Text="Checking…";verification.ForeColor=accent;
            Report(1,"Preparing file verification…");
            if(checking){
                await Task.Run(()=>CheckOriginal(input,Report,result));
                result.outcome=result.Verified();
            }else{
                install.Text="Installing…";
                await Task.Run(()=>Install(input,target,Report,result));
                target=Full(target);
                done=true;
                result.outcome=result.warnings==0?"Installation complete. Your original game files are unchanged.":
                    "Installation complete with "+result.warnings+" media differences. View the report for details.";
                install.Text=direct.Checked&&!portable.Checked?"Start game":"Open launcher";
                if(!portable.Checked){
                    try{
                        string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        Link(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Point Blank X",target,"PointBlankX.exe");
                        if(desktop.Checked)Link(desk,"Point Blank X",target,"PointBlankX.exe");
                        if(direct.Checked)Link(desk,"Point Blank X Direct Start",target,"PointBlankX.Direct.exe");
                    }catch(Exception){result.outcome="Installed. Windows could not create every shortcut. Open the launcher from your install folder.";}
                }
            }
            Report(100,result.outcome);
            verification.Text=result.warnings==0?"648 files verified":"Media changed";
            verification.ForeColor=notice.ForeColor=result.warnings==0?mint:accent;
        }catch(Exception e){
            notice.ForeColor=C("FFADAF");notice.Text=result.Fail(e);
            verification.Text=result.errors>0?result.errors+" file error"+(result.errors==1?"":"s"):result.scanned==648?"Files checked":checking?"Check failed":"Setup failed";
            verification.ForeColor=accent;progress.Width=0;
            if(!checking && !done)install.Text="Retry";
        }finally{
            cancel.Enabled=true;
            if(!done){
                foreach(var item in locks)item.Enabled=true;
                desktop.Enabled=direct.Enabled=!portable.Checked;
                checkFiles.Enabled=source.Text.Trim().Length>0;
            }
            install.Enabled=done || (destination.Text.Trim().Length>0 && result.phase!="Source selection");
            SetDiagnostic(result);
            busy=false;
        }
    }
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if SETUP_TEST
        if(args.Length==2 && args[0]=="--test-diagnostics")return TestDiagnostics(args[1]);
        if((args.Length==3 && args[0]=="--test-install") || (args.Length==2 && args[0]=="--test-check")){
            var result=new Diagnostic(args.Length==2);
            try{
                if(result.checkOnly)CheckOriginal(args[1],(n,t)=>{},result);
                else Install(args[1],args[2],(n,t)=>{},result);
                result.outcome=result.Verified();
                Console.WriteLine(result.TextReport());return 0;
            }catch(Exception e){result.Fail(e);Console.WriteLine(result.TextReport());return 1;}
        }
        if(args.Length==2 && args[0]=="--preview"){
            using(var form=new Setup()){
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Left=-12000;form.Opacity=0;form.Show();
                form.destination.Text=@"C:\Games\Point Blank X";
                form.source.Text=@"D:\Arcade\Point Blank X A63";
                form.install.Enabled=true;form.verification.Text="648 files verified";form.checkFiles.Enabled=true;form.verification.ForeColor=mint;
                var result=new Diagnostic(true){scanned=648,phase="A63 file verification"};
                result.outcome=result.Verified();form.SetDiagnostic(result);
                form.Report(100,result.outcome);form.notice.ForeColor=mint;
                form.ActiveControl=form.install;
                Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));
                    bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            return 0;
        }
#endif
        using(var form=new Setup())Application.Run(form);
        return 0;
    }
}
