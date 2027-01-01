using VanaBridge;
var tmp=Directory.CreateTempSubdirectory();
try{
    var folder=Directory.CreateDirectory(Path.Combine(tmp.FullName,"Example","vcb-mailbox")).FullName;
    File.WriteAllText(Path.Combine(folder,"vcb-marker"),"VANA-CHAT-BRIDGE/2|Example");
    using var c=new BridgeClient(folder,"Example","Sample");
    var token=File.ReadAllText(Path.Combine(folder,"vcb-pair")).Split('|')[1];
    File.WriteAllText(Path.Combine(folder,"vcb-ready"),$"V2|{token[..16]}|Example|42|11|42.42.9|11|12|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|dry|1");
    c.Tick();
    if(!c.Paired || c.Snapshot("PT")==null) throw new Exception("Expected VCB2 pairing");
    Console.WriteLine("PASS VCB2 app pairing");
}finally{tmp.Delete(true);}
static void Assert(bool ok) {if(!ok) throw new Exception("check failed");}
foreach(var bad in new[]{"", "/quit", " /quit", "a;", "x\\y", "<me>", "a|b", "a\0b", "a\nb", "é", new string('x',101)})Assert(!BridgeClient.ValidBody(bad));
Assert(BridgeClient.ValidBody("I'm 100% ready!"));Assert(BridgeClient.ValidBody(new string('x',100)));
Console.WriteLine("PASS sender validation");

var fixture=Directory.CreateTempSubdirectory();
try{
    var root=Directory.CreateDirectory(Path.Combine(fixture.FullName,"Example","vcb-mailbox")).FullName;
    string PathOf(string n)=>Path.Combine(root,"vcb-"+n);
    File.WriteAllText(PathOf("marker"),BridgeClient.Marker+"|Example");
    using var client=new BridgeClient(root,"Example","LsTranslate");
    var token=File.ReadAllText(PathOf("pair")).Split('|')[1];
    string Ready(string mode,string pt)=>$"V2|{token[..16]}|Example|42|11|{pt}|11|12|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|{mode}|1";
    File.WriteAllText(PathOf("ready"),Ready("live","42.42.9").Replace("|"+token[..16]+"|","|"+new string(token[0]=='f'?'e':'f',16)+"|")); // prior producer only
    client.Tick();Assert(!client.Paired);
    File.WriteAllText(PathOf("ready"),Ready("dry","42.42.9"));
    client.Tick();Assert(client.Paired);
    var snapshot=client.Snapshot("PT")!;
    File.WriteAllText(PathOf("ready"),Ready("dry","42.42.10"));
    try{client.Request("PT","Changed",snapshot);throw new Exception("Changed destination");}catch(InvalidOperationException){}
    client.Request("PT","Test",client.Snapshot("PT")!);
    File.WriteAllText(PathOf("ack"),$"A1|{token[..16]}|2|simulated");
    client.Tick();Assert(client.Busy);
    File.WriteAllText(PathOf("ack"),$"A1|{token[..16]}|1|simulated");
    File.Delete(PathOf("ready"));
    client.Tick();Assert(!client.Paired && client.State=="disconnected" && client.LastOutcome=="simulated");
    client.Dispose();
    using var other=new BridgeClient(root,"Example","LsTranslate");
    token=File.ReadAllText(PathOf("pair")).Split('|')[1];
    File.WriteAllText(PathOf("ready"),Ready("dry","42.42.9"));other.Tick();
    other.Request("PT","Test",other.Snapshot("PT")!);
    File.Delete(PathOf("ready"));
    other.Tick();Assert(!other.Paired && other.State=="outcome_unknown" && !File.Exists(PathOf("req")));
    other.Dispose();
    if(OperatingSystem.IsLinux()){
        File.CreateSymbolicLink(PathOf("req"),PathOf("marker"));
        try{using var rejected=new BridgeClient(root,"Example","Sample");throw new Exception("Accepted link");}catch(IOException){}
        Assert(File.ReadAllText(PathOf("marker"))==BridgeClient.Marker+"|Example");
    }
    Console.WriteLine("PASS session binding, unknown result, stale ACK and symlink checks");
}finally{fixture.Delete(true);}

