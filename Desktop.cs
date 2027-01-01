using System;
using UnityEngine;
using UnityEngine.UI;
#if PROBE
using AxisSource = PbxProbe;
#else
using AxisSource = UnityEngine.Input;
#endif

public static class PbxDesktop {
    public static void Register(LevelThumbnailController tile){TileFocus.Register(tile);}
    public static void Aim(Player player,Vector2 point){TileFocus.Aim(player,point);}
    public static void AfterGame(string scene){PostGame.AfterGame(scene);}
    internal static bool ContinueBoard(){
        Tick();
        bool pressed=false;
#if !PROBE
        if(raw)pressed=RawPair.state.Trigger(0) | RawPair.state.Trigger(1);
        for(int i=0;i<2;i++)if(UsesPad(i))pressed|=Gamepads.cursor[i].start || Gamepads.cursor[i].fire;
#endif
        return pressed;
    }
    public static void MarkSelected(LevelThumbnailController tile) {
        if (!tile || !tile.frame) return;
        TileFocus.Select(tile);
        // Insane thumbnails initially hide this border underneath their fire.
        if (!tile.frame.gameObject.activeSelf) tile.frame.gameObject.SetActive(true);
        tile.frame.color = new Color(1f, .66f, .035f, 1f);
#if PROBE
        observed = tile;
        observedFrame = Time.frameCount;
        changedFrames = 0;
        Debug.Log("[PBX] Steady selection started, insane="+tile.levelData.isInsane);
#endif
    }
#if PROBE
    public static void PrepareTile(LevelData level) {
        if (PbxProbe.insaneTest) level.isInsane=true;
    }
    static LevelThumbnailController observed;
    static int observedFrame, changedFrames;
    static void CheckSelection() {
        if (!observed || !observed.frame) return;
        int elapsed=Time.frameCount-observedFrame;
        if (elapsed < 1 || elapsed > fps) return;
        Image thumbnail=observed.btn ? observed.btn.GetComponent<Image>() : null;
        Image stamp=observed.insaneImage ? observed.insaneImage.GetComponent<Image>() : null;
        if (!observed.frame.gameObject.activeInHierarchy || observed.frame.color!=new Color(1f,.66f,.035f,1f) ||
            (thumbnail && thumbnail.color==Color.black) || (stamp && stamp.color==Color.black)) changedFrames++;
        if (observed.insaneFire && observed.insaneFire.activeInHierarchy)
            foreach (Renderer fire in observed.insaneFire.GetComponentsInChildren<Renderer>())
                if (observed.blackFireMat && fire.sharedMaterial == observed.blackFireMat) changedFrames++;
        if (elapsed==3 || elapsed==fps/2 || elapsed==fps*9/10)
            Application.CaptureScreenshot("selected-"+fps+"-"+elapsed+".png");
        if (elapsed%10==0) Debug.Log("[PBX] Selection frames="+elapsed+" changes="+changedFrames);
    }
#endif
    static bool latency, raw, borderless, showAim = true;
    internal static readonly string[] control={"mouse","keyboard"};
    static bool UsesPad(int n) {return control[n]=="gamepad";}
    static bool PointerDevice(int n) {return control[n]=="mouse"||control[n]=="lightgun";}
    static bool padCredit;
    static PbxOverlay overlay;
    static int fps, width, height, nextCheck, lastFrame = -1;
    static int lastAxisFrame = -1;
    static Vector2 axes = new Vector2(.65f,.5f);

    // Let the game's own configuration select the cost of starting and continuing.
    // Keep the operator's stored setting intact between sessions.
    public static bool FreePlay(bool cabinet) {
        string[] args=Environment.GetCommandLineArgs();
        bool enabled=Array.IndexOf(args,"-pbx-freeplay")>=0 ||
            (Array.IndexOf(args,"-pbx-credits")<0 && cabinet);
        Debug.Log("[Desktop] Free Play="+enabled);
        return enabled;
    }

