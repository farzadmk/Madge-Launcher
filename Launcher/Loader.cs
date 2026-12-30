using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Diagnostics;

partial class Launcher {
    const int ShaderProgress=0x8327;
    Window splash;
    Border shaderFill;
    TextBlock shaderStage,shaderCount;
    DispatcherTimer splashTimer;
    HwndSource splashSource;
    readonly Stopwatch lastProgress=new Stopwatch();
    readonly Stopwatch discovery=new Stopwatch(),stableQueue=new Stopwatch();
    long lastTotal;
    bool finishing;

    Grid LoaderArt(string folder){
        var scene=new Grid{Background=Paint("121829"),ClipToBounds=true};
        // Resolve local assets next to the executable. No game art is redistributed.
        foreach(string name in new[]{"xbs_splash.png","xbs_logo_480.png","xbs_logo_150.png","xbs_logo_store.png"}){
            string file=Path.Combine(folder,name);
            if(!File.Exists(file))continue;
            try{
                var image=new Image{Source=ReadPicture(file,1440),Stretch=name=="xbs_splash.png"?Stretch.UniformToFill:Stretch.Uniform};
                if(image.Stretch==Stretch.Uniform)image.Margin=new Thickness(0,40,0,85);
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                scene.Children.Add(image);
                break;
            }catch(Exception){ /* A damaged optional picture must not block launch. */ }
        }
        if(scene.Children.Count==0){
            scene.Background=new LinearGradientBrush(ColorOf("1A3E50"),ColorOf("19112E"),25);
            scene.Children.Add(new System.Windows.Shapes.Path{Data=Monogram,Fill=Accent,Stretch=Stretch.Uniform,
                Width=150,Height=124,Margin=new Thickness(0,0,0,34)});
        }
        var fade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(110,6,9,18),0));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(0,6,9,18),.24));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(0,6,9,18),.59));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(228,6,9,18),.91));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(255,6,9,18),1));
        scene.Children.Add(new Border{Background=fade});
        var badge=new StackPanel{Orientation=Orientation.Horizontal};
        badge.Children.Add(new System.Windows.Shapes.Path{Data=Monogram,Fill=Accent,Stretch=Stretch.Uniform,Width=17,Height=14,Margin=new Thickness(0,0,7,0)});
        var brand=Label("MADGE",13,Brushes.White);brand.FontWeight=FontWeights.Black;badge.Children.Add(brand);
        scene.Children.Add(new Border{Background=Paint("D0080B14"),CornerRadius=new CornerRadius(5),Padding=new Thickness(10,6,10,6),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(17),Child=badge});
        var reveal=Label("Show game  ↗",12,Brushes.White);
        var skip=new Border{Child=reveal,Background=Paint("CE080B14"),CornerRadius=new CornerRadius(5),Padding=new Thickness(10,6,10,6),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(17),
            Cursor=System.Windows.Input.Cursors.Hand,ToolTip="Continue preparing shaders in the game window (Esc)"};
        skip.MouseLeftButtonDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){e.Handled=true;CloseLoader();};
        skip.MouseEnter+=delegate{reveal.Foreground=Accent;};skip.MouseLeave+=delegate{reveal.Foreground=Brushes.White;};
        scene.Children.Add(skip);
        var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(25,0,25,24)};
        var row=new Grid();
        shaderStage=Label("Checking shader cache",17,Brushes.White);shaderStage.FontWeight=FontWeights.SemiBold;
        shaderCount=Label("",14,White);shaderCount.HorizontalAlignment=HorizontalAlignment.Right;
        row.Children.Add(shaderStage);row.Children.Add(shaderCount);panel.Children.Add(row);
        var track=new Grid{Height=5,ClipToBounds=true,Margin=new Thickness(0,12,0,0)};
        track.Children.Add(new Border{CornerRadius=new CornerRadius(3),Background=Paint("4FFFFFFF")});
        shaderFill=new Border{Background=Accent,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Width=105};
        track.Children.Add(shaderFill);panel.Children.Add(track);scene.Children.Add(panel);
        var slide=new TranslateTransform();shaderFill.RenderTransform=slide;
        slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-105,640,TimeSpan.FromSeconds(1.25)){RepeatBehavior=RepeatBehavior.Forever});
        return scene;
    }

    void LoaderProgress(long done,long total){
        lastProgress.Restart();
        if(finishing || splash==null)return;
        if(total==Int64.MinValue){
            finishing=true;
            shaderStage.Text="Opening game";
            shaderCount.Text="100%";
            shaderFill.RenderTransform=Transform.Identity;
            shaderFill.Width=Math.Max(0,splash.ActualWidth-50);
            splashTimer.Interval=TimeSpan.FromMilliseconds(160);
            return;
        }
        bool compiling=total<0;
        total=Math.Abs(total);
        if(total==0 || done<0 || done>total)return;
        // The small menu batch can finish before the world list arrives.
        // Let the queue settle before displaying a percentage.
        if(!discovery.IsRunning)discovery.Start();
        if(total!=lastTotal){lastTotal=total;stableQueue.Restart();}
        if(shaderCount.Text.Length==0 && (discovery.ElapsedMilliseconds<4000 ||
           (discovery.ElapsedMilliseconds<6500 && stableQueue.ElapsedMilliseconds<1250))){
            shaderStage.Text=compiling?"Compiling shaders":"Checking shader cache";
            return;
        }
        double fraction=(double)done/total;
        int percent=Math.Min(99,(int)(100*fraction));
        shaderStage.Text=done==total?"Finishing shader preparation":compiling?"Compiling shaders":"Preparing shaders";
        shaderCount.Text=String.Format("{0:N0} / {1:N0}     {2}%",done,total,percent);
        shaderFill.RenderTransform=Transform.Identity;
        shaderFill.Width=Math.Max(0,splash.ActualWidth-50)*Math.Min(.995,fraction);
    }
    IntPtr LoaderMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
        if(message==ShaderProgress){handled=true;LoaderProgress(wp.ToInt64(),lp.ToInt64());}
        return IntPtr.Zero;
    }
    void CloseLoader(){if(splash!=null)splash.Close();}
    void OpenLoader(ProcessStartInfo info){
        try{
            var art=LoaderArt(info.EnvironmentVariables["LARP_GAME_DIR"]);
            double width=Math.Min(688,SystemParameters.WorkArea.Width*.9);
            splash=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Title="Madge • Shader preparation",Content=art,Width=width,Height=width*9/16,Background=Brushes.Black,UseLayoutRounding=true};
            finishing=false;discovery.Reset();stableQueue.Reset();lastTotal=0;
            splashTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
            splashTimer.Tick+=delegate{if(finishing||lastProgress.Elapsed.TotalSeconds>=90)CloseLoader();};
            splash.Closed+=delegate{
                splashTimer.Stop();lastProgress.Reset();
                if(splashSource!=null && !splashSource.IsDisposed)splashSource.RemoveHook(LoaderMessage);
                splashSource=null;splash=null;shaderStage=null;shaderCount=null;shaderFill=null;
            };
            splash.MouseLeftButtonDown+=delegate{if(splash!=null && System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed)splash.DragMove();};
            splash.KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape)CloseLoader();};
            splash.Show();
            var hwnd=new WindowInteropHelper(splash).Handle;
            splashSource=HwndSource.FromHwnd(hwnd);splashSource.AddHook(LoaderMessage);
            info.EnvironmentVariables["MADGE_SPLASH"]=Process.GetCurrentProcess().Id+":"+hwnd.ToInt64();
            lastProgress.Restart();splashTimer.Start();
        }catch(Exception){CloseLoader();info.EnvironmentVariables.Remove("MADGE_SPLASH");}
    }
}
