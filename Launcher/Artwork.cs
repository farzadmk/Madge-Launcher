using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

partial class Launcher {
    static readonly Geometry Monogram=Geometry.Parse("M0,72 L0,0 16,0 44,34 72,0 88,0 88,72 69,72 69,32 44,61 19,32 19,72 Z");
    static readonly Geometry Tile=Geometry.Parse("M15,0 H169 Q176,0 175,7 L165,59 Q164,66 157,66 H7 Q0,66 1,59 L10,7 Q11,0 15,0 Z");
    static Brush WithAlpha(Color c,byte a){
        return new SolidColorBrush(Color.FromArgb(a,c.R,c.G,c.B));
    }
    Brush Tint(byte a){return WithAlpha(accentColor,a);}
    static void DrawM(DrawingContext dc,double x,double y,double scale,int style,Brush ink){
        dc.PushTransform(new MatrixTransform(scale,0,-.18*scale,scale,x,y));
        if(style==0 || style==1){
            dc.PushClip(Monogram);
            for(int i=0;i<96;i+=style==0?7:5){
                if(style==0)dc.DrawRectangle(ink,null,new Rect(-2,i,94,4));
                else dc.DrawLine(new Pen(ink,2.7),new Point(i,0),new Point(i-15,74));
            }
            dc.Pop();
        }else if(style==3){
            for(int i=0;i<3;i++){
                dc.PushTransform(new TranslateTransform(i*5,0));
                dc.DrawGeometry(null,new Pen(ink,1.8),Monogram);
                dc.Pop();
            }
        }else dc.DrawGeometry(ink,null,Monogram);
        dc.Pop();
    }
    Brush Banner(int n,bool selected){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var rect=new Rect(0,0,176,66);
            dc.PushClip(Tile);
            dc.DrawRectangle(selected?Mint:Paint("202936"),null,rect);
            if(pictures[n+1]!=null){
                dc.DrawRectangle(new ImageBrush(pictures[n+1]){Stretch=Stretch.UniformToFill},null,rect);
                dc.DrawRectangle(selected?Tint(212):Paint("A609101B"),null,rect);
            }else{
                DrawM(dc,n==3?93:97,-4,1.05,n,selected?WithAlpha(Colors.Black,30):Paint("20D6E6F8"));
            }
            dc.Pop();
        }
        var brush=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,176,66),Stretch=Stretch.Fill};
        brush.Freeze();return brush;
    }
    void Cards(int chosen){
        var panel=Get<System.Windows.Controls.Primitives.UniformGrid>("Presets");
        panel.Children.Clear();
        for(int i=0;i<5;i++){
            int n=i;
            bool selected=i==chosen;
            var b=Btn("",()=>UsePreset(n));b.Padding=new Thickness(0);b.Margin=new Thickness(2,0,2,0);
            b.ToolTip=i==4?"Adjust individual settings":"Use "+PresetNames[n]+" graphics settings";
            System.Windows.Automation.AutomationProperties.SetName(b,PresetNames[i]);
            var art=new Grid{Width=176,Height=66,Background=Banner(n,selected)};
            var label=Label(PresetNames[n],n==1?18:20,selected?Ink:White);
            label.FontFamily=new FontFamily("Arial Black");label.FontStyle=FontStyles.Italic;
            label.HorizontalAlignment=HorizontalAlignment.Center;label.FontWeight=FontWeights.Black;
            art.Children.Add(label);b.Content=art;panel.Children.Add(b);
        }
    }
    void Navigation(){
        var tabs=Get<StackPanel>("Tabs");tabs.Children.Clear();
        var icons=new[]{"\uE7F4","\uE7F8","\uE7FC","\uE7C3","\uE713","\uE9E9","\uE790"};
        for(int i=0;i<Sections.Length;i++){
            int n=i;var b=Btn("",()=>SelectTab(n));
            b.Height=37;b.Margin=new Thickness(0,1,0,1);b.Padding=new Thickness(0);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Width=140};
            var color=i==section?Accent:Paint("C3D0E0");
            var icon=Label(icons[i],16,color);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Width=30;
            row.Children.Add(icon);row.Children.Add(Label(Sections[i],14,color));
            if(i==section)b.Background=Tint(38);
            b.Content=row;tabs.Children.Add(b);
        }
    }
}