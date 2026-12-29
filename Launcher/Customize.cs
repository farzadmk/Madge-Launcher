using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Shapes;
using Path=System.IO.Path;

partial class Launcher {
    const string DefaultAccent="FF904C";
    static readonly string[] BaseNames={"Midnight","Carbon","Plum"};
    static readonly string[] BaseColors={"0A1019","110F0F","191226"};
    static readonly string[] Targets=new[]{"Launcher background"}.Concat(PresetNames.Select(p=>p+" preset")).ToArray();
    readonly string[] artPaths=new string[6];
    readonly BitmapSource[] pictures=new BitmapSource[6];
    string themeFile=Path.Combine(Home,"Madge.theme.ini");
    Color accentColor;
    Brush Accent {get{return (Brush)w.FindResource("Accent");}}
    string accentHex=DefaultAccent;
    int baseColor,artTarget,brightness=55;
    bool updatingDesign;
    static Color ColorOf(string hex){return ((SolidColorBrush)Paint(hex)).Color;}
    static BitmapSource ReadPicture(string path,int limit){
        if(!System.Text.RegularExpressions.Regex.IsMatch(path,@"^[A-Za-z]:[\\/]") ||
           new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
            throw new IOException("Choose a picture on a local drive.");
        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(file.Length==0 || file.Length>32*1024*1024)throw new IOException("Choose a PNG or JPEG under 32 MB.");
            var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            if(!(decoder is PngBitmapDecoder) && !(decoder is JpegBitmapDecoder))throw new IOException("Choose a PNG or JPEG.");
            int width=decoder.Frames[0].PixelWidth,height=decoder.Frames[0].PixelHeight;
            if(width<1 || height<1 || (long)width*height>64000000)throw new IOException("Choose a picture below 64 megapixels.");
            file.Position=0;
            var bitmap=new BitmapImage();
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.StreamSource=file;
            if(width>=height)bitmap.DecodePixelWidth=Math.Min(limit,width);else bitmap.DecodePixelHeight=Math.Min(limit,height);
            bitmap.EndInit();bitmap.Freeze();return bitmap;
        }
    }
    void LoadDesign(){
        ResetAppearance();
        try{
            if(!File.Exists(themeFile))return;
            var lines=ReadSmall(themeFile,65536).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            string hex=Setting(lines,"Accent");
            if(System.Text.RegularExpressions.Regex.IsMatch(hex,"^[0-9A-Fa-f]{6}$"))accentHex=hex.ToUpperInvariant();
            int v;
            if(Int32.TryParse(Setting(lines,"Base"),out v) && v>=0 && v<BaseNames.Length)baseColor=v;
            if(Int32.TryParse(Setting(lines,"Brightness"),out v))brightness=Clamp(v,10,100);
            for(int i=0;i<pictures.Length;i++){
                string file=Setting(lines,"Picture"+i);
                if(file=="")continue;
                artPaths[i]=file;
                try{pictures[i]=ReadPicture(file,i==0?2560:800);}catch(Exception){pictures[i]=null;}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
    }
    void ResetAppearance(){
        accentHex=DefaultAccent;baseColor=0;brightness=55;artTarget=0;
        Array.Clear(artPaths,0,artPaths.Length);Array.Clear(pictures,0,pictures.Length);
    }
    void SaveDesign(){
        var status=Get<TextBlock>("ThemeStatus");
        try{
            var lines=new[]{"Accent="+accentHex,"Base="+baseColor,"Brightness="+brightness}
                .Concat(artPaths.Select((p,i)=>String.IsNullOrEmpty(p)?null:"Picture"+i+"="+p).Where(p=>p!=null));
            WriteHistory(themeFile,String.Join(Environment.NewLine,lines)+Environment.NewLine);
            status.Text="Saved on this PC";status.Foreground=Dim;
        }catch(Exception e){status.Text="Could not save appearance";status.ToolTip=e.Message;status.Foreground=Paint("FFAD96");}
    }
    void ApplyDesign(){
        var c=ColorOf(accentHex);
        // Keep text legible with custom colors, including black or dark blue.
        while(.2126*c.R+.7152*c.G+.0722*c.B<147){
            c=Color.FromRgb((byte)(c.R+(255-c.R)/6),(byte)(c.G+(255-c.G)/6),(byte)(c.B+(255-c.B)/6));
        }
        accentColor=c;
        w.Resources["Accent"]=new SolidColorBrush(c);
        var light=Color.FromRgb((byte)(c.R+(255-c.R)/5),(byte)(c.G+(255-c.G)/5),(byte)(c.B+(255-c.B)/5));
        w.Resources["Mint"]=new LinearGradientBrush(light,c,70);
        Get<Grid>("Page").Background=Paint(BaseColors[baseColor]);
        var wall=Get<Image>("Wallpaper");wall.Source=pictures[0];wall.Opacity=brightness*.008;
        Get<Border>("VramCard").BorderBrush=Tint(80);
        if(Get<Button>("Changes").IsEnabled)Get<Button>("Changes").Background=Tint(24);
    }
    void ChangeDesign(){
        ApplyDesign();SaveDesign();Studio();if(!installing)ShowUpdate();
    }
    void PickPicture(){
        var dlg=new Microsoft.Win32.OpenFileDialog{Title="Choose a picture",Filter="PNG and JPEG pictures|*.png;*.jpg;*.jpeg",CheckFileExists=true};
        if(dlg.ShowDialog(w)!=true)return;
        var image=ReadPicture(dlg.FileName,artTarget==0?2560:800);
        pictures[artTarget]=image;artPaths[artTarget]=dlg.FileName;
        ChangeDesign();
    }
    void RefreshDesign(){
        updatingDesign=true;
        var palette=Get<StackPanel>("Swatches");palette.Children.Clear();
        foreach(string hex in new[]{"FF904C","FF7096","CD93FF","899EFF","50C4FF","60E4C8","ACE36C","FFD267"}){
            string value=hex;bool active=value==accentHex;
            var b=Btn("",()=>{accentHex=value;ChangeDesign();});
            b.ToolTip="#"+value;b.Width=39;b.Height=39;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,6,0);
            b.Content=new Border{BorderBrush=active?White:Brushes.Transparent,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(19),Padding=new Thickness(3),
                Child=new Ellipse{Width=26,Height=26,Fill=Paint(value)}};
            System.Windows.Automation.AutomationProperties.SetName(b,"Accent #"+value);
            palette.Children.Add(b);
        }
        Get<Button>("MoreColors").Content="#"+accentHex+"   …";
        Get<Button>("MoreColors").ToolTip="Choose a custom accent. Dark colors are lightened for readability.";
        var bases=Get<StackPanel>("Bases");bases.Children.Clear();
        for(int i=0;i<BaseNames.Length;i++){
            int n=i;var b=Btn(BaseNames[i],()=>{baseColor=n;ChangeDesign();});
            b.Width=100;b.Height=34;b.Margin=new Thickness(6,0,0,0);
            b.Background=baseColor==i?Tint(39):Dark;b.Foreground=baseColor==i?Accent:White;bases.Children.Add(b);
        }
        Get<Button>("PictureTarget").Content=Targets[artTarget]+"     ⌄";
        Get<TextBlock>("PictureTitle").Text=Targets[artTarget];
        var slider=Get<Slider>("Intensity");slider.Value=brightness;slider.IsEnabled=artTarget==0 && pictures[0]!=null;
        Get<TextBlock>("IntensityValue").Text=brightness+"%";
        var image=pictures[artTarget];
        string name=artPaths[artTarget];
        var caption=Get<TextBlock>("PictureName");
        caption.Text=String.IsNullOrEmpty(name)?(artTarget==0?BaseNames[baseColor]+" background":"Default M artwork"):
            image==null?"Picture unavailable":Path.GetFileName(name);
        caption.ToolTip=name;
        Get<Button>("RemoveImage").IsEnabled=!String.IsNullOrEmpty(name);
        var preview=Get<Border>("PicturePreview");
        if(image!=null)preview.Background=new ImageBrush(image){Stretch=Stretch.UniformToFill};
        else {
            var group=new DrawingGroup();
            using(var dc=group.Open()){
                dc.DrawRectangle(Paint(BaseColors[baseColor]),null,new Rect(0,0,274,164));
                DrawM(dc,100,38,1.2,artTarget==0?2:artTarget-1,Accent);
            }
            preview.Background=new DrawingBrush(group);
        }
        updatingDesign=false;
    }
    void InitDesign(){
        LoadDesign();ApplyDesign();
        Click("ChooseImage",PickPicture);
        Click("RemoveImage",delegate{artPaths[artTarget]=null;pictures[artTarget]=null;ChangeDesign();});
        Click("ResetDesign",delegate{ResetAppearance();ChangeDesign();});
        Click("PictureTarget",()=>Menu(Get<Button>("PictureTarget"),Targets,i=>{artTarget=i;RefreshDesign();},artTarget));
        Click("MoreColors",delegate{
            using(var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml("#"+accentHex)}){
                if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                accentHex=(dialog.Color.ToArgb()&0xffffff).ToString("X6");ChangeDesign();
            }
        });
        var slider=Get<Slider>("Intensity");
        slider.ValueChanged+=delegate{
            if(updatingDesign)return;
            brightness=(int)slider.Value;
            Get<Image>("Wallpaper").Opacity=brightness*.008;Get<TextBlock>("IntensityValue").Text=brightness+"%";
            SaveDesign();
        };
    }

