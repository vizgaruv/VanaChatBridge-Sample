using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VanaBridge;

internal static class Program
{
    [STAThread]
    static void Main(){
        var app=new Application();
        var page=new StackPanel{Margin=new Thickness(24)};
        var win=new Window{Title="VanaChatBridge  /  Sample",Width=560,Height=680,MinWidth=390,FontSize=16,
            Background=new SolidColorBrush(Color.FromRgb(14,27,46)),Foreground=Brushes.White,
            Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        var bridge=new BridgePanel("Sample");
        page.Children.Add(bridge);
        var channel=new ComboBox{ItemsSource=new[]{"PT","LS1","LS2"},SelectedIndex=0};
        var body=new TextBox{MinHeight=76,TextWrapping=TextWrapping.Wrap,FontSize=21,Padding=new Thickness(8)};
        var hint=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Gold};
        var request=new Button{Content="Request confirmation • 確認を依頼",MinHeight=52,FontWeight=FontWeights.Bold,
            Background=Brushes.Turquoise,Margin=new Thickness(0,12,0,8)};
        page.Children.Add(new TextBlock{Text="Channel • 宛先",Margin=new Thickness(0,12,0,4)});
        page.Children.Add(channel);
        page.Children.Add(new TextBlock{Text="English • 英文  /  1–100 ASCII bytes",Margin=new Thickness(0,12,0,4)});
        page.Children.Add(body);page.Children.Add(request);page.Children.Add(hint);
        void Edit(){
            bridge.Cancel();
            hint.Text=BridgeClient.ValidBody(body.Text)?$"{body.Text.Length} / 100 B":"Check text • 英文を確認";
        }
        body.TextChanged+=(_,_)=>Edit();
        channel.SelectionChanged+=(_,_)=>Edit();
        request.Click+=(_,_)=>{
            var ch=(string)channel.SelectedItem;
            hint.Text=bridge.Request(ch,body.Text,bridge.Snapshot(ch))?"":"Check connection, duplicate or text • 接続・重複・英文を確認";
        };
        win.Closed+=(_,_)=>bridge.Dispose();
        app.Run(win);
    }
}
