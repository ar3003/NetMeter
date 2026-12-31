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
      win.WindowState=WindowState.Minimized;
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
      field.Text="5";click();await System.Threading.Tasks.Task.Delay(600);
      log.WriteLine("restart "+((TextBlock)win.FindName("State")).Text+" "+((TextBlock)win.FindName("Sum")).Text);
      click();await System.Threading.Tasks.Task.Delay(2200);
     }catch(Exception ex){log.WriteLine(ex);}
     win.Close();
    };
    app.Run(win);
    log.WriteLine("closed");
   }catch(Exception x){log.WriteLine(x);}
  }
 }
}
