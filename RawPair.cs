using System;
using System.Runtime.InteropServices;

// Pair on the first trigger from each distinct mouse handle. No persistent device IDs.
internal sealed class PairState {
    internal readonly IntPtr[] device = new IntPtr[2];
    internal readonly float[] x = { .35f, .65f }, y = { .5f, .5f };
    readonly bool[] held = new bool[2], pressed = new bool[2];
    internal void Release() { for (int i=0; i<2; ++i) held[i] = pressed[i] = false; }
    internal void Reset() { Release(); device[0] = device[1] = IntPtr.Zero; }
    internal bool Trigger(int i) {
        bool trigger = held[i] || pressed[i];
        pressed[i] = false;
        return trigger;
    }
    internal int Input(IntPtr id, int buttons, bool absolute, float a, float b) {
        if (id == IntPtr.Zero) return -1;
        int n = Array.IndexOf(device, id);
        if (n < 0 && (buttons & 1) != 0) {
            n = Array.IndexOf(device, IntPtr.Zero);
            if (n >= 0) device[n] = id;
        }
        if (n < 0) return -1;
        x[n] = Math.Max(0, Math.Min(1, absolute ? a : x[n] + a));
        y[n] = Math.Max(0, Math.Min(1, absolute ? b : y[n] + b));
        if ((buttons & 1) != 0) pressed[n] = held[n] = true;
        if ((buttons & 2) != 0) held[n] = false;
        return n;
    }
}

#if !PAIR_TEST
internal static class RawPair {
    internal static readonly PairState state = new PairState();
    static IntPtr window, target;
    static readonly SubclassProc callback = Receive;
    static int retry;
    static bool warned;
    [StructLayout(LayoutKind.Sequential)] struct Device {
        public ushort page, usage;
        public uint flags;
        public IntPtr target;
    }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int x,y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Explicit, Size=40)] struct Mouse32 {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public IntPtr device;
        [FieldOffset(16)] public ushort flags;
        [FieldOffset(20)] public ushort buttons;
        [FieldOffset(28)] public int x;
        [FieldOffset(32)] public int y;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate IntPtr SubclassProc(IntPtr h, uint msg, IntPtr w, IntPtr l, UIntPtr id, UIntPtr data);
    [DllImport("comctl32.dll")] static extern bool SetWindowSubclass(IntPtr window, SubclassProc callback, UIntPtr id, UIntPtr data);
    [DllImport("comctl32.dll")] static extern IntPtr DefSubclassProc(IntPtr window, uint msg, IntPtr w, IntPtr l);
    [DllImport("comctl32.dll")] static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc callback, UIntPtr id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern uint GetRegisteredRawInputDevices([Out] Device[] devices, ref uint n, uint size);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle, uint cmd, out Mouse32 mouse, ref uint size, uint header);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Rect r);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window, ref Point p);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

    // Locate only this thread's own Unity window.
    delegate bool EachWindow(IntPtr h, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint tid, EachWindow cb, IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder text, int len);
    static IntPtr GameWindow() {
        IntPtr found = IntPtr.Zero;
        EnumThreadWindows(GetCurrentThreadId(), delegate(IntPtr h, IntPtr data) {
            System.Text.StringBuilder text = new System.Text.StringBuilder(128);
            GetClassName(h, text, 128);
            if (text.ToString() == "UnityWndClass") found = h;
            return true;
        }, IntPtr.Zero);
        return found;
    }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {
        internal int size;
        internal Rect monitor,work;
        internal uint flags;
    }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr h,ref MonitorInfo info);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    internal static void Borderless() {
        IntPtr win=GameWindow();
        if(win==IntPtr.Zero)return;
        MonitorInfo info=new MonitorInfo();
        info.size=Marshal.SizeOf(typeof(MonitorInfo));
        if(!GetMonitorInfo(MonitorFromWindow(win,2),ref info))return;
        Rect m=info.monitor;
        int style=GetWindowLong(win,-16);
        SetWindowLong(win,-16,(style & ~0x00CF0000) | unchecked((int)0x80000000));
        bool ok=SetWindowPos(win,IntPtr.Zero,m.left,m.top,m.right-m.left,m.bottom-m.top,0x0034);
        Rect actual;
        if(ok && GetClientRect(win,out actual))UnityEngine.Debug.Log("[Desktop] Borderless "+actual.right+"x"+actual.bottom+
            " target="+(m.right-m.left)+"x"+(m.bottom-m.top)+" decorated="+((GetWindowLong(win,-16)&0x00CF0000)!=0));
    }
