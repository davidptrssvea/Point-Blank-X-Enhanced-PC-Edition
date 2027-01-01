using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only called with the verified A63 runtime in the disposable staging folder.
internal sealed class GamePatch {
    readonly ModuleDefinition game,desktop;
    GamePatch(ModuleDefinition game,ModuleDefinition desktop){
        this.game=game;
        this.desktop=desktop;
    }
    static void Require(bool matches,string part){
        if(!matches)throw new Setup.Problem("Unexpected "+part+" in the game assembly. Use an unmodified A63 copy.");
    }
    static MethodDefinition Find(ModuleDefinition module,string type,string method){
        var owner=module.GetType(type);
        Require(owner!=null,"type "+type);
        var matches=owner.Methods.Where(m=>m.Name==method).ToArray();
        Require(matches.Length==1,"method "+type+"."+method);
        return matches[0];
    }
    MethodBody Body(string type,string method){return Find(game,type,method).Body;}
    static Instruction At(MethodBody body,int offset){
        var i=body.Instructions.FirstOrDefault(x=>x.Offset==offset);
        Require(i!=null,"instruction in "+body.Method.Name);
        return i;
    }
    static string Member(Instruction i){
        var member=i==null?null:i.Operand as MemberReference;
        return member==null?null:member.Name;
    }
    static void Set(Instruction i,OpCode code,object value=null){
        i.OpCode=code;
        i.Operand=value;
    }
    MethodReference Call(string name,string type="PbxDesktop"){
        return game.ImportReference(Find(desktop,type,name));
    }
    void Insert(MethodBody body,Instruction before,string name,bool self=false,string type="PbxDesktop"){
        var il=body.GetILProcessor();
        if(self)il.InsertBefore(before,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(before,il.Create(OpCodes.Call,Call(name,type)));
    }
    internal static void Apply(string managed){
        var dll=Path.Combine(managed,"Assembly-CSharp.dll");
        using(var input=new MemoryStream(File.ReadAllBytes(dll)))
        using(var module=ModuleDefinition.ReadModule(input))
        using(var helper=ModuleDefinition.ReadModule(Path.Combine(managed,"PbxDesktop.dll"))){
            var patch=new GamePatch(module,helper);
            patch.Configure();
            patch.HookDesktop();
            module.Write(dll);
        }
        using(var check=ModuleDefinition.ReadModule(dll)){
            Require(check.GetTypes().Sum(t=>t.Methods.Count)==6357 &&
                !check.AssemblyReferences.Any(r=>r.Name=="PbxProbe") &&
                check.AssemblyReferences.Count(r=>r.Name=="PbxDesktop")==1,"patched output");
        }
    }
    void Configure(){
        var boot=Body("BootSceneController","Start");
        Require(Member(boot.Instructions[3])=="set_visible" && Member(At(boot,0x48))=="SetResolution","boot code");
        foreach(var i in boot.Instructions)
            if(i.Offset>=0x0d && i.Offset<=0x48)Set(i,OpCodes.Nop);

        // Separate the two Start keys from simulated coin and service errors.
        var update=Body("BNUsioController","update");
        foreach(int offset in new[]{0x063d,0x0649}){
            var call=At(update,offset);
            Require((Member(call)=="setCoinError" || Member(call)=="setServiceError") &&
                Member(call.Previous)=="GetKey","simulated input");
            Set(call.Previous.Previous,OpCodes.Ldc_I4_0);
            Set(call.Previous,OpCodes.Nop);
        }
        var aim=At(Body("Player","Update"),0x94);
        Require(Member(aim)=="isCrosshairVisible" && Member(aim.Previous)=="shared","reticle code");
        Set(aim.Previous,OpCodes.Ldarg_0);
        Set(aim,OpCodes.Call,Find(game,"Player","isPlayerActive"));

        // The operator's clock setting must never change the host PC clock.
        var clock=Find(game,"Artoncode.Core.Utility.SystemTimeUtility","SetSystemTime");
        var calls=game.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody)
            .SelectMany(m=>m.Body.Instructions).Where(i=>i.Operand==clock).ToArray();
        Require(calls.Length==2,"clock calls");
        foreach(var call in calls){
            Require(call.Next.OpCode.Code==Code.Pop,"clock result");
            Set(call,OpCodes.Pop);
            Set(call.Next,OpCodes.Nop);
        }
        var read=At(Body("Config","loadConfig"),0x188);
        Require(Equals(read.Operand,"TICKET_DISPENSER") && Member(read.Previous)=="get_defaultManager" &&
                Member(read.Next)=="getString","ticket option");
        Set(read.Previous,OpCodes.Nop);
        read.Operand="OFF";
        Set(read.Next,OpCodes.Nop);
    }
    void HookDesktop(){
        var player=Body("Player","Update");
        var aimAt=At(player,104);
        Require(Member(aimAt.Next)=="crosshair" && player.Variables[2].VariableType.Name=="Vector2","aim coordinates");
        var il=player.GetILProcessor();
        il.InsertBefore(aimAt,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(aimAt,il.Create(OpCodes.Ldloc_2));
        Insert(player,aimAt,"Aim");
        var activate=Body("LevelThumbnailController","activate");
        Insert(activate,activate.Instructions.Last(),"Register",true);

        var end=At(Body("GameOverController/<closeCoroutine>c__Iterator117","MoveNext"),250);
        Require(Member(end)=="LoadLevel" && Equals(end.Previous.Operand,"InitialScene"),"Game Over transition");
        end.Operand=Call("AfterGame");

        // Preserve the activation delay, clickable state and the first visible frame.
        var blink=Body("LevelThumbnailController/<blinkFrame>c__IteratorB0","MoveNext");
        var repeat=At(blink,334);
        Require(repeat.OpCode.Code==Code.Br && ((Instruction)repeat.Operand).Offset==123 &&
            repeat.Next.Offset==339 && repeat.Next.Next.OpCode.Code==Code.Ldc_I4_M1 &&
            Member(At(blink,99))=="set_interactable","thumbnail activation");
        Set(repeat,OpCodes.Nop);
        var selection=Body("LevelThumbnailController","select");
        var dark=game.GetType("LevelThumbnailController").Fields.SingleOrDefault(f=>f.Name=="isBlacken");
        Require(selection.Instructions.Count==6 && Member(selection.Instructions[2])=="selectCoroutine" &&
            Member(selection.Instructions[3])=="StartCoroutine" && dark!=null,"thumbnail confirmation");
        var sel=selection.GetILProcessor();
        selection.Instructions.Clear();
        sel.Emit(OpCodes.Ldarg_0);
        sel.Emit(OpCodes.Ldc_I4_1);
        sel.Emit(OpCodes.Stfld,dark);
        sel.Emit(OpCodes.Ldarg_0);
        sel.Emit(OpCodes.Call,Call("MarkSelected"));
        sel.Emit(OpCodes.Ret);

        var config=Body("Config","loadConfig");
        var free=config.Instructions.SingleOrDefault(i=>Equals(i.Operand,"COIN_FREE_PLAY"));
        Require(free!=null && Member(free.Next)=="getString" && Equals(free.Next.Next.Operand,"ON") &&
            Member(free.Next.Next.Next)=="op_Equality" && Member(free.Next.Next.Next.Next.Next)=="isFreePlay","Free Play configuration");
        Insert(config,free.Next.Next.Next.Next,"FreePlay");
        foreach(var hook in new[]{new[]{"Tracking","trackGame","Track"},new[]{"FinalResultSceneController","Start","Complete"},
                                  new[]{"TitleController","Start","Clear"}}){
            var body=Body(hook[0],hook[1]);
            Insert(body,body.Instructions[0],hook[2],hook[2]=="Track","ScoreEvents");
        }
        var boot=Body("BootSceneController","Start");
        Insert(boot,At(boot,0x4d),"Init");
        var tick=Body("BNUsioController","update");
        Insert(tick,tick.Instructions[0],"Tick");
        var starts=tick.Instructions.Where(i=>Member(i)=="GetKey" &&
            (Convert.ToInt32(i.Previous.Operand)==49 || Convert.ToInt32(i.Previous.Operand)==50)).ToArray();
        var credits=Body("InputWrapper","isCreditAdded").Instructions.Where(i=>
            Member(i)=="GetKeyDown" && Convert.ToInt32(i.Previous.Operand)==48).ToArray();
        Require(starts.Length==2 && credits.Length==1,"start or credit input");
        foreach(var i in starts)i.Operand=Call("StartButton");
        credits[0].Operand=Call("Credit");
        var scene=Body("SceneManager","restructureScene");
        Insert(scene,scene.Instructions.Last(),"AfterScene",true);
        Insert(player,At(player,0x94).Next,"ShowReticle");
        foreach(string method in new[]{"Update","shoot","simulateButtonClick"}){
            foreach(var i in Body("Player",method).Instructions){
                if(i.OpCode.Code==Code.Ldc_R4 && (Equals(i.Operand,1920f) || Equals(i.Operand,1080f)))
                    Set(i,OpCodes.Call,Call(Equals(i.Operand,1920f)?"UiWidth":"UiHeight"));
            }
        }
        var position=Body("InputWrapper","getPositionOnScreen");
        foreach(var i in position.Instructions)
            if(Member(i)=="get_mousePosition")i.Operand=Call("Pointer");
        foreach(var i in Body("InputWrapper","isShooting").Instructions){
            if(Member(i)=="GetMouseButton")i.Operand=Call("FireOne");
            if(Member(i)=="GetKey")i.Operand=Call("FireTwo");
        }
        var axis=At(position,0x75);
        Require(Equals(axis.Operand,"Horizontal"),"P2 axes");
        Set(axis,OpCodes.Call,Call("PlayerTwo"));
        Set(axis.Next,OpCodes.Ret);
        var pos=position.Instructions;
        while(pos.Last()!=axis.Next)pos.RemoveAt(pos.Count-1);
    }
}
