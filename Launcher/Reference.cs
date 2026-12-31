using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

partial class Launcher {
    bool benchmarking;
    volatile string benchmarkResult;
    volatile bool benchmarkReadFailed;
    const string ResultMarker="MADGE_REFERENCE_V2 ";

    // Set only the benchmark child environment. Preserve the user's saved
    // profile, launch mode, executable selections, driver and cache location.
    static void ReferenceSettings(ProcessStartInfo cmd,string backend){
        var env=cmd.EnvironmentVariables;
        env["MADGE_REFERENCE"]="1";
        env["LARP_LOG"]="info";
        env["LARP_RESOLUTION"]="3840x2160";
        env["LARP_UPSCALER"]=backend;
        env["LARP_UPSCALER_SCALE"]="quality";
        env["LARP_FRAME_GENERATION"]="off";
        env["LARP_FRAME_RATE"]="120";
        env["LARP_TEXTURE_DETAIL"]="full";
        env["LARP_DRAW_SCALE"]="100%";
        env["LARP_CROWD_DENSITY"]="100%";
        env["LARP_TRAFFIC_DENSITY"]="100%";
        env["LARP_RR"]="off";
        env["LARP_RT"]="hardware";
        ShaderPreparation(cmd,true);
    }

    void BenchmarkRow(Panel rows){
        var block=new StackPanel{Margin=new Thickness(0,0,0,10)};
        block.Children.Add(Label("4K benchmark",17,White));
        var note=Label("Series X  •  1440p to 4K  •  Quality  •  Ray tracing on  •  Frame generation off",13,Dim);
        note.TextWrapping=TextWrapping.Wrap;
        note.Margin=new Thickness(0,5,0,10);
        block.Children.Add(note);
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var up in SupportsDlss()?new[]{"dlss","fsr"}:new[]{"fsr"}){
            string choice=up;
            var button=Btn("Test "+Format(up),()=>StartReference(choice));
            button.Background=Dark;button.Height=34;button.Width=116;
            button.Margin=new Thickness(0,0,8,0);
            actions.Children.Add(button);
        }
        block.Children.Add(actions);
        rows.Children.Add(block);
    }

    void StartReference(string backend){
        if(child!=null || installing)return;
        if(Validate(paths,false)!=null){Setup(true);return;}
        string message="Start a clean run with "+Format(backend)+" Quality, full textures and 100% draw distance, pedestrians and traffic? 4K can exceed your GPU memory budget.\n\n"+
            "Load your save and play in the world without pausing. The window title shows the 30-second warm-up and 60-second capture. Close the game after capture completes to see the result.\n\n"+
            "Your launcher profile stays unchanged. Normal in-game autosaves still apply. The test runs locally.";
        if(MessageBox.Show(w,message,"4K benchmark",MessageBoxButton.OKCancel,MessageBoxImage.Information)==MessageBoxResult.OK)
            Launch(false,backend);
    }

    // Keep the numeric record and a warning flag. Raw messages can contain
    // paths, file names and account details and must never enter the report.
    void ObserveBenchmark(object sender,DataReceivedEventArgs e){
        ObserveLine(e.Data);
    }
    void ObserveLine(string line){
        if(benchmarkResult!=null || line==null)return;
        if(line.IndexOf("dstorage: request failed",StringComparison.Ordinal)>=0)benchmarkReadFailed=true;
        if(line.Length>512)return;
        int offset=line.IndexOf(ResultMarker,StringComparison.Ordinal);
        if(offset<0)return;
        string report=ParseReference(line.Substring(offset+ResultMarker.Length));
        if(report!=null)benchmarkResult=report;
    }
    string BenchmarkReport(){
        return benchmarkResult+(benchmarkReadFailed?
            "\n\nAsset read failures detected. Some detail may be missing. Verify your game files before comparing visual quality.":"");
    }
    static string ParseReference(string values){
        var parts=values.Trim().Split(' ');
        if(parts.Length!=12)return null;
        long[] n=new long[parts.Length];
        for(int i=0;i<parts.Length;i++)
            if(!long.TryParse(parts[i],NumberStyles.None,CultureInfo.InvariantCulture,out n[i]))return null;
        if((n[0]!=1&&n[0]!=2)||n[1]<1||n[1]>32768||n[2]<60000000||n[2]>5000000000L||
           n[3]<=0||n[3]>n[2]||n[4]!=(n[1]+99)/100||n[5]>n[6]||n[6]>n[3]||n[7]>1048576||
           n[8]>n[1]||n[11]>n[1]||(n[8]>0)!=(n[6]>=100000))return null;
        return String.Format(CultureInfo.InvariantCulture,
            "Series X  •  {0} Quality  •  2560×1440 to 3840×2160\nRay tracing on  •  Frame generation off\n{1} frames in {2:F2} s\n\n"+
            "{3:F2} rendered FPS  •  {4:F2} FPS 1% low\nMean frame time  {5:F2} ms\n95th percentile  {6:F2} ms\nLongest frame  {7:F2} ms\nPeak local GPU memory  {8}\n\n"+
            "Frames at least 100 ms  {9}\nMissed draws or dispatches  {10}\nMissed indirect executions  {11}\nFrames with at least 1 ms of pipeline waits  {12}",
            n[0]==1?"DLSS":"FSR",n[1],n[2]/1e6,n[1]*1e6/n[2],n[4]*1e6/n[3],n[2]/1000.0/n[1],
            n[5]/1000.0,n[6]/1000.0,n[7]==0?"Unavailable":(n[7]/1024.0).ToString("F2",CultureInfo.InvariantCulture)+" GiB",
            n[8],n[9],n[10],n[11])+"\n\n"+StabilityAdvice(n[8],n[9],n[10],n[11]);
    }

    static string StabilityAdvice(long slow,long draws,long indirect,long waits){
        if(draws>0 || indirect>0)
            return (slow>0?"Slow frames and missing rendering work detected. ":"Missing rendering work detected. ")+
                "Some objects may be missing. Repeat the same route with the same shader cache.";
        if(slow==0)return "No missed draws or frames of 100 ms or longer in this capture.";
        return "Slow frames detected with no missed draws. "+(waits>0?
            "Pipeline waits also occurred. Repeat the same route to check for first-use shader stalls.":
            "No pipeline waits reached 1 ms. Check GPU load and memory pressure during the slow section.");
    }

    void ShowBenchmark(){
        if(benchmarkResult==null){
            Error("No complete 4K run was recorded. Stay in gameplay for 90 seconds with the original benchmark settings. Loading screens and menus can restart the timer.");
            return;
        }
        string report=BenchmarkReport();
        string note="";
        try{
            string folder=Full("Benchmarks");
            Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+".txt");
            using(var output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write)))
                output.WriteLine(report);
            note="\n\nSaved in the Benchmarks folder beside the launcher.";
        }catch(IOException){note="\n\nCould not save this result.";}
        catch(UnauthorizedAccessException){note="\n\nCould not save this result.";}
        MessageBox.Show(w,report+note,"Local 4K benchmark",MessageBoxButton.OK,MessageBoxImage.Information);
    }

    bool TestReference(){
        if(!StabilityAdvice(0,0,0,0).StartsWith("No missed") ||
           !StabilityAdvice(1,0,0,0).Contains("GPU load") ||
           !StabilityAdvice(1,0,0,2).Contains("first-use") ||
           !StabilityAdvice(1,0,1,1).StartsWith("Slow frames and missing") ||
           !StabilityAdvice(0,1,0,0).StartsWith("Missing rendering"))return false;
        string before=String.Join("\n",ProfileLines());
        var saved=profiles[profile];
        var priorCache=cacheOverride;
        string probe=Path.Combine(Home,".gpu-test-"+Guid.NewGuid().ToString("N"));
        string hint=null;
        try{
            Directory.CreateDirectory(probe);
            cacheOverride=probe;
            profiles[profile]=new System.Collections.Generic.Dictionary<string,string>(saved);
            Overrides["shader_preload"]="full";
            var full=Command(false).EnvironmentVariables;
            if(full["LARP_LAZY_PIPELINES"]!="0" || full["LARP_LAZY_DRAWN_REPLAY"]!="0")return false;
            Overrides["shader_preload"]="previously used";
            Overrides["fps_target"]="40";
            Overrides["upscaler"]="dlss";
            Overrides["upscaler_mode"]="quality";
            if(Command(false,"dlss").EnvironmentVariables["MADGE_FPS_TARGET"]!=null)return false;
            var used=Command(false).EnvironmentVariables;
            if(used["MADGE_FPS_TARGET"]!="40" || used["MADGE_TUNE_KEY"].Length!=32)return false;
            if(Command(true).EnvironmentVariables["MADGE_TUNE_KEY"]!=null)return false;
            hint=Path.Combine(probe,"madge-gpu-"+used["MADGE_TUNE_KEY"]+".hint");
            File.WriteAllText(hint,"performance");
            var tuned=Command(false).EnvironmentVariables;
            if(tuned["LARP_UPSCALER_SCALE"]!="performance" || tuned["MADGE_FPS_TARGET"]!=null ||
               Command(false,"fsr").EnvironmentVariables["LARP_UPSCALER_SCALE"]!="quality" ||
               Overrides["upscaler_mode"]!="quality")return false;
            Remeasure(used["MADGE_TUNE_KEY"]);
            if(File.Exists(hint) || Command(false).EnvironmentVariables["MADGE_FPS_TARGET"]!="40" ||
               Overrides["upscaler_mode"]!="quality")return false;
            File.WriteAllText(hint,"unknown");
            if(Command(false).EnvironmentVariables["MADGE_FPS_TARGET"]!="40")return false;
            Overrides["fps_target"]="30";
            if(TuningKey()==used["MADGE_TUNE_KEY"])return false;
            if(used["LARP_LAZY_PIPELINES"]!="1" || used["LARP_LAZY_DRAWN_REPLAY"]!="1" ||
               used["LARP_WAIT_PIPELINES"]!="1" || used["LARP_CUT_PSO_PRELOAD"]!="1")return false;
        }finally{
            profiles[profile]=saved;cacheOverride=priorCache;
            if(hint!=null)File.Delete(hint);
            if(Directory.Exists(probe))Directory.Delete(probe);
        }
        foreach(var b in new[]{"dlss","fsr"}){
            var cmd=Command(false,b);
            var e=cmd.EnvironmentVariables;
            if(cmd.FileName!=BuiltIn || !cmd.Arguments.Contains("--console series-x --execute") ||
                !cmd.RedirectStandardError || e["LARP_NO_MODS"]!="1" || e["LARP_UPSCALER"]!=b ||
                e["LARP_UPSCALER_SCALE"]!="quality" || e["LARP_FRAME_GENERATION"]!="off" ||
                e["LARP_RESOLUTION"]!="3840x2160" || e["MADGE_REFERENCE"]!="1" || e["LARP_RT"]!="hardware" ||
                e["LARP_DRAW_SCALE"]!="100%" || e["LARP_TEXTURE_DETAIL"]!="full" ||
                e["LARP_LAZY_PIPELINES"]!="1" || e["LARP_LAZY_DRAWN_REPLAY"]!="1" ||
                e["LARP_WAIT_PIPELINES"]!="1" || e["LARP_CUT_PSO_PRELOAD"]!="1")return false;
        }
        ObserveLine("WARN dstorage: request failed: archive=private-test");
        ObserveLine("INFO larp_gpu::host::reference: "+ResultMarker+"1 1800 60000000 900000 18 47000 64000 6144 0 1 2 3");
        var result=BenchmarkReport();
        if(!result.Contains("Asset read failures")||result.Contains("private-test"))return false;
        benchmarkReadFailed=false;
        benchmarkResult=null;
        return result!=null && result.Contains("30.00 rendered FPS") && result.Contains("20.00 FPS 1% low") &&
            result.Contains("6.00 GiB") && result.Contains("dispatches  1") && result.Contains("executions  2") &&
            result.Contains("pipeline waits  3") && ParseReference("2 1800 59000000 900000 18 47000 64000 6144 0 0 0 0")==null &&
            ParseReference("3 1800 60000000 900000 18 47000 64000 6144 0 0 0 0")==null && ParseReference("invalid")==null &&
            ParseReference("2 1800 60000000 900000 18 47000 64000 6144 1 0 0 0")==null &&
            before==String.Join("\n",ProfileLines());
    }
}