    public static void Init() {
        string[] args = Environment.GetCommandLineArgs();
        latency = Array.IndexOf(args, "-pbx-lowlatency") >= 0;
        borderless = Array.IndexOf(args, "-pbx-borderless") >= 0;
        if(borderless)RawPair.Borderless();
        bool twoPointers=Array.IndexOf(args, "-pbx-raw") >= 0;
        for(int i=0;i<2;i++){
            string key="-pbx-input"+(i+1);
            int j=Array.IndexOf(args,key);
            string s=j>=0 && j+1<args.Length ? args[j+1] : "";
            control[i]=s=="gamepad"||s=="mouse"||s=="lightgun"?s:
                twoPointers?"legacy":i==0?"mouse":"keyboard";
        }
        raw=twoPointers || (PointerDevice(0)&&PointerDevice(1));
        Debug.Log("[Desktop] P1="+control[0]+" P2="+control[1]);
#if PROBE
        if (Array.IndexOf(args, "-pbx-window-test") >= 0) RawPair.TestWindow();
#endif
        if (!overlay) {
            GameObject layer = new GameObject("PC controls");
            UnityEngine.Object.DontDestroyOnLoad(layer);
            overlay = layer.AddComponent<PbxOverlay>();
        }
        overlay.frame = Array.IndexOf(args, "-pbx-border") >= 0;
        overlay.enabled = raw || overlay.frame;
        fps = Array.IndexOf(args, "-pbx120") >= 0 ? 120 : 60;
        showAim = Array.IndexOf(args, "-pbx-hideaim") < 0;
        QualitySettings.vSyncCount = 0;
        if (latency) QualitySettings.maxQueuedFrames = 1;
        Application.targetFrameRate = fps;
        Debug.Log("[Desktop] target=" + fps + " vSync=" + QualitySettings.vSyncCount +
                  " queued=" + QualitySettings.maxQueuedFrames + " latency=" + latency +
                  " raw=" + raw + " border=" + overlay.frame);
        Layout();
    }

    public static void AfterScene(SceneManager owner) {
        // The game groups loose roots under the outgoing scene, even persistent objects.
        if (overlay) overlay.transform.SetParent(owner.transform, false);
        if(borderless)RawPair.Borderless();
        Layout();
        nextCheck = Time.frameCount + 3;
    }

    public static void Layout() {
        width = Screen.width;
        height = Screen.height;
        nextCheck = Time.frameCount + 240;
        if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        foreach (CanvasScaler s in UnityEngine.Object.FindObjectsOfType<CanvasScaler>()) {
            Canvas c = s.GetComponent<Canvas>();
            if (!c || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            Vector2 size = s.referenceResolution;
            if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                Mathf.Abs(size.x / size.y - 16f / 9f) < .01f) {
                s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                // Menu backgrounds and shutters are fixed-size artwork, unlike the controls.
                foreach (string part in new string[] { "BG", "UpperDoor", "BottomDoor", "Door Container/UpperDoor", "Door Container/BottomDoor" }) {
                    RectTransform panel = s.transform.FindChild(part) as RectTransform;
                    if (!panel || Mathf.Abs(panel.rect.width - 2040f) > 1 || panel.rect.height < 950) continue;
                    float k = Mathf.Max(1f, UiWidth() / 2020f);
                    Vector3 scale = panel.localScale;
                    scale.x = k;
                    if (part == "BG") {
                        if (!s.transform.parent || s.transform.parent.name != "LevelSelectionScene") continue;
                        scale.y = k;
                    }
                    panel.localScale = scale;
                }
            }
        }
    }

    public static void Tick() {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
#if PROBE
        CheckSelection();
#endif
        padCredit=false;
        if(UsesPad(0)||UsesPad(1)){
            float aspect=Screen.width/(float)Screen.height;
#if !PROBE
            bool focused=Gamepads.Focused();
#endif
            for(int i=0;i<2;i++)if(UsesPad(i)){
                var stick=Gamepads.cursor[i];
                PadSample sample=new PadSample();
#if PROBE
                Vector3 goal=PbxProbe.get_mousePosition();
                sample.lx=(short)Mathf.Clamp((goal.x/Screen.width-stick.x)*850000,-32767,32767);
                sample.ly=(short)Mathf.Clamp((goal.y/Screen.height-stick.y)*850000,-32767,32767);
                if(i==0 && PbxProbe.GetKeyDown(KeyCode.Alpha0))sample.buttons|=0x4000;
                if(PbxProbe.GetKey(i==0?KeyCode.Alpha1:KeyCode.Alpha2))sample.buttons|=0x10;
                if(i==0?PbxProbe.GetMouseButton(0):PbxProbe.GetKey(KeyCode.Space))sample.rightTrigger=255;
                bool active=true;
#else
                bool active=focused && Gamepads.Poll(i,lastFrame,out sample);
#endif
                stick.Update(active,sample,Time.unscaledDeltaTime,aspect);
                padCredit|=stick.credit;
                if(stick.exit)Application.Quit();
            }
        }
        if (Input.GetKeyDown(KeyCode.F3)) showAim = !showAim;
        if (Input.GetKeyDown(KeyCode.F4) && overlay) overlay.frame = !overlay.frame;
        if (raw) {
#if PROBE
            // Same pairing and trigger state as the interactive build, with two synthetic devices.
            Vector3 a = PbxProbe.get_mousePosition();
            RawPair.state.Input(new IntPtr(11), PbxProbe.GetMouseButton(0) || lastFrame < 5 ? 1 : 2,
                true, a.x / Screen.width, a.y / Screen.height);
            Vector3 b=PbxProbe.Naming?a:new Vector3(Screen.width*(.22f+.08f*((lastFrame/13)%8)),Screen.height*(.24f+.12f*((lastFrame/91)%5)),0);
            RawPair.state.Input(new IntPtr(22), PbxProbe.GetKey(KeyCode.Space) || lastFrame < 5 ? 1 : 2,
                true, b.x/Screen.width,b.y/Screen.height);
#else
            RawPair.Poll();
#endif
            if (Input.GetKeyDown(KeyCode.F6)) RawPair.state.Reset();
        }
        if (overlay) {
            overlay.next = raw ? (RawPair.state.device[0] == IntPtr.Zero ? 1 : RawPair.state.device[1] == IntPtr.Zero ? 2 : 0) : 0;
            overlay.enabled = overlay.frame || overlay.next != 0;
        }
        if (width != Screen.width || height != Screen.height || lastFrame >= nextCheck) Layout();
    }

