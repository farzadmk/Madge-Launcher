using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path=System.IO.Path;

partial class Launcher {
    static readonly string[] Sections={"Graphics","Display","Controls","Game","Launcher","Advanced","Customize"};
    static readonly string[] PresetNames={"Max FPS","Performance","Balanced","Quality","Custom"};
    static readonly string[] Specs={
        "0|console|Console quality||series-s|series-x",
        "0|upscaler|Upscaling|UPSCALER|dlss|fsr|xess|off",
        "0|upscaler_mode|Upscaling mode|UPSCALER_SCALE|native|ultra quality|quality|balanced|performance|ultra performance",
        "0|upscaler_sharpener|Sharpening filter|SHARPENER|rcas|cas|nis",
        "0|upscaler_sharpening|Sharpness|SHARPENING|off|0.1|0.2|0.3|0.4|0.5|0.6|0.7|0.8|0.9|1",
        "0|ray_reconstruction|Ray Reconstruction|RR|off|on",
        "0|anisotropic_filtering|16× anisotropic filtering|ANISO_16|off|on",
        "0|full_reflections|Full-detail reflections|FULL_REFLECTIONS|off|on",
        "1|resolution|Resolution|RESOLUTION|1280x720|1600x900|1920x1080|2560x1440|3840x2160",
        "1|display_mode|Window mode|DISPLAY_MODE|windowed|borderless",
        "1|frame_rate|Frame rate cap|FRAME_RATE|30|40|60|120",
        "1|fps_target|Next-launch FPS target||30|40|60",
        "1|frame_generator|Frame generator|FRAME_GENERATOR|dlss|fsr|xess",
        "1|frame_generation|Frame generation|FRAME_GENERATION|off|2x|3x|4x",
        "1|hdr|HDR|HDR|off|on",
        "3|texture_detail|Texture quality|TEXTURE_DETAIL|full|1 level down|2 levels down",
        "3|draw_scale|Draw distance|DRAW_SCALE|20%|30%|40%|50%|60%|70%|80%|90%|100%|125%|150%",
        "3|crowd_density|Pedestrian density|CROWD_DENSITY|0%|10%|25%|40%|50%|65%|75%|85%|100%|125%|150%",
        "3|traffic_density|Traffic density|TRAFFIC_DENSITY|0%|10%|25%|40%|50%|65%|75%|85%|100%|125%|150%",
        "3|first_person|First person|FIRST_PERSON|off|on|vehicles",
        "3|dark_edges|Dark edges|DARK_EDGES|off|on",
        "5|shader_preload|Shader preparation||previously used|full",
        "5|reflex|NVIDIA Reflex|REFLEX|off|on|boost",
        "5|frame_pacing|Smooth frame pacing|FRAME_PACING|off|on",
        "5|texture_sharpness|Texture sharpness|SECONDARY_MIP_BIAS|sharp|soft|off",
        "5|shadow_smoothing|Shadow smoothing|SHADOW_SMOOTHING|off|on",
        "5|perf_overlay|Performance overlay|PERF_OVERLAY|off|simple|full"
    };
    static readonly string[][] Options=Specs.Select(s=>s.Split('|')).ToArray();
    readonly Dictionary<string,string>[] profiles=Enumerable.Range(0,3).Select(i=>new Dictionary<string,string>()).ToArray();
    Dictionary<string,string> Overrides {get{return profiles[profile];}}
    string[] baseline={};
    int section,profile;
    bool changedOnly,testing,custom;
    string gpu="your GPU";
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString("#"+hex);}
    Brush Mint {get{return (Brush)w.FindResource("Mint");}}
    static readonly Brush White=Paint("F1F7FF"), Dim=Paint("9BAFC9"), Dark=Paint("1D2B3F"), Ink=Paint("06202A");
    TextBlock Label(string s,double size,Brush color){
        return new TextBlock{Text=s,Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    Button Btn(string s,Action action,bool slant=false){
        var b=new Button{Content=s};
        if(slant)b.FontWeight=FontWeights.SemiBold;
        b.Click+=delegate{try{action();}catch(Exception e){Error(e.Message);}};
        return b;
    }
    void Menu(Button b,string[] items,Action<int> action,int selected){
        var menu=new ContextMenu{PlacementTarget=b,Placement=PlacementMode.Bottom,Background=Dark,Foreground=White,BorderBrush=Paint("314156"),MinWidth=b.ActualWidth};
        for(int i=0;i<items.Length;i++){
            int n=i;
            var option=new MenuItem{Header=items[n],IsChecked=selected==n,Padding=new Thickness(10,6,12,6),Foreground=White,Background=Dark};
            option.Click+=delegate{action(n);};
            menu.Items.Add(option);
        }
        menu.IsOpen=true;
    }
    void ReadProfiles(string[] lines){
        int n;
        if(Int32.TryParse(Setting(lines,"Profile"),out n) && n>=1 && n<=3)profile=n-1;
        for(int i=0;i<3;i++)foreach(var spec in Options){
            string v=Setting(lines,"P"+(i+1)+"."+spec[1]);
            if(spec.Skip(4).Contains(v))profiles[i][spec[1]]=v;
        }
    }
    IEnumerable<string> ProfileLines(){
        yield return "Profile="+(profile+1);
        for(int i=0;i<3;i++)foreach(var pair in profiles[i])yield return "P"+(i+1)+"."+pair.Key+"="+pair.Value;
    }
    void Persist(){
        if(testing || Validate(paths,mode!=2)!=null)return;
        try{Write(paths);}catch(Exception e){Error("Could not save your launcher profile.\n"+e.Message);}
    }
    string Value(string key){
        if(key=="upscaler_mode" && mode==1)return "balanced";
        if(Overrides.ContainsKey(key))return Overrides[key];
        if(key=="console")return "series-s";
        if(key=="resolution" && resolutionOverride!="")return resolutionOverride;
        string v=Setting(baseline,key);
        return (v==""||v=="default")?"auto":v;
    }
    static string Format(string v){
        if(String.IsNullOrEmpty(v))return "Auto";
        if(new[]{"dlss","fsr","xess","cas","rcas","nis","hdr"}.Contains(v))return v.ToUpperInvariant();
        if(v=="series-s")return "Series S";
        if(v=="series-x")return "Series X";
        return Char.ToUpperInvariant(v[0])+v.Substring(1);
    }
    void ApplyProfile(ProcessStartInfo cmd){
        foreach(var spec in Options)if(spec[3]!="" && Overrides.ContainsKey(spec[1]))
            cmd.EnvironmentVariables["LARP_"+spec[3]]=Overrides[spec[1]];
        if(Overrides.ContainsKey("shader_preload"))
            ShaderPreparation(cmd,Overrides["shader_preload"]=="previously used");
    }
    string TuningKey(){
        var fields=new[]{runtimeHash,gpu,adapterDriver,profile.ToString(),Modes[mode],OutputResolution()}
            .Concat(Options.Where(s=>s[0]=="0"||s[0]=="1"||s[0]=="3"||s[0]=="5").Select(s=>s[1]+"="+Value(s[1])));
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            var bytes=hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(String.Join("|",fields)));
            return BitConverter.ToString(bytes,0,16).Replace("-","").ToLowerInvariant();
        }
    }
    static string ReadTuning(string dir,string key){
        try{
            var f=new FileInfo(Path.Combine(dir,"madge-gpu-"+key+".hint"));
            if(!f.Exists||f.Length>16)return "";
            string value=File.ReadAllText(f.FullName);
            if(value=="keep"||value=="quality"||value=="balanced"||value=="performance")return value;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return "";
    }
    string TunedMode(){
        if(!Overrides.ContainsKey("fps_target")||Value("upscaler")=="off")return "";
        return ReadTuning(CacheFolder,TuningKey());
    }
    void ApplyTuning(ProcessStartInfo cmd){
        if(!Overrides.ContainsKey("fps_target")||Value("upscaler")=="off")return;
        var env=cmd.EnvironmentVariables;
        string key=TuningKey(),hint=ReadTuning(CacheFolder,key);
        if(hint==""){
            env["MADGE_FPS_TARGET"]=Overrides["fps_target"];
            env["MADGE_TUNE_KEY"]=key;
        }else if(hint!="keep")env["LARP_UPSCALER_SCALE"]=hint;
    }
    static void ShaderPreparation(ProcessStartInfo cmd,bool selective){
        var env=cmd.EnvironmentVariables;
        env["LARP_LAZY_PIPELINES"]=selective?"1":"0";
        env["LARP_LAZY_DRAWN_REPLAY"]=selective?"1":"0";
        if(selective)env["LARP_CUT_PSO_PRELOAD"]="1";
        // On first use, wait for a missing world shader instead of skipping its draw.
        if(selective)env["LARP_WAIT_PIPELINES"]="1";
    }
    void SetMode(int n){
        if(child!=null)return;
        ((RadioButton)Get<UniformGrid>("Modes").Children[n]).IsChecked=true;
        Persist();
    }
    void Choose(string key,string value){
        custom=true;
        if(key=="upscaler_mode" && mode==1)SetMode(0);
        if(value=="auto")Overrides.Remove(key);else Overrides[key]=value;
        Persist();Studio();
    }
    static readonly string[] PresetKeys={"upscaler","upscaler_mode","texture_detail","draw_scale","crowd_density","traffic_density",
        "anisotropic_filtering","full_reflections"};
    string[] Preset(int n){
        string density=new[]{"40%","50%","75%","100%"}[n];
        return new[]{SupportsDlss()?"dlss":"fsr",new[]{"performance","balanced","quality","quality"}[n],
            n==0?"1 level down":"full",new[]{"50%","70%","80%","100%"}[n],density,density,
            n>=2?"on":"off",n==3?"on":"off"};
    }
    void UsePreset(int n){
        custom=n==4;
        if(custom){SelectTab(0);return;}
        if(mode==1)SetMode(0);
        var values=Preset(n);
        for(int i=0;i<values.Length;i++)Overrides[PresetKeys[i]]=values[i];
        Persist();SelectTab(0);
    }
    void SelectTab(int n){
        section=n;changedOnly=false;Get<TextBox>("Search").Text="";Get<ScrollViewer>("Scroll").ScrollToHome();Studio();
    }
    void Row(Panel body,string[] spec){
        string key=spec[1],v=Value(key);
        var line=new Grid{Height=45};
        if(key=="anisotropic_filtering")line.ToolTip="Sharpens roads and walls at shallow angles. Changing this can recompile some shaders.";
        if(key=="full_reflections")line.ToolTip="Forces full detail on ray-traced reflections. Turn off to use the console preset and reduce GPU work.";
        if(key=="frame_pacing")line.ToolTip="Evens out frames below the cap. This may add some input delay.";
        if(key=="fps_target")line.ToolTip="Measure 24 seconds of gameplay. If the GPU stays overloaded, lower the internal resolution next launch. Stops at Performance. Turn off to restore your saved mode.";
        line.Children.Add(Label((Overrides.ContainsKey(key)?"•  ":"")+spec[2],15,Overrides.ContainsKey(key)?Accent:White));
        if(key=="console"){
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,0,0)};
            foreach(string item in new[]{"series-s","series-x"}){
                string choice=item;
                var b=Btn(Format(item),()=>Choose(key,choice),true);b.Width=109;b.Height=34;b.Margin=new Thickness(2);b.FontSize=13;
                b.Background=v==item?Mint:Dark;b.Foreground=v==item?Ink:White;buttons.Children.Add(b);
            }
            line.Children.Add(buttons);
        }else if(key=="upscaler_sharpening"){
            var slider=new Slider{Minimum=0,Maximum=10,Width=170,IsSnapToTickEnabled=true,TickFrequency=1,VerticalAlignment=VerticalAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,80,0),Foreground=Accent,Value=v=="auto"?2:Math.Max(0,Array.IndexOf(spec,v)-4)};
            var output=Label(v=="auto"?"Auto":Format(v),14,White);output.HorizontalAlignment=HorizontalAlignment.Right;
            slider.ValueChanged+=delegate{var val=spec[4+(int)slider.Value];output.Text=Format(val);Overrides[key]=val;Persist();Summary();};
            line.Children.Add(slider);line.Children.Add(output);
        }else if(spec.Length==6 && spec[4]=="off" && spec[5]=="on"){
            var b=Btn("",()=>Choose(key,v=="on"?"off":"on"));b.HorizontalAlignment=HorizontalAlignment.Right;b.Padding=new Thickness(3);
            var track=new Border{Width=48,Height=26,CornerRadius=new CornerRadius(14),Background=v=="on"?Accent:Paint("3B4960")};
            track.Child=new Ellipse{Width=20,Height=20,Fill=White,Margin=new Thickness(3),HorizontalAlignment=v=="on"?HorizontalAlignment.Right:HorizontalAlignment.Left};
            b.Content=track;b.ToolTip=v=="auto"?"Use game default. Click to enable.":Format(v);line.Children.Add(b);
        }else{
            var choices=new[]{"auto"}.Concat(spec.Skip(4)).ToArray();
            Func<string,string> caption=x=>key=="fps_target"?(x=="auto"?"Off":x+" FPS"):Format(x);
            int idx=Math.Max(0,Array.IndexOf(choices,v));
            var group=new Grid{Width=226,Height=36};
            var bkg=new Border{CornerRadius=new CornerRadius(8),Background=Dark,Child=group,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            var center=Btn(caption(v),()=>Menu((Button)group.Children[0],choices.Select(caption).ToArray(),i=>Choose(key,choices[i]),idx));
            center.Margin=new Thickness(27,0,27,0);center.Padding=new Thickness(0,0,0,4);group.Children.Add(center);
            foreach(int d in new[]{-1,1}){
                int step=d;
                var arrow=Btn(d<0?"‹":"›",()=>Choose(key,choices[(idx+step+choices.Length)%choices.Length]));
                arrow.HorizontalAlignment=d<0?HorizontalAlignment.Left:HorizontalAlignment.Right;arrow.Foreground=Dim;arrow.FontSize=17;arrow.Width=29;arrow.Padding=new Thickness(1);
                group.Children.Add(arrow);
            }
            var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,4),IsHitTestVisible=false};
            for(int i=0;i<choices.Length;i++)dots.Children.Add(new Border{Height=2,Width=9,Margin=new Thickness(2,0,2,0),Background=i==idx?Accent:Paint("40506C")});
            group.Children.Add(dots);line.Children.Add(bkg);
        }
        body.Children.Add(line);
    }
    void Info(Panel body,string title,string text){
        var t=Label(title,17,White);t.Margin=new Thickness(0,8,0,4);body.Children.Add(t);
        var note=Label(text,15,Dim);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,0,0,13);body.Children.Add(note);
    }
    void Summary(){
        int chosen=Enumerable.Range(0,4).FirstOrDefault(n=>Preset(n).SequenceEqual(PresetKeys.Select(Value)));
        if(custom || !Preset(chosen).SequenceEqual(PresetKeys.Select(Value)))chosen=4;
        Cards(chosen);
        MemoryView();
        Get<TextBlock>("SummaryTitle").Text=PresetNames[chosen];
        Get<TextBlock>("Subtitle").Text=new[]{"Prioritize frame rate.","Full textures, fewer crowds.","16× filtering, standard reflections.","16× filtering, full reflections.","Your mix of settings below."}[chosen];
        var summary=Get<StackPanel>("Summary");summary.Children.Clear();
        foreach(var key in PresetKeys.Skip(1).Take(5)){
            var line=new Grid{Height=25};line.Children.Add(Label(Options.First(s=>s[1]==key)[2],14,Dim));
            var v=Label(Format(Value(key)),14,White);v.HorizontalAlignment=HorizontalAlignment.Right;line.Children.Add(v);summary.Children.Add(line);
        }
        Get<Button>("Changes").Content=(changedOnly?"Show all":"Show changed")+"  ("+Overrides.Count+")";
        Get<Button>("Mode").Content=Modes[mode]+"   ⌄";
        Get<Button>("Profile").Content="Profile "+(profile+1)+"     ⌄";
        var hint=TunedMode();
        string desc=PresetNames[chosen]+", "+Format(Value("console"))+", "+Format(Value("upscaler"))+" "+Format(hint==""||hint=="keep"?Value("upscaler_mode"):hint)+", "+Format(Value("resolution"));
        if(Overrides.ContainsKey("fps_target"))desc+=Value("upscaler")=="off"?", tuning unavailable":hint==""?", measuring on next play":", target "+Overrides["fps_target"]+" FPS";
        if(Validate(paths,mode!=2)==null)Get<TextBlock>("Details").Text=desc;
    }
    void Studio(){
        Navigation();
        var rows=Get<StackPanel>("Rows");rows.Children.Clear();
        string search=Get<TextBox>("Search").Text.Trim();
        Get<TextBlock>("Placeholder").Visibility=search.Length==0?Visibility.Visible:Visibility.Hidden;
        Get<TextBlock>("Headline").Text=search!=""?"Search settings":changedOnly?"Profile changes":Sections[section];
        bool design=section==6 && search=="" && !changedOnly;
        Get<Grid>("Body").Visibility=design?Visibility.Collapsed:Visibility.Visible;
        Get<Grid>("Design").Visibility=design?Visibility.Visible:Visibility.Collapsed;
        if(design)RefreshDesign();
        else if(search!=""||changedOnly){
            if(!changedOnly && "customize color accent theme background wallpaper photo picture".IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0){
                var open=Btn("Customize appearance",()=>SelectTab(6));open.Background=Dark;open.Height=38;rows.Children.Add(open);
            }
            foreach(var spec in Options.Where(s=>s[2].IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0 && (!changedOnly||Overrides.ContainsKey(s[1]))))Row(rows,spec);
            if(!changedOnly && "pack cache shader cache folder location storage pipelines".IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)CacheRow(rows);
            if(!changedOnly && "4k benchmark reference performance test".IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)BenchmarkRow(rows);
            if(rows.Children.Count==0)Info(rows,"No matching settings","Try a different search or select a tab above.");
        }else if(section==2){
            Info(rows,"Meditation • Madge with TrueKeys","After sitting down, use WASD for the left circle. Hold U and move the mouse to position the right circle. Release U to recenter it.");
            Info(rows,"Keyboard and mouse",Validate(paths,mode!=2)==null?(TrueKeys?"TrueKeys is installed for this game folder.":"Use the runtime controls in F10."):"Set up your game paths first.");
            var keys=Btn("Edit keybinds",()=>Get<Button>("Keys").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
            keys.IsEnabled=Get<Button>("Keys").IsEnabled;keys.Background=Dark;keys.HorizontalAlignment=HorizontalAlignment.Left;rows.Children.Add(keys);
        }else if(section==4){
            CacheRow(rows);
            Info(rows,"Launch mode",Modes[mode]+". Use the menu beside Play to switch between Modded, Performance and Clean.");
            var gameRow=new DockPanel{Margin=new Thickness(0,6,0,18)};
            var setup=Btn("Change game paths",()=>Setup(true));setup.Background=Dark;setup.Height=35;DockPanel.SetDock(setup,Dock.Right);gameRow.Children.Add(setup);
            var labels=new StackPanel{Margin=new Thickness(0,0,12,0)};
            labels.Children.Add(Label("Game folder",17,White));
            var gameFolder=Label(Game==""?"Choose your installation.":Path.GetDirectoryName(Game),14,Dim);
            gameFolder.ToolTip=gameFolder.Text;gameFolder.Margin=new Thickness(0,4,0,0);labels.Children.Add(gameFolder);
            gameRow.Children.Add(labels);rows.Children.Add(gameRow);
            var profileNote=Label("Profile "+(profile+1)+" is saved locally and applied at launch.",14,Dim);
            profileNote.ToolTip="Reset a section to use the game’s saved values. Performance mode overrides scaling with Balanced.";rows.Children.Add(profileNote);
        }else{
            if(section==5)BenchmarkRow(rows);
            foreach(var spec in Options.Where(s=>s[0]==section.ToString())){
                Row(rows,spec);
                if(spec[1]=="shader_preload"){
                    var hint=Label("Previously used starts faster but can pause in new areas. Full prepares all known pipelines before play and takes longer to start.",13,Dim);
                    hint.TextWrapping=TextWrapping.Wrap;
                    hint.Margin=new Thickness(0,0,0,10);
                    rows.Children.Add(hint);
                }
                if(spec[1]=="console"){var sub=Label("IMAGE QUALITY",11,Dim);sub.FontWeight=FontWeights.Bold;sub.Height=34;sub.Padding=new Thickness(0,10,0,0);rows.Children.Add(sub);}
            }
        }
        Get<Button>("Reset").IsEnabled=section!=2 && section!=4 && !changedOnly && search=="";
        Summary();
    }
    void InitStudio(){
        Gpu();
        Click("Settings",()=>SelectTab(0));
        Click("Max",delegate{w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;});
        Click("System",delegate{RefreshGpu();Studio();MessageBox.Show(w,gpu+"\nVRAM    "+Get<TextBlock>("Memory").Text+"\n"+Environment.ProcessorCount+" logical processors\n"+Environment.OSVersion.VersionString+"\n\nMadge Launcher   •   Windows x64\nBased on VODKA Continued by ClemEsBot1 and VODKA by skuza and contributors.",Title);});
        Click("Profile",()=>Menu(Get<Button>("Profile"),new[]{"Profile 1","Profile 2","Profile 3"},i=>{profile=i;custom=false;Persist();Studio();},profile));
        Click("Mode",()=>Menu(Get<Button>("Mode"),Modes,SetMode,mode));
        Click("Arrow",()=>Menu(Get<Button>("Arrow"),Modes,SetMode,mode));
        Click("Changes",delegate{changedOnly=!changedOnly;Get<TextBox>("Search").Clear();Studio();});
        Click("Reset",delegate{foreach(var opt in Options.Where(s=>s[0]==section.ToString()))Overrides.Remove(opt[1]);Persist();Studio();});
        Get<TextBox>("Search").TextChanged+=delegate{changedOnly=false;Studio();};
    }
}
