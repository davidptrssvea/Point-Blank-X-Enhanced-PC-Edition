using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;

[assembly: AssemblyProduct("Point Blank X PC Preview")]
[assembly: AssemblyVersion("0.3.6.0")]

internal sealed partial class Arcade : Window {
    internal static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Work=Path.Combine(Root,"PC"), SettingsFile=Path.Combine(Root,"profile.dat");
    readonly Grid view;
    readonly DispatcherTimer timer=new DispatcherTimer(), boardTimer=new DispatcherTimer();
    readonly ComboBox res,display,input,second;
    int savedResolution;
    bool borderless;
    bool DualPointers { get {return input.SelectedIndex<2 && second.SelectedIndex<2;} }
    bool AnyPad { get {return input.SelectedIndex==2 || second.SelectedIndex==2;} }
    readonly CheckBox latency,fast,hideAim,frame,online,freePlay;
    readonly PasswordBox key1,key2;
    readonly TextBox url;
    readonly Profile profile;
    readonly bool testing;
    Process game;
    bool busy, loading=true, syncing, closed, initialized, editing;
    int posted,page;
    internal T Find<T>(string name) where T:FrameworkElement {return (T)view.FindName(name);}
    Button Btn(string name){return Find<Button>(name);}
    TextBlock L(string name){return Find<TextBlock>(name);}
    string Status {set{L("State").Text=value;L("State").ToolTip=value;}}
    static Brush ColorBrush(string color){return (Brush)new BrushConverter().ConvertFromString("#"+color);}
    void VisiblePart(string name,bool on){Find<FrameworkElement>(name).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
    ComboBox Combo(string name,params string[] items){
        var box=Find<ComboBox>(name);box.ItemsSource=items;box.SelectedIndex=0;return box;
    }
    static bool On(CheckBox check){return check.IsChecked==true;}
    internal static bool IsDirect(string[] args) {
        return !args.Contains("--settings") && !args.Contains("--menu") && (args.Contains("--no-launcher") ||
            args.Contains("--direct-play") || Environment.GetEnvironmentVariable("SVEA_LAUNCH_MODE")=="direct");
    }
    internal Arcade(string[] args=null,bool test=false) {
        testing=test;
        args=args??new string[0];
        Title="Point Blank X   /   Sveakungen Arcade";
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this,new WindowChrome {CaptionHeight=0,ResizeBorderThickness=new Thickness(5),
            GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=ColorBrush("0C0D18");
        double k=Math.Min(1,Math.Min(SystemParameters.WorkArea.Width/1180,SystemParameters.WorkArea.Height/760));
        Width=1160*k;Height=740*k;MinWidth=740;MinHeight=470;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("home.xaml"))
            view=(Grid)XamlReader.Load(stream);
        Content=new Viewbox {Child=view,Stretch=Stretch.Uniform};
        Find<Border>("Hero").Background=TargetArt.Hero();
        view.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
            if(e.GetPosition(view).Y>77)return;
            if(e.ClickCount==2) MaximizeToggle();else if(e.LeftButton==MouseButtonState.Pressed) DragMove();
        };
        Btn("Min").Click+=delegate {WindowState=WindowState.Minimized;};
        Btn("Max").Click+=delegate {MaximizeToggle();};
        Btn("Exit").Click+=delegate {Close();};
        Btn("Home").Click+=delegate {Navigate(0);};
        Btn("Settings").Click+=delegate {Navigate(1);};
        Btn("Team").Click+=delegate {Navigate(2);};
        Btn("SaveSettings").Click+=delegate {if(Save()) {Navigate(0);Status="Settings saved.";}};
        try {profile=testing?new Profile():Profile.Load(SettingsFile);}
        catch {profile=new Profile();Status="Could not read the saved profile.";}
        res=Combo("Res",Cabinet.Resolutions);
        display=Combo("Display","Windowed","Fullscreen","Borderless");
        input=Combo("Input","Mouse","Light gun","Gamepad (XInput)");
        second=Combo("Second","Mouse","Light gun","Gamepad (XInput)","Keyboard");
        latency=Find<CheckBox>("Low");fast=Find<CheckBox>("Fast");
        freePlay=Find<CheckBox>("FreePlay");freePlay.IsChecked=profile.freePlay;
        hideAim=Find<CheckBox>("HideAim");frame=Find<CheckBox>("Frame");online=Find<CheckBox>("Online");
        key1=Find<PasswordBox>("Key1");key2=Find<PasswordBox>("Key2");url=Find<TextBox>("Url");
        res.SelectedIndex=profile.resolution;display.SelectedIndex=profile.display;input.SelectedIndex=profile.input;
        second.SelectedIndex=profile.second<0?(profile.input==1?1:3):profile.second;
        savedResolution=res.SelectedIndex;
        latency.IsChecked=profile.latency;fast.IsChecked=profile.fast;hideAim.IsChecked=profile.hide;frame.IsChecked=profile.border;
        url.Text=profile.url;
        key1.Password=profile.team[0]==null ? "" : profile.team[0].key;
        key2.Password=profile.team[1]==null ? "" : profile.team[1].key;
        online.IsChecked=profile.online && profile.team[0]!=null;
        if(profile.team[0]==null || (profile.cache!=null && profile.cache.binding!=profile.team[0].binding))profile.cache=null;
        input.SelectionChanged+=delegate{Describe();if(!loading && input.SelectedIndex>=0)device.SelectedIndex=input.SelectedIndex;};
        second.SelectionChanged+=delegate{Describe();};
        res.SelectionChanged+=delegate{Describe();};
        display.SelectionChanged+=delegate{UpdateDisplay();Describe();};
        UpdateDisplay();
        foreach(CheckBox c in new[]{fast,latency,hideAim,frame,freePlay}) c.Click+=delegate{Describe();};
        online.Click+=delegate{
            Describe();
            if(Save()) {
                Status=On(online)?"New scores will be shared with the league.":"Score sharing is off.";
                if(On(online)) ChooseBoard(1);
            }
        };
        Btn("Play").Click+=async delegate{await Launch();};
        Btn("Connect").Click+=async delegate{await Connect();};
        Btn("CopyKey").Click+=delegate{
            if(profile.team[0]==null || editing)return;
            try{
                Clipboard.SetText(profile.team[0].key);
                Status="P1 key copied for web sign-in. Keep it private and clear your clipboard after use.";
            }catch(Exception){Status="Clipboard busy. Try again.";}
        };
        Btn("Retry").Click+=async delegate{
            Busy(true);posted=0;Status="Syncing queued scores…";
            try {await Sync();} finally {Busy(false);}
            await RefreshBoards(true);
        };
        Btn("Web").Click+=delegate{
            try{Process.Start(new ProcessStartInfo(League.Origin(url.Text)){UseShellExecute=true});}
            catch(Exception e){Status=e.Message;}
        };
#if LEAGUE_HOST
        InitializeHost();
#endif
        Btn("Forget").Click+=delegate {ClearAccount(true);if(Save())Status="Player keys and the cached leaderboard have been cleared.";};
        url.TextChanged+=delegate{if(!loading){loading=true;key1.Clear();key2.Clear();loading=false;EditLogin();}};
        key1.PasswordChanged+=delegate{if(!loading)EditLogin();};
        key2.PasswordChanged+=delegate{if(!loading)EditLogin();};
        foreach(var box in new[]{key1,key2}) {
            box.GotKeyboardFocus+=delegate(object sender,System.Windows.Input.KeyboardFocusChangedEventArgs e) {
                var field=(PasswordBox)sender;
                if(field.Password.Length==43)field.Dispatcher.BeginInvoke(new Action(field.SelectAll));
            };
        }
        InitializeBoard();
        loading=false;
        Navigate(args.Contains("--settings")?1:0);
        KeyDown+=delegate(object sender,KeyEventArgs e) {
            if(busy)return;
#if LEAGUE_HOST
            if(HostKey(e))return;
#endif
            if(e.Key==Key.Escape){if(page==0)Close();else Navigate(0);e.Handled=true;}
            if(e.Key==Key.F5){Reload();e.Handled=true;}
            if(e.Key==Key.F11){MaximizeToggle();e.Handled=true;}
        };
        timer.Interval=TimeSpan.FromSeconds(8);
        timer.Tick+=async delegate{if(game!=null && !game.HasExited) await Sync();};
        boardTimer.Interval=TimeSpan.FromSeconds(90);
        boardTimer.Tick+=async delegate{if(IsActive && !busy && IsVisible && WindowState!=WindowState.Minimized) await RefreshBoards(false);};
        Loaded+=async delegate{
            if(testing || initialized)return;
            initialized=true;
            boardTimer.Start();
            await RefreshBoards(true);
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
#if LEAGUE_HOST
            if(HostLocked()){e.Cancel=true;return;}
#endif
            if(busy || syncing){e.Cancel=true;Status="Wait for the game or sync to finish.";return;}
            closed=true;boardTimer.Stop();timer.Stop();Save();
        };
    }
    void MaximizeToggle(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    internal void Navigate(int target) {
#if LEAGUE_HOST
        if(!LeaveHost())return;
#endif
        if(editing && page==2 && target!=2) {
            loading=true;
            url.Text=profile.url;
            key1.Password=profile.team[0]==null?"":profile.team[0].key;
            key2.Password=profile.team[1]==null?"":profile.team[1].key;
            loading=false;editing=false;
            Status="Changes discarded. Select Connect after entering your key to save it.";
        }
        page=target;
        for(int i=0;i<3;i++) {
            VisiblePart(new[]{"PlayPage","VideoPage","LeaguePage"}[i],i==page);
            Btn(new[]{"Home","Settings","Team"}[i]).Foreground=ColorBrush(i==page?"FFD061":"D2D1E6");
        }
        Canvas.SetLeft(Find<Border>("ActiveLine"),new double[]{246,395,587}[target]);
        Find<Border>("ActiveLine").Width=target==0?104:145;
        Describe();
        if(target==2 && profile.team[0]==null) key1.Focus();
        if(target==0) Btn("Play").IsDefault=true;else Btn("Play").IsDefault=false;
    }
    void UpdateDisplay(){
        bool full=display.SelectedIndex==2;
        if(full==borderless)return;
        if(full)savedResolution=res.SelectedIndex;
        borderless=full;
        res.IsEnabled=!full;
        res.Opacity=full?.74:1;
        res.ToolTip=full?"Borderless uses the monitor's desktop resolution.":null;
        res.SelectedIndex=full?res.Items.Count-1:savedResolution;
    }
    void Describe() {
        var a=profile.team[0];var b=profile.team[1];
        bool free=On(freePlay);
        L("ModeLabel").Text=On(online)&&a!=null?(free?"PRIVATE LEAGUE   /   FREE PLAY":"PRIVATE LEAGUE"):(free?"FREE PLAY":"LOCAL PLAY");
        bool pad=input.SelectedIndex==2;
        L("StartGuide").Text=free?(pad?"Press Start on your gamepad to play.":"Press 1 on the title screen to play."):
            pad?"Press X three times, then press Start.":"Press 0 three times, then press 1 to start.";
        L("TwoGuide").Text=free?(second.SelectedIndex==2?"Player 2 can join with Start on their gamepad or the 2 key.":"For two players, press 1 and 2. No credits needed."):
            AnyPad?"For two players, add six credits. Press Start on each pad or use 1 and 2.":"For two players, add six credits and press 1 and 2.";
        L("CreditKey").Text=free?(pad?"Start":"1"):(pad?"X × 3":"0 × 3");
        L("CreditAction").Text=free?"Start P1":"Credits";
        L("StartKey").Text=free?(second.SelectedIndex==2?"Start":"2"):(pad?"Start":"1 / 2");
        L("StartAction").Text=free?"Start P2":"Start";
        L("ShootKey").Text=pad?"RT / A":input.SelectedIndex==1?"Trigger":"Left click";
        string controls=AnyPad?"Either stick aims. LT slows aim. RT or A shoots. X adds credit. Hold Back + Start to exit.":
            DualPointers?"Raw Input pairs two devices. Pull P1's trigger first, then P2's. Press F6 to pair again.":
            "P1 aims with the pointer and fires with a click. P2 uses the arrow keys and Space.";
        if(input.SelectedIndex==1||second.SelectedIndex==1)controls+=" Use Light gun for guns that emulate a mouse.";
        L("Hint").Text=controls;
        L("Loadout").Text=res.SelectedItem+"    /    "+display.SelectedItem+"    /    "+(On(fast)?"120":"60")+" fps";
        L("Footer").Text=DeviceNames[input.SelectedIndex]+" + "+DeviceNames[second.SelectedIndex]+"    /    "+(On(latency)?"Low latency":"Standard queue")+"    /    "+(DualPointers?"F6 to pair again":"Backspace for test menu");
        L("Account").Text=a==null?"Paste the one-time invite code from your host into P1 and select Connect. You can also use an existing player key. P2 is optional.":
            a.title+"   •   P1  "+a.name+"   /   P2  "+(b==null?"local guest":b.name)+"\n"+(On(online)?"Scores are queued on this PC if you go offline.":"Sharing is off. You can still view league scores.");
        if(editing)L("Account").Text="Enter the 10-character invite code or player key from your host. Select Connect to save your connection.";
        VisiblePart("CopyKey",!editing&&a!=null);
#if LEAGUE_HOST
        VisiblePart("Invite",HostAvailable);
#endif
        online.IsEnabled=!editing&&a!=null;Btn("Retry").IsEnabled=!editing&&a!=null&&On(online);
        if(!loading) DrawScores();
    }
    void EditLogin(){editing=true;Describe();}
    void ClearAccount(bool keys) {
        editing=false;
        loading=true;
        if(keys){key1.Clear();key2.Clear();}
        profile.team=new Member[2];profile.cache=null;profile.online=false;online.IsChecked=false;
        loading=false;remoteNote=null;boardChoice=0;earlier=false;seen=-1;accessVersion++;Describe();
    }
    void ReadOptions(Profile p) {
        p.resolution=borderless?savedResolution:res.SelectedIndex;p.input=input.SelectedIndex;p.second=second.SelectedIndex;p.display=display.SelectedIndex;
        p.hide=On(hideAim);p.fast=On(fast);p.latency=On(latency);p.border=On(frame);
        p.freePlay=On(freePlay);
        p.online=On(online) && p.team[0]!=null;
    }
    bool Save() {
        if(testing)return true;
        try{
            ReadOptions(profile);profile.Save(SettingsFile);return true;
        }catch(Exception e){Status=e.Message;return false;}
    }
    void Busy(bool on){busy=on;view.IsEnabled=!on;}
    async Task Connect() {
        Busy(true);Status="Checking league membership…";
        try{
            string addr=League.Origin(url.Text);
            var team=new Member[2];
            string typed=key1.Password.Trim();
            string entry1=await League.Exchange(addr,typed);
            loading=true;key1.Password=entry1;loading=false;
            team[0]=await League.Connect(addr,entry1);
            if(!String.IsNullOrWhiteSpace(key2.Password)) {
                try {
                    string entry2=await League.Exchange(addr,key2.Password);
                    loading=true;key2.Password=entry2;loading=false;
                    team[1]=await League.Connect(addr,entry2);
                    if(team[0].league!=team[1].league || team[0].id==team[1].id)
                        throw new Exception("Use two different members of the same league.");
                } catch(Exception e) {
                    // A redeemed P1 invite cannot be used a second time.
                    if(typed==entry1)throw;
                    team[1]=null;
                    loading=true;key2.Clear();loading=false;
                    ApplyConnection(addr,team);
                    if(Save())Status="P1 saved. Check P2 and reconnect. "+e.Message;
                    return;
                }
            }
            ApplyConnection(addr,team);
            if(Save())Status="Connected to "+team[0].title+(On(online)?".":". Tick the box to share new scores.");
            ChooseBoard(1);
        }catch(Exception e){Status=e.Message;}
        finally{Busy(false);}
        await RefreshBoards(false);
    }
    void ApplyConnection(string addr,Member[] team) {
        if(profile.cache!=null && profile.cache.binding!=team[0].binding){profile.cache=null;seen=-1;}
        if(profile.team[0]==null || profile.team[0].binding!=team[0].binding)online.IsChecked=false;
        editing=false;accessVersion++;profile.team=team;profile.url=addr;remoteNote=null;Describe();
    }
    async Task Sync() {
        if(syncing || !profile.online)return;
        syncing=true;
        try {
            string warning="";
            for(int i=0;i<2;i++) {
                try {posted+=await League.Send(Work,profile.url,profile.team[i]);}
                catch(Exception e){if(warning=="")warning="P"+(i+1)+" saved locally. "+e.Message;}
            }
            Status=warning!=""?warning:"Private league   •   Scores sent: "+posted+".";
        }finally{syncing=false;}
    }
    internal string Arguments() {
        var settings=new Profile{team=profile.team};
        ReadOptions(settings);
        return Cabinet.Arguments(settings);
    }
    async Task Launch() {
        Busy(true);posted=0;
        try{
            if(!Save())throw new Exception("Could not save your launch settings.");
            using(var board=new ScoreFeed(Work,profile))
            using(Process p=Cabinet.Start(profile,board)){
                game=p;timer.Start();Hide();
                await Task.Run((Action)p.WaitForExit);
                timer.Stop();game=null;
                while(syncing)await Task.Delay(100);
                await Sync();
                if(p.ExitCode!=0){Status="Game exited with code "+p.ExitCode+". See PC\\Player.log.";}
                else if(!profile.online)Status="Game closed. See Local for your scores.";
            }
        }catch(Exception e){Status=e.Message;}
        finally{timer.Stop();game=null;Busy(false);}
        Opacity=1;ShowInTaskbar=true;Show();Activate();boardTimer.Start();
        await RefreshBoards(true);
    }

    [STAThread] public static int Main(string[] args) {
        if(IsDirect(args))return Cabinet.Run();
        bool acquired;
        using(var mutex=new Mutex(true,Cabinet.MutexName,out acquired)) {
            if(!acquired)return 0;
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            try {return new Application().Run(new Arcade(args));}
            catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"Point Blank X");return 1;}
        }
    }
}
