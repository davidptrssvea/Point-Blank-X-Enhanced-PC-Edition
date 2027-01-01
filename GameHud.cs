using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class FocusRing : RawImage {
    public override bool Raycast(Vector2 point,Camera camera){return false;}
}

// Keep the exact screen positions computed by Player.Update, including the
// hidden sight and both independently assigned devices.
public sealed class TileFocus : MonoBehaviour {
    static readonly Vector2[] aim=new Vector2[2];
    static readonly int[] frames={-1,-1};
    static readonly Button[] hit=new Button[2];
    static readonly List<RaycastResult> hits=new List<RaycastResult>();
    static int scanned=-1;
    static Texture2D ring;
    static LevelThumbnailController chosen;
    LevelThumbnailController tile;
    RectTransform rect;
    FocusRing outline;
    bool focus;
    public static void Aim(Player p,Vector2 point){
        if(p.isInDemo || !p.isPlayerActive())return;
        int n=p.getName()=="P1"?0:1;
        aim[n]=point;frames[n]=Time.frameCount;
    }
    public static void Register(LevelThumbnailController item) {
        if(!item || !item.btn || item.GetComponent<TileFocus>())return;
        var f=item.gameObject.AddComponent<TileFocus>();
        f.tile=item;
        f.rect=item.btn.transform as RectTransform;
        if(!ring)ring=MakeRing();
        var layer=new GameObject("Aim highlight",typeof(RectTransform),typeof(CanvasRenderer));
        layer.layer=item.btn.gameObject.layer;
        var rt=(RectTransform)layer.transform;
        rt.SetParent(f.rect,false);
        bool fire=item.insaneImage && item.insaneImage.activeSelf;
        rt.anchorMin=fire?new Vector2(-.062f,-.105f):new Vector2(-.024f,-.04f);
        rt.anchorMax=Vector2.one-rt.anchorMin;
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        f.outline=layer.AddComponent<FocusRing>();
        f.outline.texture=ring;
        f.outline.enabled=false;
        chosen=null;
    }
    public static void Select(LevelThumbnailController selected){chosen=selected;}
    static void FindTargets() {
        if(scanned==Time.frameCount)return;
        scanned=Time.frameCount;
        var events=EventSystem.current;
        for(int i=0;i<2;++i){
            hit[i]=null;
            if(frames[i]!=scanned || !events)continue;
            var data=new PointerEventData(events);
            data.position=aim[i];
            events.RaycastAll(data,hits);
            foreach(var r in hits){
                if(!r.gameObject)continue;
                var b=r.gameObject.GetComponent<Button>();
                if(b){if(b.IsInteractable() && b.isActiveAndEnabled)hit[i]=b;break;}
            }
            hits.Clear();
        }
    }
    void LateUpdate(){
        if(!outline)return;
        if(!tile || !rect || chosen){outline.enabled=focus=false;return;}
        FindTargets();
        bool now=(tile.btn==hit[0] || tile.btn==hit[1]) && tile.btn && tile.btn.IsInteractable();
        if(tile.frame && tile.btn && tile.btn.IsInteractable()){
            Color shade=now?new Color(1f,.91f,.025f):new Color(.47f,.49f,.78f);
            if(tile.frame.color!=shade)tile.frame.color=shade;
        }
#if PROBE
        if(now!=focus){
            Debug.Log("[PBX] Hover "+(now?"on ":"off ")+tile.name+" P1="+(tile.btn==hit[0])+" P2="+(tile.btn==hit[1]));
            if(now)Application.CaptureScreenshot("hover-"+Time.frameCount+".png");
        }
#endif
        if(now!=focus)outline.enabled=focus=now;
    }
    static Texture2D MakeRing(){
        const int w=424,h=264;
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
        t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
        var colors=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float dx=Mathf.Max(0,Mathf.Abs(x+.5f-w/2)-189),dy=Mathf.Max(0,Mathf.Abs(y+.5f-h/2)-109);
            float d=Mathf.Sqrt(dx*dx+dy*dy);
            if(d<6 || d>22)continue;
            Color c=d<8 || d>19?new Color(.14f,.07f,.01f,.9f):d<11?new Color(1f,1f,.74f):new Color(1f,.91f,.025f);
            c.a*=Mathf.Min(1f,Mathf.Min(d-6,22-d));
            colors[y*w+x]=c;
        }
        t.SetPixels32(colors);t.Apply(false,true);return t;
    }
}

