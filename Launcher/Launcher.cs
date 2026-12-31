using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Threading;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;

[assembly: AssemblyTitle("Madge Launcher")]
[assembly: AssemblyProduct("Madge")]
[assembly: AssemblyVersion("1.6.5.0")]

partial class Launcher {
    const string Title="Madge Launcher";
    const string GameName="game_scarlett_master.exe";
    static readonly string[] Runners={"madge.exe","vodka-continued.exe","vodka.exe"};
    static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
    string Config=Path.Combine(Home,"Madge.local.ini");
    static readonly string[] Fields={"Game","ModGame","Data"};
    static readonly string[] Modes={"Modded","Performance","Clean"};
    static string Full(string path) {
        path=path.Trim().Trim('"');
        return path==""?"":Path.GetFullPath(Path.Combine(Home,path));
    }
    static string Portable(string path) {
        return path.StartsWith(Home,StringComparison.OrdinalIgnoreCase)?path.Substring(Home.Length):path;
    }
    string[] paths={"","",""};
    // Keep the existing local data, bindings and plug-in layout on upgrades.
    string Root=Home;
    string modRunner;
    string outdatedRunner;
    string savedModPath="";
    string Data {get{return paths[2]==""?Path.Combine(Root,"data"):paths[2];}}
    string Game {get{return mode!=2 && paths[1]!=""?paths[1]:paths[0];}}
    string Runner {get{return mode!=2 && paths[1]!="" && modRunner!=null?modRunner:BuiltIn;}}
    string Work {get{return Path.GetDirectoryName(Runner);}}
    void LocateLocalFiles(){
        string old=Path.Combine(Home,"VRAM-Test");
        Root=(paths[1].StartsWith(old+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) ||
              paths[2].StartsWith(old+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))?old:Home;
        // The local VISE loader needs to be next to the executable. Only use
        // a staged copy that is byte-identical to the embedded release.
        string local=Path.Combine(Root,"Modded","madge.exe");
        bool staged=paths[1]!="" && File.Exists(local);
        modRunner=staged && Digest(local)==runtimeHash?local:null;
        outdatedRunner=staged && modRunner==null && File.Exists(Path.Combine(Root,"Modded","vise-bundle.json"))?local:null;
    }
    bool TrueKeys {get{return Game!="" && File.Exists(Path.Combine(Path.GetDirectoryName(Game),"truekeys.ini"));}}
    string Bindings {get{return TrueKeys?Path.Combine(Path.GetDirectoryName(Game),"bindings.ini"):Path.Combine(Root,"bindings.ini");}}
    string Mods {get{return Path.Combine(paths[1]!="" && modRunner!=null?Path.GetDirectoryName(modRunner):Root,"mods");}}
    string SaveRoot {get{return Path.Combine(Data,"7952987A","saves");}}
    Window w;
    int mode=2;
    string resolutionOverride="";
    Process child;
    bool checking;
    readonly Queue<string> log=new Queue<string>();
    DispatcherTimer poll=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(500)};
    T Get<T>(string name) where T:FrameworkElement {return (T)w.FindName(name);}
    void Click(string name,Action action){Get<Button>(name).Click+=delegate{try{action();}catch(Exception e){Error(e.Message);}};}
    void Error(string s){MessageBox.Show(w,s,Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
    static bool Running(){
        foreach(string name in Runners)
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name)))using(p){if(!p.HasExited)return true;}
        return false;
    }
    void Status(string s,bool ok){
        Get<TextBlock>("Status").Text=s;
        Get<System.Windows.Shapes.Ellipse>("Led").Fill=ok?Brushes.Aquamarine:Brushes.PeachPuff;
    }
    static string Setting(string[] lines,string key){
        foreach(string l in lines){
            var pair=l.Split(new[]{'='},2);
            if(pair.Length==2 && pair[0].Trim()==key)return pair[1].Trim();
        }
        return "";
    }
    void Load(){
        if(File.Exists(Config)){
            string[] lines=File.ReadAllLines(Config);
            for(int i=0;i<Fields.Length;i++){
                try{paths[i]=Full(Setting(lines,Fields[i]));}catch(ArgumentException){paths[i]="";}catch(NotSupportedException){paths[i]="";}
            }
            savedModPath=Setting(lines,"ModGame");
            cacheOverride=Setting(lines,"ShaderCache");
            resolutionOverride=Setting(lines,"Resolution"); ReadProfiles(lines);
            int saved=Array.IndexOf(Modes,Setting(lines,"Mode"));
            if(saved>=0)mode=saved;
        }
        if(paths[0]=="")paths[0]=new[]{GameName,@"game\"+GameName}.Select(Full).FirstOrDefault(File.Exists)??"";
        LocateLocalFiles();
    }
    // Another installer may have updated ModGame while this window was open.
    // Never save a stale profile over that change or start the wrong runner.
    void RefreshModPath(){
        if(!File.Exists(Config))return;
        string[] lines=File.ReadAllLines(Config);
        string current=Setting(lines,"ModGame");
        if(current==savedModPath)return;
        string next=Full(current);
        paths[1]=next;
        LocateLocalFiles();
        savedModPath=current;
    }
    void Write(string[] selected,string cache=null){
        if(selected==paths)RefreshModPath();
        var lines=Fields.Select((key,i)=>key+"="+Portable(selected[i])).Concat(new[]{"Mode="+Modes[mode],"Resolution="+resolutionOverride}).Concat(ProfileLines());
        string location=cache??cacheOverride;
        if(location!="")lines=lines.Concat(new[]{"ShaderCache="+location});
        string tmp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(tmp,lines);
        if(File.Exists(Config))File.Replace(tmp,Config,null);else File.Move(tmp,Config);
        savedModPath=Portable(selected[1]);
    }
    void Setup(bool show){
        Get<StackPanel>("Tools").IsEnabled=!show;
        Get<Grid>("Main").IsEnabled=!show;
        Get<Grid>("Paths").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Get<Button>("Play").IsDefault=!show;
        Get<Button>("Save").IsDefault=show;
        if(show){
            for(int i=0;i<Fields.Length;i++)Get<TextBox>(Fields[i]+"Path").Text=paths[i];
            Get<TextBox>("GamePath").Focus();
        }
    }
    void Pick(int i){
        var field=Get<TextBox>(Fields[i]+"Path");
        if(i==2){
            using(var dlg=new System.Windows.Forms.FolderBrowserDialog()){
                dlg.Description="Choose the data folder that holds the title's saves and settings.";
                if(Directory.Exists(field.Text))dlg.SelectedPath=field.Text;
                if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK)field.Text=dlg.SelectedPath;
            }
        }else{
            var dlg=new Microsoft.Win32.OpenFileDialog{Title="Select the game executable",
                Filter="Game executable|"+GameName};
            if(File.Exists(field.Text))dlg.InitialDirectory=Path.GetDirectoryName(field.Text);
            if(dlg.ShowDialog(w)==true)field.Text=dlg.FileName;
        }
    }
    static string Validate(string[] p,bool mods){
        if(!File.Exists(p[0])||!String.Equals(Path.GetFileName(p[0]),GameName,StringComparison.OrdinalIgnoreCase))
            return "Choose "+GameName+" in your game folder.";
        if(mods && p[1]!="" && (!File.Exists(p[1])||!String.Equals(Path.GetFileName(p[1]),GameName,StringComparison.OrdinalIgnoreCase)))
            return "Select a valid modded game executable or clear that field.";
        if(p[2]!="" && !Directory.Exists(p[2]))return "Choose an existing data folder or clear that field.";
        return null;
    }
    void Save(){
        string[] selected=Fields.Select(key=>Full(Get<TextBox>(key+"Path").Text)).ToArray();
        string problem=Validate(selected,true);
        if(problem!=null){Error(problem);return;}
        Write(selected);paths=selected;LocateLocalFiles();Setup(false);Update();
    }
    void Update(){
        string problem=Validate(paths,mode!=2);
        bool valid=problem==null;
        string[] lines={};
        if(valid){
            try{lines=File.ReadAllLines(Path.Combine(Data,"7952987A","settings.ini"));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        baseline=lines;
        if(valid)ReadObservations(Path.Combine(Data,"7952987A"),!testing);
        else {observations.Clear();historyFolder=lastStamp="";}
        if(!valid)Get<TextBlock>("Details").Text=problem;
        foreach(string item in new[]{"Mods","Saves","Keys","Check"})Get<Button>(item).IsEnabled=valid;
        Get<Button>("Play").IsEnabled=true;
        Get<TextBlock>("PlayLabel").Text=valid?"PLAY":"SET UP";
        Status(valid?"Ready to play":"Setup needed",valid);Studio();
    }
    void Open(string path,bool edit){
        if(edit){
            if(!File.Exists(path)){Error("Controls have not been created yet. Start the game and use F10 to configure them.");return;}
            Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\"");
        }else{
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        }
    }
    ProcessStartInfo Command(bool check,string reference=null){
        bool bench=reference!=null;
        var executable=bench?paths[0]:Game;
        var runtime=bench?BuiltIn:Runner;
        var console=bench?"series-x":Value("console");
        var info=new ProcessStartInfo(runtime,"run \""+executable+"\" --console "+console+(check?"":" --execute"+(bench||mode==2?"":" -- -skipToIIS"))){
            WorkingDirectory=Path.GetDirectoryName(runtime),UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=check||bench,RedirectStandardError=check||bench
        };
        var env=info.EnvironmentVariables;
        env.Remove("MADGE_FPS_TARGET");
        env.Remove("MADGE_TUNE_KEY");
        if(resolutionOverride!="")env["LARP_RESOLUTION"]=resolutionOverride;
        string gameFolder=String.IsNullOrEmpty(executable)?"":Path.GetDirectoryName(executable)??"";
        env["LARP_GAME_DIR"]=gameFolder;
        env["LARP_DATA_DIR"]=Data;
        env["LARP_CACHE_DIR"]=CacheFolder;
        bool keys=gameFolder!="" && File.Exists(Path.Combine(gameFolder,"truekeys.ini"));
        env["LARP_MNK_BINDINGS"]=bench?Path.Combine(keys?gameFolder:Root,"bindings.ini"):Bindings;
        if(keys)env["LARP_MOUSE_RAW_THREAD"]="0";
        env["LARP_NO_MODS"]=bench||mode==2?"1":"0";
        env["LARP_MODS_DIR_ONLY"]="1";
        env["LARP_MODS_DIR"]=Mods;
        if(bench)ReferenceSettings(info,reference);
        else{
            ApplyProfile(info);
            if(mode==1)env["LARP_UPSCALER_SCALE"]="balanced";
            if(!check)ApplyTuning(info);
        }
        foreach(string name in new[]{"shader-replace","dlss","fsr","streamline","xess"}){
            string dir=Path.Combine(RuntimeFolder,name);
            if(!bench && name!="shader-replace" && Root!=Home && Directory.Exists(Path.Combine(Home,name)))
                dir=Path.Combine(Home,name);
            if(Directory.Exists(dir))env[name=="shader-replace"?"LARP_SHADER_REPLACE":name=="streamline"?"LARP_STREAMLINE_DIR":"LARP_"+name.ToUpperInvariant()+"_PATH"]=dir;
        }
        return info;
    }
    void Capture(object _,DataReceivedEventArgs e){
        if(e.Data==null)return;
        lock(log){if(log.Count==180)log.Dequeue();log.Enqueue(e.Data.Substring(0,Math.Min(2048,e.Data.Length)));}
    }
    bool RefreshModRunner(){
        if(outdatedRunner==null)return true;
        string local=outdatedRunner;
        if(MessageBox.Show(w,"The VISE runner differs from the built-in version. Replace it with a verified copy? Madge will keep the old file as a backup. Your mods and scripts stay in place.\n\n"+local,
            "Update modded runner",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        CheckDirectory(Path.GetDirectoryName(local));
        if((File.GetAttributes(local)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected linked modded runner.");
        string tmp=local+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            File.Copy(BuiltIn,tmp);
            if(Digest(tmp)!=runtimeHash)throw new IOException("Restart Madge to restore its built-in files.");
            File.Replace(tmp,local,local+"."+Guid.NewGuid().ToString("N")+".previous");
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        LocateLocalFiles();
        return modRunner==local;
    }
    void Launch(bool check,string reference=null){
        if(child!=null || installing)return;
        bool bench=reference!=null;
        if(!bench && mode!=2)RefreshModPath();
        if(Validate(paths,!bench && mode!=2)!=null){Setup(true);return;}
        if(Running()){Error("A runtime is already open. Close it before starting another session.");return;}
        if(!bench && mode!=2 && !RefreshModRunner())return;
        string runtime=bench?BuiltIn:Runner;
        if(!File.Exists(runtime) || Digest(runtime)!=runtimeHash){Error("Restart Madge to restore its built-in files.");return;}
        try{CheckCache(CacheFolder);}
        catch(Exception e){SelectTab(4);EditCache(true);CacheError(e);return;}
        var p=new Process{StartInfo=Command(check,reference)};
        if(check){log.Clear();p.OutputDataReceived+=Capture;p.ErrorDataReceived+=Capture;}
        if(bench){
            benchmarkResult=null;
            benchmarkReadFailed=false;
            p.OutputDataReceived+=ObserveBenchmark;
            p.ErrorDataReceived+=ObserveBenchmark;
        }
        if(!check)OpenLoader(p.StartInfo);
        try{p.Start();}
        catch(Exception ex){CloseLoader();p.Dispose();Error("Launch failed. "+ex.Message);return;}
        child=p;
        checking=check;
        benchmarking=bench;
        Get<Button>("UpdateButton").IsEnabled=false;
        if(check || bench){p.BeginOutputReadLine();p.BeginErrorReadLine();}
        Get<Button>("Play").IsEnabled=Get<Button>("Check").IsEnabled=Get<Button>("Setup").IsEnabled=Get<UniformGrid>("Modes").IsEnabled=false;
        Get<Grid>("Body").IsEnabled=Get<UniformGrid>("Presets").IsEnabled=Get<Button>("Mode").IsEnabled=Get<Button>("Arrow").IsEnabled=false;
        Get<TextBlock>("PlayLabel").Text=check?"Checking…":"Running";
        Status(check?"Checking setup…":bench?"4K test running":"Game running",true);
        if(!check){
            if(!bench)try{Write(paths);}catch(IOException){}catch(UnauthorizedAccessException){}
            w.WindowState=WindowState.Minimized;
        }
        poll.Start();
    }
    void Finished(){
        if(child==null||!child.HasExited)return;
        CloseLoader();
        poll.Stop();
        child.WaitForExit();
        int result=child.ExitCode;
        child.Dispose();child=null;Get<Button>("UpdateButton").IsEnabled=true;
        Get<Grid>("Body").IsEnabled=Get<UniformGrid>("Presets").IsEnabled=Get<Button>("Mode").IsEnabled=Get<Button>("Arrow").IsEnabled=true;
        Get<Button>("Setup").IsEnabled=Get<UniformGrid>("Modes").IsEnabled=true;
        Update();
        if(packing){
            packing=false;
            Status(result==0?"Shader cache packed":"Cache packing failed",result==0);
            if(result!=0)Error("Check free disk space and play once before packing the shader cache.");
            return;
        }
        if(!checking)w.WindowState=WindowState.Normal;
        string location="";
        if(checking)try{
            string file=Full("Madge-check.log");
            File.WriteAllLines(file,log);location="\n"+file;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        if(result!=0){
            Status(checking?"Setup check failed":"Launch failed",false);
            Error(checking?"The setup check failed with code "+result+location:"The game stopped with exit code "+result+". Run Check setup to inspect the selected files.");
        }else if(checking)Status("Setup check passed",true);
        if(benchmarking){
            benchmarking=false;
            if(result==0)ShowBenchmark();
        }
    }
    Launcher(bool isTest){
        testing=isTest;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))w=(Window)XamlReader.Load(s);
        double scale=Math.Min(1,Math.Min(SystemParameters.WorkArea.Width/1160,SystemParameters.WorkArea.Height/744));
        w.Width=1160*scale; w.Height=744*scale;
        InitDesign();
        InitUpdates();
        InitStudio();
        InitCache();
        Get<Grid>("Bar").MouseLeftButtonDown+=delegate(object o,System.Windows.Input.MouseButtonEventArgs e){if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed) w.DragMove();};
        Click("Quit",w.Close);
        Click("Min",delegate{w.WindowState=WindowState.Minimized;});
        Click("Mods",delegate{Open(Mods,false);});
        Click("Saves",delegate{Open(SaveRoot,false);});
        Click("Keys",delegate{Open(TrueKeys?Path.Combine(Path.GetDirectoryName(Game),"truekeys.ini"):Bindings,true);});
        Click("Play",delegate{Launch(false);});
        Click("Check",delegate{Launch(true);});
        Click("Setup",delegate{Setup(true);});
        Click("Cancel",delegate{Setup(false);});
        Click("Save",Save);
        for(int i=0;i<Fields.Length;i++){int n=i;Click("Pick"+Fields[i],delegate{Pick(n);});}
        poll.Tick+=delegate{Finished();};
        w.Closed+=delegate{CloseLoader();};
        Load();
        var modes=Get<UniformGrid>("Modes");
        for(int i=0;i<3;i++){
            int n=i;
            ((RadioButton)modes.Children[i]).Checked+=delegate{mode=n;Update();};
        }
        ((RadioButton)modes.Children[mode]).IsChecked=true;
        w.Activated+=delegate{if(child==null)Update();};
        w.StateChanged+=delegate{if(w.WindowState!=WindowState.Minimized)RefreshGpu();};
        if(Validate(paths,mode!=2)!=null)Setup(true);
    }
    void Preview(string file){
        var page=Get<Grid>("Page");
        page.Measure(new Size(1160,744));page.Arrange(new Rect(0,0,1160,744));page.UpdateLayout();
        var bitmap=new RenderTargetBitmap(1160,744,96,96,PixelFormats.Pbgra32);
        bitmap.Render(page);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(Full(file)))encoder.Save(f);
    }
    int Test(bool setup){
        testing=true;
        if(!setup && Running())return 20;
        w.ShowInTaskbar=false;
        w.ShowActivated=false;
        w.Opacity=0;
        w.Show();
        w.UpdateLayout();
        if(!w.IsLoaded || Get<Button>("Play").ActualWidth<170)return 21;
        if(w.FindName("Version")!=null || w.FindName("Status")==null)return 124;
        if(Fields.Length!=3 || !File.Exists(BuiltIn) || w.FindName("RuntimePath")!=null || w.FindName("PickRuntime")!=null)return 24;
        if(setup){
            FillSystem();
            DrawGpuCards(CheckGraphics());
            SystemPanel(true);
            Preview("system-check.png");
            File.WriteAllText(Full("system-check.txt"),SystemReport());
            if(SystemReport().Contains(Home))return 125;
            SystemPanel(false);
            Setup(true);
            if(!TestReference())return 117;
            var oldGpu=gpu;var oldNvidia=nvidia;var oldAmd=amd;var oldTotal=totalMiB;
            try{
                foreach(string device in new[]{"Radeon RX test","Intel Arc test","GTX test","RTX test"}){
                    gpu=device;nvidia=device=="GTX test"||device=="RTX test";amd=device.StartsWith("Radeon");
                    if(Preset(0)[0]!=(device=="RTX test"?"dlss":"fsr"))return 115;
                    foreach(int capacity in new[]{4096,6144,8192,12288,16384,24576}){
                        totalMiB=capacity;
                        if(BudgetMiB()<=0 || BudgetMiB()>=capacity || EstimateMiB()<=0)return 116;
                    }
                }
            }finally{gpu=oldGpu;nvidia=oldNvidia;amd=oldAmd;totalMiB=oldTotal;}
            if(Fields.Any(key=>!Get<TextBox>(key+"Path").IsVisible || !Get<Button>("Pick"+key).IsVisible))return 25;
            if(!Get<Grid>("Paths").IsVisible || Get<Button>("Check").IsEnabled)return 22;
            Preview("first-run.png");
            Get<Button>("Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Get<Button>("Play").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!Get<Grid>("Paths").IsVisible || child!=null)return 23;
            w.Close();return 0;
        }
        for(int i=0;i<3;i++){
            ((RadioButton)Get<UniformGrid>("Modes").Children[i]).IsChecked=true;
            if(mode!=i || Validate(paths,i!=2)!=null)return 10+i;
            if(i==0){
                TestCacheFolder();
                var saved=new Dictionary<string,string>(Overrides);
                var priorTotal=totalMiB;var priorLive=liveMiB;var priorNvidia=nvidia;var priorAmd=amd;var priorGpu=gpu;var priorBase=baseline;
                totalMiB=8192;liveMiB=1400;nvidia=true;amd=false;gpu="RTX test";baseline=new string[0];
                profiles[profile]=new Dictionary<string,string>{{"resolution","1920x1080"},{"frame_generation","2x"},{"frame_generator","dlss"}};
                UsePreset(0);
                if(Command(false).EnvironmentVariables["LARP_FULL_REFLECTIONS"]!="off")return 121;
                var estimate=Get<TextBlock>("Estimate").Text;
                var live=Get<TextBlock>("Memory").Text;
                double lowWidth=Get<Border>("Meter").Width;
                if(EstimateMiB()!=5685)return 81;
                UsePreset(1);
                if(Get<TextBlock>("Estimate").Text==estimate || Get<Border>("Meter").Width<=lowWidth)return 82;
                UsePreset(3);
                if(Command(false).EnvironmentVariables["LARP_ANISO_16"]!="on" ||
                   Command(false).EnvironmentVariables["LARP_FULL_REFLECTIONS"]!="on")return 122;
                if(EstimateMiB()!=5940 || Get<TextBlock>("Memory").Text!=live)return 83;
                var records=observations.ToArray();observations.Clear();
                var driver=adapterDriver;adapterDriver="test";
                var obs=new Observation{schema=1,windows=8,totalSamples=7200,medianBudgetMb=7000,medianUsedMb=4800,peakUsedMb=5250,
                    gpu="RTX test",driverVersion="test",console="series-s",resolution="1920x1080",upscaler="dlss",upscalerMode="quality",
                    textureDetail="full",frameGeneration="2x",frameGenerator="dlss",modsEnabled=true,drawScale="80%",crowdDensity="75%",trafficDensity="75%",
                    anisotropicFiltering="on",fullReflections="off",shadowSmoothing="default"};
                observations.Add(obs);MemoryView();
                if(!obs.Valid() || Get<TextBlock>("Source").Text!="Estimated VRAM")return 87;
                UsePreset(2);
                if(Command(false).EnvironmentVariables["LARP_ANISO_16"]!="on" ||
                   Command(false).EnvironmentVariables["LARP_FULL_REFLECTIONS"]!="off")return 123;
                if(Get<TextBlock>("Source").Text!="Recorded VRAM" || Get<Border>("Meter").Width!=205.5)return 88;
                // A target can change the next launch without changing the saved preset.
                var originalCache=cacheOverride;
                var isolated=Path.Combine(Home,".tune-test-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(isolated);
                try{
                    cacheOverride=isolated;
                    Overrides["fps_target"]="30";
                    var key=TuningKey();
                    var path=Path.Combine(isolated,"madge-gpu-"+key+".hint");
                    int original=EstimateMiB();
                    File.WriteAllText(path,"performance");
                    Summary();
                    if(Get<TextBlock>("Source").Text!="Estimated VRAM" || EstimateMiB()>=original ||
                       Value("upscaler_mode")!="quality" || Command(false).EnvironmentVariables["LARP_UPSCALER_SCALE"]!="performance")return 131;
                    obs.upscalerMode="performance";MemoryView();
                    if(Get<TextBlock>("Source").Text!="Recorded VRAM")return 132;
                    obs.upscalerMode="quality";
                    File.WriteAllText(path,"keep");MemoryView();
                    if(Get<TextBlock>("Source").Text!="Recorded VRAM" || EstimateMiB()!=original)return 133;
                    Remeasure(key);
                    if(File.Exists(path) || Get<TextBlock>("Source").Text!="Recorded VRAM")return 134;
                }finally{
                    obs.upscalerMode="quality";Overrides.Remove("fps_target");cacheOverride=originalCache;
                    Directory.Delete(isolated,true);
                }
                foreach(string key in new[]{"anisotropic_filtering","full_reflections","shadow_smoothing"}){
                    Choose(key,key=="anisotropic_filtering"?"off":"on");
                    if(Get<TextBlock>("Source").Text!="Estimated VRAM")return 125;
                    if(key=="shadow_smoothing")Choose(key,"auto");
                    UsePreset(2);
                    if(Get<TextBlock>("Source").Text!="Recorded VRAM")return 126;
                }
                foreach(string key in new[]{"draw_scale","crowd_density","traffic_density"}){
                    Choose(key,"100%");
                    if(Get<TextBlock>("Source").Text!="Estimated VRAM")return 89;
                    UsePreset(2);
                }
                // Round-trip two measured presets through disk and reopen the history
                // without the latest file. No test data enters a player's data folder.
                var prevFolder=historyFolder;var prevStamp=lastStamp;
                string testDir=Path.Combine(Home,".vram-test-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(testDir);
                string latest=Path.Combine(testDir,"vram-observed.json");
                string archive=Path.Combine(testDir,"madge-vram-history.json");
                try{
                    var json=new System.Web.Script.Serialization.JavaScriptSerializer();
                    File.WriteAllText(latest,json.Serialize(obs));ReadObservations(testDir,true);
                    var quality=json.Deserialize<Observation>(json.Serialize(obs));
                    quality.fullReflections="on";
                    quality.drawScale=quality.crowdDensity=quality.trafficDensity="100%";
                    quality.peakUsedMb=6048;quality.maxPressureLevel=1;
                    File.WriteAllText(latest,json.Serialize(quality));ReadObservations(testDir,true);
                    File.WriteAllText(latest,"{");
                    historyFolder="";ReadObservations(testDir,true);MemoryView();
                    if(observations.Count!=2 || Get<Border>("Meter").Width!=205.5)return 93;
                    UsePreset(3);
                    if(Get<TextBlock>("Fit").Text!="Pressure seen" || Math.Abs(Get<Border>("Meter").Width-274*6048.0/7000)>.001)return 94;
                    Choose("traffic_density","50%");
                    if(Get<TextBlock>("Source").Text!="Estimated VRAM" || BudgetMiB()!=7000)return 95;
                    UsePreset(2);
                }finally{
                    historyFolder=prevFolder;lastStamp=prevStamp;
                    observations.Clear();observations.Add(obs);
                    File.Delete(latest);File.Delete(archive);Directory.Delete(testDir);
                }
                obs.driverVersion="old";MemoryView();if(Get<TextBlock>("Source").Text!="Estimated VRAM")return 90;
                obs.driverVersion="test";obs.modsEnabled=false;MemoryView();if(Get<TextBlock>("Source").Text!="Estimated VRAM")return 91;
                obs.modsEnabled=null;obs.drawScale=obs.crowdDensity=obs.trafficDensity=null;MemoryView();
                if(Get<TextBlock>("Source").Text!="Similar run")return 92;
                observations.Clear();observations.AddRange(records);adapterDriver=driver;
                UsePreset(3);
                Choose("ray_reconstruction","on");
                if(EstimateMiB()!=6250)return 84;
                Choose("resolution","3840x2160");
                if(Get<TextBlock>("Fit").Text!="Over budget" || Get<Border>("Meter").Width!=274)return 85;
                totalMiB=0;liveMiB=-1;MemoryView();
                if(Get<TextBlock>("Memory").Text!="Unavailable" || Get<Border>("Meter").Width!=0)return 86;
                totalMiB=priorTotal;liveMiB=priorLive;nvidia=priorNvidia;amd=priorAmd;gpu=priorGpu;baseline=priorBase;
                profiles[profile]=new Dictionary<string,string>(saved);
                for(int tab=0;tab<6;tab++){SelectTab(tab);if(Get<StackPanel>("Rows").Children.Count==0)return 70+tab;}
                Get<TextBox>("Search").Text="texture quality";
                if(Get<StackPanel>("Rows").Children.Count!=1)return 76;
                UsePreset(2);
                var probe=Command(true);
                if(probe.EnvironmentVariables["LARP_DRAW_SCALE"]!="80%" || probe.EnvironmentVariables["LARP_CROWD_DENSITY"]!="75%" || probe.Arguments.Contains("--execute"))return 77;
                Choose("console","series-x");
                if(!Command(true).Arguments.Contains("--console series-x"))return 78;
                profiles[profile]=saved;custom=false;SelectTab(0);
            }
            var cmd=Command(false);
            if(cmd.EnvironmentVariables["LARP_CACHE_DIR"]!=CacheFolder || Command(true).EnvironmentVariables["LARP_CACHE_DIR"]!=CacheFolder)return 28;
            if(cmd.FileName!=BuiltIn && cmd.FileName!=modRunner)return 26;
            if(cmd.EnvironmentVariables["LARP_SHADER_REPLACE"]!=Path.Combine(RuntimeFolder,"shader-replace"))return 27;
            if(!cmd.Arguments.Contains("--execute") || cmd.EnvironmentVariables["LARP_NO_MODS"]!=(i==2?"1":"0") ||
               (i==1 && cmd.EnvironmentVariables["LARP_UPSCALER_SCALE"]!="balanced"))return 60+i;
            Get<Button>("Check").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(child==null || !checking || Get<Button>("Play").IsEnabled)return 40+i;
            if(!child.WaitForExit(60000)||child.ExitCode!=0)return 30+i;
            Finished();
            if(!Get<Button>("Play").IsEnabled || Get<TextBlock>("Status").Text!="Setup check passed")return 50+i;
            Update();
            if(i==0){
                Preview("preview.png");
                var keep=profiles[profile];profiles[profile]=new Dictionary<string,string>(keep);
                UsePreset(2);Preview("balanced-preview.png");
                UsePreset(3);Preview("quality-preview.png");
                Status("Game running",true);
                Preview("running-preview.png");
                Status("Ready to play",true);
                profiles[profile]=keep;
            }
        }
        w.Close();
        return 0;
    }
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] args){
        bool test=args.Length==1 && (args[0]=="--test"||args[0]=="--test-setup"||args[0]=="--test-design"||args[0]=="--test-update");
        try{
            SetProcessDPIAware();
            bool acquired;
            using(var single=new Mutex(true,test?null:@"Local\MadgeLauncher",out acquired)){
                if(!acquired && args.Length==1 && args[0]=="--relaunch"){
                    try{acquired=single.WaitOne(12000);}catch(AbandonedMutexException){acquired=true;}
                }
                if(!acquired){if(!test)MessageBox.Show("Madge Launcher is already open.",Title);return 2;}
                var app=new Application();
                InitializeRuntime(app,test);
                var launcher=new Launcher(test);
                if(test && args[0]=="--test-update")return launcher.TestUpdates();
                if(test && args[0]=="--test-design")return launcher.TestDesign();
                if(test)return launcher.Test(args[0]=="--test-setup");
                return app.Run(launcher.w);
            }
        }catch(Exception e){
            if(test)File.WriteAllText(Full("launcher-test-error.txt"),e.ToString());
            else MessageBox.Show(e.Message,Title);
            return 1;
        }
    }
}
