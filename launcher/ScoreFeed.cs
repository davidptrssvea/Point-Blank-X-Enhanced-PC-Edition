using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

// One ephemeral file pair per game process. Only the matching top five, the
// current names and ranks are sent to the game. Keys stay in the launcher.
internal sealed class ScoreFeed : IDisposable {
    readonly string token=Guid.NewGuid().ToString("N"), file,work;
    readonly Profile profile;
    readonly Timer timer;
    readonly object gate=new object();
    bool disposed;
    int running;
    string last;
    internal string Argument {get{return " -pbx-board "+token;}}
    internal ScoreFeed(string work,Profile p) {
        this.work=work;profile=p;
        file=Path.Combine(Path.GetTempPath(),"pbx-"+token);
        timer=new Timer(Check,null,500,500);
    }
    static string Clean(string name) {
        return new string((name??"").Where(c=>!char.IsControl(c)).Take(22).ToArray());
    }
    static bool SameGroup(ScoreRow a,ScoreRow b) {
        return b.stage=="" && a.mode==b.mode && a.players==b.players && a.device==b.device && (a.continues>0)==(b.continues>0);
    }
    internal static string Table(ScoreData local,ScoreData league,Profile p,string request,bool cached) {
        var sb=new StringBuilder();
        var ids=request.Split('|');
        for(int i=0;i<ids.Length && i<2;i++){
            int slot=i+1;
            var run=local.records.FirstOrDefault(x=>x.id==ids[i] && x.slot==slot && x.stage=="");
            if(run==null)continue;
            bool shared=p.online && league!=null && p.team[i]!=null && p.team[0]!=null && league.binding==p.team[0].binding;
            string name=shared?(i==0?league.name:p.team[i].name):run.name;
            var rows=local.records.Where(r=>SameGroup(run,r)).ToList();
            int localRank=1+rows.Count(s=>s.points>run.points);
            int rank=localRank;
            if(shared){
                rows=league.records.Where(r=>SameGroup(run,r)).ToList();
                // Include both players now, even while the upload is still queued.
                for(int j=0;j<ids.Length && j<2;j++){
                    if(p.team[j]==null)continue;
                    var score=local.records.FirstOrDefault(x=>x.slot==j+1 && x.id==ids[j] && SameGroup(run,x));
                    if(score==null)continue;
                    string person=j==0?league.name:p.team[j].name;
                    if(!rows.Any(x=>x.name==person && x.points>=score.points)){
                        rows.RemoveAll(x=>x.name==person);
                        rows.Add(new ScoreRow{name=person,points=score.points,seq=Int64.MaxValue});
                    }
                }
                rank=rows.Any(s=>s.name==name && s.points>run.points)?0:1+rows.Count(s=>s.name!=name && s.points>run.points);
            }
            sb.Append(run.id).Append('\t').Append(shared?(cached?"FRIENDS  /  CACHED":"FRIENDS"):"LOCAL")
                .Append('\t').Append(Clean(name)).Append('\t').Append(rank>0?rank.ToString(CultureInfo.InvariantCulture):"");
            int position=0,display=0,prior=-1;
            // Identify both new runs by ID, even with identical names or tied scores.
            var owners=new StringBuilder();
            foreach(var r in rows.OrderByDescending(x=>x.points).ThenByDescending(x=>!shared && ids.Contains(x.id)).ThenBy(x=>x.seq).Take(5)){
                ++position;
                owners.Append(!shared && ids.Contains(r.id)?r.slot:0);
                if(r.points!=prior)display=position;
                prior=r.points;
                sb.Append('\t').Append(display).Append('\t').Append(Clean(r.name)).Append('\t').Append(r.points.ToString("N0",CultureInfo.InvariantCulture));
            }
            // The initials prompt always uses the local rank, even on a friends board.
            sb.Append('\t').Append(run.points>0?localRank:0).Append('\t').Append(owners).Append('\n');
        }
        return sb.ToString();
    }
    void Publish(string content) {
        lock(gate){
            if(disposed || content.Length==0)return;
            File.WriteAllText(file+".new",content,new UTF8Encoding(false));
            if(File.Exists(file+".scores"))File.Replace(file+".new",file+".scores",null);
            else File.Move(file+".new",file+".scores");
        }
    }
    async void Check(object state) {
        if(Interlocked.Exchange(ref running,1)!=0)return;
        try{
            var input=new FileInfo(file+".request");
            if(!input.Exists || input.Length>100)return;
            string request=File.ReadAllText(input.FullName);
            if(last==request || request.Length<36)return;
            var local=ScoreData.Local(work);
            string board=Table(local,null,profile,request,false);
            if(board.Length==0)return;
            Publish(board);
            if(request.Split('|').Any(id=>id.Length>0 && !board.Contains(id+"\t")))return;
            if(profile.online && profile.team[0]!=null) {
                try{
                    var fresh=await League.ReadBoard(profile.url,profile.team[0]);
                    Publish(Table(local,fresh,profile,request,false));
                }catch(AccessDenied){/* Keep local scores only. */}
                catch(Exception){Publish(Table(local,profile.cache,profile,request,true));}
            }
            last=request;
        }catch(Exception){/* Retry on the next tick if a file was moving. */}
        finally{Interlocked.Exchange(ref running,0);}
    }
    public void Dispose(){
        timer.Dispose();
        lock(gate){
            disposed=true;
            foreach(string suffix in new[]{".request",".scores",".new"}){
                try{File.Delete(file+suffix);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
}
