using System;
using System.IO;
using System.Linq;

using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Web.Script.Serialization;

internal static class Checks {
    static void Check(bool condition) { if (!condition) throw new Exception("Test failed"); }
    [STAThread] public static void Main(string[] args) {
        if(args.Length>0) {
            var url=args[0];
            Check(url.StartsWith("http://127.0.0.1:"));
            string work=args[1];
            for(int i=0;i<2;i++) {
                var member=League.Connect(url,League.Exchange(url,Console.ReadLine()).GetAwaiter().GetResult()).GetAwaiter().GetResult();
                string dir=Path.Combine(work,"Save","Scores",member.binding);
                Directory.CreateDirectory(dir);
                int copied=0;
                foreach(string file in Directory.GetFiles(work,"*.json")) {
                    if(File.ReadAllText(file).Contains("\"slot\":"+(i+1)+",")) {
                        File.Copy(file, Path.Combine(dir,Path.GetFileName(file)));
                        copied++;
                    }
                }
                Check(copied>0);
                string realKey=member.key;
                member.key=new String('a',43);
                bool rejected=false;
                try { League.Send(work,url,member).GetAwaiter().GetResult(); } catch { rejected=true; }
                Check(rejected && Directory.GetFiles(dir,"*.json").Length==copied);
                member.key=realKey;
                Check(League.Send(work,url,member).GetAwaiter().GetResult()==copied);
                Check(League.Send(work,url,member).GetAwaiter().GetResult()==0);
                if(i==1){
                    var board=League.ReadBoard(url,member).GetAwaiter().GetResult();
                    var expected=Directory.GetFiles(work,"*-end.json").Select(file=>new JavaScriptSerializer().Deserialize<ScoreRow>(File.ReadAllText(file)).points);
                    Check(board.records.Length==Directory.GetFiles(work,"*.json").Length && board.Highest()>0);
                    Check(board.recent.Select(row=>row.points).OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x)));
                    Console.WriteLine("PASS both scores in launcher API");
                }
                Console.WriteLine("OK player "+(i+1)+" uploaded "+copied);
            }
            return;
        }
        var s=new PairState();
        var a=new IntPtr(10);var b=new IntPtr(20);
        Check(s.Input(a,0,true,.2f,.4f)==-1);
        Check(s.Input(a,1,true,.2f,.4f)==0);
        Check(s.Input(a,2,true,.2f,.4f)==0);
        Check(s.Trigger(0) && !s.Trigger(0)); // press and release between two frames
        Check(s.Input(b,1,true,.8f,.3f)==1);
        Check(s.Trigger(1) && s.Trigger(1) && !s.Trigger(0));
        Check(s.Input(new IntPtr(30),1,true,1,1)==-1);
        Check(s.x[0]==.2f && s.x[1]==.8f);
        Check(s.Input(b,0,false,.3f,-.5f)==1 && s.x[1]==1 && s.y[1]==0);
        s.Release(); Check(!s.Trigger(1) && s.device[1]==b);
        s.Reset();Check(s.Input(b,1,true,.8f,.3f)==0);
        Console.WriteLine("PASS separate device pairing, short press, hold, clamping, focus release and reset");
        var pad=new PadCursor();
        var sample=new PadSample{lx=5000};
        pad.Update(true,sample,.016f,1);
        Check(pad.x==.5f && pad.y==.5f);
        sample.lx=32767;sample.buttons=0x4010;sample.rightTrigger=100;
        pad.Update(true,sample,.02f,1);
        Check(pad.fire&&pad.credit&&pad.start&&pad.x>.5f);
        float distance=pad.x-.5f;sample.leftTrigger=255;
        pad.Update(true,sample,.02f,1);
        Check(!pad.credit && pad.x-.5f<distance*1.5f);
        sample.buttons=0x1030;sample.rightTrigger=0;
        for(int i=0;i<100;i++)pad.Update(true,sample,.02f,1);
        Check(pad.fire && pad.exit && !pad.start && pad.x==1);
        pad.Update(false,sample,.01f,1);Check(!pad.fire&&!pad.start&&!pad.credit&&!pad.exit);
        int connected=0;
        for(int i=0;i<2;i++)if(Gamepads.Poll(i,1,out sample))connected++;
        Console.WriteLine("PASS XInput poll, dead zone, precision, trigger, credit, start, exit and focus release. Pads present: "+connected);
        var wpf=new Application();
        var app=new Arcade(new string[0],true);
        app.RunTests();
        Check(app.Arguments().Contains("-pbx-lowlatency"));
        Check(!app.Arguments().Contains("-pbx-p1"));
        Check(Arcade.IsDirect(new[]{"--no-launcher"}));
        Check(Arcade.IsDirect(new[]{"--direct-play"}));
        Check(!Arcade.IsDirect(new[]{"--direct-play","--menu"}));
        var cabinet=new Profile{input=1,second=1,display=1,resolution=3,freePlay=false,border=true,fast=true,online=true};
        cabinet.team[0]=new Member{key="private-test",binding=new string('a',32)};
        var cli=Cabinet.Arguments(cabinet);
        Check(cli.Contains("-screen-width 3840 -screen-height 2160 -screen-fullscreen 1") &&
              cli.Contains("-pbx-credits") && cli.Contains("-pbx-raw") && cli.Contains("-pbx-border") &&
              cli.Contains("-pbx120") && cli.Contains("-pbx-p1 ") && !cli.Contains("private-test"));
        cabinet.online=false;
        Check(!Cabinet.Arguments(cabinet).Contains("-pbx-p1"));
        CheckInGameScores();
        CheckLocalInitials();
        Check(!Arcade.IsDirect(new[]{"--settings"}));
        app.Close();
        foreach(string bad in new[]{"http://example.org","https://user@example.com","https://localhost/?key=1","file:///tmp/x"}) {
            bool refused=false;
            try { League.Origin(bad); } catch { refused=true; }
            Check(refused);
        }
        var p=new Profile();
        p.team[0]=new Member {name="Test",key="private-test-key"};
        string temp=Path.Combine(Arcade.Root,"test-profile.dat");
        p.Save(temp);p.Save(temp);
        Check(Profile.Load(temp).team[0].key==p.team[0].key);
        Check(!File.ReadAllText(temp).Contains("private-test-key"));
        File.Delete(temp);
        Console.WriteLine("PASS launcher, profile roundtrip, endpoint validation");
    }
    static void CheckLocalInitials() {
        string work=Path.Combine(Arcade.Root,"tests","tmp",Guid.NewGuid().ToString("N"));
        string folder=Path.Combine(work,"Save","Scores",new string('a',32));
        string path=Path.Combine(work,"Save","Initials"),id=Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(path);
        Directory.CreateDirectory(Path.Combine(folder,"sent"));
        foreach(string suffix in new[]{"1","end"}){
            var score=new {id=id+"-"+suffix,stage=suffix=="end"?"":"LEVEL",slot=2,players=2,mode="PRACTICE",device="lightgun",points=200};
            File.WriteAllText(Path.Combine(folder,score.id+".json"),new JavaScriptSerializer().Serialize(score));
        }
        string name=Path.Combine(path,id+".txt");
        var old=ScoreData.Local(work);
        Check(old.records.Length==2 && old.records.All(r=>r.name=="P2"));
        File.WriteAllText(name,"\u00C5KE");
        Check(ScoreData.Local(work).records.Count(r=>r.name=="\u00C5KE")==2);
        foreach(string file in Directory.GetFiles(folder,"*.json"))
            File.Move(file,Path.Combine(folder,"sent",Path.GetFileName(file)));
        Check(ScoreData.Local(work).recent.Single().name=="\u00C5KE");
        foreach(string value in new[]{"","ABCD","ABC\n","A\tB","<x>",new string('Z',99)}){
            File.WriteAllText(name,value);
            Check(ScoreData.Local(work).records.Count(r=>r.name=="P2")==2);
        }
        File.WriteAllText(name,"A");
        Check(ScoreData.Local(work).recent.Single().name=="A");
        Console.WriteLine("PASS local initials, stages, sent queue, invalid names and legacy scores");
    }
    static void CheckInGameScores() {
        var me=new Member{name="Alex",binding="example",key="private-sentinel"};
        var settings=new Profile{team=new[]{me,null},online=true};
        var mine=new ScoreRow{slot=1,name="P1",players=2,mode="PRACTICE",id="new",stage="",device="mouse",points=500};
        var guest=new ScoreRow{slot=2,name="P2",players=2,mode="PRACTICE",id="guest",stage="",device="gamepad",points=450};
        var other=new ScoreRow{name="Bea",players=2,mode="PRACTICE",stage="",device="mouse",points=500};
        var old=new ScoreRow{name="Alex",players=2,mode="PRACTICE",stage="",device="mouse",points=300};
        var local=new ScoreData{records=new[]{mine,guest}};
        var league=new ScoreData{binding="example",name="Alex",records=new[]{old,other}};
        var rows=ScoreFeed.Table(local,league,settings,"new|guest",false);
        Check(rows.Contains("new\tFRIENDS\tAlex\t1\t1\tBea\t500\t1\tAlex\t500") &&
            rows.Contains("guest\tLOCAL\tP2\t1") && !rows.Contains("private-sentinel"));
        old.points=900;
        rows=ScoreFeed.Table(local,league,settings,"new|guest",true);
        Check(rows.Contains("FRIENDS  /  CACHED\tAlex\t\t1\tAlex\t900"));
        settings.online=false;
        rows=ScoreFeed.Table(local,league,settings,"new|guest",false);
        Check(!rows.Contains("Alex") && !rows.Contains("Bea") && rows.Contains("new\tLOCAL\tP1"));
        mine.name="DAV";guest.name="EVE";guest.device=mine.device="lightgun";
        mine.points=guest.points=450;
        var top=Enumerable.Range(1,5).Select(i=>new ScoreRow{slot=1,name="TOP",players=2,mode="PRACTICE",
            id="prev"+i,stage="",device="lightgun",points=450+i,seq=i}).ToArray();
        top[0].points=450;
        local.records=top.Concat(new[]{mine,guest}).ToArray();
        rows=ScoreFeed.Table(local,null,settings,"new|guest",false);
        Check(rows.Contains("guest\tLOCAL\tEVE\t5") && rows.Contains("\t5\tDAV\t450\t5\t00001\n"));
        top[0].points++;
        rows=ScoreFeed.Table(local,null,settings,"new|guest",false);
        Check(rows.Contains("new\tLOCAL\tDAV\t6") && rows.Contains("\t6\t00000\n"));
        settings.online=true;
        rows=ScoreFeed.Table(local,league,settings,"new|guest",false);
        Check(rows.Contains("new\tFRIENDS\tAlex\t1\t1\tAlex\t450\t6\t0\n") && !rows.Contains("DAV"));
        guest.points=0;
        Check(ScoreFeed.Table(local,null,settings,"|guest",false).Contains("\t0\t00000\n"));
        Console.WriteLine("PASS post-game rankings, ties, device filters, offline mode and local guest");
    }
}


