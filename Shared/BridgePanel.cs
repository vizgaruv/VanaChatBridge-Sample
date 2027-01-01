using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace VanaBridge;

public sealed class BridgePanel : StackPanel, IDisposable
{
    readonly DispatcherTimer timer = new() { Interval=TimeSpan.FromMilliseconds(500) };
    readonly TextBox path=new(), actor=new(){MaxLength=16};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightCyan};
    readonly Button mockConfirm=new(){Content="Confirm mock • 模擬で確認",Visibility=Visibility.Collapsed};
    readonly string source;
    BridgeClient? client;
    bool mock;
    string? draft, previous;
    long deadline, generation;

    public event Action? CancelTranslation;
    public BridgePanel(string source,bool mockOnly=false)
    {
        this.source=source;
        Background=new SolidColorBrush(Color.FromRgb(14,27,46));
        Margin=new Thickness(0,6,0,6);
        Children.Add(new TextBlock{Text="VanaChatBridge  /  Confirm in game • ゲーム内確認必須",Foreground=Brushes.Gold,TextWrapping=TextWrapping.Wrap});
        var settings=new Expander{Header="Connection • 接続設定",Foreground=Brushes.White,IsExpanded=source=="Sample"};
        Children.Add(settings);
        var box=new StackPanel();
        settings.Content=box;
        void Field(string title,TextBox input){
            box.Children.Add(new TextBlock{Text=title,Foreground=Brushes.White});
            input.TextChanged+=(_,_)=>Stop();
            box.Children.Add(input);
        }
        Field("Mailbox folder • 接続フォルダー",path);
        Field("Character • キャラクター名",actor);
        var row=new WrapPanel();
        box.Children.Add(row);
        void Add(string label,Action click){
            var b=new Button{Content=label,Padding=new Thickness(8,4,8,4),Margin=new Thickness(2)};
            b.Click+=(_,_)=>Safe(click);
            row.Children.Add(b);
        }
        if(!mockOnly) Add("Pair SIM • 模擬接続",()=>{ Stop(); client=new BridgeClient(path.Text,actor.Text,source); Refresh(); });
        if(!mockOnly) Add("LIVE • 承認後のみ",()=>{
            if(MessageBox.Show("Only after staff approval. Request LIVE pairing? This is not proof of approval.\n運営承認後のみ。実送信の接続を要求しますか？ この設定は承認の証明ではありません。",
                "VanaChatBridge",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            Stop();client=new BridgeClient(path.Text,actor.Text,source,true);Refresh();
        });
        Add("Stop • 停止",Stop);
        Add("Offline mock • 単体テスト",()=>{Stop();mock=true;Refresh();});
        Children.Add(status);
        var cancel=new Button{Content="Cancel request • 依頼取消",MinHeight=32};
        cancel.Click+=(_,_)=>{CancelTranslation?.Invoke();Cancel();};
        Children.Add(cancel);
        Children.Add(mockConfirm);
        mockConfirm.Click+=(_,_)=>{
            if(draft!=null) Finish(Environment.TickCount64<deadline?"Simulated • 模擬完了":"Expired • 期限切れ");
        };
        timer.Tick+=(_,_)=>Safe(()=>{
            if(draft!=null && Environment.TickCount64>=deadline) Finish("Expired • 期限切れ");
            if(client!=null){client.Tick();Refresh();}
        });
        timer.Start();
        Refresh();
    }
    void Safe(Action run){
        try{run();}
        catch(Exception){Stop();status.Text="Connection error • 通信エラー／結果不明。自動再送なし";}
    }
    void Refresh(){
        status.Foreground=client?.Live==true?Brushes.Gold:Brushes.LightCyan;
        status.Text=mock?"Offline mock • 単体テスト接続中":client==null?"Stopped • 停止中":
            (client.Live?"LIVE 実送信 / ":"SIM 模擬 / ")+$"{client.Identity}   {client.State}   "+(client.State=="pairing"?"Compare • 照合 "+client.Code:client.State switch{
                "ready"=>"接続中","zoning"=>"エリア移動中：送信停止","zoning_unknown"=>"エリア移動中：前の依頼結果不明・再送なし","ready_after_unknown"=>"接続復帰：前の依頼結果不明・再送なし","offered"=>"確認待ち","cancel_requested"=>"取消要求中","cancelled"=>"取消済み",
                "client"=>"Client request only • クライアント処理依頼済・到達未確認","simulated"=>"模擬完了","expired"=>"期限切れ","rejected"=>"拒否","changed"=>"宛先変更",
                "disconnected"=>"切断","stopped"=>"停止",_=>"結果不明・再送なし"});
        if(client?.LastOutcome is string outcome && outcome!=client.State)
            status.Text += "\n前回の結果: "+(outcome switch {"client"=>"処理依頼済・到達未確認","simulated"=>"模擬完了","changed"=>"移動・宛先変更で取消","cancelled"=>"取消済み","expired"=>"期限切れ","outcome_unknown"=>"結果不明・再送なし",_=>outcome});
    }
    void Finish(string message){
        draft=null;mockConfirm.Visibility=Visibility.Collapsed;status.Text=message;
    }
    void Stop(){
        ++generation;
        var old=client;client=null;mock=false;
        try{old?.Dispose();}catch(Exception){}
        Finish(old?.State=="outcome_unknown"||old?.LastOutcome=="outcome_unknown"?"Unknown • 結果不明":"Stopped • 停止中");
    }
    public void Cancel(){
        Safe(()=>{
            if(draft!=null) Finish("Cancelled • 取消済み");
            if(client?.Busy==true){client.Cancel();Refresh();}
        });
    }
    public string? Snapshot(string channel){
        string? value=null;
        Safe(()=>{
            string? dest=mock && draft==null?channel:client?.Snapshot(channel);
            if(dest!=null)value=generation+"|"+dest;
        });
        return value;
    }
    public bool Request(string channel,string text,string? snapshot){
        if(snapshot==null || snapshot!=Snapshot(channel) || !BridgeClient.ValidBody(text) || previous==channel+"|"+text)return false;
        bool accepted=false;
        Safe(()=>{
            if(mock){
                draft=channel+"    "+text;
                deadline=Environment.TickCount64+30000;
                status.Text=$"Mock • 確認待ち  {text.Length}/100 B\n{draft}";
                mockConfirm.Visibility=Visibility.Visible;
            }else{
                try { client!.Request(channel,text,snapshot[(snapshot.IndexOf('|')+1)..]); }
                catch(InvalidOperationException){Refresh();return;}
                Refresh();
            }
            previous=channel+"|"+text;accepted=true;
        });
        return accepted;
    }
    public void Dispose(){timer.Stop();Stop();}
}
