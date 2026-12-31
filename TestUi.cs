using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.IO;
using NetMeter;
class TestUi {
 [STAThread] static void Main(){
  string dir=AppDomain.CurrentDomain.BaseDirectory;
  using(var log=new StreamWriter(dir+"ui-test.txt")){
   log.AutoFlush=true;
   try {
    var app=new Application();
    var view=new PanelWindow();
    var win=view.Window;
    win.ShowInTaskbar=false;win.WindowStyle=WindowStyle.None;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-5000;win.Top=-5000;
    win.ContentRendered+=async (s,e)=>{
     try{
      var cmd=(Button)win.FindName("Toggle");
      var field=(TextBox)win.FindName("Seconds");
      Action click=()=>cmd.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      log.WriteLine("default "+field.Text);
      field.Text="1";click();
      await System.Threading.Tasks.Task.Delay(1700);
      log.WriteLine("started "+((TextBlock)win.FindName("State")).Text);
      var palette=(ComboBox)win.FindName("Theme");
      int original=palette.SelectedIndex;
      Action checkColors=()=>{
       string before=((TextBlock)win.FindName("Sum")).Text;
       try{
        for(int i=0;i<palette.Items.Count;i++){
         palette.SelectedIndex=i;
         if(((TextBlock)win.FindName("Sum")).Text!=before)throw new Exception("Theme changed totals.");
        }
       }finally{palette.SelectedIndex=original;}
       log.WriteLine("Theme check OK: "+palette.Items.Count+" presets, "+before);
      };
      checkColors();
      var promptTimer=new System.Windows.Threading.DispatcherTimer();
      promptTimer.Interval=TimeSpan.FromMilliseconds(350);
      promptTimer.Tick+=delegate{
       promptTimer.Stop();
       if(win.OwnedWindows.Count==1){
        var dialog=win.OwnedWindows[0];
        var minimize=dialog.FindName("Minimize") as Button;
        if(minimize!=null)minimize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else dialog.Close();
       }
      };
      promptTimer.Start();win.Close();
      await System.Threading.Tasks.Task.Delay(850);
      if(win.IsVisible)throw new Exception("Minimize did not hide the window.");
      using(var client=new System.Net.WebClient()){
       System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
       client.Proxy=null;
       log.WriteLine((await client.DownloadDataTaskAsync("https://www.microsoft.com/favicon.ico")).Length);
      }
      await System.Threading.Tasks.Task.Delay(3100);
      if(((TextBlock)win.FindName("Down")).Text=="0 B")throw new Exception("No traffic recorded while hidden.");
      log.WriteLine("monitoring while minimized OK");
      win.Show();
      win.WindowState=WindowState.Normal;
      log.WriteLine("totals "+((TextBlock)win.FindName("Down")).Text+" / "+((TextBlock)win.FindName("Up")).Text);
      var source=(FrameworkElement)win.Content;
      win.UpdateLayout();
      var bmp=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);
      bmp.Render(win);
      var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
      using(var stream=File.Create(dir+"preview.png"))enc.Save(stream);
      click();await System.Threading.Tasks.Task.Delay(2100);
      log.WriteLine("stop "+((TextBlock)win.FindName("State")).Text+" "+((TextBlock)win.FindName("Sum")).Text);
      checkColors();
      win.Hide();
      if(!view.trayStart.Enabled || view.trayStop.Enabled)throw new Exception("Invalid stopped menu state.");
      field.Text="5";view.trayStart.PerformClick();await System.Threading.Tasks.Task.Delay(900);
      if(win.IsVisible || view.trayStart.Enabled || !view.trayStop.Enabled || ((TextBlock)win.FindName("Sum")).Text!="0 B")
          throw new Exception("Hidden Start failed.");
      log.WriteLine("restart "+((TextBlock)win.FindName("State")).Text+" "+((TextBlock)win.FindName("Sum")).Text);
      view.trayStop.PerformClick();await System.Threading.Tasks.Task.Delay(2500);
      if(win.IsVisible || !view.trayStart.Enabled || view.trayStop.Enabled || ((TextBlock)win.FindName("State")).Text!="Start")
          throw new Exception("Hidden Stop failed.");
      log.WriteLine("Tray Start and Stop OK, window stayed hidden");
     }catch(Exception ex){log.WriteLine(ex);}
     view.ExitApp();
    };
    app.Run(win);
    log.WriteLine("closed");
   }catch(Exception x){log.WriteLine(x);}
  }
 }
}
