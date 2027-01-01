using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed partial class Setup {
    // Only Problem messages, fixed labels, manifest names and typed error codes
    // are shareable. Raw output and Exception.Message can contain private paths.
    sealed class Problem : Exception {
        internal Problem(string instruction) : base(instruction) {}
    }
    sealed class Diagnostic {
        internal readonly bool checkOnly;
        internal string phase="Source selection", outcome="In progress", first="", remedy="";
        internal int scanned, errors, warnings;
        internal readonly List<string> details=new List<string>();
        readonly HashSet<string> hints=new HashSet<string>();
        internal Diagnostic(bool verify) {checkOnly=verify;}
        internal void Phase(string name){phase=name;}
        internal void RecordFile(string code,string file){
            string action;
            switch(code){
                case "LOCKED": action="Close the game or any app using this file, then retry.";break;
                case "MISSING": action="Extract the missing files from your original A63 copy.";break;
                case "EMPTY": action="Replace the empty file with the original A63 file.";break;
                case "HASH_MISMATCH": action="Use the original, unmodified A63 file.";break;
                case "MEDIA_CHANGED": action="This differs from the reference media. Restore the original if you see problems.";break;
                case "DENIED": action="Check read access to the original files and write access to the destination.";break;
                case "LONG_PATH": action="Use shorter local folder paths.";break;
                case "DISK_FULL": action="Free up space on the installation drive and retry.";break;
                case "LINK": action="Use an extracted folder without symbolic links or junctions.";break;
                case "UNREADABLE": action="Check that the file is accessible and fully downloaded.";break;
                default: return;
            }
            if(code=="MEDIA_CHANGED")warnings++;
            else {
                if(errors++==0){
                    first=code.Replace('_',' ')+": "+Path.GetFileName(file);
                    remedy=action;
                }
            }
            details.Add("["+code+"] "+file);
            hints.Add(action);
        }
        internal string FileSummary(){
            return first+(errors>1?" (+"+(errors-1)+" more)":"")+". "+remedy;
        }
        internal string Verified(){
            return scanned+" files checked. "+(warnings==0?"All matched A63.":warnings+" media difference"+(warnings==1?"":"s")+". View the report for details.");
        }
        internal void Output(string line,Action<int,string> progress){
            if(line.StartsWith("PBX_CHECK ")){
                int n;
                if(Int32.TryParse(line.Substring(10),out n) && n>=0 && n<=648){
                    scanned=n;
                    progress(4+(checkOnly?96:35)*n/648,"Checking A63 files…    "+n+" / 648");
                }
            }else if(line.StartsWith("PBX_ISSUE ")){
                var match=Regex.Match(line,@"^PBX_ISSUE ([A-Z_]+) (PBX100-2-NA-MPR0-A63(?:\.exe|_Data\\[A-Za-z0-9_.\\ -]+))$");
                if(match.Success)RecordFile(match.Groups[1].Value,match.Groups[2].Value);
            }else if(line.StartsWith("PBX_HASH ")){
                var match=Regex.Match(line,@"^PBX_HASH ([0-9A-F]{12}) ([0-9A-F]{12})$");
                if(match.Success)details.Add("    SHA-256 prefix   Expected "+match.Groups[1].Value+"   Found "+match.Groups[2].Value);
            }else if(line.StartsWith("PBX_PHASE ")){
                var parts=line.Split(' ');
                switch(parts[1]){
                    case "verify":
                        Phase("A63 file verification");
                        if(parts.Length==3 && Regex.IsMatch(parts[2],@"^[0-9.]+$"))details.Add("Windows PowerShell "+parts[2]);
                        break;
                    case "tools": Phase("Loading the patch tools");break;
                    case "copy": Phase("Copying the game files"); break;
                    case "patch": Phase("Building the game patch");break;
                    case "launcher": Phase("Building the launcher and Direct Start");break;
                    case "finish": Phase("Finishing the PC build");break;
                }
            }else if(line.StartsWith("PBX_FAILURE ")){
                var m=Regex.Match(line,@"^PBX_FAILURE ((?:Build|A63Check|Desktop|BuildLauncher)\.ps1) (\d+) ([A-Za-z0-9]+Exception) (-?\d+)$");
                int hr;
                if(m.Success && Int32.TryParse(m.Groups[4].Value,out hr)){
                    details.Add(m.Groups[1].Value+" line "+m.Groups[2].Value+" / "+m.Groups[3].Value+" / 0x"+hr.ToString("X8"));
                    if(errors==0)NativeHint(hr);
                }
            }else if(line.StartsWith("PBX_STEP ")){
                int value;
                if(Int32.TryParse(line.Substring(9),out value) && value>=10 && value<=92)
                    progress(value,value<75?"Copying verified game files…":value<90?"Preparing controls, display and in-game scores…":"Building the launcher and Direct Start…");
            }else ReadCompilerCode(line);
        }
        string compiler="",native="";
        void ReadCompilerCode(string line){
            if(compiler.Length!=0 || line.IndexOf("warning CS",StringComparison.OrdinalIgnoreCase)>=0)return;
            var m=Regex.Match(line,@"\bCS[0-9]{4}\b");
            if(m.Success){compiler=m.Value;details.Add("C# compiler error "+compiler);}
        }
        void NativeHint(int hr){
            switch(hr & 65535){
                case 32: case 33: native="A file is locked. Close any running game or launcher and retry.";break;
                case 5: native="Access denied. Check permissions and choose a writable location.";break;
                case 112: native="The destination drive is full. Free up space and retry.";break;
                case 206: native="A path is too long. Use shorter local folder names.";break;
            }
        }
        internal string BuildFailure(int exitCode,string stderr){
            details.Add("PowerShell exit code "+exitCode);
            if(errors>0)return FileSummary();
            if(Regex.IsMatch(stderr,@"PSSecurityException|AuthorizationManager|running scripts is disabled",RegexOptions.IgnoreCase))
                return "Windows blocked the build script. Review Windows PowerShell policy or contact your administrator.";
            if(Regex.IsMatch(stderr,@"UnauthorizedAccessException|PermissionDenied|Access is denied",RegexOptions.IgnoreCase))
                return "Access denied during "+phase.ToLowerInvariant()+". Check the folder permissions.";
            ReadCompilerCode(stderr);
            if(compiler.Length!=0){
                string hint=compiler=="CS0016"?"Check that the output folder is writable.":compiler=="CS0006"?"A compiler reference is missing. Check .NET Framework 4.8 and the mod package.":"See the report and run Build.cmd from the manual ZIP for full output.";
                return phase+" failed ("+compiler+"). "+hint;
            }
            if(native.Length!=0)return native;
            if(Regex.IsMatch(stderr,@"0x80131515|FileLoadException",RegexOptions.IgnoreCase))
                return "Windows could not load a required assembly. Check file permissions and the extracted mod package.";
            if(phase=="Loading the patch tools")return "Could not load Mono.Cecil. Use a fresh copy of the complete installer.";
            if(phase=="Starting Windows PowerShell")return "Windows PowerShell could not start the build. Check script permissions and Windows PowerShell 5.1.";
            return phase+" failed. See the report for details or run Build.cmd from the ZIP for full output.";
        }
        internal string Fail(Exception e){
            var reason=e.GetBaseException();
            if(reason is Problem)return outcome=reason.Message;
            details.Add(reason.GetType().Name+" / 0x"+reason.HResult.ToString("X8"));
            NativeHint(reason.HResult);
            if(native.Length!=0)return outcome=native;
            if(reason is InvalidDataException)return outcome="The setup package could not be read. Download the installer again.";
            if(reason is DirectoryNotFoundException || reason is FileNotFoundException)return outcome=phase+" failed. A required file or folder is missing.";
            if(reason is ArgumentException || reason is NotSupportedException)return outcome="Invalid path. Choose a local folder using Browse.";
            return outcome=phase+" failed. View the report for the error code.";
        }
        internal string TextReport(){
            var b=new StringBuilder();
            b.AppendLine("Point Blank X / "+Edition+" / Setup "+typeof(Setup).Assembly.GetName().Version.ToString(3));
            b.AppendLine("Action: "+(checkOnly?"Check files":"Install or update"));
            b.AppendLine("Step: "+phase);
            b.AppendLine("Result: "+outcome);
            b.AppendLine("Required build: "+Game);
            b.AppendLine("Files checked: "+scanned+" / 648   File errors: "+errors+"   Media warnings: "+warnings);
            b.AppendLine("Windows: "+Environment.OSVersion.Version+" / "+(Environment.Is64BitOperatingSystem?"64-bit":"32-bit"));
            try {
                object release=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",null);
                b.AppendLine(".NET Framework release: "+(release is int?release.ToString():"unknown"));
            } catch(Exception){b.AppendLine(".NET Framework release: unavailable");}
            foreach(var hint in hints)b.AppendLine("Suggested fix: "+hint);
            foreach(var line in details)b.AppendLine(line);
            return b.ToString();
        }
    }

    string diagnosticText;
    void SetDiagnostic(Diagnostic result){
        diagnosticText=result==null?null:result.TextReport();
        copyReport.Enabled=viewReport.Enabled=result!=null;
        copyReport.Text="Copy diagnostic report";
    }
    void CopyDiagnostic(Button button){
        if(String.IsNullOrEmpty(diagnosticText))return;
        try{
            writeClipboard(diagnosticText);
            button.Text="Report copied";
        }catch(System.Runtime.InteropServices.ExternalException){
            button.Text="Clipboard busy · retry";
        }
    }
    Action<string> writeClipboard=message=>Clipboard.SetText(message,TextDataFormat.UnicodeText);
    void ShowDiagnostic(){
        if(String.IsNullOrEmpty(diagnosticText))return;
        using(var dialog=new Form{Text="Point Blank X  /  Diagnostic report",StartPosition=FormStartPosition.CenterParent,
            MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,BackColor=ink,ForeColor=Color.White,
            FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(S(720),S(526))}){
            var heading=new Label{Text="Diagnostic report",Bounds=R(25,15,670,38),Font=Face(23,true),ForeColor=accent};
            var text=new TextBox{Multiline=true,ReadOnly=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,
                Text=diagnosticText,BackColor=panel,ForeColor=Color.White,Font=Face(15),Bounds=R(25,60,670,358),BorderStyle=BorderStyle.None};
            var privacy=new Label{Text="Local only. Review the report before sharing. No files are sent.",Font=Face(14),ForeColor=muted,Bounds=R(25,428,670,28)};
            var close=new Button{Text="Close",Bounds=R(25,464,120,41),FlatStyle=FlatStyle.Flat,BackColor=field,Font=Face(15,true),DialogResult=DialogResult.Cancel};
            var copy=new Button{Text="Copy diagnostic report",Bounds=R(440,464,255,41),FlatStyle=FlatStyle.Flat,BackColor=accent,ForeColor=ink,Font=Face(15,true)};
            copy.Click+=delegate{CopyDiagnostic(copy);};
            dialog.Controls.AddRange(new Control[]{heading,text,privacy,close,copy});
            dialog.CancelButton=close;
            dialog.Shown+=delegate{text.Select(0,0);text.ScrollToCaret();};
            dialog.ShowDialog(this);
        }
    }
}
