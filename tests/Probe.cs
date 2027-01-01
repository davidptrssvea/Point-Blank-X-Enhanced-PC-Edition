using UnityEngine;

// Stand-in for Unity's input getters, exclusively in the disposable QA build.
public static class PbxProbe {
    static string scene = "BootScene";
    static int startFrame, frame, lastFrame = -1;
    static int credits;
    static float started, sceneStart;
    static bool title, duo, extended, timing, quickFinal, freePlay;
    static int naming=-1;
    static int nameFrame;
    static bool initialsTest,picture,skipBoard;
    public static void Initials(int slot) {
        naming=slot<2?slot:-1;
        nameFrame=Time.frameCount;
        picture=false;
    }
    // Both virtual guns deliberately hold their triggers during each shot.
    // P1 types DAZ, deletes Z and saves DAV. P2 saves A-ring, K, E.
    static readonly int[][] shots={new[]{3,0,25,29,21,31},new[]{26,10,4,31}};
    public static Vector3 NameAim(int slot,out bool fire) {
        // Use the same sample for aim and fire, even if a screenshot stalls a frame.
        int elapsed=Time.frameCount-nameFrame, step=elapsed/60;
        fire=naming==slot && elapsed%60>=43 && (initialsTest?step<shots[slot].Length:skipBoard && step==0);
        int key=initialsTest?shots[slot][Mathf.Min(step,shots[slot].Length-1)]:30;
        float x=key==31?1028:key==30?252:145+110*(key%10);
        float y=key>=30?583:297+91*(key/10);
        if(!picture && naming==slot && step==(initialsTest?shots[slot].Length-1:0)){
            picture=true;Application.CaptureScreenshot("initials-"+slot+".png");
        }
        float k=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        return new Vector3(Screen.width*.5f+(x-640)*k,Screen.height*.5f-(y-360)*k,0);
    }
    public static bool Naming {get{return naming>=0;}}
    public static bool insaneTest;
    static float previous;
    static int samples;
    static readonly float[] times = new float[8192];

    public static void Init() {
        Application.runInBackground = true;
        AudioListener.volume = 0f;
        started = Time.realtimeSinceStartup;
        Scene(Application.loadedLevelName);
        duo = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-duo") >= 0;
        freePlay = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-freeplay") >= 0;
        extended = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-long") >= 0;
        timing = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-timing") >= 0;
        quickFinal = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-final-test") >= 0;
        initialsTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-initials-test") >= 0;
        skipBoard = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-skip-board") >= 0;
        insaneTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pbx-insane-test") >= 0;
        Debug.Log("[PBX] QA active duo=" + duo);
    }

    public static void Scene(string next) {
        Report();
        scene = next;
        startFrame = Time.frameCount;
        sceneStart = Time.realtimeSinceStartup;
        title = scene == "TitleScene";
        Debug.Log("[PBX] Scene " + scene + " " + Screen.width + "x" + Screen.height
            + " fullscreen=" + Screen.fullScreen + " at " + sceneStart);
    }

    static void Report() {
        if (samples < 1) return;
        System.Array.Sort(times, 0, samples);
        float total = 0;
        for (int i = 0; i < samples; i++) total += times[i];
        Debug.Log("[PBX] Timing " + scene + " samples=" + samples + " fps=" + samples * 1000f / total +
            " median_ms=" + times[samples / 2] + " p95_ms=" + times[samples * 95 / 100] +
            " p99_ms=" + times[samples * 99 / 100] + " max_ms=" + times[samples-1]);
        samples = 0;
    }

