using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

#if CABINET
[assembly: System.Reflection.AssemblyProduct("Point Blank X Direct Start")]
[assembly: System.Reflection.AssemblyVersion("0.3.6.0")]
#endif

internal static class Cabinet {
    internal const string MutexName=@"Local\PointBlankX.A63.Arcade";
    const string PlayerName="PBX100-2-NA-MPR0-A63";
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Work=Path.Combine(Root,"PC");
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    internal static readonly string[] Resolutions={"1280 × 720","1920 × 1080","2560 × 1440","3840 × 2160",
        "2560 × 1080","3440 × 1440","5120 × 1440","Desktop resolution"};

    internal static string Arguments(Profile p) {
        int second=p.second<0?(p.input==1?1:3):p.second;
        if(p.input<0 || p.input>2 || second>3 || p.display<0 || p.display>2)throw new InvalidDataException();
        int width,height;
        if(p.display==2 || p.resolution==Resolutions.Length-1){
            var bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            width=bounds.Width;height=bounds.Height;
        }else{
            var parts=Resolutions[p.resolution].Split('×');
            width=int.Parse(parts[0]);height=int.Parse(parts[1]);
        }
        string args="-screen-width "+width+" -screen-height "+height+" -screen-fullscreen "+(p.display==1?1:0)+" -logFile Player.log";
        if(p.display==2)args+=" -popupwindow -pbx-borderless";
        args+=p.freePlay?" -pbx-freeplay":" -pbx-credits";
        if(p.latency)args+=" -pbx-lowlatency";
        if(p.fast)args+=" -pbx120";
        args+=" -pbx-input1 "+ScoreData.Devices[p.input]+" -pbx-input2 "+ScoreData.Devices[second];
        if(p.input<2 && second<2)args+=" -pbx-raw";
        if(p.hide)args+=" -pbx-hideaim";
        if(p.border)args+=" -pbx-border";
        if(p.online && p.team[0]!=null)for(int i=0;i<2;i++)if(p.team[i]!=null){
            string binding=p.team[i].binding;
            if(!Regex.IsMatch(binding??"",@"\A[a-f0-9]{32}\z"))throw new InvalidDataException();
            args+=" -pbx-p"+(i+1)+" "+binding;
        }
        return args;
    }
    internal static Process Start(Profile p,ScoreFeed board) {
        if(Process.GetProcessesByName(PlayerName).Length>0)throw new InvalidOperationException("The game is already running.");
        string data=Path.Combine(Work,PlayerName+"_Data");
        string exe=Path.Combine(Work,PlayerName+".exe");
        if(!File.Exists(exe) || !File.Exists(Path.Combine(data,"Managed","PbxDesktop.dll")) || !File.Exists(Path.Combine(data,"Setting.ini")))
            throw new FileNotFoundException("Game files missing. Run setup or Build.cmd first.");
        return Process.Start(new ProcessStartInfo(exe,Arguments(p)+board.Argument){UseShellExecute=false,WorkingDirectory=Work});
    }

    static async Task Sync(Profile p) {
        for(int i=0;i<2;i++){
            try{await League.Send(Work,p.url,p.team[i]);}
            catch(Exception){/* Leave unacknowledged files in the queue. */}
        }
    }
    static int End(int code,string message) {
        try{File.WriteAllText(Path.Combine(Root,"DirectStart.log"),DateTime.Now.ToString("s")+"  "+message+Environment.NewLine);}
        catch(Exception){}
        return code;
    }
    // A cabinet frontend tracks this process until the game exits. No WPF window,
    // shell script, clipboard access, or changes to the saved launcher profile.
    internal static int Run() {
        bool acquired;
        using(var mutex=new Mutex(true,MutexName,out acquired)) {
            if(!acquired)return End(2,"Close the other Point Blank X session before using Direct Start.");
            SetProcessDPIAware();
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            Profile p;
            try {
                string file=Path.Combine(Root,"profile.dat");
                p=File.Exists(file)?Profile.Load(file):new Profile{display=2};
            }catch(Exception){return End(3,"Could not load the profile. Check the Windows account and open PointBlankX.exe.");}
            try {
                using(var board=new ScoreFeed(Work,p))
                using(var game=Start(p,board)) {
                    Task transfer=null;
                    if(p.online && p.team[0]!=null){
                        while(!game.WaitForExit(8000)){
                            if(transfer==null || transfer.IsCompleted)transfer=Sync(p);
                        }
                        // A slow or offline server must not hold up the frontend.
                        if(transfer==null || transfer.IsCompleted)transfer=Sync(p);
                        transfer.Wait(2500);
                    }else game.WaitForExit();
                    int code=game.ExitCode;
                    return End(code,code==0?"Game closed.":"Game exited with code "+code+@". Check PC\Player.log.");
                }
            }catch(FileNotFoundException){return End(4,"Game files missing. Run setup or Build.cmd first.");}
            catch(InvalidOperationException){return End(2,"Check whether the game is already running.");}
            catch(Exception){return End(5,@"Could not start the game. Check PointBlankX.exe settings and PC\Player.log.");}
        }
    }
#if CABINET
    [STAThread] public static int Main(){return Run();}
#endif
}
