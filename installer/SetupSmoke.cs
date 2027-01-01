using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using System.Threading;

// Release smoke test, outside the two player packages. Use only a disposable destination.
static class SetupSmoke {
    static T Field<T>(Form form,string name){
        return (T)form.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
    }
    static void Check(bool success,string message){
        if(!success)throw new Exception(message);
    }
    static void Click(Form form,string name,string expected){
        var button=Field<Button>(form,name);
        Check(button.Enabled && button.Text==expected,"Unexpected button: "+button.Text);
        var watch=Stopwatch.StartNew();
        // This off-screen test pumps messages without the main Application.Run loop.
        // DoEvents can restore the previous context, so install it before each click.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        button.PerformClick();
        while(Field<bool>(form,"busy") && watch.Elapsed.TotalMinutes<4){
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Application.DoEvents();
        var report=Field<string>(form,"diagnosticText")??"";
        Console.WriteLine(report);
        Check(!Field<bool>(form,"busy") && report.Contains("648 / 648   File errors: 0") &&
            Field<Button>(form,"copyReport").Enabled && Field<Button>(form,"viewReport").Enabled,
            "The verification or installation did not complete.");
        Check(!report.Contains(@":\") && !report.Contains("PowerShell"),"Unexpected report content.");
    }
    [STAThread] static int Main(string[] args){
        try{
            Check(args.Length==4 && new[]{"fresh","update","check"}.Contains(args[3]),"SetupSmoke setup.exe A63-folder disposable-folder check|fresh|update");
            bool update=args[3]=="update";
            Check(update?File.Exists(Path.Combine(args[2],"pbx-setup.txt")):!Directory.Exists(args[2]),"Unexpected test folder.");
            var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Control.CheckForIllegalCrossThreadCalls=true;
            using(var form=(Form)Activator.CreateInstance(assembly.GetType("Setup",true),true)){
                form.ShowInTaskbar=false;
                form.StartPosition=FormStartPosition.Manual;
                form.Left=-14000;
                form.Opacity=0;
                form.Show();
                Field<TextBox>(form,"source").Text=args[1];
                Field<TextBox>(form,"destination").Text=args[2];
                Field<CheckBox>(form,"portable").Checked=true;
                Click(form,"checkFiles","Check files");
                Check(!Field<bool>(form,"done") && Directory.Exists(args[2])==update,"Check files altered the destination.");
                if(args[3]!="check"){
                    Click(form,"install",update?"Update":"Install");
                    Check(Field<bool>(form,"done") && Field<Button>(form,"install").Text=="Open launcher","Setup did not finish.");
                }
            }
            Console.WriteLine("PASS "+args[3]+" with release form "+assembly.GetName().Version);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
