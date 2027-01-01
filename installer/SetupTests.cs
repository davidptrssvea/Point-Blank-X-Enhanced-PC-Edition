// Compiled only into the local installer test harness.
using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class Setup {
    static void Expect(bool ok,string reason){
        if(!ok)throw new Exception(reason);
    }
    static void ClickAndWait(Setup form,Button button){
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        Expect(button.Enabled,"Expected an enabled button.");
        button.PerformClick();
        var deadline=Stopwatch.StartNew();
        while(form.busy && deadline.ElapsedMilliseconds<60000){
            Application.DoEvents();Thread.Sleep(10);
        }
        Application.DoEvents();
        Expect(!form.busy && form.copyReport.Enabled && form.viewReport.Enabled,
            "Missing diagnostic actions for "+button.Text+". Busy="+form.busy+" Copy="+form.copyReport.Enabled+" View="+form.viewReport.Enabled+" Result="+form.notice.Text);
    }
    static int TestDiagnostics(string output){
        try {
            Control.CheckForIllegalCrossThreadCalls=true;
            string tree=Path.Combine(output,"Private Test Folder");
            string data=Path.Combine(tree,Game+"_Data");
            string exe=Path.Combine(tree,Game+".exe");
            string dest=Path.Combine(output,"Destination");
            if(Directory.Exists(output))throw new Exception("Choose a fresh test directory.");
            Directory.CreateDirectory(data);
            File.WriteAllText(exe,"Not a real game executable");
            File.WriteAllBytes(Path.Combine(data,"mainData"),new byte[0]);
            File.WriteAllText(Path.Combine(data,"level0"),"Changed fixture");
            using(var form=new Setup()){
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;
                form.Left=-12000;form.Opacity=0;form.Show();
                string copied=null;
                form.writeClipboard=text=>copied=text; // Preserve the operator's clipboard.
                form.source.Text=Path.Combine(output,Other+"_Data");
                Expect(!form.install.Enabled && form.notice.Text.Contains("A64 detected"),"Expected revision warning.");
                form.copyReport.PerformClick();
                Expect(copied!=null && copied.Contains("A64 detected"),"Missing revision report.");
                form.destination.Text=dest;
                form.source.Text=tree;
                Expect(!form.copyReport.Enabled,"Stale report after editing source.");
                using(File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.None)){
                    ClickAndWait(form,form.checkFiles);
                    form.copyReport.PerformClick();
                    Expect(copied.Contains("[LOCKED] "+Game+".exe") && copied.Contains("Files checked: 648 / 648"),"Locked EXE not diagnosed.");
                    Expect(copied.Contains("[MISSING] "+Game+@"_Data\Managed\Assembly-CSharp.dll"),"Missing file not reported.");
                    Expect(copied.Contains("[EMPTY] "+Game+@"_Data\mainData"),"Empty file not reported.");
                    Expect(copied.Contains("[MEDIA_CHANGED] "+Game+@"_Data\level0") && copied.Contains("SHA-256 prefix"),"Missing media warning.");
                    Expect(!copied.Contains(output) && !copied.Contains("Private Test Folder") && !copied.Contains(@":\"),"Absolute path in report.");
                    Expect(copied==form.diagnosticText && form.copyReport.Text=="Report copied","Copy action failed.");
                    Expect(!Directory.Exists(dest),"Check files changed the destination.");
                }
                ClickAndWait(form,form.checkFiles);
                form.copyReport.PerformClick();
                Expect(!copied.Contains("[LOCKED]") && copied.Contains("[HASH_MISMATCH] "+Game+".exe"),"Stale result after unlocking file.");
                form.destination.Text=dest+"-new";
                ClickAndWait(form,form.install);
                Expect(form.diagnosticText.Contains("[HASH_MISMATCH]") && form.diagnosticText.Contains("Install or update"),"Install skipped verification.");
                Expect(!Directory.Exists(dest+"-new"),"Failed validation created a partial installation.");
                form.writeClipboard=text=>{throw new System.Runtime.InteropServices.ExternalException();};
                form.copyReport.PerformClick();
                Expect(form.copyReport.Text.Contains("retry"),"Missing clipboard retry feedback.");
            }
            var diag=new Diagnostic(false);
            diag.Output("PBX_PHASE launcher",(n,t)=>{});
            diag.Output(@"A:\Secret\Private Test Folder\Launcher.cs(10,8): error CS0006: SecretValue",(n,t)=>{});
            diag.outcome=diag.BuildFailure(1,@"A:\Secret\file.cs");
            Expect(diag.TextReport().Contains("CS0006") && !diag.TextReport().Contains("Secret"),"Compiler diagnostic must exclude raw output.");
            Expect(new Diagnostic(false).BuildFailure(1,"PSSecurityException").Contains("blocked"),"Missing PowerShell hint.");
            Console.WriteLine("PASS A64, locked, missing, empty, modified, all 648 entries, media warnings, check and install, report copy, privacy, compiler and PowerShell hints");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
