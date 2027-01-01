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
[assembly: AssemblyVersion("0.3.4.0")]

internal sealed class Setup : Form {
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
    readonly Button install,cancel;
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
                using(var d=new OpenFileDialog{Title="Choose the original A63 game executable",Filter="Point Blank X A63|"+Game+".exe",CheckFileExists=true}){
                    if(Directory.Exists(t.Text))d.InitialDirectory=t.Text;
                    if(d.ShowDialog(this)==DialogResult.OK)t.Text=Path.GetDirectoryName(d.FileName);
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
                if(File.Exists(path))path=Path.GetDirectoryName(path);
                t.Text=input?SourceFolder(path):InstallFolder(path);
            };
        }
        t.TextChanged+=delegate{ValidateFields();};
        return t;
    }
    static string SourceFolder(string path){
        if(File.Exists(path) || Path.GetFileName(path.TrimEnd('\\')).Equals(Game+"_Data",StringComparison.OrdinalIgnoreCase))return Path.GetDirectoryName(path.TrimEnd('\\'));
        return path;
    }
    static string InstallFolder(string folder){
        return Path.GetFileName(folder).Equals("Point Blank X",StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(folder,"pbx-setup.txt"))
            ?folder:Path.Combine(folder,"Point Blank X");
    }
    void ValidateFields(){
        if(source==null || install==null || busy || done)return;
        try{
            string src=SourceFolder(source.Text.Trim().Trim('"'));
            bool ready=src.Length>0 && File.Exists(Path.Combine(src,Game+".exe")) && File.Exists(Path.Combine(src,Game+"_Data","mainData"));
            verification.Text=ready?"A63 files found":src.Length==0?"Required":"Check folder";
            verification.ForeColor=ready?mint:accent;
            install.Text=File.Exists(Path.Combine(destination.Text,"pbx-setup.txt"))?"Update":"Install";
            notice.Text=ready?"Setup verifies the game files before installing. Your originals stay in place.":
                "Choose the original game folder or drop the A63 executable in the first field.";
            notice.ForeColor=muted;
            install.Enabled=ready && destination.Text.Trim().Length>0;
        }catch(Exception){install.Enabled=false;notice.Text="Check the folder paths.";}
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
        TextAt(Edition+"    /    0.3.4",409,28,277,31,15,muted,true).TextAlign=ContentAlignment.MiddleRight;
        TextAt("01    Original game files",33,103,360,27,18,Color.White,true);
        verification=TextAt("Required",425,103,261,27,14,accent,true);verification.TextAlign=ContentAlignment.MiddleRight;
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
        install=ButtonAt("Install",488,571,197,41,InstallClick,true);
        AcceptButton=install;CancelButton=cancel;
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        ValidateFields();
    }

    const string Marker="pbx-setup.txt";
    static string Full(string path){
        if(String.IsNullOrWhiteSpace(path))throw new IOException("Choose a folder first.");
        var result=Path.GetFullPath(path.Trim().Trim('"'));
        if(result.Length<=Path.GetPathRoot(result).Length || result.StartsWith(@"\\"))
            throw new IOException("Use a folder on a local drive.");
        return result.TrimEnd('\\');
    }
    static bool Within(string path,string folder){
        return (path+"\\").StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase);
    }
    static void CheckPath(string folder){
        for(var item=new DirectoryInfo(folder);item!=null;item=item.Parent)
            if(item.Exists && (item.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Choose a location without folder links.");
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
    static void Build(string stage,string source,Action<int,string> report){
        string powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var cmd=new ProcessStartInfo(powershell,"-NoLogo -NoProfile -NonInteractive -STA -File \""+Path.Combine(stage,"Build.ps1")+"\" -Source \""+source+"\" -SetupProgress"){
            WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
        };
        using(var child=Process.Start(cmd)){
            var error=child.StandardError.ReadToEndAsync();
            string line;
            while((line=child.StandardOutput.ReadLine())!=null){
                if(!line.StartsWith("PBX_STEP "))continue;
                int value;
                if(Int32.TryParse(line.Substring(9),out value) && value>=10 && value<=92)
                    report(value,value<75?"Copying verified game files…":value<90?"Preparing controls, display and in-game scores…":"Building the launcher and Direct Start…");
            }
            child.WaitForExit();
            if(child.ExitCode!=0){
                string info=error.Result;
                if(info.Contains("Different A63 file")||info.Contains("Expected 231 levels")||info.Contains("Cannot find path"))
                    throw new IOException("Incomplete or modified A63 files. Check the original EXE and its matching data folder.");
                if(info.IndexOf("PSSecurityException",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new IOException("Windows blocked the build script. Review your Windows PowerShell settings.");
                throw new IOException("Build failed. Check your A63 files, .NET Framework 4.8 and free disk space.");
            }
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
            if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException("The current installation contains linked files.");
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
    static void Install(string source,string target,Action<int,string> report){
        source=Full(SourceFolder(source));target=Full(target);
        if(Within(target,source)||Within(source,target))throw new IOException("Choose a separate install location outside the original game folder.");
        CheckPath(target);
        if(!File.Exists(Path.Combine(source,Game+".exe"))||!File.Exists(Path.Combine(source,Game+"_Data","mainData")))
            throw new IOException("Select the original A63 EXE and keep its complete data folder beside it.");
        bool existing=Directory.Exists(target);
        if(existing && Directory.EnumerateFileSystemEntries(target).Any()){
            if(!File.Exists(Path.Combine(target,Marker))||File.ReadAllText(Path.Combine(target,Marker))!=Edition||
                !File.Exists(Path.Combine(target,"PC",Game+".exe"))||!File.Exists(Path.Combine(target,"PointBlankX.exe"))||
                Directory.Exists(Path.Combine(target,"league","online")))
                throw new IOException("Choose a new folder or a previous setup installation of the same edition.");
            foreach(string name in new[]{"PointBlankX","PointBlankX.Direct",Game})
                foreach(var proc in Process.GetProcessesByName(name)){
                    using(proc)if(Within(proc.MainModule.FileName,target))throw new IOException("Close the game and launcher before updating this installation.");
                }
        }else existing=false;
        if(new DriveInfo(Path.GetPathRoot(target)).AvailableFreeSpace<2684354560L)throw new IOException("Setup needs 2.5 GB of free disk space.");
        string parent=Path.GetDirectoryName(target);
        string stage=Path.Combine(parent,".pbx-stage-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(stage))throw new IOException("Cannot create the temporary build folder.");
        Directory.CreateDirectory(stage);
        try{
            report(5,"Checking the original A63 game files…");
            Unpack(stage);
            Build(stage,source,report);
            foreach(string file in new[]{"PointBlankX.exe","PointBlankX.Direct.exe",Path.Combine("PC",Game+".exe"),Path.Combine("PC",Game+"_Data","Managed","PbxDesktop.dll")})
                if(!File.Exists(Path.Combine(stage,file)))throw new IOException("The build is incomplete.");
            File.WriteAllText(Path.Combine(stage,Marker),Edition);
            report(95,"Finishing installation…");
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
        try{
            string target=Full(destination.Text);
            if(done){
                string exe=direct.Checked&&!portable.Checked?"PointBlankX.Direct.exe":"PointBlankX.exe";
                Process.Start(new ProcessStartInfo(Path.Combine(target,exe)){WorkingDirectory=target,UseShellExecute=false});
                Close();return;
            }
            string input=source.Text.Trim().Trim('"');
            busy=true;install.Enabled=cancel.Enabled=false;
            foreach(var item in locks)item.Enabled=false;
            install.Text="Installing…";
            await Task.Run(()=>Install(input,target,Report));
            done=true;
            Report(100,"Installation complete. Your original game files are unchanged.");
            notice.ForeColor=mint;install.Text=direct.Checked&&!portable.Checked?"Start game":"Open launcher";
            if(!portable.Checked){
                try{
                    string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    Link(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Point Blank X",target,"PointBlankX.exe");
                    if(desktop.Checked)Link(desk,"Point Blank X",target,"PointBlankX.exe");
                    if(direct.Checked)Link(desk,"Point Blank X Direct Start",target,"PointBlankX.Direct.exe");
                }catch(Exception){notice.Text="Installed. Windows could not create every shortcut. Open the launcher from your install folder.";}
            }
        }catch(Exception e){
            notice.ForeColor=C("FFADAF");notice.Text=e.Message;
            if(!done){
                foreach(var item in locks)item.Enabled=true;
                desktop.Enabled=direct.Enabled=!portable.Checked;
                progress.Width=0;install.Text="Retry";
            }
        }finally{busy=false;install.Enabled=cancel.Enabled=true;}
    }
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if SETUP_TEST
        if(args.Length==3 && args[0]=="--test-install"){
            try{Install(args[1],args[2],(n,t)=>{});return 0;}
            catch(Exception e){Console.WriteLine(e.Message);return 1;}
        }
        if(args.Length==2 && args[0]=="--preview"){
            using(var form=new Setup()){
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Left=-12000;form.Opacity=0;form.Show();
                form.destination.Text=@"C:\Games\Point Blank X";
                form.source.Text=@"D:\Arcade\Point Blank X A63";
                form.install.Enabled=true;form.verification.Text="A63 files found";form.verification.ForeColor=mint;
                form.notice.Text="Setup verifies the game files before installing. Your originals stay in place.";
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