    int TestDesign(){
        themeFile=Full(".theme-test-"+Guid.NewGuid().ToString("N")+".ini");
        try{
            w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;w.Show();
            Setup(false);ResetAppearance();ApplyDesign();SelectTab(6);
            Preview("customize.png");
            if(!Get<Grid>("Design").IsVisible || Get<StackPanel>("Tabs").Children.Count!=7)return 101;
            SelectTab(0);UsePreset(2);Preview("graphics.png");
            artPaths[0]=artPaths[2]=Full("graphics.png");
            accentHex="60E4C8";brightness=75;baseColor=1;
            SaveDesign();LoadDesign();ApplyDesign();SelectTab(6);
            if(pictures[0]==null || pictures[2]==null || accentHex!="60E4C8" || brightness!=75 || baseColor!=1)return 102;
            Preview("theme-test.png");
            Get<Button>("ResetDesign").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            LoadDesign();
            if(pictures.Any(p=>p!=null) || accentHex!=DefaultAccent || baseColor!=0)return 103;
            File.WriteAllText(themeFile,"Picture0="+Full("missing-picture.png")+"\nAccent=broken\nBrightness=500");
            LoadDesign();
            if(pictures[0]!=null || accentHex!=DefaultAccent || brightness!=100)return 104;
            return 0;
        }finally{if(File.Exists(themeFile))File.Delete(themeFile);w.Close();}
    }
}