    public static bool Credit(KeyCode key) {
        Tick();
#if PROBE
        if(UsesPad(0))return padCredit;
#endif
        return padCredit || AxisSource.GetKeyDown(key);
    }
    public static bool StartButton(KeyCode key) {
        Tick();
        int n=key==KeyCode.Alpha1 ? 0 : 1;
#if PROBE
        if(UsesPad(n))return Gamepads.cursor[n].start;
#endif
        return (UsesPad(n)&&Gamepads.cursor[n].start)||AxisSource.GetKey(key);
    }
    public static bool ShowReticle(bool active) { return active && showAim; }
    public static float UiWidth() { return Mathf.Max(1920f, Screen.width * 1080f / Screen.height); }
    public static float UiHeight() { return Mathf.Max(1080f, Screen.height * 1920f / Screen.width); }

    public static Vector3 Pointer() {
        if(UsesPad(0)){
            var pad=Gamepads.cursor[0];return new Vector3(pad.x*Screen.width,pad.y*Screen.height,0);
        }
        if (raw) return new Vector3(RawPair.state.x[0] * Screen.width, RawPair.state.y[0] * Screen.height, 0);
#if PROBE
        return PbxProbe.get_mousePosition();
#else
        return Input.mousePosition;
#endif
    }

    public static bool FireOne(int button) {
        if(UsesPad(0))return Gamepads.cursor[0].fire;
        if (raw) return RawPair.state.Trigger(0);
#if PROBE
        return PbxProbe.GetMouseButton(button);
#else
        return Input.GetMouseButton(button) || Input.GetMouseButtonDown(button);
#endif
    }
    public static bool FireTwo(KeyCode button) {
        if(UsesPad(1))return Gamepads.cursor[1].fire;
        if (raw) return RawPair.state.Trigger(1);
        if(PointerDevice(1))return AxisSource.GetMouseButton(0);
#if PROBE
        return PbxProbe.GetKey(button);
#else
        return Input.GetKey(button) || Input.GetKeyDown(button);
#endif
    }

    // A second reading in Player.shoot must not move P2 along the axes again.
    public static Vector2 PlayerTwo() {
        if(UsesPad(1))return new Vector2(Gamepads.cursor[1].x,Gamepads.cursor[1].y);
        if (raw) return new Vector2(RawPair.state.x[1], RawPair.state.y[1]);
        if(PointerDevice(1)){
#if PROBE
            Vector3 p=PbxProbe.get_mousePosition();
#else
            Vector3 p=Input.mousePosition;
#endif
            return new Vector2(p.x/Screen.width,p.y/Screen.height);
        }
        if (Time.frameCount != lastAxisFrame) {
            lastAxisFrame = Time.frameCount;
#if PROBE
            axes.x = Mathf.Clamp01(axes.x + AxisSource.GetAxis("Horizontal") * Time.deltaTime);
            axes.y = Mathf.Clamp01(axes.y + AxisSource.GetAxis("Vertical") * Time.deltaTime);
#else
            // Unity's default axes also include sticks. Keep keyboard scores independent.
            axes.x=Mathf.Clamp01(axes.x+((Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0))*Time.deltaTime);
            axes.y=Mathf.Clamp01(axes.y+((Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0))*Time.deltaTime);
#endif
        }
        return axes;
    }
}

public sealed class PbxOverlay : MonoBehaviour {
    public bool frame;
    public int next;
    void OnGUI() {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -10000;
        int w = Screen.width, h = Screen.height;
        if (frame) {
            int b = Mathf.Max(4, Mathf.RoundToInt(h * .015f));
            GUI.DrawTexture(new Rect(0,0,w,b), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,h-b,w,b), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,0,b,h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(w-b,0,b,h), Texture2D.whiteTexture);
        }
        if (next != 0) GUI.Box(new Rect(w/2-148,h*.045f,296,28),
            next == 1 ? "RAW INPUT    /    Pull P1 trigger    /    F6 reset" : "RAW INPUT    /    Pull P2 trigger    /    F6 reset");
    }
}