// The launcher writes a small, temporary score table. No network or player keys
// enter Unity. A final total remains visible even if the table is unavailable.
public sealed class PostGame : MonoBehaviour {
    sealed class Entry {
        public string id,mode,device,score,scope="LOCAL",name,rank="";
        public string initials,owners="";
        public int localRank=-1;
        public readonly List<string[]> rows=new List<string[]>();
        public string DisplayName {get{return scope=="LOCAL" && initials!=null?initials:name;}}
    }
    static readonly Entry[] results=new Entry[2];
    static readonly string file=BoardPath();
    static string BoardPath(){
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-pbx-board");
        if(i<0 || i+1>=args.Length || args[i+1].Length!=32)return null;
        foreach(char c in args[i+1])if("0123456789abcdef".IndexOf(c)<0)return null;
        return Path.Combine(Path.GetTempPath(),"pbx-"+args[i+1]);
    }
    static string Number(int n){return n.ToString("N0",CultureInfo.InvariantCulture);}
    public static void ResetScores(){results[0]=results[1]=null;}
    public static void Record(int slot,string id,string mode,string device,int points,bool pair,bool continued){
        results[slot]=new Entry{id=id,name="P"+(slot+1),score=Number(points),
            mode=mode+"   /   "+(pair?"DUO":"SOLO")+"   /   "+(continued?"WITH CONTINUES":"NO CONTINUES"),
            device=(device=="lightgun"?"LIGHT GUN":device.ToUpperInvariant())};
        if(file==null)return;
        try{
            File.WriteAllText(file+".request",(results[0]==null?"":results[0].id)+"|"+(results[1]==null?"":results[1].id));
        }catch(IOException){}
    }
    string next;
    float start,lastRead;
    bool released,leaving;
    const float Duration=10f;
    static readonly Color gold=new Color(1f,.81f,.32f),muted=new Color(.73f,.75f,.86f),
        mint=new Color(.4f,.91f,.8f),white=new Color(.98f,.98f,1f);
    public static void AfterGame(string scene){
        if(results[0]==null && results[1]==null){Application.LoadLevel(scene);return;}
        try{
            var board=new GameObject("PBX high scores").AddComponent<PostGame>();
            board.next=scene;board.start=Time.realtimeSinceStartup;
            board.Read();board.CheckRanks();
        }catch(Exception){ResetScores();Application.LoadLevel(scene);}
    }
    string previous;
    void Read(){
        lastRead=Time.realtimeSinceStartup;
        if(file==null)return;
        try{
            var output=new FileInfo(file+".scores");
            if(!output.Exists || output.Length>12000)return;
            string content=File.ReadAllText(output.FullName);
            if(content==previous)return;
            previous=content;
            foreach(string line in content.Split('\n')){
                var cells=line.TrimEnd('\r').Split('\t');
                int end=cells.Length-2,localRank;
                if(end<4 || (end-4)%3!=0 || end>19 || cells[end+1].Length!=(end-4)/3 ||
                    !Int32.TryParse(cells[end],out localRank) || localRank<0)continue;
                foreach(Entry e in results){
                    if(e==null || e.id!=cells[0])continue;
                    e.scope=cells[1];e.name=cells[2];e.rank=cells[3];e.rows.Clear();
                    e.localRank=localRank;e.owners=cells[end+1];
                    for(int i=4;i<end;i+=3)e.rows.Add(new[]{cells[i],cells[i+1],cells[i+2]});
#if PROBE
                    Debug.Log("[PBX] High scores read "+e.scope+" rows="+e.rows.Count);
#endif
                }
            }
        }catch(Exception){}
    }
#if PROBE
    bool captured;
#endif
    void Update(){
        if(leaving)return;
        if(Time.realtimeSinceStartup-lastRead>.6f)Read();
        if(checking){CheckRanks();return;}
        float age=Time.realtimeSinceStartup-start;
        if(entering<2){UpdateInitials(age);return;}
        bool press=Input.GetKey(KeyCode.Alpha1)||Input.GetKey(KeyCode.Alpha2)||Input.GetKey(KeyCode.Return)||
            Input.GetKey(KeyCode.Space)||Input.GetMouseButton(0);
        press|=PbxDesktop.ContinueBoard();
        if(!press)released=true;
#if PROBE
        if(!captured && age>1.5f){captured=true;Application.CaptureScreenshot("high-scores.png");}
        if(age>2.5f && Array.IndexOf(Environment.GetCommandLineArgs(),"-pbx-skip-board")>=0)press=true;
#endif
        if(age>=Duration || (age>.65f && released && press)){
            leaving=true;ResetScores();
#if PROBE
            Debug.Log("[PBX] High scores closed after "+age);
#endif
            Application.LoadLevel(next);
        }
        if(press)released=false;
    }
    // Each player uses their own sight. The trigger must be released between
    // choices, including the transitions between players and the final board.
    const string Letters="ABCDEFGHIJKLMNOPQRSTUVWXYZ\u00C5\u00C4\u00D6";
    const int Delete=29,Skip=30,Save=31;
    const float IdleLimit=25f;
    bool checking=true,saveFailed;
    int entering=-1,hover=-1;
    float activity;
    string typed="";
    Vector2 sight;
    void CheckRanks(){
        if(file!=null && Time.realtimeSinceStartup-start<2f)
            foreach(Entry e in results)if(e!=null && e.localRank<0)return;
        checking=false;NextPlayer();
    }
    void NextPlayer(){
        start=activity=Time.realtimeSinceStartup;
        released=saveFailed=false;typed="";hover=-1;sight=new Vector2(-100,-100);
        while(++entering<2){
            Entry e=results[entering];
            if(e!=null && e.localRank>=1 && e.localRank<=5)break;
        }
#if PROBE
        PbxProbe.Initials(entering);
        Debug.Log(entering<2?"[PBX] Initials P"+(entering+1):"[PBX] High scores visible");
#endif
    }
    void SaveName(){
        if(typed.Length==0)return;
        Entry e=results[entering];
        string tmp=null;
        try{
            // The ID comes from ScoreEvents.Save, never from the temporary table.
            const string dir="Save/Initials";
            Directory.CreateDirectory(dir);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            string path=Path.Combine(dir,e.id.Substring(0,32)+".txt");
            tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,typed);
            File.Move(tmp,path);
        }catch(Exception){
            try{if(tmp!=null)File.Delete(tmp);}catch(Exception){}
            saveFailed=true;return;
        }
        e.initials=typed;
        NextPlayer();
    }
    static Rect KeyRect(int key){
        if(key==Skip)return new Rect(95,544,314,78);
        if(key==Save)return new Rect(871,544,314,78);
        return new Rect(95+110*(key%10),257+91*(key/10),100,81);
    }
    void UpdateInitials(float age){
        if(Time.realtimeSinceStartup-activity>=IdleLimit){NextPlayer();return;}
        PbxDesktop.Tick();
        Vector2 p;
        if(entering==0)p=PbxDesktop.Pointer();
        else {p=PbxDesktop.PlayerTwo();p.x*=Screen.width;p.y*=Screen.height;}
        float k=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        sight=new Vector2(640+(p.x-Screen.width*.5f)/k,360-(p.y-Screen.height*.5f)/k);
        hover=-1;
        for(int i=0;i<=Save;i++)if(KeyRect(i).Contains(sight)){hover=i;break;}
        bool fire=entering==0?PbxDesktop.FireOne(0):PbxDesktop.FireTwo(KeyCode.Space);
        bool confirm=PbxDesktop.StartButton(entering==0?KeyCode.Alpha1:KeyCode.Alpha2) ||
            Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
        bool select=(fire || confirm) && released;
        released=!fire && !confirm;
        int choice=select?(confirm?Save:hover):-1;
        if(!select && released){
            if(Input.GetKeyDown(KeyCode.Backspace))choice=Delete;
            else {
                string input=Input.inputString;
                if(!String.IsNullOrEmpty(input) && input.Length==1)choice=Letters.IndexOf(Char.ToUpperInvariant(input[0]));
            }
        }
        if(choice<0)return;
#if PROBE
        Debug.Log("[PBX] Key P"+(entering+1)+" index="+choice+" count="+typed.Length+" age="+age+" shot="+fire);
#endif
        if(choice==Skip){NextPlayer();return;}
        if(choice<Delete?typed.Length==3:typed.Length==0)return;
        activity=Time.realtimeSinceStartup;saveFailed=false;
        if(choice==Save)SaveName();
        else if(choice==Delete)typed=typed.Substring(0,typed.Length-1);
        else typed+=Letters[choice];
    }

    static readonly Color tileColor=new Color(.14f,.15f,.25f),edge=new Color(.27f,.29f,.42f),ink=new Color(.055f,.06f,.11f);
    void DrawInitials(){
        Entry e=results[entering];
        Color accent=entering==0?gold:mint;
        const TextAnchor center=TextAnchor.MiddleCenter;
        Fill(95,35,162,43,accent);
        Text(95,35,162,43,"PLAYER "+(entering+1),21,ink,center,true);
        Text(274,35,200,43,e.device,18,muted,TextAnchor.MiddleLeft,true);
        Text(430,35,420,43,"LOCAL HIGH SCORE     #"+e.localRank,22,accent,center,true);
        Text(852,31,333,51,e.score+"  PTS",29,white,TextAnchor.MiddleRight,true);
        Fill(95,93,1090,2,edge);
        Text(85,104,1110,60,"SHOOT YOUR INITIALS",42,white,center,true);
        for(int i=0;i<3;i++){
            int x=506+i*92;
            bool filled=i<typed.Length,active=i==typed.Length;
            Fill(x,172,84,66,active?tileColor:ink);
            Fill(x,233,84,5,active||filled?accent:edge);
            if(filled)Text(x,170,84,63,typed[i].ToString(),45,accent,center,true);
        }
        for(int i=0;i<=Save;i++){
            Rect r=KeyRect(i);
            bool enabled=i==Skip || (i<Delete?typed.Length<3:typed.Length>0);
            bool hot=i==hover && enabled;
            bool primary=i==Save && enabled;
            Color border=hot?white:primary?accent:enabled?edge:tileColor;
            Fill(r.x,r.y,r.width,r.height,border);
            float b=hot?4:2;
            Fill(r.x+b,r.y+b,r.width-2*b,r.height-2*b,hot||primary?accent:enabled?tileColor:ink);
            string label=i==Skip?"SKIP":i==Save?"SAVE":i==Delete?"DEL":Letters[i].ToString();
            Text(r.x,r.y,r.width,r.height,label,i<Delete?36:i==Delete?24:28,hot||primary?ink:enabled?white:edge,center,true);
        }
        float left=Mathf.Clamp01(1f-(Time.realtimeSinceStartup-activity)/IdleLimit);
        Text(409,544,462,78,"Skipping in "+Mathf.CeilToInt(IdleLimit*left)+"s",20,muted,center,false);
        Fill(447,603,386,4,edge);Fill(447,603,386*left,4,accent);
        Text(80,637,1120,47,saveFailed?"Could not save initials. Retry or shoot SKIP. Your score is safe.":
            "Choose 1 to 3 letters, then shoot SAVE or press Start.",21,saveFailed?gold:white,center,false);
        if(PbxDesktop.ShowReticle(true)){
            float x=sight.x,y=sight.y;
            // Open corners leave the letter visible even with the gun dead centre.
            for(int j=1;j>=0;j--){
                Color c=j==1?Color.black:Color.white;
                for(int u=-1;u<=1;u+=2)for(int v=-1;v<=1;v+=2){
                    Fill(x+u*21-6-j,y+v*26-1-j,12+2*j,2+2*j,c);
                    Fill(x+u*26-1-j,y+v*21-6-j,2+2*j,12+2*j,c);
                }
                Fill(x-1-j,y-1-j,2+2*j,2+2*j,c);
            }
        }
    }

    GUIStyle textStyle;
    void Text(float x,float y,float w,float h,string s,int size,Color c,TextAnchor anchor,bool bold){
        textStyle.fontSize=size;textStyle.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        textStyle.alignment=anchor;textStyle.normal.textColor=c;
        GUI.Label(new Rect(x,y,w,h),s,textStyle);
    }
    static void Fill(float x,float y,float w,float h,Color c){
        GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
    }
    void Card(int slot,float x,float w){
        Entry e=results[slot];Color accent=slot==0?gold:mint;
        float y=135f;
        Fill(x,y,w,440,new Color(.105f,.11f,.2f));
        Fill(x,y,w,4,accent);
        Text(x+23,y+11,w-182,35,e.scope,19,accent,TextAnchor.MiddleLeft,true);
        Text(x+w-176,y+11,152,35,e.device,18,white,TextAnchor.MiddleRight,true);
        Text(x+23,y+44,w-46,26,e.mode,16,muted,TextAnchor.MiddleLeft,true);
        int count=Math.Max(1,e.rows.Count);
        for(int i=0;i<count;i++){
            var row=e.rows.Count>0?e.rows[i]:new[]{"",e.name,e.score};
            int owner=i<e.owners.Length?e.owners[i]-'1':slot;
            string label=row[1];
            if(e.scope=="LOCAL" && owner>=0 && owner<2 && results[owner]!=null && results[owner].initials!=null)
                label=results[owner].initials;
            bool own=e.scope=="LOCAL"?owner==slot:row[1]==e.name && row[2]==e.score;
            float top=y+81+49*i;
            Fill(x+16,top,w-32,44,own?new Color(.23f,.2f,.17f):new Color(.145f,.15f,.25f));
            if(own)Fill(x+16,top,4,44,accent);
            Text(x+28,top,52,44,row[0]==""?"":"#"+row[0],19,own?accent:muted,TextAnchor.MiddleLeft,true);
            Text(x+84,top,w-265,44,label,label.Length>16?17:21,own?accent:white,TextAnchor.MiddleLeft,true);
            Text(x+w-174,top,144,44,row[2],row[2].Length>10?19:23,own?accent:white,TextAnchor.MiddleRight,true);
        }
        Fill(x+20,y+336,w-40,1,new Color(.28f,.29f,.42f));
        Text(x+24,y+350,w-206,27,"P"+(slot+1)+"   /   THIS RUN"+(e.rank.Length>0?"     #"+e.rank:""),17,accent,TextAnchor.MiddleLeft,true);
        Text(x+24,y+378,w-225,45,e.DisplayName,e.DisplayName.Length>16?18:24,white,TextAnchor.MiddleLeft,true);
        Text(x+w-246,y+351,220,72,e.score,e.score.Length>9?28:39,accent,TextAnchor.MiddleRight,true);
    }
    void OnGUI(){
        if(leaving || Event.current.type!=EventType.Repaint)return;
        if(textStyle==null){textStyle=new GUIStyle(GUI.skin.label);textStyle.richText=false;textStyle.wordWrap=false;
            textStyle.clipping=TextClipping.Clip;textStyle.padding=new RectOffset(0,0,0,0);}
        int depth=GUI.depth;var matrix=GUI.matrix;var color=GUI.color;
        try{
            GUI.depth=-9500;GUI.matrix=Matrix4x4.identity;
            Fill(0,0,Screen.width,Screen.height,new Color(.044f,.05f,.094f));
            float k=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*k)*.5f,(Screen.height-720*k)*.5f,0),Quaternion.identity,new Vector3(k,k,1));
            if(checking){Text(60,320,1160,80,"Checking local scores...",32,white,TextAnchor.MiddleCenter,true);return;}
            if(entering<2){DrawInitials();return;}
            Text(60,22,1160,32,"POINT BLANK X     /     GAME OVER",17,gold,TextAnchor.MiddleCenter,true);
            Text(60,49,1160,72,"HIGH SCORES",53,white,TextAnchor.MiddleCenter,true);
            if(results[0]!=null && results[1]!=null){Card(0,54,574);Card(1,652,574);}
            else Card(results[0]==null?1:0,218,844);
            float left=Mathf.Clamp01(1f-(Time.realtimeSinceStartup-start)/Duration);
            Text(80,595,1120,47,"Press Start or shoot to continue     ·     "+Mathf.CeilToInt(Duration*left)+"s",23,white,TextAnchor.MiddleCenter,true);
            Fill(340,653,600,5,new Color(.18f,.18f,.29f));Fill(340,653,600*left,5,gold);
        }finally{GUI.matrix=matrix;GUI.color=color;GUI.depth=depth;}
    }
}
