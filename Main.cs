using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Interop;
using System.Reflection;
using System.Globalization;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

[assembly: AssemblyVersion("1.0.5.0")]
namespace NetMeter {
public partial class PanelWindow {
    public Window Window;
    readonly StackPanel list;
    readonly TextBox input;
    readonly Button toggle;
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>();

    Traffic current;
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    internal readonly Forms.ToolStripMenuItem trayStart=new Forms.ToolStripMenuItem("Start");
    internal readonly Forms.ToolStripMenuItem trayStop=new Forms.ToolStripMenuItem("Stop");
    Window about;
    Window closePrompt;
    bool exiting, promptPending;
    WindowState lastState=WindowState.Normal;
    bool busy;
    int seconds=5;
    Row[] displayed=new Row[0];
    static Brush ColorOf(string color){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;}
    T Find<T>(string key) where T:class {return Window.FindName(key) as T;}
    public PanelWindow(){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))Window=(Window)XamlReader.Load(s);
        list=Find<StackPanel>("Rows");input=Find<TextBox>("Seconds");toggle=Find<Button>("Toggle");
        toggle.Click+=delegate{Switch();};
        Find<Button>("About").Click+=delegate{ShowAbout();};
        Find<Button>("Less").Click+=delegate{Interval(seconds-1);};
        Find<Button>("More").Click+=delegate{Interval(seconds+1);};
        input.PreviewTextInput+=(s,e)=>{e.Handled=e.Text.Any(c=>c<'0'||c>'9');};
        input.LostKeyboardFocus+=delegate{Apply();};
        input.KeyDown+=(s,e)=>{if(e.Key==Key.Return){Apply();toggle.Focus();e.Handled=true;}};
        timer.Tick+=delegate{if(current!=null && !busy){if(current.Error!=null)Switch();else Draw(current.Snapshot());}};
        Window.Closing+=(s,e)=>{
            if(!exiting){
                e.Cancel=true;
                if(!busy && !promptPending && closePrompt==null){
                    promptPending=true;
                    Window.Dispatcher.BeginInvoke(new Action(AskToClose));
                }
                return;
            }
            timer.Stop();
            if(current!=null)current.Dispose();
        };
        Interval(5);
        SetupThemes();
        Draw(new Row[0]);
        SetupTray();
    }
    void SetupTray(){
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.Text="NetMeter — Stopped";
        menu.Items.Add("Show NetMeter",null,delegate{Restore();});
        var hide=menu.Items.Add("Hide to tray",null,delegate{Window.Hide();});
        menu.Items.Add(new Forms.ToolStripSeparator());
        trayStart.Click+=delegate{if(current==null)Switch();};
        trayStop.Click+=delegate{if(current!=null)Switch();};
        menu.Items.Add(trayStart);
        menu.Items.Add(trayStop);
        UpdateControls();
        menu.Items.Add(new Forms.ToolStripSeparator());
        var info=menu.Items.Add("About",null,delegate{Window.Dispatcher.BeginInvoke(new Action(ShowAbout));});
        var exit=menu.Items.Add("Exit",null,delegate{ExitApp();});
        menu.Opening+=delegate{
            hide.Visible=Window.IsVisible && about==null && closePrompt==null;
            info.Enabled=closePrompt==null;
            exit.Enabled=!busy;
        };
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{Restore();};
        tray.Visible=true;
        Window.StateChanged+=delegate{
            if(Window.WindowState==WindowState.Minimized)Window.Hide();
            else lastState=Window.WindowState;
        };
        Window.Closed+=delegate{
            tray.Visible=false;
            var icon=tray.Icon;
            tray.Dispose();menu.Dispose();
            if(icon!=null)icon.Dispose();
        };
    }
    internal void ExitApp(){
        if(busy || exiting)return;
        exiting=true;
        if(closePrompt!=null)closePrompt.Close();
        if(about!=null)about.Close();
        Window.Close();
    }
    void AskToClose(){
        promptPending=false;
        if(exiting || busy || !Window.IsVisible)return;
        Window dialog;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Close.xaml"))
            dialog=(Window)XamlReader.Load(stream);
        dialog.Owner=Window;
        dialog.Resources.MergedDictionaries.Add(Window.Resources);
        dialog.SourceInitialized+=delegate{TitleTheme(dialog);};
        ((TextBlock)dialog.FindName("Message")).Text=current!=null
            ?"Minimize to keep monitoring in the tray. Exit stops monitoring and clears this session."
            :"Minimize to keep NetMeter in the tray. Exit closes the app and clears this session.";
        bool quit=false,hide=false;
        ((Button)dialog.FindName("Minimize")).Click+=delegate{hide=true;dialog.Close();};
        ((Button)dialog.FindName("Exit")).Click+=delegate{quit=true;dialog.Close();};
        closePrompt=dialog;
        UpdateControls();
        try{dialog.ShowDialog();}
        finally{closePrompt=null;if(!exiting)UpdateControls();}
        if(quit)ExitApp();
        else if(hide && !exiting)Window.Hide();
    }
    void Restore(){
        if(closePrompt!=null){closePrompt.Activate();return;}
        if(about!=null)about.Close();
        Window.Show();
        Window.WindowState=lastState;
        Window.Activate();
    }
    static void OpenPage(Window owner,string url){
        try {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
        } catch(Exception){
            MessageBox.Show(owner,"Could not open the browser.\n"+url,"NetMeter",MessageBoxButton.OK,MessageBoxImage.Information);
        }
    }
    void ShowAbout(){
        if(exiting || closePrompt!=null)return;
        if(about!=null){about.Activate();return;}
        Window dialog;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("About.xaml"))
            dialog=(Window)XamlReader.Load(stream);
        if(Window.IsVisible)dialog.Owner=Window;
        else dialog.WindowStartupLocation=WindowStartupLocation.CenterScreen;
        dialog.Resources.MergedDictionaries.Add(Window.Resources);
        dialog.SourceInitialized+=delegate{TitleTheme(dialog);};
        ((Button)dialog.FindName("Profile")).Click+=delegate{OpenPage(dialog,"https://github.com/ar3003");};
        about=dialog;
        try { dialog.ShowDialog(); }
        finally { about=null; }
    }
    void Apply(){int val;Interval(int.TryParse(input.Text,out val)?val:seconds);}
    void Interval(int value){
        seconds=Math.Max(1,Math.Min(300,value));
        input.Text=seconds.ToString();
        timer.Interval=TimeSpan.FromSeconds(seconds);
        Find<Button>("Less").IsEnabled=seconds>1;Find<Button>("More").IsEnabled=seconds<300;
    }
    void Style(bool on){
        tray.Text=on?"NetMeter — Monitoring":"NetMeter — Stopped";
        Find<TextBlock>("State").Text=on?"Stop":"Start";
        toggle.Background=Paint(on?"Danger":"Accent");
        Find<System.Windows.Shapes.Path>("Symbol").Data=Geometry.Parse(on?"M0,0 H11 V11 H0Z":"M0,0 L11,6 0,12Z");
    }
    void UpdateControls(){
        toggle.IsEnabled=!busy;
        trayStart.Enabled=!busy && closePrompt==null && current==null;
        trayStop.Enabled=!busy && closePrompt==null && current!=null;
    }
    async void Switch(){
        if(busy)return;
        busy=true;UpdateControls();
        try{
            if(current==null){
                Apply();
                var session=new Traffic();
                await Task.Run(()=>session.Start());
                current=session;Style(true);
                Find<ScrollViewer>("Scroll").ScrollToTop();
                icons.Clear();
                Draw(new Row[0]);timer.Start();
            }else{
                timer.Stop();
                var session=current;
                await Task.Run(()=>session.Dispose());
                current=null;Style(false);Draw(session.Snapshot());
                if(session.Error!=null)throw new Exception(session.Error);
                if(session.Lost>0)MessageBox.Show(Window,"Windows reported lost network events. Totals may be incomplete.","NetMeter");
            }
        }catch(Exception ex){MessageBox.Show(Window,ex.Message,"NetMeter",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{busy=false;UpdateControls();}
    }
    static string Amount(long n){
        if(n<1000)return n+" B";
        string[] units={"KB","MB","GB","TB","PB","EB"};
        int index=0;double value=n/1000d;
        while(value>=999.995 && index<units.Length-1){value/=1000;index++;}
        return value.ToString("0.00",CultureInfo.InvariantCulture)+" "+units[index];
    }
    static TextBlock Label(string text,Brush color,bool bold){
        return new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center,Foreground=color,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    UIElement Icon(Row r){
        ImageSource image;
        if(!icons.TryGetValue(r.Name,out image)){
            try{
                if(!String.IsNullOrEmpty(r.File) && !r.File.StartsWith(@"\\"))
                    using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(r.File)){
                        image=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                        image.Freeze();
                    }
            }catch(Exception){}
            icons.Add(r.Name,image);
        }
        if(image!=null)return new Image{Source=image,Width=22,Height=22,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,12,0)};
        var letter=Label(r.Reason==null?r.Name.Substring(0,1).ToUpperInvariant():"?",Paint("AccentText"),true);letter.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Background=Paint("Tint"),CornerRadius=new CornerRadius(6),Width=23,Height=23,Child=letter,Margin=new Thickness(0,0,11,0)};
    }
    UIElement Entry(Row r,long total){
        var grid=new Grid();
        foreach(double w in new[]{2d,1d,1d,1.08})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
        var app=new DockPanel{Margin=new Thickness(0,0,8,0)};
        app.Children.Add(Icon(r));
        var title=Label(r.Name,Paint("Ink"),true);
        if(r.Reason==null){title.ToolTip=r.Name;app.Children.Add(title);}
        else {
            var detail=Label(r.Reason+" · "+r.Protocol,Paint("Muted"),false);
            detail.FontSize=12;
            var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            lines.Children.Add(title);lines.Children.Add(detail);app.Children.Add(lines);
            app.ToolTip=r.Name+"\n"+detail.Text+"\nWindows reported traffic, but NetMeter could not identify the application.";
        }
        grid.Children.Add(app);
        int col=0;
        foreach(var value in new[]{r.Down,r.Up,r.Total}){
            col++;
            var num=Label(Amount(value),Paint(col==1?"AccentText":col==2?"Upload":"Ink"),col==3);
            num.HorizontalAlignment=HorizontalAlignment.Right;num.ToolTip=value.ToString("N0")+" bytes";
            Grid.SetColumn(num,col);grid.Children.Add(num);
        }
        double ratio=total>0?(double)r.Total/total:0;
        var track=new Grid{Height=3,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(25,0,0,6)};
        track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});
        track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
        var fill=new Border{Background=Paint("Bar"),CornerRadius=new CornerRadius(2)};
        Grid.SetColumn(fill,1);track.Children.Add(fill);Grid.SetColumn(track,3);grid.Children.Add(track);
        var cell=new Border{Child=grid,Height=50,BorderBrush=Paint("Divider"),BorderThickness=new Thickness(0,0,0,1),Background=Brushes.Transparent};
        cell.MouseEnter+=delegate{cell.Background=Paint("Hover");};cell.MouseLeave+=delegate{cell.Background=Brushes.Transparent;};
        return cell;
    }
    public void Draw(Row[] rows){
        displayed=rows;
        long down=rows.Sum(r=>r.Down),up=rows.Sum(r=>r.Up);
        Find<TextBlock>("Down").Text=Amount(down);Find<TextBlock>("Up").Text=Amount(up);Find<TextBlock>("Sum").Text=Amount(down+up);
        var empty=Find<TextBlock>("Empty");
        empty.Visibility=rows.Length>0?Visibility.Collapsed:Visibility.Visible;
        empty.Text=current==null?"Press Start to begin":"Waiting for internet traffic…";
        list.Children.Clear();
        foreach(var r in rows)list.Children.Add(Entry(r,down+up));
        var scroll=Find<ScrollViewer>("Scroll");
        scroll.UpdateLayout();
        double padding=scroll.ComputedVerticalScrollBarVisibility==Visibility.Visible?Math.Max(2,26-SystemParameters.VerticalScrollBarWidth):26;
        foreach(Border b in list.Children)b.Padding=new Thickness(20,0,padding,0);
    }
    [STAThread] public static void Main(){
        var app=new Application();
        app.Run(new PanelWindow().Window);
    }
}
}
