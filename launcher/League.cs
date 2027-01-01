using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;

internal sealed class ScoreRow {
    public string name, mode, stage, received, id;
    public string device="legacy";
    public int players, continues, points, slot;
    public long seq;
    public bool Sane() {
        return Array.IndexOf(ScoreData.Devices,device)>=0 && points>=0 && (players==1 || players==2) && continues>=0 && continues<=999 &&
            Array.IndexOf(ScoreData.Modes,mode)>=0 && stage!=null &&
            Regex.IsMatch(stage,@"\A[A-Z0-9._-]{0,40}\z") && received!=null && received.Length<=32 &&
            !String.IsNullOrEmpty(name) && name.Length<=60;
    }
}

internal sealed class ScoreData {
    internal static readonly string[] Devices={"mouse","lightgun","gamepad","keyboard","legacy"};
    internal static readonly string[] Modes={"PRACTICE","BEGINNER","EXPERT","INSANE","KIDS"};
    public string title,name,binding,updated;
    public ScoreRow[] records=new ScoreRow[0], recent=new ScoreRow[0];
    public long seen=-1;

    internal long Highest() { return records.Concat(recent).Select(s=>s.seq).DefaultIfEmpty(0L).Max(); }
    // The local name belongs to a run, even after its score files move to sent.
    // Never read names from the upload payload or add local names to that payload.
    static string ReadInitials(string folder,string run) {
        try {
            var file=new FileInfo(Path.Combine(folder,run+".txt"));
            if(!file.Exists || file.Length>12 || (file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            string value=File.ReadAllText(file.FullName);
            return Regex.IsMatch(value,@"\A[A-Z\u00C5\u00C4\u00D6]{1,3}\z")?value:null;
        } catch(Exception) { return null; }
    }
    internal static ScoreData Local(string game) {
        var result=new ScoreData { title="Local high scores" };
        var serializer=new JavaScriptSerializer();
        var all=new Dictionary<string,ScoreRow>();
        string root=Path.Combine(game,"Save","Scores");
        string folderNames=Path.Combine(game,"Save","Initials");
        var names=new Dictionary<string,string>();
        try {
            if(!Directory.Exists(folderNames) || (File.GetAttributes(folderNames)&FileAttributes.ReparsePoint)!=0)
                folderNames=null;
        } catch(Exception) { folderNames=null; }
        if (!Directory.Exists(root)) return result;
        if ((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0) return result;
        foreach (string folder in Directory.GetDirectories(root)) {
            string key=Path.GetFileName(folder);
            if (key!="offline" && !Regex.IsMatch(key,@"\A[a-f0-9]{32}\z")) continue;
            if ((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) continue;
            foreach (string dir in new[]{folder, Path.Combine(folder,"sent")}) {
                if (!Directory.Exists(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) continue;
                foreach(string file in Directory.GetFiles(dir,"*.json")) {
                    try {
                        var info=new FileInfo(file);
                        if ((info.Attributes&FileAttributes.ReparsePoint)!=0 || info.Length>2048) continue;
                        var row=serializer.Deserialize<ScoreRow>(File.ReadAllText(file));
                        if (row==null || row.id==null || row.id+".json"!=info.Name ||
                            !Regex.IsMatch(row.id,@"\A[a-f0-9]{32}-(end|[1-9][0-9]{0,3})\z") ||
                            row.id.EndsWith("-end")!=(row.stage=="") || (row.slot!=1 && row.slot!=2)) continue;
                        string run=row.id.Substring(0,32), initials;
                        if(!names.TryGetValue(run,out initials))
                            names[run]=initials=folderNames==null?null:ReadInitials(folderNames,run);
                        row.name=initials??("P"+row.slot);
                        row.received=info.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        row.seq=info.LastWriteTimeUtc.Ticks;
                        if (row.Sane()) all[row.id]=row;
                    } catch (Exception) { /* A pending file may have just moved to sent. */ }
                }
            }
        }
        result.records=all.Values.OrderByDescending(s=>s.points).ThenBy(s=>s.seq).ToArray();
        result.recent=all.Values.Where(s=>s.stage=="").OrderByDescending(s=>s.seq).Take(30).ToArray();
        return result;
    }
}

internal sealed class AccessDenied : Exception { }

internal sealed class Member {
    public string id { get; set; }
    public string name { get; set; }
    public string league { get; set; }
    public string title { get; set; }
    public string key { get; set; }
    public string binding { get; set; }
}

internal sealed class Profile {
#if ARCADE_LEAGUE
    public string url = LeaguePreset.Url;
#else
    public string url = "http://127.0.0.1:8787";
#endif
    public Member[] team = new Member[2];
    public int resolution, input, display;
    public int second=-1;
    public bool latency = true, fast, hide, border;
    public bool freePlay = true;
    public bool online;
    public ScoreData cache;
    static readonly byte[] salt = Encoding.UTF8.GetBytes("PointBlankX-private-v1");
    public static Profile Load(string file) {
        if (!File.Exists(file)) return new Profile();
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(file), salt, DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer {MaxJsonLength=8388608}.Deserialize<Profile>(Encoding.UTF8.GetString(plain));
    }
    public void Save(string file) {
        byte[] plain = Encoding.UTF8.GetBytes(new JavaScriptSerializer {MaxJsonLength=8388608}.Serialize(this));
        string temp = file + ".new";
        File.WriteAllBytes(temp, ProtectedData.Protect(plain, salt, DataProtectionScope.CurrentUser));
        if (File.Exists(file)) File.Replace(temp, file, null);
        else File.Move(temp, file);
    }
}

internal static class League {
    internal static string Origin(string text) {
        Uri u;
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out u) || u.UserInfo.Length != 0 ||
            u.PathAndQuery != "/" || u.Fragment.Length != 0 ||
            !(u.Scheme == "https" || (u.Scheme == "http" && (u.Host == "127.0.0.1" || u.Host == "[::1]" || u.Host == "localhost"))))
            throw new Exception("Enter an HTTPS address or http://127.0.0.1:8787 for local testing.");
        return u.GetLeftPart(UriPartial.Authority);
    }

    static HttpClient Client(string url, string key, int limit=32768) {
        if (key!=null && !Regex.IsMatch(key, @"\A[A-Za-z0-9_-]{43}\z")) throw new Exception("Enter a 10-character invite code or a 43-character player key from your host.");
        var h = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
        var client = new HttpClient(h) { BaseAddress = new Uri(Origin(url)), Timeout = TimeSpan.FromSeconds(6),
                                         MaxResponseContentBufferSize = limit };
        if(key!=null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return client;
    }

    internal static async Task<ScoreData> ReadBoard(string url, Member user) {
        using (var client=Client(url,user.key,2097152))
        using (var response=await client.GetAsync("/api/board?activity=1")) {
            if ((int)response.StatusCode==401 || (int)response.StatusCode==403) throw new AccessDenied();
            response.EnsureSuccessStatusCode();
            var data=new JavaScriptSerializer().Deserialize<ScoreData>(await response.Content.ReadAsStringAsync());
            if (data==null || data.records==null || data.recent==null || String.IsNullOrEmpty(data.title) ||
                String.IsNullOrEmpty(data.name) || data.title.Length>100 || data.name.Length>60 ||
                data.records.Concat(data.recent).Any(s=>s==null || !s.Sane() || s.seq<0))
                throw new InvalidDataException("Unexpected response from the league.");
            data.updated=DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
            data.seen=-1;data.binding=user.binding;
            if (data.recent.Length==0)
                data.recent=data.records.Where(s=>s.stage=="").OrderByDescending(s=>s.received).Take(30).ToArray();
            return data;
        }
    }

    internal static async Task<string> Exchange(string url,string entry) {
        string code=entry.Trim().Replace("-","").Replace(" ","").ToUpperInvariant();
        if(!Regex.IsMatch(code,@"\A[A-HJ-NP-Z2-9]{10}\z"))return entry.Trim();
        using(var client=Client(url,null))
        using(var payload=new StringContent(new JavaScriptSerializer().Serialize(new {code=code}),Encoding.UTF8,"application/json"))
        using(var reply=await client.PostAsync("/api/join",payload)){
            if((int)reply.StatusCode==429)throw new Exception("Too many attempts. Wait a minute before trying again.");
            if((int)reply.StatusCode==404)throw new Exception("This server needs an update to accept invite codes.");
            if((int)reply.StatusCode!=200)throw new Exception("Invite code invalid, expired or already used. Ask your host for a new code.");
            string key;
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(await reply.Content.ReadAsStringAsync());
            if(data==null||!data.TryGetValue("key",out key)||!Regex.IsMatch(key??"", @"\A[A-Za-z0-9_-]{43}\z"))
                throw new Exception("Unexpected reply from the league.");
            return key;
        }
    }

    internal static async Task<Member> Connect(string url, string key) {
        using (var client = Client(url, key))
        using (var response = await client.GetAsync("/api/me")) {
            if ((int)response.StatusCode != 200) throw new Exception("Sign-in failed. Check the server and your key.");
            var user = new JavaScriptSerializer().Deserialize<Member>(await response.Content.ReadAsStringAsync());
            if (user == null || !Regex.IsMatch(user.id ?? "", @"\A[a-f0-9]{32}\z") ||
                !Regex.IsMatch(user.league ?? "", @"\A[a-f0-9]{32}\z") ||
                String.IsNullOrEmpty(user.name) || String.IsNullOrEmpty(user.title)) throw new Exception("Unknown league server.");
            user.key = key;
            // Bind an offline queue to this exact player and origin, even across a key rotation.
            using (var hash = SHA256.Create()) {
                var bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(Origin(url) + "/" + user.league + "/" + user.id));
                user.binding = BitConverter.ToString(bytes, 0, 16).Replace("-","").ToLowerInvariant();
            }
            return user;
        }
    }

    internal static async Task<int> Send(string game, string url, Member user) {
        if (user == null) return 0;
        if (!Regex.IsMatch(user.binding ?? "", @"\A[a-f0-9]{32}\z")) throw new InvalidDataException();
        string dir = Path.Combine(game, "Save", "Scores", user.binding);
        if (!Directory.Exists(dir)) return 0;
        int count = 0;
        using (var client = Client(url, user.key)) {
            foreach (string file in Directory.GetFiles(dir, "*.json")) {
                if (new FileInfo(file).Length > 2048) throw new InvalidDataException("Score file too large.");
                string json = File.ReadAllText(file);
                // Folder identity follows the member when friends swap player slots.
                using (var payload = new StringContent(json, Encoding.UTF8, "application/json"))
                using (var response = await client.PostAsync("/api/scores", payload)) {
                    if ((int)response.StatusCode != 200)
                        throw new Exception("Server returned " + (int)response.StatusCode + ". Your score is still saved locally.");
                    var ack = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(
                        await response.Content.ReadAsStringAsync());
                    if (ack == null || !ack.ContainsKey("stored") || !(ack["stored"] is bool))
                        throw new Exception("Unexpected server response. Your score is still saved locally.");
                }
                Directory.CreateDirectory(Path.Combine(dir,"sent"));
                File.Move(file, Path.Combine(dir, "sent", Path.GetFileName(file)));
                count++;
            }
        }
        return count;
    }
}