#if PROBE
    internal static void TestWindow() {
        IntPtr found=GameWindow();
        if (found != IntPtr.Zero) Attach(found);
        UnityEngine.Debug.Log("[Raw] Window test found=" + (found != IntPtr.Zero) + " attached=" + (target != IntPtr.Zero));
    }
#endif

    // Stay on the Unity window thread. Observe the existing WM_INPUT route if registered.
    internal static void Poll() {
        IntPtr fg = GetForegroundWindow();
        if (target != IntPtr.Zero) {
            if (fg != window) state.Release();
            return;
        }
        Attach(fg);
    }

    static void Attach(IntPtr fg) {
        uint pid;
        if (IntPtr.Size != 4 || fg == IntPtr.Zero || GetWindowThreadProcessId(fg, out pid) != GetCurrentThreadId()
            || pid != GetCurrentProcessId() || retry-- > 0) return;
        retry = 60;
        uint n = 64, size = (uint)Marshal.SizeOf(typeof(Device));
        Device[] registered = new Device[n];
        uint count = GetRegisteredRawInputDevices(registered, ref n, size);
        if (count > registered.Length) return;
        IntPtr receiver = fg;
        bool found = false;
        for (int i=0; i<count; ++i) {
            if (registered[i].page != 1 || registered[i].usage != 2) continue;
            if (registered[i].target != IntPtr.Zero) receiver = registered[i].target;
            found = true;
            break;
        }
        if (!found && !RegisterRawInputDevices(new Device[] { new Device {page=1, usage=2} }, 1, size)) return;
        if (GetWindowThreadProcessId(receiver, out pid) != GetCurrentThreadId() || pid != GetCurrentProcessId()
            || !SetWindowSubclass(receiver, callback, new UIntPtr(6201), UIntPtr.Zero)) {
            if (!warned) UnityEngine.Debug.LogWarning("[Raw] Cannot observe this Unity input window.");
            warned = true;
            return;
        }
        window = fg; target = receiver;
        UnityEngine.Debug.Log("[Raw] Ready. Trigger player 1, then player 2. F6 clears both. Existing route=" + found);
    }

    static IntPtr Receive(IntPtr h, uint msg, IntPtr w, IntPtr l, UIntPtr id, UIntPtr data) {
        try {
#if !PROBE
            if (msg == 0x00ff && w == IntPtr.Zero && window == GetForegroundWindow()) Read(l);
#endif
            if (msg == 0x0082) {
                RemoveWindowSubclass(h, callback, id);
                target = window = IntPtr.Zero;
                state.Reset();
            }
        } catch { state.Release(); }
        return DefSubclassProc(h, msg, w, l);
    }

    static void Read(IntPtr handle) {
        Mouse32 m; uint size = 40;
        if (GetRawInputData(handle, 0x10000003, out m, ref size, 16) != 40 || m.type != 0) return;
        Rect rect;
        if (!GetClientRect(window, out rect) || rect.right <= 1 || rect.bottom <= 1) return;
        if ((m.flags & 1) == 0) {
            state.Input(m.device, m.buttons, false, (float)m.x / rect.right, -(float)m.y / rect.bottom);
            return;
        }
        if (m.x < 0 || m.x > 65535 || m.y < 0 || m.y > 65535) return;
        bool multi = (m.flags & 2) != 0;
        Point p = new Point();
        p.x = (multi ? GetSystemMetrics(76) : 0) + (int)Math.Round(m.x / 65535.0 * (GetSystemMetrics(multi ? 78 : 0)-1));
        p.y = (multi ? GetSystemMetrics(77) : 0) + (int)Math.Round(m.y / 65535.0 * (GetSystemMetrics(multi ? 79 : 1)-1));
        if (!ScreenToClient(window, ref p)) return;
        state.Input(m.device, m.buttons, true, (float)p.x / (rect.right-1), 1f - (float)p.y / (rect.bottom-1));
    }
}
#endif
