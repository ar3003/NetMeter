using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace NetMeter {
public partial class PanelWindow {
    const string Preferences=@"HKEY_CURRENT_USER\Software\NetMeter";
    sealed class Theme {
        public string Name,Accent,Text,Upload,Tint,Bar;
        public bool Dark;
        public Theme(bool dark,string name,string accent,string text,string upload,string tint,string bar){
            Dark=dark; Name=(dark?"Dark":"Light")+" · "+name;
            Accent=accent;Text=text;Upload=upload;Tint=tint;Bar=bar;
        }
    }
    static readonly Theme[] themes={
        new Theme(false,"System","","","","",""){Name="System"},
        new Theme(false,"Teal",  "#087F79","#00756C","#515EC1","#E6F6F3","#51BAB1"),
        new Theme(false,"Blue",  "#205FC9","#1858B0","#7852B7","#EAF2FF","#639FED"),
        new Theme(false,"Violet","#7441BE","#7138B2","#146F83","#F2ECFF","#AD89EB"),
        new Theme(true, "Teal",  "#087872","#5CDECC","#ACB5FF","#143737","#41BDAE"),
        new Theme(true, "Blue",  "#265FC3","#87BEFF","#D2ACFF","#192F50","#68A4F4"),
        new Theme(true, "Violet","#7341C1","#CAA7FF","#69D6E5","#302548","#AF87FC")
    };
    static object ReadPreference(string key,string name){
        try{return Registry.GetValue(key,name,null);}
        catch(System.Security.SecurityException){}
        catch(UnauthorizedAccessException){}
        catch(System.IO.IOException){}
        return null;
    }
    static Color Blend(Color a,Color b,double ratio){
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*ratio),(byte)(a.G+(b.G-a.G)*ratio),(byte)(a.B+(b.B-a.B)*ratio));
    }
    static string Hex(Color c){return String.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
    static double Luminance(Color c){return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB;}
    static Theme WindowsTheme(){
        const string root=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\";
        bool night=Object.Equals(ReadPreference(root+@"CurrentVersion\Themes\Personalize","AppsUseLightTheme"),0);
        var raw=ReadPreference(root+"DWM","AccentColor");
        if(!(raw is int))return themes[night?4:1];
        int abgr=(int)raw;
        var accent=Color.FromRgb((byte)abgr,(byte)(abgr>>8),(byte)(abgr>>16));
        var button=accent;
        // Keep the white Start label and the smaller colored amounts readable.
        while(Luminance(button)>.18)button=Blend(button,Colors.Black,.08);
        var text=night?accent:button;
        if(night){while(Luminance(text)<.45)text=Blend(text,Colors.White,.12);}
        else {while(Luminance(text)>.14)text=Blend(text,Colors.Black,.08);}
        var tint=Blend(night?Color.FromRgb(25,35,50):Colors.White,text,night?.13:.08);
        return new Theme(night,"System",Hex(button),Hex(text),night?"#C1B6FF":"#574CB0",Hex(tint),Hex(Blend(text,tint,.28)));
    }
    bool refreshPending;
    IntPtr OnWindowsSetting(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
        if((msg==0x1A || msg==0x320 || msg==0x31A) && !refreshPending){
            refreshPending=true;
            Window.Dispatcher.BeginInvoke(new Action(delegate{
                refreshPending=false;
                if(exiting || Find<ComboBox>("Theme").SelectedIndex!=0)return;
                ApplyTheme(themes[0]);
                if(about!=null)TitleTheme(about);
                if(closePrompt!=null)TitleTheme(closePrompt);
                Draw(displayed);
            }));
        }
        return IntPtr.Zero;
    }
    bool dark;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    void TitleTheme(Window window){
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero)return;
        int value=dark?1:0;
        if(DwmSetWindowAttribute(handle,20,ref value,4)!=0)
            DwmSetWindowAttribute(handle,19,ref value,4);
    }
    Brush Paint(string key){return (Brush)Window.Resources[key];}
    void SetColor(string key,string hex){Window.Resources[key]=ColorOf(hex);}
    void SetupThemes(){
        var picker=Find<ComboBox>("Theme");
        var saved=ReadPreference(Preferences,"Theme") as string;
        foreach(var theme in themes){
            var swatch=new Border{Width=26,Height=19,CornerRadius=new CornerRadius(5),
                BorderThickness=new Thickness(1),BorderBrush=ColorOf("#8092A8"),
                Background=ColorOf(theme.Dark?"#162132":"#FFFFFF"),Margin=new Thickness(0,0,10,0)};
            if(theme==themes[0]){
                swatch.Background=Brushes.Transparent;
                swatch.BorderThickness=new Thickness(0);
                var monitor=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,1 H21 V14 H1 Z M11,14 V18 M5,18 H17"),
                    StrokeThickness=1.6,HorizontalAlignment=HorizontalAlignment.Center};
                monitor.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Muted");
                swatch.Child=monitor;
            }else swatch.Child=new System.Windows.Shapes.Ellipse{Width=11,Height=11,Fill=ColorOf(theme.Text)};
            var label=new TextBlock{Text=theme.Name,FontSize=14,VerticalAlignment=VerticalAlignment.Center};
            label.SetResourceReference(TextBlock.ForegroundProperty,"Ink");
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            content.Children.Add(swatch);content.Children.Add(label);
            var item=new ComboBoxItem{Content=content};
            System.Windows.Automation.AutomationProperties.SetName(item,theme.Name);
            picker.Items.Add(item);
        }
        Window.SourceInitialized+=delegate{
            TitleTheme(Window);
            HwndSource.FromHwnd(new WindowInteropHelper(Window).Handle).AddHook(OnWindowsSetting);
        };
        picker.SelectedIndex=Math.Max(0,Array.FindIndex(themes,t=>t.Name==saved));
        ApplyTheme(themes[picker.SelectedIndex]);
        picker.SelectionChanged+=delegate{
            if(picker.SelectedIndex<0)return;
            var theme=themes[picker.SelectedIndex];
            ApplyTheme(theme);
            Draw(displayed);
            try{Registry.SetValue(Preferences,"Theme",theme.Name);}
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            catch(System.IO.IOException){}
        };
    }
    void ApplyTheme(Theme t){
        if(t==themes[0])t=WindowsTheme();
        dark=t.Dark;
        SetColor("Page",dark?"#101722":"#F3F6FA");
        SetColor("Surface",dark?"#192332":"#FFFFFF");
        SetColor("Header",dark?"#202D40":"#F8FAFD");
        SetColor("Ink",dark?"#F1F5FC":"#14283F");
        SetColor("Muted",dark?"#B0C0D6":"#526581");
        SetColor("Edge",dark?"#33455C":"#DCE4EE");
        SetColor("Divider",dark?"#2A384C":"#EAF0F5");
        SetColor("Hover",dark?"#2C3B53":"#EDF2F9");
        SetColor("Danger","#B7324B");
        SetColor("DangerLight",dark?"#462734":"#FBEAEC");
        SetColor("DangerText",dark?"#FFA6B7":"#AA273D");
        SetColor("Accent",t.Accent);
        SetColor("AccentText",t.Text);
        SetColor("Upload",t.Upload);
        SetColor("Tint",t.Tint);
        SetColor("Bar",t.Bar);
        toggle.Background=Paint(current==null?"Accent":"Danger");
        TitleTheme(Window);
    }
}
}
