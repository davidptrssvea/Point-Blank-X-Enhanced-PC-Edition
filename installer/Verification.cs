using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal sealed partial class Setup {
    sealed class Entry {
        internal string Path, Hash;
        internal bool Media;
    }

    // Check files reads only the two manifests and the selected files.
    // The console builder reads the same manifests from the extracted ZIP.
    static string[] Manifest(string name){
#if MANUAL
        return File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name));
#else
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            var entry=zip.GetEntry("PointBlankX/"+name);
            if(entry==null || entry.Length>500000)throw new InvalidDataException();
            var lines=new List<string>();
            using(var reader=new StreamReader(entry.Open())){
                string line;
                while((line=reader.ReadLine())!=null)lines.Add(line);
            }
            return lines.ToArray();
        }
#endif
    }
    static List<Entry> Catalog(){
        var files=new List<Entry>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(bool media in new[]{false,true}){
            string[] lines=Manifest(media?"A63.media.sha256":"A63.sha256");
            if(lines.Length!=(media?613:35))throw new InvalidDataException();
            foreach(string line in lines){
                var m=Regex.Match(line,@"\A([A-F0-9]{64})  ("+Game+@"(?:\.exe|_Data\\[A-Za-z0-9_.\\ -]+))\z");
                string path=m.Groups[2].Value;
                if(!m.Success || path.Contains("..") || !seen.Add(path))throw new InvalidDataException();
                foreach(string part in path.Split('\\')){
                    if(part.Length==0 || part.EndsWith(".") || part.EndsWith(" "))throw new InvalidDataException();
                }
                files.Add(new Entry{Path=path,Hash=m.Groups[1].Value,Media=media});
            }
        }
        return files;
    }
    static string FileIssue(Exception error){
        if(error is FileNotFoundException || error is DirectoryNotFoundException)return "MISSING";
        if(error is UnauthorizedAccessException)return "DENIED";
        if(error is PathTooLongException)return "LONG_PATH";
        switch(error.HResult & 65535){
            case 32: case 33:return "LOCKED";
            case 112:return "DISK_FULL";
            default:return "UNREADABLE";
        }
    }
    static string Hex(byte[] digest){return BitConverter.ToString(digest).Replace("-","");}
    static bool Linked(string source,string relative){
        foreach(string part in relative.Split('\\')){
            source=Path.Combine(source,part);
            if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)return true;
        }
        return false;
    }
    static List<Entry> VerifyOriginal(string source,Action<int,string> report,Diagnostic result){
        result.Phase("Reading the A63 verification lists");
        var files=Catalog();
        result.Phase("A63 file verification");
        using(var sha=new SHA256CryptoServiceProvider()){
            foreach(var item in files){
                string issue=null,hash=null;
                try{
                    if(Linked(source,item.Path))issue="LINK";
                    else using(var stream=File.OpenRead(Path.Combine(source,item.Path))){
                        if(stream.Length==0)issue="EMPTY";
                        else {
                            hash=Hex(sha.ComputeHash(stream));
                            if(hash!=item.Hash)issue=item.Media?"MEDIA_CHANGED":"HASH_MISMATCH";
                        }
                    }
                }catch(IOException e){issue=FileIssue(e);}
                 catch(UnauthorizedAccessException){issue="DENIED";}
                 catch(System.Security.SecurityException){issue="DENIED";}
                if(issue!=null){
                    result.RecordFile(issue,item.Path);
                    if(hash!=null)result.details.Add("    SHA-256 prefix   Expected "+item.Hash.Substring(0,12)+"   Found "+hash.Substring(0,12));
                }
                int n=++result.scanned;
                if(n%8==0 || n==files.Count)
                    report(4+(result.checkOnly?96:35)*n/files.Count,"Checking A63 files…    "+n+" / "+files.Count);
            }
        }
        if(result.errors!=0)throw new Problem(result.FileSummary());
        return files;
    }
    static void CheckOriginal(string input,Action<int,string> report,Diagnostic result){
        VerifyOriginal(RequireOriginal(input),report,result);
    }
}