    public static void Tick() {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        if (scene == null) Scene(Application.loadedLevelName);
        frame = lastFrame - startFrame;
        if(quickFinal && title && frame==110 && sceneStart-started>30)Application.Quit();
        if (insaneTest && scene.EndsWith(".P") && frame == 70) Application.Quit();
        if (frame == 180)
            Debug.Log("[PBX] Mean fps " + (frame / (Time.realtimeSinceStartup - sceneStart)));
        if (timing && scene.EndsWith(".P")) {
            float t = Time.realtimeSinceStartup;
            if (t - sceneStart >= 3 && frame > 1 && samples < times.Length) times[samples++] = (t - previous) * 1000;
            previous = t;
        }
        if (!timing && frame == 60) {
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c.isRootCanvas) Debug.Log("[PBX] Canvas " + c.name + " " + c.renderMode + " " + c.scaleFactor + " " + c.pixelRect);
            foreach (Camera c in Camera.allCameras)
                Debug.Log("[PBX] Camera " + c.name + " " + c.pixelRect + " " + c.aspect);
            foreach (RectTransform rect in UnityEngine.Object.FindObjectsOfType<RectTransform>()) {
                if (rect.rect.width >= 1880 && rect.rect.height > 950 && rect.parent)
                    Debug.Log("[PBX] Layer " + rect.parent.name + "/" + rect.name + " " + rect.rect);
            }
        }
        if (!timing && scene != "BootScene" && (frame == 70 || frame == 200 || frame == 360 || frame == 550 || frame == 750 || frame == 1010))
            Application.CaptureScreenshot("frame-" + lastFrame + "-" + scene + ".png");
        if (Time.realtimeSinceStartup - started > (extended ? 230f : quickFinal ? 150f : 55f)) { Report(); Application.Quit(); }
    }

    // Test only the transition after a real stage without needing to win four stages.
    public static string NextPractice() { return quickFinal ? "FinalResultScene" : "LevelSelectionScene"; }
    public static void Doors() { Debug.Log("[PBX] Final doors closed"); }
    public static void EndScreen() { Debug.Log("[PBX] Final results leaving"); }

    public static bool GetKeyDown(KeyCode key) {
        if (!freePlay && title && key == KeyCode.Alpha0 && frame >= 95 && frame % 15 == 0 && credits < (duo ? 6 : 3)) {
            Debug.Log("[PBX] Credit " + (++credits));
            return true;
        }
        return false;
    }

    public static bool GetKey(KeyCode key) {
        if(Naming && key==KeyCode.Space){bool fire;NameAim(1,out fire);return fire;}
        if (title && (key == KeyCode.Alpha1 || (duo && key == KeyCode.Alpha2)) &&
                (freePlay || credits >= 3) && frame >= 220 && frame % 90 == 0) {
            Debug.Log("[PBX] Start " + key);
            return true;
        }
        if (duo && key == KeyCode.Space && scene.EndsWith(".P")) return frame % 13 < 2;
        return false;
    }

    public static float GetAxis(string axis) {
        if (!duo) return 0f;
        if (axis == "Horizontal") return frame % 100 < 50 ? 1f : -1f;
        return frame % 80 < 40 ? 1f : -1f;
    }

    public static Vector3 get_mousePosition() {
        if(Naming){bool fire;return NameAim(naming,out fire);}
        float x = .22f, y = .69f;
        if (scene == "LevelSelectionScene" && frame > 380) {
            x = (frame / 90) % 2 == 0 ? .30f : .70f;
            y = (frame / 180) % 2 == 0 ? .75f : .31f;
        }
        if (scene.EndsWith(".P")) {
            x = .08f + .14f * ((frame / 6) % 7);
            y = .28f + .14f * ((frame / 42) % 5);
        }
        if (scene == "LevelSelectionScene")
            x = .5f + (x-.5f) * (16f/9f) * Screen.height / Screen.width;
        return new Vector3(Screen.width * x, Screen.height * y, 0f);
    }

    public static bool GetMouseButton(int index) {
        if(Naming){bool fire;NameAim(0,out fire);return fire;}
        if (insaneTest && scene == "LevelSelectionScene") return false;
        return !title && (freePlay || credits >= 3) && index == 0 && frame >= 90 && frame % (scene.EndsWith(".P") ? 6 : 35) < 2;
    }

    public static void Shot(string p) { if (!timing) Debug.Log("[PBX] Shot " + p + " " + scene + " " + frame); }
    public static void Hit(string p) { if (!timing) Debug.Log("[PBX] Hit " + p + " " + scene + " " + frame); }
    public static void Join(string p) { Debug.Log("[PBX] Requested join " + p + " " + scene + " " + frame); }
}