Assert(BridgeClient.LocalWindowsPath(@"C:\Test\Example\vcb-mailbox"));
foreach(var bad in new[]{@"\\server\share\Example\vcb-mailbox",@"//server/share",@"\\?\C:\test",@"C:relative",@"C:\Test:stream",@"C:\テスト",@"C:\a\..\b",@"C:\a.\b",@"C:\"+new string('a',247)})
    Assert(!BridgeClient.LocalWindowsPath(bad));
Console.WriteLine("PASS Windows lexical path boundary");

if(OperatingSystem.IsLinux()){
    var tree=Directory.CreateTempSubdirectory();
    try{
        var real=Directory.CreateDirectory(Path.Combine(tree.FullName,"real")).FullName;
        var box=Directory.CreateDirectory(Path.Combine(real,"Example","vcb-mailbox")).FullName;
        File.WriteAllText(Path.Combine(box,"vcb-marker"),BridgeClient.Marker+"|Example");
        var alias=Directory.CreateSymbolicLink(Path.Combine(tree.FullName,"alias"),real);
        try{
            using var rejected=new BridgeClient(Path.Combine(alias.FullName,"Example","vcb-mailbox"),"Example","Sample");
            throw new Exception("Followed linked ancestor");
        }catch(IOException){}
        Assert(Directory.GetFiles(box).Length==1);
        Console.WriteLine("PASS ancestor symlink rejection");
    }finally{tree.Delete(true);}
}

var liveRoot=Directory.CreateTempSubdirectory();
try{
    var dir=Directory.CreateDirectory(Path.Combine(liveRoot.FullName,"Example","vcb-mailbox")).FullName;
    string F(string k)=>Path.Combine(dir,"vcb-"+k);
    File.WriteAllText(F("marker"),BridgeClient.Marker+"|Example");
    foreach(var app in new[]{"Sample","LsTranslate"}){
        using var live=new BridgeClient(dir,"Example",app,true);
        var pair=File.ReadAllText(F("pair")).Split('|');
        Assert(pair[0]=="P2" && pair[2]==app);
        string tag=pair[1][..16];
        string ready=$"V2|{tag}|Example|42|11|42.42.9|11|12|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|";
        File.WriteAllText(F("ready"),(ready+"dry|1").Replace("|"+tag+"|","|"+new string(tag[0]=='f'?'e':'f',16)+"|"));live.Tick();Assert(!live.Paired); // previous producer
        File.WriteAllText(F("ready"),ready+"live|1");live.Tick();Assert(live.Paired);
        live.Request("LS2","Ready?",live.Snapshot("LS2")!);
        File.WriteAllText(F("ack"),$"A1|{tag}|1|simulated");live.Tick();Assert(live.Busy);
        File.WriteAllText(F("ack"),$"A1|{tag}|1|client");live.Tick();Assert(!live.Busy && live.State=="client");
    }
    Console.WriteLine("PASS both producer labels, live mode pin and client result");
}finally{liveRoot.Delete(true);}

var zoneRoot=Directory.CreateTempSubdirectory();
try{
    var zdir=Directory.CreateDirectory(Path.Combine(zoneRoot.FullName,"Example","vcb-mailbox")).FullName;
    string ZF(string k)=>Path.Combine(zdir,"vcb-"+k);
    File.WriteAllText(ZF("marker"),BridgeClient.Marker+"|Example");
    using var zc=new BridgeClient(zdir,"Example","Sample");
    var ztoken=File.ReadAllText(ZF("pair")).Split('|')[1];
    string ztag=ztoken[..16];
    long znow()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|11|42.42.9|11|12|{znow()}|dry|1");
    zc.Tick();Assert(zc.Paired);
    var beforeZone=zc.Snapshot("PT")!;
    zc.Request("PT","Pending zone",beforeZone);
    File.WriteAllText(ZF("ack"),$"A1|{ztag}|1|changed");
    File.WriteAllText(ZF("pause"),$"Z2|{ztag}|Example|42|2|{znow()}|dry");
    File.Delete(ZF("ready"));zc.Tick();
    if(!zc.Paired || zc.Snapshot("PT")!=null)throw new Exception("Zone pause must preserve pairing but block requests");
    Assert(!zc.Busy && !File.Exists(ZF("req")) && File.Exists(ZF("pulse")) && zc.LastOutcome=="changed");
    // Same-zone return is a new epoch. Old translated snapshots cannot be re-used.
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|11|42.42.9|11|12|{znow()}|dry|2");
    File.Delete(ZF("pause"));zc.Tick();
    Assert(zc.State=="ready" && zc.Paired && zc.Snapshot("PT")!=beforeZone && zc.LastOutcome=="changed");
    try{zc.Request("PT","Stale snapshot",beforeZone);throw new Exception("Old zone snapshot accepted");}catch(InvalidOperationException){}
    zc.Request("PT","New zone",zc.Snapshot("PT")!);
    Assert(File.ReadAllText(ZF("req")).Split('|')[9]=="2");
    File.WriteAllText(ZF("ack"),$"A1|{ztag}|2|simulated");zc.Tick();Assert(!zc.Busy);
    // A whole transition may happen while the producer UI is momentarily blocked.
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|12|42.42.9|11|12|{znow()}|dry|3");
    zc.Tick();Assert(zc.Paired && zc.Snapshot("PT")!=null);
    // Explicit identity change must break the session but preserve a valid old ACK.
    zc.Request("PT","Identity change with ACK",zc.Snapshot("PT")!);
    File.WriteAllText(ZF("ack"),$"A1|{ztag}|3|simulated");
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|99|12|99.99.9|11|12|{znow()}|dry|4");
    zc.Tick();Assert(!zc.Paired && zc.Snapshot("PT")==null && zc.LastOutcome=="simulated");
    zc.Dispose();
    using var zlate=new BridgeClient(zdir,"Example","Sample",true);
    ztag=File.ReadAllText(ZF("pair")).Split('|')[1][..16];
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|11|42.42.9|11|12|{znow()}|live|1");
    zlate.Tick();zlate.Request("PT","Unknown on zone",zlate.Snapshot("PT")!);
    File.WriteAllText(ZF("pause"),$"Z2|{ztag}|Example|42|2|{znow()}|live");File.Delete(ZF("ready"));zlate.Tick();
    Assert(zlate.Paired&&!zlate.Busy&&zlate.LastOutcome=="outcome_unknown"&&zlate.Snapshot("PT")==null);
    // Late ACK is still authoritative for this retired request, never triggers retry.
    File.WriteAllText(ZF("ack"),$"A1|{ztag}|1|client");zlate.Tick();
    Assert(zlate.LastOutcome=="client"&&!zlate.Busy&&!File.Exists(ZF("req")));
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|12|42.42.9|11|12|{znow()}|live|2");File.Delete(ZF("pause"));zlate.Tick();
    Assert(zlate.Paired&&zlate.LastOutcome=="client"&&zlate.Snapshot("PT")!=null);
    // Explicit close during zone destroys both records and the sender retires within 2 seconds.
    File.WriteAllText(ZF("pause"),$"Z2|{ztag}|Example|42|3|{znow()}|live");File.Delete(ZF("ready"));zlate.Tick();
    File.Delete(ZF("pause"));zlate.Tick();System.Threading.Thread.Sleep(2100);zlate.Tick();
    Assert(!zlate.Paired&&zlate.Snapshot("PT")==null&&!File.Exists(ZF("pulse")));
    zlate.Dispose();
    using var zexpired=new BridgeClient(zdir,"Example","Sample");
    ztag=File.ReadAllText(ZF("pair")).Split('|')[1][..16];
    File.WriteAllText(ZF("ready"),$"V2|{ztag}|Example|42|11|42.42.9|11|12|{znow()}|dry|1");zexpired.Tick();
    File.WriteAllText(ZF("pause"),$"Z2|{ztag}|Example|42|2|{znow()-120}|dry");File.Delete(ZF("ready"));zexpired.Tick();
    Assert(!zexpired.Paired&&!File.Exists(ZF("pulse")));
    Console.WriteLine("PASS zone pause, pending invalidation, same-zone epoch, missed transition, identity revoke, late ACK, close and expiry");
}finally{zoneRoot.Delete(true);}

// VCB1 must never accidentally pair after the update.
var legacy=Directory.CreateTempSubdirectory();
try{
    var f=Directory.CreateDirectory(Path.Combine(legacy.FullName,"Example","vcb-mailbox")).FullName;
    File.WriteAllText(Path.Combine(f,"vcb-marker"),"VANA-CHAT-BRIDGE/1|Example");
    try{using var old=new BridgeClient(f,"Example","Sample");throw new Exception("Accepted VCB1 marker");}catch(IOException){}
    if(Directory.EnumerateFiles(f).Count()!=1)throw new Exception("Legacy mailbox modified");
    Console.WriteLine("PASS VCB1 marker rejected without modifying legacy mailbox");
}finally{legacy.Delete(true);}

// Producer-side boundary cases: protocol errors must fail closed, not rely on receiver rejection.
var failures=0;
void GuardCase(string title,Action<BridgeClient,Action<string,string?>,string> run)
{
    var t=Directory.CreateTempSubdirectory();
    try {
        var p=Directory.CreateDirectory(Path.Combine(t.FullName,"Example","vcb-mailbox")).FullName;
        void put(string k,string? v){var f=Path.Combine(p,"vcb-"+k);if(v==null)File.Delete(f);else File.WriteAllText(f,v);}
        put("marker","VANA-CHAT-BRIDGE/2|Example");
        using var c=new BridgeClient(p,"Example","Sample");
        string tag=File.ReadAllText(Path.Combine(p,"vcb-pair")).Split('|')[1][..16];
        string ready=$"V2|{tag}|Example|42|11|42.42.9|11|12|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|dry|1";
        put("ready",ready);c.Tick();
        if(!c.Paired)throw new Exception("fixture did not pair");
        run(c,put,tag);
        Console.WriteLine("PASS "+title);
    }catch(Exception e){Console.WriteLine("FAIL "+title+": "+e.Message);failures++;}
    finally{t.Delete(true);}
}
long UnixNow()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
string ReadyRecord(string tag,int zone,int epoch,string actor="Example",string mode="dry")=>$"V2|{tag}|{actor}|42|{zone}|42.42.9|11|12|{UnixNow()}|{mode}|{epoch}";
string PauseRecord(string tag,int age=0)=>$"Z2|{tag}|Example|42|2|{UnixNow()-age}|dry";
GuardCase("unannounced same-epoch zone change rejects snapshots and pairing",(c,put,tag)=>{
    put("ready",ReadyRecord(tag,12,1));
    bool rejected=c.Snapshot("PT")==null;
    c.Tick();
    if(!rejected || c.Paired || c.Snapshot("PT")!=null)throw new Exception("same epoch zone change accepted");
});
GuardCase("present wrong mode after pause is not absence and cannot resume",(c,put,tag)=>{
    put("pause",PauseRecord(tag)); // old ready may overlap pause publication, still safe.
    c.Tick();if(!c.Paired||c.Snapshot("PT")!=null)throw new Exception("valid pause overlap rejected");
    put("ready",ReadyRecord(tag,12,2,mode:"live"));put("pause",null);c.Tick();
    bool disconnected=!c.Paired;
    put("ready",ReadyRecord(tag,12,2));c.Tick();
    if(!disconnected||c.Paired)throw new Exception("invalid ready treated as transient absence");
});
GuardCase("corrupt present ready after pause cannot resume",(c,put,tag)=>{
    put("pause",PauseRecord(tag));put("ready",null);c.Tick();
    put("ready",new string('x',513));put("pause",null);c.Tick();
    bool disconnected=!c.Paired;
    put("ready",ReadyRecord(tag,12,2));c.Tick();
    if(!disconnected||c.Paired)throw new Exception("malformed present ready treated as absence");
});
GuardCase("late observed pause honors absolute 120 second deadline",(c,put,tag)=>{
    put("pause",PauseRecord(tag,80));put("ready",null);c.Tick();
    if(!c.Paired)throw new Exception("valid 80 second pause rejected");
    // Move only the monotonic test timestamp beyond the remaining ~40 seconds.
    // A wrongly restarted full 120-second budget would still pass the next resume.
    typeof(BridgeClient).GetField("suspendedAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(c,System.Diagnostics.Stopwatch.GetTimestamp()-41*System.Diagnostics.Stopwatch.Frequency);
    put("ready",ReadyRecord(tag,12,2));put("pause",null);c.Tick();
    if(c.Paired)throw new Exception("resumed after receiver pause deadline");
});
GuardCase("same epoch zone change with matching ACK preserves outcome",(c,put,tag)=>{
    c.Request("PT","Test acknowledged",c.Snapshot("PT")!);
    put("ack",$"A1|{tag}|1|simulated");put("ready",ReadyRecord(tag,12,1));c.Tick();
    if(c.Paired||c.LastOutcome!="simulated")throw new Exception("terminal ACK lost");
});
GuardCase("rewritten pause timestamp cannot extend an existing suspension",(c,put,tag)=>{
    put("pause",PauseRecord(tag,10));put("ready",null);c.Tick();
    if(!c.Paired)throw new Exception("valid pause rejected");
    put("pause",PauseRecord(tag));c.Tick();
    if(c.Paired)throw new Exception("rewritten pause timestamp accepted");
});
GuardCase("new ready can precede valid pause removal",(c,put,tag)=>{
    put("pause",PauseRecord(tag));c.Tick();
    put("ready",ReadyRecord(tag,12,2));c.Tick();
    if(!c.Paired||c.Snapshot("PT")!=null)throw new Exception("ready overlap either ended or permitted requests");
    put("pause",null);c.Tick();
    if(!c.Paired||c.Snapshot("PT")==null)throw new Exception("valid overlap didn't resume");
});
foreach(var fields in new[]{
    "42|12||11|12",       // empty PT
    "42|12|42.42.9|11.2|12", // dotted LS1
    "+42|12|42.42.9|11|12", // noncanonical ID
    "42|+12|42.42.9|11|12", // noncanonical zone
    "42|12|42.42.42|11|12", // repeated PT member
    "42|12|9.9.10|11|12"    // self absent
}){
    GuardCase("malformed ready on resume "+fields,(c,put,tag)=>{
        put("pause",PauseRecord(tag));put("ready",null);c.Tick();
        put("ready",$"V2|{tag}|Example|{fields}|{UnixNow()}|dry|2");put("pause",null);c.Tick();
        if(c.Paired||c.Snapshot("PT")!=null)throw new Exception("malformed ready accepted");
    });
}
foreach(var remove in new[]{false,true}){
    GuardCase("next-epoch zone mutation while pause "+(remove?"removed":"present"),(c,put,tag)=>{
        put("pause",PauseRecord(tag));put("ready",null);c.Tick();
        put("ready",ReadyRecord(tag,12,2));c.Tick();
        if(!c.Paired||c.Snapshot("PT")!=null)throw new Exception("first next-epoch overlap invalid");
        put("ready",ReadyRecord(tag,13,2));if(remove)put("pause",null);c.Tick();
        if(c.Paired)throw new Exception("same next-epoch zone changed");
    });
}
foreach(var fault in new[]{"ready","pause"}){
    GuardCase("snapshot-observed malformed "+fault+" permanently invalidates pairing",(c,put,tag)=>{
        var before=c.Snapshot("PT")!;
        put(fault,"bad-record");
        bool blocked=c.Snapshot("PT")==null;
        if(fault=="ready")put("ready",ReadyRecord(tag,11,1));else put("pause",null);
        bool accepted=false;
        try{c.Request("PT","Old draft",before);accepted=true;}catch(InvalidOperationException){}
        if(!blocked||accepted||c.Paired||c.Snapshot("PT")!=null)throw new Exception("connection reused after observed fault");
    });
}
GuardCase("snapshot-observed wrong identity is not recoverable",(c,put,tag)=>{
    var before=c.Snapshot("PT")!;
    put("ready",ReadyRecord(tag,11,1,actor:"Other"));
    if(c.Snapshot("PT")!=null)throw new Exception("wrong identity not blocked");
    put("ready",ReadyRecord(tag,11,1));
    if(c.Paired||c.Snapshot("PT")!=null)throw new Exception("paired again after wrong identity");
});
GuardCase("snapshot-observed valid pause pins invalidation before Tick",(c,put,tag)=>{
    var before=c.Snapshot("PT")!;
    put("pause",PauseRecord(tag));
    if(c.Snapshot("PT")!=null||!c.Paired)throw new Exception("valid pause did not block safely");
    put("pause",null);
    if(c.Snapshot("PT")!=null)throw new Exception("old zone snapshot accepted after observed pause");
    put("ready",ReadyRecord(tag,12,2));c.Tick();
    if(!c.Paired||c.Snapshot("PT")==null||c.Snapshot("PT")==before)throw new Exception("fresh epoch did not resume");
});
GuardCase("snapshot-observed newer epoch cannot roll back to old ready",(c,put,tag)=>{
    var before=c.Snapshot("PT")!;
    put("ready",ReadyRecord(tag,12,2));
    if(c.Snapshot("PT")!=null)throw new Exception("new epoch requires fresh snapshot");
    put("ready",ReadyRecord(tag,11,1));
    if(c.Snapshot("PT")!=null||c.Paired)throw new Exception("old epoch re-used after newer observation");
});
GuardCase("missing ready observed by snapshot retires old draft",(c,put,tag)=>{
    var before=c.Snapshot("PT")!;
    put("ready",null);
    if(c.Snapshot("PT")!=null)throw new Exception("missing ready not blocked");
    put("ready",ReadyRecord(tag,11,1));
    bool accepted=false;
    try{c.Request("PT","Old draft",before);accepted=true;}catch(InvalidOperationException){}
    if(c.Paired||accepted)throw new Exception("paired after observed disconnect");
});
GuardCase("snapshot disconnect retains late matching terminal ACK",(c,put,tag)=>{
    c.Request("PT","Pending old request",c.Snapshot("PT")!);
    put("pause",PauseRecord(tag));put("ready",null);c.Tick();
    if(c.LastOutcome!="outcome_unknown")throw new Exception("pending result did not retire");
    put("ready",ReadyRecord(tag,12,2));put("pause",null);c.Tick();
    if(!c.Paired)throw new Exception("valid epoch did not resume");
    put("ack",$"A1|{tag}|1|simulated");
    put("ready","invalid");
    c.Snapshot("PT");
    if(c.Paired||c.LastOutcome!="simulated")throw new Exception("terminal ACK lost by snapshot disconnect");
});
foreach(var mode in new[]{"wrong-mode","malformed","prior-tag"}){
    var initial=Directory.CreateTempSubdirectory();
    try{
        var p=Directory.CreateDirectory(Path.Combine(initial.FullName,"Example","vcb-mailbox")).FullName;
        string F(string k)=>Path.Combine(p,"vcb-"+k);
        File.WriteAllText(F("marker"),"VANA-CHAT-BRIDGE/2|Example");
        using var c=new BridgeClient(p,"Example","Sample");
        var tag=File.ReadAllText(F("pair")).Split('|')[1][..16];
        var prior=new string(tag[0]=='f'?'e':'f',16);
        File.WriteAllText(F("ready"),mode switch {
            "wrong-mode"=>ReadyRecord(tag,11,1,mode:"live"),
            "malformed"=>"bad-record",
            _=>ReadyRecord(prior,11,1,mode:"live")
        });
        c.Tick();
        if(c.Paired)throw new Exception("bad startup ready paired");
        var pulsePresent=File.Exists(F("pulse"));
        File.WriteAllText(F("ready"),ReadyRecord(tag,11,1));c.Tick();
        if(mode=="prior-tag"){
            if(!pulsePresent||!c.Paired)throw new Exception("normal prior-session handoff rejected");
        }else if(pulsePresent||c.Paired)throw new Exception("invalid current startup recording didn't revoke pairing attempt");
        Console.WriteLine("PASS startup "+mode);
    }catch(Exception e){Console.WriteLine("FAIL startup "+mode+": "+e.Message);failures++;}
    finally{initial.Delete(true);}
}
foreach(var live in new[]{false,true})foreach(var age in new[]{28,31}){
    var timed=Directory.CreateTempSubdirectory();
    try{
        var p=Directory.CreateDirectory(Path.Combine(timed.FullName,"Example","vcb-mailbox")).FullName;
        string F(string k)=>Path.Combine(p,"vcb-"+k);
        File.WriteAllText(F("marker"),"VANA-CHAT-BRIDGE/2|Example");
        using var c=new BridgeClient(p,"Example","Sample",live);
        var tag=File.ReadAllText(F("pair")).Split('|')[1][..16];
        // Simulate an initial UI stall without a 31-second wall-clock sleep.
        var started=typeof(BridgeClient).GetField("pairedAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        started.SetValue(c,System.Diagnostics.Stopwatch.GetTimestamp()-age*System.Diagnostics.Stopwatch.Frequency);
        File.WriteAllText(F("ready"),ReadyRecord(tag,11,1,mode:live?"live":"dry"));c.Tick();
        if(c.Paired!=(age<30)||File.Exists(F("pulse"))!=(age<30))throw new Exception("initial pair deadline ignored");
        Console.WriteLine($"PASS initial pair deadline age={age} live={live}");
    }catch(Exception e){Console.WriteLine($"FAIL initial pair deadline age={age} live={live}: {e.Message}");failures++;}
    finally{timed.Delete(true);}
}
// A producer snapshot is a local, non-portable grant for one observed destination.
foreach(var channel in new[]{"PT","LS1","LS2"}){
    foreach(var observation in new[]{"tick","snapshot","unavailable"}){
        GuardCase($"observed destination ABA {channel} via {observation}",(c,put,tag)=>{
            var old=c.Snapshot(channel)!;
            var unaffected=c.Snapshot(channel=="PT"?"LS1":"PT")!;
            var a=ReadyRecord(tag,11,1);
            var fields=a.Split('|');int k=channel=="PT"?5:channel=="LS1"?6:7;
            fields[k]=observation=="unavailable"?"-":channel=="PT"?"42.42.10":"75";
            put("ready",string.Join("|",fields));
            if(observation=="snapshot")c.Snapshot(channel=="PT"?"LS1":"PT");else c.Tick();
            put("ready",ReadyRecord(tag,11,1));c.Tick();
            bool denied=false;try{c.Request(channel,"Old draft",old);}catch(InvalidOperationException){denied=true;}
            if(!denied||!c.Paired||c.Snapshot(channel)==old||c.Snapshot(channel=="PT"?"LS1":"PT")!=unaffected)
                throw new Exception("ABA reused old draft or invalidated unrelated channel");
            c.Request(channel,"Fresh draft",c.Snapshot(channel)!);
            if(!c.Busy)throw new Exception("fresh draft rejected");
        });
    }
}
var repair=Directory.CreateTempSubdirectory();
try{
    var p=Directory.CreateDirectory(Path.Combine(repair.FullName,"Example","vcb-mailbox")).FullName;
    string F(string k)=>Path.Combine(p,"vcb-"+k);
    File.WriteAllText(F("marker"),BridgeClient.Marker+"|Example");
    string old;
    using(var c=new BridgeClient(p,"Example","Sample")){
        string tag=File.ReadAllText(F("pair")).Split('|')[1][..16];
        File.WriteAllText(F("ready"),ReadyRecord(tag,11,1));c.Tick();
        old=c.Snapshot("PT")!;
    }
    using(var c=new BridgeClient(p,"Example","Sample")){
        string tag=File.ReadAllText(F("pair")).Split('|')[1][..16];
        File.WriteAllText(F("ready"),ReadyRecord(tag,11,1));c.Tick();
        bool denied=false;try{c.Request("PT","Old session draft",old);}catch(InvalidOperationException){denied=true;}
        if(!denied||!c.Paired||c.Snapshot("PT")==old)throw new Exception("old session snapshot accepted");
        c.Request("PT","Fresh session draft",c.Snapshot("PT")!);
        if(!c.Busy||File.ReadAllText(F("req")).Split('|').Length!=11)throw new Exception("wire format changed");
    }
    Console.WriteLine("PASS explicit re-pair snapshot binding");
}catch(Exception e){Console.WriteLine("FAIL explicit re-pair snapshot binding: "+e.Message);failures++;}
finally{repair.Delete(true);}
foreach(var obs in new[]{"tick","snapshot"})foreach(var fault in new[]{"epoch-skip","monotonic-expired","wall-expired"}){
    GuardCase($"missed transition {fault} via {obs}",(c,put,tag)=>{
        if(fault=="monotonic-expired")
            typeof(BridgeClient).GetField("pairedAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(c,System.Diagnostics.Stopwatch.GetTimestamp()-121*System.Diagnostics.Stopwatch.Frequency);
        if(fault=="wall-expired"){
            var field=typeof(BridgeClient).GetField("lastReadyWall",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            if(field!=null)field.SetValue(c,UnixNow()-121);
        }
        put("ready",ReadyRecord(tag,12,fault=="epoch-skip"?3:2));
        if(obs=="tick")c.Tick();else c.Snapshot("PT");
        if(c.Paired)throw new Exception("unbounded missed transition preserved pairing");
    });
}
GuardCase("short missed transition remains usable",(c,put,tag)=>{
    var old=c.Snapshot("PT")!;
    put("ready",ReadyRecord(tag,12,2));c.Snapshot("PT");c.Tick();
    if(!c.Paired||c.Snapshot("PT")==null||c.Snapshot("PT")==old)throw new Exception("valid next epoch failed");
});
GuardCase("party slot reorder is a changed binding, not an invalid player ID order",(c,put,tag)=>{
    var old=c.Snapshot("PT")!;
    put("ready",ReadyRecord(tag,11,1).Replace("|42.42.9|","|42.9.42|"));
    c.Tick();
    bool denied=false;try{c.Request("PT","Old ordered draft",old);}catch(InvalidOperationException){denied=true;}
    if(!c.Paired||!denied||c.Snapshot("PT")==old)throw new Exception("slot order change reused old binding");
    c.Request("PT","New ordered draft",c.Snapshot("PT")!);
    if(!c.Busy)throw new Exception("new valid ordered draft blocked");
});
GuardCase("opportunistic snapshot does not extend missed-transition heartbeat budget",(c,put,tag)=>{
    var started=typeof(BridgeClient).GetField("pairedAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
    started.SetValue(c,System.Diagnostics.Stopwatch.GetTimestamp()-121*System.Diagnostics.Stopwatch.Frequency);
    if(c.Snapshot("PT")==null)throw new Exception("fresh same-epoch ready unavailable");
    put("ready",ReadyRecord(tag,12,2));c.Tick();
    if(c.Paired)throw new Exception("snapshot extended heartbeat budget");
});
foreach(var fault in new[]{"wrong-mode","malformed","next-zone-changed"}){
    GuardCase("first snapshot pause/ready overlap "+fault,(c,put,tag)=>{
        put("pause",PauseRecord(tag));
        put("ready",fault=="wrong-mode"?ReadyRecord(tag,12,2,mode:"live"):
            fault=="malformed"?"bad-ready":ReadyRecord(tag,12,2));
        if(c.Snapshot("PT")!=null)throw new Exception("requests permitted during pause");
        if(fault=="next-zone-changed"&&!c.Paired)throw new Exception("valid overlap rejected");
        if(fault!="next-zone-changed"&&c.Paired)throw new Exception("malformed overlapping ready preserved pairing");
        put("ready",ReadyRecord(tag,13,2));put("pause",null);c.Tick();
        if(c.Paired)throw new Exception("changed or invalid first overlap accepted");
    });
}
GuardCase("first snapshot valid pause/next ready overlap resumes at same pinned zone",(c,put,tag)=>{
    put("pause",PauseRecord(tag));put("ready",ReadyRecord(tag,12,2));
    if(c.Snapshot("PT")!=null||!c.Paired)throw new Exception("valid pause overlap blocked pairing");
    put("pause",null);c.Tick();
    if(!c.Paired||c.Snapshot("PT")==null)throw new Exception("valid same zone failed to resume");
});
foreach(var overlap in new[]{false,true})foreach(var observe in new[]{"tick","snapshot"}){
    GuardCase($"first pause after stale heartbeat {overlap} via {observe}",(c,put,tag)=>{
        typeof(BridgeClient).GetField("pairedAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(c,System.Diagnostics.Stopwatch.GetTimestamp()-121*System.Diagnostics.Stopwatch.Frequency);
        put("pause",PauseRecord(tag));put("ready",overlap?ReadyRecord(tag,12,2):null);
        if(observe=="tick")c.Tick();else c.Snapshot("PT");
        if(c.Paired)throw new Exception("stale initial heartbeat accepted");
    });
}
foreach(var overlap in new[]{false,true})foreach(var observe in new[]{"tick","snapshot"}){
    GuardCase($"initial pause exact wall deadline {overlap} via {observe}",(c,put,tag)=>{
        typeof(BridgeClient).GetField("lastReadyWall",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(c,UnixNow()-120);
        put("pause",PauseRecord(tag));put("ready",overlap?ReadyRecord(tag,12,2):null);
        if(observe=="tick")c.Tick();else c.Snapshot("PT");
        if(c.Paired)throw new Exception("expired wall clock heartbeat accepted");
    });
}
if(failures!=0)throw new Exception($"{failures} producer guard regression(s)");
