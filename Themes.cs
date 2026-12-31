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
        new Theme(false,"Teal",  "#007970","#00655D","#474FA6","#C1EEE5","#12A394"),
        new Theme(false,"Blue",  "#205FC9","#124EAA","#6E389D","#CFE3FF","#387EE3"),
        new Theme(false,"Violet","#7441BE","#6125A7","#075F78","#E7D6FF","#9351DA"),
        new Theme(true, "Teal",  "#00796F","#6BF6D9","#C5C5FF","#10463F","#36D5B7"),
        new Theme(true, "Blue",  "#265FC3","#9BCEFF","#E1BCFF","#163B68","#51A9FF"),
        new Theme(true, "Violet","#7341C1","#E0BEFF","#78E1EC","#422566","#C387FF")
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
        while(Luminance(button)>.165)button=Blend(button,Colors.Black,.08);
        var text=night?accent:button;
        if(night){while(Luminance(text)<.55)text=Blend(text,Colors.White,.12);}
        else {while(Luminance(text)>.10)text=Blend(text,Colors.Black,.08);}
        var tint=Blend(night?Color.FromRgb(15,20,29):Colors.White,button,night?.45:.17);
        return new Theme(night,"System",Hex(button),Hex(text),night?"#D4C9FF":"#493C99",Hex(tint),Hex(Blend(text,tint,.18)));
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
        var accent=(Color)ColorConverter.ConvertFromString(t.Accent);
        var paper=dark?Color.FromRgb(8,10,18):Colors.White;
        var surface=Blend(dark?Color.FromRgb(17,20,30):Colors.White,accent,dark?.22:.035);
        var header=new LinearGradientBrush(accent,Blend(accent,Colors.Black,dark?.32:.22),0);
        header.Freeze();
        Window.Resources["Header"]=header;
        SetColor("Page",Hex(Blend(paper,accent,.16)));
        SetColor("Surface",Hex(surface));
        SetColor("Ink",dark?"#F6F7FF":"#142039");
        SetColor("Muted",dark?"#C1CDE0":"#40506B");
        SetColor("Edge",Hex(Blend(surface,accent,dark?.68:.31)));
        SetColor("Divider",Hex(Blend(surface,accent,dark?.28:.12)));
        SetColor("Hover",Hex(Blend(surface,accent,dark?.29:.10)));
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
