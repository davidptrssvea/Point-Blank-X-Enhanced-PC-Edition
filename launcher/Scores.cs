using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;

internal sealed partial class Arcade {
    ScoreData localBoard=new ScoreData();
    int boardChoice, accessVersion, refreshId;
    long seen=-1;
    bool filtering, picked, started, earlier;
    string remoteNote;
    ComboBox mode,players,rules,stage,device;
    static readonly string[] DeviceNames={"Mouse","Light gun","Gamepad","Keyboard"};
    static readonly string[] Names={"Practice","Beginner","Expert","Insane","Kids"};
    static readonly CultureInfo English=CultureInfo.GetCultureInfo("en-GB");
    internal void InitializeBoard(){
        filtering=true;
        device=Combo("Device",DeviceNames);
        device.SelectedIndex=input.SelectedIndex;
        mode=Combo("Mode",Names);
        players=Combo("Players","Solo","Duo");
        rules=Combo("Rules","No continues","Continues");
        stage=Combo("Stage","Full game");
        foreach(var box in new[]{mode,players,rules,stage,device}) box.SelectionChanged+=delegate{
            if(filtering)return;
            picked=true;DrawScores();Find<ScrollViewer>("Scroll").ScrollToTop();
        };
        Btn("Local").Click+=delegate{ChooseBoard(0);};
        Btn("Friends").Click+=delegate{ChooseBoard(1);};
        Btn("Recent").Click+=delegate{ChooseBoard(2);};
        Btn("Earlier").Click+=delegate{
            earlier=!earlier;picked=false;started=true;
            filtering=true;stage.SelectedIndex=0;filtering=false;
            DrawScores();Find<ScrollViewer>("Scroll").ScrollToTop();
        };
        Btn("Refresh").Click+=delegate{Reload();};
        Btn("Share").Click+=delegate{
            if(boardChoice==2 && profile.cache!=null && NewCount()>0) {
                profile.cache.seen=seen=profile.cache.Highest();Save();DrawScores();
            }else {
                Navigate(2);
#if LEAGUE_HOST
                if(HostAvailable && On(online))OpenHost();
#endif
            }
        };
        if(profile.cache!=null)seen=profile.cache.seen;
        boardChoice=profile.team[0]!=null && profile.cache!=null && profile.cache.records.Any(s=>s.name!=profile.cache.name)?1:0;
        filtering=false;
    }
    void Reload(){if(!busy)RefreshNow();}
    async void RefreshNow(){await RefreshBoards(true);}
    internal async Task RefreshBoards(bool includeLocal) {
        int generation=++refreshId;
        if(includeLocal) {
            try{
                var local=await Task.Run(()=>ScoreData.Local(Work));
                if(closed || generation!=refreshId)return;
                localBoard=local;DrawScores();
            }catch(Exception){Status="Could not load all local scores.";}
        }
        var user=profile.team[0];int version=accessVersion;
        if(user==null || closed)return;
        remoteNote="Refreshing…";DrawScores();
        try{
            var data=await League.ReadBoard(profile.url,user);
            if(closed || generation!=refreshId || version!=accessVersion || user!=profile.team[0])return;
            if(seen<0)seen=data.Highest();
            data.seen=seen;
            profile.cache=data;user.name=data.name;user.title=data.title;remoteNote=null;
            if(!started && !picked && boardChoice==0 && data.records.Any(s=>s.name!=data.name))boardChoice=1;
            started=true;
            if(!testing)Save();
            Describe();
        }catch(AccessDenied){
            if(closed || generation!=refreshId || version!=accessVersion)return;
            ClearAccount(true);Save();Status="Access denied. Reconnect using a valid player key.";
        }catch(Exception){
            if(closed || generation!=refreshId || version!=accessVersion)return;
            remoteNote=profile.cache==null?"League offline":"Offline  ·  "+Stamp(profile.cache.updated);
            DrawScores();
        }
    }
    internal void ChooseBoard(int which) {
        if(which!=0 && profile.team[0]==null) {
            Navigate(2);Status="Join a private league to see your friends' scores.";return;
        }
        started=true;boardChoice=which;picked=false;earlier=false;
        filtering=true;device.SelectedIndex=input.SelectedIndex;stage.SelectedIndex=0;filtering=false;
        DrawScores();Find<ScrollViewer>("Scroll").ScrollToTop();
    }
    int NewCount(){return profile.cache==null || seen<0?0:profile.cache.recent.Count(s=>s.name!=profile.cache.name && s.seq>seen);}
    static string Stamp(string stamp) {
        DateTime time;
        if(!DateTime.TryParseExact(stamp,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,
              DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time))return "";
        time=time.ToLocalTime();
        return time.Date==DateTime.Today?"Today "+time.ToString("HH:mm"):time.ToString("d MMM HH:mm",English);
    }
    internal void DrawScores(){
        if(filtering || loading)return;
        var data=boardChoice==0?localBoard:profile.cache;
        bool recent=boardChoice==2;
        int n=NewCount();
        for(int i=0;i<3;i++){
            var b=Btn(new[]{"Local","Friends","Recent"}[i]);
            b.Background=ColorBrush(i==boardChoice?"443A33":"25253D");
            b.Foreground=ColorBrush(i==boardChoice?"FFDA76":"D4D3E5");
            b.BorderBrush=ColorBrush(i==boardChoice?"CC9844":"42435F");
        }
        Btn("Recent").Content=n==0?"Recent":"Recent   +"+n;
        Btn("Recent").ToolTip="Latest 30 results across all devices. The counter shows unread scores from friends.";
        Btn("Share").Content=recent && n>0?"Mark new scores as read    ✓":
            !On(online)?"Share high scores with friends   →":"Manage my league   →";
        bool hasEarlier=!recent && data!=null && data.records.Any(s=>s.device=="legacy");
        if(!hasEarlier)earlier=false;
        VisiblePart("Earlier",hasEarlier);
        Btn("Earlier").Content=earlier?"Back to scores":"Earlier scores";
        L("ScoreHeading").Text=earlier?"Earlier Scores":"High Scores";
        Canvas.SetLeft(Btn("Earlier"),earlier?339:201);
        VisiblePart("Device",!recent&&!earlier);
        VisiblePart("BoardHint",!hasEarlier);
        L("BoardHint").Width=recent?270:135;
        L("BoardHint").Text=boardChoice==0?"On this PC":remoteNote??(data==null?"":data.title);
        L("BoardHint").ToolTip=boardChoice==0||data==null?null:data.title+"   ·   "+Stamp(data.updated);
        var list=Find<StackPanel>("Rows");list.Children.Clear();
        VisiblePart("Filters",!recent);VisiblePart("RecentTitle",recent);
        if(data==null){Empty("League unavailable","Try refreshing or check your connection.");return;}
        ScoreRow[] items;
        if(recent) {
            items=data.recent;
            L("RecentTitle").Text=n==0?"LAST 30 RESULTS":"NEW FROM FRIENDS   •   "+n+" OF THE LAST 30";
        }else{
            filtering=true;
            string previous=stage.SelectedItem as string;
            string control=earlier?"legacy":ScoreData.Devices[device.SelectedIndex];
            var group=data.records.Where(s=>s.device==control).ToArray();
            if(!picked && group.Length>0) {
                var first=data.recent.FirstOrDefault(s=>s.device==control)??group.OrderByDescending(s=>s.seq).First();
                mode.SelectedIndex=Array.IndexOf(ScoreData.Modes,first.mode);
                players.SelectedIndex=first.players-1;rules.SelectedIndex=first.continues==0?0:1;
            }
            var candidates=group.Where(s=>s.mode==ScoreData.Modes[mode.SelectedIndex] &&
               s.players==players.SelectedIndex+1 && (s.continues>0)==(rules.SelectedIndex==1)).ToArray();
            var options=new[]{"Full game"}.Concat(candidates.Select(s=>s.stage).Where(s=>s!="").Distinct().OrderBy(x=>x)).ToArray();
            if(!stage.Items.Cast<string>().SequenceEqual(options))stage.ItemsSource=options;
            stage.SelectedIndex=Array.IndexOf(options,previous)>0?Array.IndexOf(options,previous):
                (!picked && candidates.Length>0 && !candidates.Any(s=>s.stage=="") && options.Length>1?1:0);
            string selected=stage.SelectedIndex==0?"":(string)stage.SelectedItem;
            items=candidates.Where(s=>s.stage==selected).OrderByDescending(s=>s.points).ThenBy(s=>s.seq).Take(100).ToArray();
            filtering=false;
        }
        if(items.Length==0){
            if(!recent && !earlier && !data.records.Any(s=>s.device==ScoreData.Devices[device.SelectedIndex]))
                Empty("No "+DeviceNames[device.SelectedIndex].ToLowerInvariant()+" scores yet",
                    hasEarlier?"Your previous results are under Earlier scores.":"Finish a game with these controls to see your score here.");
            else if(data.records.Length==0)Empty(boardChoice==0?"No local scores yet":"No league scores yet",
                boardChoice==0?"Finish a game to see your scores here.":"Turn on sharing in Private League and play a game.");
            else Empty(recent?"No completed games":"No scores in this category",recent?"See Friends for individual stage scores.":"Try a different control type, mode or stage.");
            return;
        }
        int rank=0,last=-1;
        for(int i=0;i<items.Length;i++){
            var s=items[i];if(last!=s.points)rank=i+1;last=s.points;
            bool mine=boardChoice!=0 && s.name==data.name;
            bool fresh=boardChoice!=0 && !mine && seen>=0 && s.seq>seen;
            Row(list,s,recent?0:rank,mine,fresh);
        }
    }
    void Empty(string title,string hint) {
        var list=Find<StackPanel>("Rows");
        var icon=Text("\uE734",30,"ABAACE",false);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
        icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Margin=new Thickness(0,39,0,9);
        list.Children.Add(icon);
        var main=Text(title,18,"F7F6FF",true);main.HorizontalAlignment=HorizontalAlignment.Center;list.Children.Add(main);
        var sub=Text(hint,14,"BCBBD0",false);sub.TextWrapping=TextWrapping.Wrap;sub.TextAlignment=TextAlignment.Center;
        sub.Margin=new Thickness(36,5,36,0);list.Children.Add(sub);
    }
    static TextBlock Text(string text,double size,string color,bool bold){
        return new TextBlock{Text=text,FontSize=size,Foreground=ColorBrush(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static void Add(Grid grid,UIElement child,int col){Grid.SetColumn(child,col);grid.Children.Add(child);}
    static void Row(Panel list, ScoreRow s,int rank,bool mine,bool fresh){
        bool first=rank==1;
        string tone=first?"FFCF66":mine?"72E9D1":"F0F1FF";
        var line=new Border {Background=ColorBrush(first?"382F32":mine?"183337":"21223A"),
            CornerRadius=new CornerRadius(7),Padding=new Thickness(10,0,12,0),Height=50,Margin=new Thickness(0,0,4,5)};
        var g=new Grid();line.Child=g;list.Children.Add(line);
        foreach(double w in new double[]{42,0,45,106})g.ColumnDefinitions.Add(new ColumnDefinition{Width=w>0?new GridLength(w):new GridLength(1,GridUnitType.Star)});
        var place=Text(rank==0?"\uE823":rank.ToString("00"),15,first?"FFCF66":"ADB1D2",true);
        if(rank==0)place.FontFamily=new FontFamily("Segoe MDL2 Assets");
        Add(g,place,0);
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Add(g,info,1);
        info.Children.Add(Text(s.name,16,tone,true));
        string prefix=s.device=="legacy"?"":DeviceNames[Array.IndexOf(ScoreData.Devices,s.device)]+" · ";
        string small=rank==0?prefix+Names[Array.IndexOf(ScoreData.Modes,s.mode)]+" · "+(s.players==1?"Solo":"Duo")+(s.continues>0?" · Cont.":""):Stamp(s.received);
        info.Children.Add(Text(small,12,"BDBFD9",false));
        Add(g,Text(fresh?"NEW":mine?"YOU":"",12,fresh?"FFA666":"72E9D1",true),2);
        var score=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Add(g,score,3);
        var pts=Text(s.points.ToString("N0",English),19,tone,true);pts.TextAlignment=TextAlignment.Right;score.Children.Add(pts);
        if(rank==0){var date=Text(Stamp(s.received),12,"BDBFD9",false);date.TextAlignment=TextAlignment.Right;score.Children.Add(date);}
        line.ToolTip=s.name+"   /   "+s.points.ToString("N0",English)+" points   /   "+Stamp(s.received);
    }
}