internal sealed partial class Arcade {
    internal void Picture(string name) {
        view.Measure(new Size(1160,740));view.Arrange(new Rect(0,0,1160,740));view.UpdateLayout();
        view.Dispatcher.Invoke(new Action(delegate{}),DispatcherPriority.Background);
        var bmp=new RenderTargetBitmap(1160,740,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine(Root,name+".png")))encoder.Save(file);
    }
    void Require(bool ok){if(!ok)throw new Exception("Scoreboard test failed");}
    internal void RunTests() {
        WindowStartupLocation=WindowStartupLocation.Manual;ShowInTaskbar=false;Left=-16000;Top=-16000;Opacity=0;Show();
        Require(On(freePlay)&&Arguments().Contains("-pbx-freeplay")&&!L("StartGuide").Text.Contains("credit"));
        freePlay.IsChecked=false;Describe();
        Require(Arguments().Contains("-pbx-credits") && L("CreditAction").Text=="Credits");
        freePlay.IsChecked=true;Describe();
        Picture("arcade");Navigate(1);Picture("settings");Navigate(2);Picture("league");
        Navigate(0);
        ChooseBoard(1);Require(page==2);
        Navigate(0);Status="";
        var t=Path.Combine(Root,"results","simulation");
        if(Directory.Exists(t)){
            var local=Path.Combine(Root,"local-qa");
            foreach(string bucket in new[]{"offline",new string('b',32)+@"\sent","simulation"}){
                string copy=Path.Combine(local,"Save","Scores",bucket);Directory.CreateDirectory(copy);
                foreach(var f in Directory.GetFiles(t,"*.json"))File.Copy(f,Path.Combine(copy,Path.GetFileName(f)),true);
            }
            localBoard=ScoreData.Local(local);
            Require(localBoard.records.Length==8 && localBoard.recent.Length==2);
            ChooseBoard(0);
            Require(device.Items.Count==4 && device.SelectedIndex==0 && !earlier && Btn("Earlier").IsVisible);
            Picture("earlier-link");
            Btn("Earlier").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(earlier && !device.IsVisible && Find<StackPanel>("Rows").Children.Count==2);
            Picture("records");
            stage.SelectedItem="H12.P";Require(Find<StackPanel>("Rows").Children.Count==2);
            Btn("Earlier").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!earlier && device.SelectedIndex==0);
        }
        var saved=Path.Combine(Root,"tests","tmp",Guid.NewGuid().ToString("N"));
        var folder=Directory.CreateDirectory(Path.Combine(saved,"Save","Scores","offline"));
        var initials=Directory.CreateDirectory(Path.Combine(saved,"Save","Initials"));
        string[] labels={"DAV","\u00C5KE","LIV","SAM"};
        for(int i=0;i<labels.Length;i++){
            string run=Guid.NewGuid().ToString("N");
            var result=new {id=run+"-end",slot=i%2+1,device="lightgun",mode="PRACTICE",players=2,
                stage="",points=new[]{52450,44660,44660,35090}[i]};
            var file=Path.Combine(folder.FullName,result.id+".json");
            File.WriteAllText(file,new JavaScriptSerializer().Serialize(result));
            File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddMinutes(-84+21*i));
            File.WriteAllText(Path.Combine(initials.FullName,run+".txt"),labels[i]);
        }
        localBoard=ScoreData.Local(saved);
        input.SelectedIndex=1;ChooseBoard(0);
        var namedRows=Find<StackPanel>("Rows").Children.OfType<Border>().ToArray();
        Require(namedRows.Length==labels.Length);
        for(int i=0;i<labels.Length;i++)Require(namedRows[i].ToolTip.ToString().StartsWith(labels[i]+" "));
        Picture("local-initials");
        input.SelectedIndex=0;
        profile.team[0]=new Member {name="Saga",title="Arcade League",binding=new string('a',32)};
        var cache=new ScoreData {name="Saga",title="Arcade League",records=new ScoreRow[6],binding=profile.team[0].binding,updated="2026-12-31 16:45:00"};
        for(int i=0;i<6;i++)cache.records[i]=new ScoreRow{
          name=new[]{"Viktor","Saga","Nils","Alma","Alex","Bo"}[i],mode="PRACTICE",stage="",seq=new int[]{25,8,7,23,10,9}[i],
          device="mouse",players=1,points=new int[]{52450,44660,44660,35090,21500,11200}[i],received="2026-12-31 1"+i+":03:44"
        };
        cache.recent=cache.records.OrderByDescending(s=>s.seq).ToArray();
        profile.cache=cache;seen=cache.seen=15;online.IsChecked=true;Describe();ChooseBoard(1);
        Require(NewCount()==2);Picture("friends");
        Navigate(2);Picture("connected");
