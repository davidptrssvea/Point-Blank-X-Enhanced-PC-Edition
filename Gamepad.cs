using System;
using System.Runtime.InteropServices;

// Button masks and layout from Windows XINPUT_STATE. No global input injection.
[StructLayout(LayoutKind.Sequential)]
internal struct PadSample {
    internal uint packet;
    internal ushort buttons;
    internal byte leftTrigger, rightTrigger;
    internal short lx,ly,rx,ry;
}

internal sealed class PadCursor {
    internal float x=.5f, y=.5f;
    internal bool fire, credit, start, exit;
    bool lastCredit, connected;
    float exitTime;
    internal void Update(bool active,PadSample pad,float dt,float aspect) {
        credit=start=fire=exit=false;
        if(!active) {connected=false;lastCredit=false;exitTime=0;return;}
        bool add=(pad.buttons&0x4000)!=0;
        credit=connected && add && !lastCredit;
        lastCredit=add;connected=true;
        start=(pad.buttons&0x10)!=0 && (pad.buttons&0x20)==0;
        fire=(pad.buttons&0x1000)!=0 || pad.rightTrigger>=40;
        dt=Math.Min(.05f,Math.Max(0,dt));
        exitTime=(pad.buttons&0x30)==0x30 ? exitTime+dt : 0;
        exit=exitTime>=1.2f;
        float ax=pad.lx,ay=pad.ly,bx=pad.rx,by=pad.ry;
        if(bx*bx+by*by>ax*ax+ay*ay){ax=bx;ay=by;}
        double mag=Math.Sqrt(ax*ax+ay*ay);
        if(mag<=8000)return;
        double amount=Math.Min(1,(mag-8000)/24767);
        double speed=(.28*amount+.72*amount*amount)*1.75*dt*(pad.leftTrigger>=40?.32:1);
        x=(float)Math.Max(0,Math.Min(1,x+ax/mag*speed/Math.Max(.5f,aspect)));
        y=(float)Math.Max(0,Math.Min(1,y+ay/mag*speed));
    }
}

internal static class Gamepads {
    [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState")]
    static extern uint Read(int index,out PadSample pad);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    static readonly int[] assigned={-1,-1};
    static readonly int[] retry={0,0};
    internal static readonly PadCursor[] cursor={new PadCursor(),new PadCursor()};
    internal static bool Focused() {
        uint pid;
        return GetWindowThreadProcessId(GetForegroundWindow(),out pid)!=0 && pid==GetCurrentProcessId();
    }
    internal static bool Poll(int slot,int frame,out PadSample pad) {
        pad=new PadSample();
        if(frame<retry[slot])return false;
        int previous=assigned[slot];
        if(previous>=0 && Read(previous,out pad)==0)return true;
        assigned[slot]=-1;
        for(int i=0;i<4;i++) {
            if(i==assigned[1-slot] || i==previous)continue;
            if(Read(i,out pad)==0){assigned[slot]=i;return true;}
        }
        // Unoccupied XInput slots can be slow to query.
        retry[slot]=frame+45;
        return false;
    }
}
