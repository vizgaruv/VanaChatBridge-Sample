// Protocol VCB2. No network, input simulation, raw text logging, or game command API.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace VanaBridge;
public sealed class BridgeClient : IDisposable
{
    public const string Marker="VANA-CHAT-BRIDGE/2";
    public static bool ValidBody(string? s) => s is { Length: >=1 and <=100 }
        && s[0]!=' ' && s[0]!='/' && s[^1]!=' '
        && s.All(c=>c is >= ' ' and <= '~' && c is not (';' or '\\' or '<' or '>' or '|'));
    static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    const string Prefix="vcb-";
    readonly string root,tag,token,character; readonly FileStream owner;
    long seq, started, pairedAt, lastReadyWall, suspendedAt, pauseStartedWall, missingPauseAt, retiredSeq;
    readonly string?[] observedDestinations=new string?[3];
    readonly long[] destinationGeneration=new long[3];
    double suspendBudgetSeconds; bool disposed, ended, resumeUncertain;
    int epoch, pauseEpoch, observedEpoch; string? boundId, boundZone, pauseZone, observedZone;
    string? binding, previous;
    public bool Busy {get;private set;}
    public bool Paired {get;private set;}
    public string Code=>token[^8..];
    public string State {get;private set;}="pairing";
    public string? LastOutcome {get;private set;}
    public string Mode {get;private set;}="-";
    public string Identity=>character;
    // All instance operations run on a single UI thread.
    public bool Live {get;}
    public BridgeClient(string folder,string actor,string source,bool live=false)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(actor,@"\A[A-Za-z]{1,16}\z") || source is not ("LsTranslate" or "Sample"))
            throw new ArgumentException("Invalid identity.");
        Live=live;
        character=actor;
        if(OperatingSystem.IsWindows() && !LocalWindowsPath(folder))throw new IOException("Invalid local path.");
        if(!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\",StringComparison.Ordinal) || folder.StartsWith("//",StringComparison.Ordinal))
            throw new IOException("Choose a local mailbox.");
        root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if(!string.Equals(Path.GetFileName(root),"vcb-mailbox",StringComparison.OrdinalIgnoreCase))throw new IOException("Wrong folder.");
        if(OperatingSystem.IsWindows() && Path.Combine(root,"vcb-cancel-pending").Length>=250)
            throw new IOException("Mailbox path too long.");
        CheckDir();
        if(new DirectoryInfo(root).Parent?.Name!=actor || Read("marker")!=Marker+"|"+actor)throw new IOException("Mailbox not identified.");
        token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        tag=token[..16];
        owner=new FileStream(Safe("owner"), FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        try
        {
            // Exclusive producer lock. Retire old producer files only, never touch game-owned results.
            foreach(var n in new[]{"req","cancel","pair","pulse","req-pending","pair-pending","pulse-pending","cancel-pending"}) Drop(n);
            Write("pulse",$"H1|{token}|{Now}");
            Write("pair",$"P{(Live?2:1)}|{token}|{source}|{Now}|{character}");
            pairedAt=Stopwatch.GetTimestamp();
        }catch{End("disconnected");owner.Dispose();throw;}
    }
    internal static bool LocalWindowsPath(string path)
    {
        if(path.Length is <4 or >=250 || !char.IsAsciiLetter(path[0]) || path[1]!=':' ||
           path[2] is not ('/' or '\\') || path.Any(c=>c<' ' || c>'~') || path.IndexOf(':',2)>=0)
            return false;
        return path[3..].TrimEnd('/','\\').Split('/','\\')
            .All(part=>part.Length>0 && !part.EndsWith('.') && !part.EndsWith(' '));
    }
    void CheckDir()
    {
        if(OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(root)!).DriveType!=DriveType.Fixed)
            throw new IOException("Local fixed drive required.");
        // Validate ancestors first. Never probe a child through a rejected junction.
        var ancestors=new System.Collections.Generic.Stack<string>();
        for(DirectoryInfo? d=new(root);d!=null;d=d.Parent) ancestors.Push(d.FullName);
        foreach(var path in ancestors)
            if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
                throw new IOException("Unsafe directory.");
    }
    string Safe(string n)
    {
        CheckDir();var p=Path.Combine(root,Prefix+n);
        try { if((File.GetAttributes(p)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new IOException("Unsafe file."); }
        catch(FileNotFoundException){}
        return p;
    }
    string? Read(string n)
    {
        try{
            using var f=new FileStream(Safe(n),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            var buf=new byte[513];var count=f.ReadAtLeast(buf,buf.Length,false);
            if(count>512 || buf.Take(count).Any(b=>b<32||b>126))return string.Empty; // present but invalid, never a missing-file race
            return Encoding.ASCII.GetString(buf,0,count);
        }catch(FileNotFoundException){return null;}
    }
    void Write(string n,string text,bool replace=true)
    {
        var tmp=Safe(n+"-pending");var dest=Safe(n);
        // Fixed private temporary name behind the exclusive producer lock.
        Drop(n+"-pending");
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(Encoding.ASCII.GetBytes(text));f.Flush(true);}
            File.Move(tmp,dest,replace);
        }finally{Drop(n+"-pending");}
    }
    void Drop(string n)=>File.Delete(Safe(n));
    static bool Fresh(string val,int seconds) => long.TryParse(val,NumberStyles.None,CultureInfo.InvariantCulture,out var t) &&
        t>0 && val==t.ToString(CultureInfo.InvariantCulture) && Now>=t && Now-t<seconds;
    static bool PositiveId(string val)=>int.TryParse(val,NumberStyles.None,CultureInfo.InvariantCulture,out var id) &&
        id>0 && val==id.ToString(CultureInfo.InvariantCulture);
    static bool ValidParty(string val,string self)
    {
        if(val=="-")return true;
        var parts=val.Split('.');
        if(parts.Length is <3 or >7 || !parts.All(PositiveId))return false;
        var members=parts.Skip(1).ToArray();
        return members.Distinct().Count()==members.Length && members.Contains(parts[0]) && members.Contains(self);
    }
    string[]? ReadyFields(string? record)
    {
        var a=record?.Split('|');
        return a is {Length:11} && a[0]=="V2" && a[1].Length==16 &&
            a[1].All(c=>char.IsAsciiDigit(c)||c is >= 'a' and <= 'f') && a[2]==character
            && (a[9] is "live" or "dry") && PositiveId(a[3]) && PositiveId(a[4]) && PositiveId(a[10])
            && long.TryParse(a[8],NumberStyles.None,CultureInfo.InvariantCulture,out var t) &&
                t>0 && t<=Now && a[8]==t.ToString(CultureInfo.InvariantCulture)
            && ValidParty(a[5],a[3]) && (a[6]=="-" || PositiveId(a[6])) && (a[7]=="-" || PositiveId(a[7]))?a:null;
    }
    string[]? Ready(string? record)
    {
        var a=ReadyFields(record);
        return a!=null && a[1]==tag && Fresh(a[8],4) && a[9]==(Live?"live":"dry")?a:null;
    }
    // On an explicit new pairing, the game's previous valid beacon can remain until
    // the receiver consumes the pair offer. It cannot authorize the new producer.
    bool PriorReady(string? record)=>ReadyFields(record) is string[] a && a[1]!=tag;
    string[]? Pause(string? record)
    {
        var a=record?.Split('|');
        return a is {Length:7} && a[0]=="Z2" && a[1]==tag && a[2]==character && a[3]==boundId &&
            PositiveId(a[4]) &&
            Fresh(a[5],120) && a[6]==(Live?"live":"dry") ? a : null;
    }
    bool WrongContext(string[] a)
    {
        var ep=int.Parse(a[10],CultureInfo.InvariantCulture);
        return a[3]!=boundId || ep<epoch ||
            (ep>epoch && (epoch==int.MaxValue || ep!=epoch+1 || (pauseEpoch==0 && MissedWindowExpired()))) ||
            (ep==epoch && a[4]!=boundZone) ||
            (pauseEpoch!=0 && pauseZone!=null && ep==pauseEpoch && a[4]!=pauseZone) ||
            (observedEpoch>epoch && (ep<observedEpoch || (ep==observedEpoch && a[4]!=observedZone)));
    }
    bool MissedWindowExpired()=>Now<lastReadyWall || Now-lastReadyWall>=120 ||
        Stopwatch.GetElapsedTime(pairedAt).TotalSeconds>=120;
    bool PauseExpired()=>Now<pauseStartedWall || Now-pauseStartedWall>=120 ||
        Stopwatch.GetElapsedTime(suspendedAt).TotalSeconds>=suspendBudgetSeconds;
    bool ObservePause(string[]? pause,string[]? ready)
    {
        if(!Paired || pause==null || epoch==int.MaxValue || (pauseEpoch==0 && MissedWindowExpired()) ||
            !int.TryParse(pause[4],out var pe) || pe!=epoch+1 || pe<observedEpoch ||
            !long.TryParse(pause[5],NumberStyles.None,CultureInfo.InvariantCulture,out var startWall) ||
            (pauseEpoch!=0 && (pauseEpoch!=pe || pauseStartedWall!=startWall)) ||
            (ready!=null && ready[10]!=epoch.ToString(CultureInfo.InvariantCulture) &&
                ready[10]!=pe.ToString(CultureInfo.InvariantCulture)))return false;
        if(pauseEpoch==0){
            pauseEpoch=pe;pauseStartedWall=startWall;suspendedAt=Stopwatch.GetTimestamp();pauseZone=null;
            suspendBudgetSeconds=120-(Now-startWall);
        }
        if(ready!=null && ready[10]==pe.ToString(CultureInfo.InvariantCulture))pauseZone=ready[4];
        missingPauseAt=0;
        return !PauseExpired();
    }
    // Track every channel from each validated beacon, even when another channel is selected.
    // A locally observed A->B->A cannot recreate the earlier grant; unobserved changes
    // are still checked against the receiver's current destination at actual confirmation.
    void ObserveDestinations(string[] a)
    {
        for(int n=0;n<3;n++)if(observedDestinations[n]!=a[n+5]){
            observedDestinations[n]=a[n+5];destinationGeneration[n]=checked(destinationGeneration[n]+1);
        }
    }
    string Binding(string[] a,string ch)=>string.Join("|",a[2],a[3],a[4],ch,a[Index(ch)],a[10],a[9],tag,
        destinationGeneration[Index(ch)-5].ToString(CultureInfo.InvariantCulture));
    static int Index(string ch)=>ch switch{"PT"=>5,"LS1"=>6,"LS2"=>7,_=>throw new ArgumentException("Channel")};
    public string? Snapshot(string ch)
    {
        if(ended||disposed||!Paired||Busy||pauseEpoch!=0)return null;
        var rawPause=Read("pause");
        var rawReady=Read("ready");
        if(rawPause==null && rawReady==null){
            rawPause=Read("pause");
            rawReady=Read("ready");
        }
        var a=Ready(rawReady);
        if(rawReady!=null && (a==null||WrongContext(a))){
            End(resumeUncertain?"outcome_unknown":"disconnected");return null;
        }
        if(a!=null)ObserveDestinations(a);
        if(rawPause!=null){
            if(!ObservePause(Pause(rawPause),a))End(resumeUncertain?"outcome_unknown":"disconnected");
            else State=resumeUncertain?"zoning_unknown":"zoning";
            return null;
        }
        if(a==null){End(resumeUncertain?"outcome_unknown":"disconnected");return null;}
        int ep=int.Parse(a[10],CultureInfo.InvariantCulture);
        if(ep>epoch){
            // Never reuse a snapshot from an epoch older than one actually observed.
            // Tick still reconciles the authenticated pause/ready transition and heartbeat.
            observedEpoch=ep;observedZone=a[4];return null;
        }
        int i=Index(ch);
        return a[i]=="-"?null:Binding(a,ch);
    }
    public void Request(string ch,string text,string snapshot)
    {
        if(previous==ch+"|"+text||!ValidBody(text)||snapshot==null||Snapshot(ch)!=snapshot)throw new InvalidOperationException("Not ready or changed.");
        var b=snapshot.Split('|');
        Write("req",$"R2|{token}|{++seq}|{Now}|{string.Join("|",b.Take(6))}|{text}",false);
        previous=ch+"|"+text;Busy=true;binding=snapshot;State="offered";LastOutcome=null;retiredSeq=0;resumeUncertain=false;started=Stopwatch.GetTimestamp();
    }
    public void Cancel()
    {
        if(!disposed&&!ended&&Busy && State!="cancel_requested"){
            try {Write("cancel",$"C1|{token}|{seq}");State="cancel_requested";}
            catch {End("outcome_unknown");throw;}
        }
    }
    string? AckFor(long n)
    {
        var v=Read("ack")?.Split('|');
        return v is {Length:4}&&v[0]=="A1"&&v[1]==tag&&v[2]==n.ToString(CultureInfo.InvariantCulture)&&
            (v[3]==(Live?"client":"simulated") || v[3] is "cancelled" or "expired" or "changed" or "disconnected" or "rejected" or "uncertain" or "stopped")?v[3]:null;
    }
    void End(string status)
    {
        // The session is invalidated even if a late terminal acknowledgement is available.
        string? terminal=null;
        if(Busy||retiredSeq!=0){
            try{terminal=AckFor(Busy?seq:retiredSeq);}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        if(terminal!=null){
            LastOutcome=terminal;
            if(status=="outcome_unknown"&&terminal!="uncertain")status="disconnected";
        }else if(Busy)LastOutcome=status=="outcome_unknown"?"outcome_unknown":status;
        ended=true;State=status;Busy=false;Paired=false;binding=null;retiredSeq=0;
        foreach(var n in new[]{"pulse","pair","req","cancel"}) try{Drop(n);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Tick()
    {
        if(ended||disposed)return;
        string? rawPause=Read("pause");
        string? rawReady=Read("ready");
        if(rawPause==null && rawReady==null){
            rawPause=Read("pause");
            rawReady=Read("ready");
        }
        var a=Ready(rawReady);
        var pause=Pause(rawPause);
        bool badReady=rawReady!=null && (a==null ? Paired||!PriorReady(rawReady) : Paired&&WrongContext(a));
        if(a!=null&&!badReady)ObserveDestinations(a);
        void RetireUnknown()
        {
            retiredSeq=seq;LastOutcome="outcome_unknown";resumeUncertain=true;
            Busy=false;binding=null;Drop("req");Drop("cancel");
        }
        if(retiredSeq!=0 && !Busy && AckFor(retiredSeq) is string late)
        {
            retiredSeq=0;LastOutcome=late;resumeUncertain=late=="uncertain";
            if(late is "disconnected" or "stopped" or "uncertain"){End(late);return;}
            if(State=="ready_after_unknown")State="ready";
        }
        if(Busy)
        {
            var v=AckFor(seq);
            if(v!=null)
            {Busy=false;binding=null;State=v;LastOutcome=v;Drop("req");Drop("cancel");
                if(State is "disconnected" or "stopped" or "uncertain"){End(State);return;}
                if(a==null && pause==null){End("disconnected");return;}
            }
            else if(badReady){End("outcome_unknown");return;}
            else if(Stopwatch.GetElapsedTime(started).TotalSeconds>=30){End("outcome_unknown");return;}
            else if(a!=null&&binding!=null&&rawPause==null&&a[10]==epoch.ToString(CultureInfo.InvariantCulture)){
                var b=binding.Split('|');if(Binding(a,b[3])!=binding)Cancel();
            }
        }
        if(badReady){End(Busy||resumeUncertain?"outcome_unknown":"disconnected");return;}
        if(rawPause!=null)
        {
            if(!ObservePause(pause,a)){End(Busy||resumeUncertain?"outcome_unknown":"disconnected");return;}
            if(Busy)RetireUnknown();
            State=resumeUncertain?"zoning_unknown":"zoning";
            Write("pulse",$"H1|{token}|{Now}");
            return;
        }
        if(pauseEpoch!=0)
        {
            if(PauseExpired()){End(resumeUncertain?"outcome_unknown":"disconnected");return;}
            // A brief producer read race is safe: no requests while paused, no auto-retry.
            if(a==null){
                if(missingPauseAt==0)missingPauseAt=Stopwatch.GetTimestamp();
                if(Stopwatch.GetElapsedTime(missingPauseAt).TotalSeconds>=2){End(resumeUncertain?"outcome_unknown":"disconnected");return;}
                Write("pulse",$"H1|{token}|{Now}");return;
            }
            if(a[10]!=pauseEpoch.ToString(CultureInfo.InvariantCulture)){End(resumeUncertain?"outcome_unknown":"disconnected");return;}
            epoch=pauseEpoch;boundZone=a[4];pauseEpoch=0;pauseZone=null;observedEpoch=0;observedZone=null;missingPauseAt=0;
            State=resumeUncertain?"ready_after_unknown":"ready";resumeUncertain=false;
        }
        if(a==null && Paired){End(Busy?"outcome_unknown":"disconnected");return;}
        if(!Paired && Stopwatch.GetElapsedTime(pairedAt).TotalSeconds>=30)
        {End(Busy?"outcome_unknown":"disconnected");return;}
        if(a!=null){
            if(!Paired){
                if(a[10]!="1"){End("disconnected");return;}
                boundId=a[3];boundZone=a[4];epoch=1;State="ready";Paired=true;
            }else if(a[10]!=epoch.ToString(CultureInfo.InvariantCulture)){
                // Same authenticated receiver can finish the zone transition while this UI stalls.
                // Never reuse an old snapshot, and retire a pending request without resending.
                if(!int.TryParse(a[10],out var nextEpoch)||nextEpoch<=epoch){End(Busy?"outcome_unknown":"disconnected");return;}
                if(Busy){RetireUnknown();State="ready_after_unknown";}
                else State="ready";
                epoch=nextEpoch;boundZone=a[4];observedEpoch=0;observedZone=null;
            }
            pairedAt=Stopwatch.GetTimestamp();lastReadyWall=Now;Mode=a[9];
        }
        Write("pulse",$"H1|{token}|{Now}");
    }
    public void Dispose()
    {
        if(disposed)return;
        try{if(!ended)End(Busy?"outcome_unknown":"stopped");}
        finally{disposed=true;owner.Dispose();}
    }
}