#if LEAGUE_HOST
        HostTests();
#else
        Require(!Btn("Invite").IsVisible);
#endif
        Navigate(0);
        cache.records[4].device="gamepad";cache.records[5].device="lightgun";
        device.SelectedIndex=2;Require(Find<StackPanel>("Rows").Children.Count==1);
        device.SelectedIndex=1;Require(Find<StackPanel>("Rows").Children.Count==1);
        device.SelectedIndex=0;Require(Find<StackPanel>("Rows").Children.Count==4);
        ChooseBoard(2);Picture("recent");
        Btn("Share").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Require(NewCount()==0);
        Navigate(2);key2.Password="unsaved";
        Require(editing && !online.IsEnabled && profile.team[0]!=null);
        Navigate(0);Require(!editing && profile.team[0]!=null && key2.Password=="");
        Btn("Forget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Require(profile.cache==null && boardChoice==0);
        Status="";Navigate(1);res.SelectedIndex=3;display.SelectedIndex=2;
        input.SelectedIndex=2;second.SelectedIndex=1;
        Require(Arguments().Contains("-popupwindow -pbx-borderless")&&!res.IsEnabled&&Arguments().Contains("-pbx-input1 gamepad -pbx-input2 lightgun")&&!Arguments().Contains("-pbx-raw"));
        Picture("borderless");
        display.SelectedIndex=1;Require(res.IsEnabled&&res.SelectedIndex==3&&Arguments().Contains("-screen-fullscreen 1"));
        input.SelectedIndex=0;Require(Arguments().Contains("-pbx-raw"));
        display.SelectedIndex=0;res.SelectedIndex=0;second.SelectedIndex=3;
        Console.WriteLine("PASS WPF home, league, settings, local scores, ties, new results, access reset, direct play");
    }
}
