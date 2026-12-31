using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Runtime.InteropServices;

partial class Launcher {
    // The portable Windows subset of Madge's budget.ts. The shared model is
    // embedded so the launcher also works when copied as a single file.
    sealed class Model {
        public int reserve_percent, reserve_min, reserve_max, split, output_pixels, internal_pixels;
        public int output_rate, output_min, output_max, internal_rate, internal_min, internal_max;
        public int feature_rate,alternate_generator,neural_base,neural_rate,warp,warp_with_fg,warp_rate;
        public int margin_divisor,margin_min;
        public int[] series_s,series_x,pro,amd,texture_one,texture_two,rr,fg;
        public Dictionary<string,int[]> scales;
        public static Model Load(){
            using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("vram-model.json"))
            using(var reader=new StreamReader(file))return new JavaScriptSerializer().Deserialize<Model>(reader.ReadToEnd());
        }
    }
    readonly Model model=Model.Load();
    int totalMiB, liveMiB=-1;
    bool nvidia,amd,refreshing;
    readonly DispatcherTimer monitor=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
    static int Round(double n){return (int)Math.Round(n,MidpointRounding.AwayFromZero);}
    static int Clamp(int n,int min,int max){return Math.Max(min,Math.Min(max,n));}
    bool SupportsDlss(){
        return nvidia && gpu.IndexOf("RTX",StringComparison.OrdinalIgnoreCase)>=0;
    }
    int BudgetMiB(){
        // A recent Windows allowance on this adapter is more useful than a
        // fixed percentage of the card. Only the budget transfers across presets.
        var recent=observations.Find(SameCard);
        if(recent!=null)return recent.medianBudgetMb;
        return Math.Max(0,totalMiB-Clamp(totalMiB*model.reserve_percent/100,model.reserve_min,model.reserve_max));
    }
    string OutputResolution(){
        bool x=Value("console")=="series-x";
        int width,height;
        var dims=Value("resolution").Split('x');
        if(dims.Length!=2 || !Int32.TryParse(dims[0],out width) || !Int32.TryParse(dims[1],out height) || width<1 || height<1 || width>65535 || height>65535){
            var screen=System.Windows.Forms.Screen.PrimaryScreen;
            width=x?3840:1920;height=x?2160:1080;
            if(screen!=null){
                var b=screen.Bounds;
                width=1280;height=720;
                bool found=false;
                foreach(string size in new[]{"3840x2400","3840x2160","3440x1440","2560x1600","2560x1440","1920x1200","1920x1080","1680x1050","1664x936","1280x800","1280x720"}){
                    var parts=size.Split('x');int w=Int32.Parse(parts[0]),h=Int32.Parse(parts[1]);
                    if(w>b.Width || h>b.Height || (!x && w*h>2560*1440))continue;
                    bool match=w*b.Height==h*b.Width;
                    if(match||!found){width=w;height=h;found=true;}
                    if(match)break;
                }
            }
        }
        return width+"x"+height;
    }
    int EstimateMiB(string scale=null){
        var m=model;
        bool x=Value("console")=="series-x";
        int tier=BudgetMiB()<m.split?0:1;
        string up=Value("upscaler");
        if(scale==null)scale=LaunchScale(TunedMode());
        bool enabled=up!="off",dlss=SupportsDlss() && (up=="dlss" || up=="auto");
        var dimensions=OutputResolution().Split('x');
        int width=Int32.Parse(dimensions[0]),height=Int32.Parse(dimensions[1]);
        double pixels=(double)width*height, delta=(pixels-m.output_pixels)/1e6;
        if(!x && scale=="native" && (!dlss || Array.IndexOf(new[]{"1280x720","1280x800","1664x936","1680x1050","1920x1080","1920x1200","2560x1440"},width+"x"+height)<0))scale="quality";
        int[] ratio;
        if(!m.scales.TryGetValue(scale,out ratio))ratio=m.scales[x?"performance":"quality"];
        double factor=(double)ratio[0]/ratio[1];
        if(!enabled){
            var split=Value("scaling_mode").Split('/');
            int a,b;
            factor=split.Length==2 && Int32.TryParse(split[0],out a) && Int32.TryParse(split[1],out b) && a>0 && b>=a?(double)a/b:(x?.5:2.0/3);
        }
        int baseCost=(x?m.series_x:m.series_s)[tier]+(amd?m.amd[tier]:0);
        if(x && Value("bvh_quality")=="ultra" && Value("vehicle_max_texture_quality")=="ultra")baseCost+=m.pro[tier];
        if(Value("texture_detail")=="1 level down")baseCost-=m.texture_one[tier];
        if(Value("texture_detail")=="2 levels down")baseCost-=m.texture_two[tier];
        int output=Clamp(Round(delta*m.output_rate),m.output_min,m.output_max);
        int render=Clamp(Round((pixels*factor*factor-m.internal_pixels)/1e6*m.internal_rate),m.internal_min,m.internal_max);
        int extra=Math.Max(0,Round(delta*m.feature_rate));
        int effects=dlss && Value("ray_reconstruction")=="on"?m.rr[tier]+extra:0;
        int fg=Array.IndexOf(new[]{"2x","3x","4x"},Value("frame_generation"));
        string generator=Value("frame_generator");
        bool alternate=generator=="fsr"||generator=="xess"||!SupportsDlss();
        if(!SupportsDlss() && generator=="dlss" && fg>0)fg=0;
        if(enabled && fg>=0)effects+=m.fg[fg]+(alternate?m.alternate_generator:0)+extra;
        if(nvidia && enabled && Value("frame_warp")=="on" && (fg<0||!alternate))
            effects+=(fg>=0?m.warp_with_fg:m.warp)+Math.Max(0,Round(delta*m.warp_rate));
        if(SupportsDlss() && enabled && Value("neural_rendering")=="on"){
            string ns=Value("neural_rendering_scale"),np=Value("neural_rendering_passes");
            double nr=ns=="25%"?.25:ns=="50%"?.5:ns=="75%"?.75:1;
            int passes=totalMiB<=8192?1:np=="3x"?3:np=="2x"?2:1;
            double work=pixels*nr*nr;
            effects+=passes*(m.neural_base+Round(work*m.neural_rate/m.output_pixels))+(passes>1?(int)Math.Ceiling(work/262144):0);
        }
        return baseCost+output+render+effects;
    }
    void MemoryView(string scale=null){
        bool legacy;
        if(scale==null)scale=LaunchScale(TunedMode());
        var run=FindRun(scale,out legacy);
        int cost=run==null?EstimateMiB(scale):run.peakUsedMb,budget=BudgetMiB();
        if(run!=null){
            budget=run.medianBudgetMb;
        }
        // Keep the safety signal from a session in which the pager had to evict.
        bool pressure=run!=null && (run.maxPressureLevel>0 || run.overTargetSamples>0);
        bool high=budget>0 && cost>budget;
        bool close=budget>0 && cost+Math.Max(model.margin_min,budget/model.margin_divisor)>=budget;
        var fit=Get<TextBlock>("Fit");
        fit.Text=budget==0?"Estimate":high?"Over budget":pressure?"Pressure seen":close?"Near limit":"Within budget";
        fit.Foreground=high?Paint("FF8692"):close||pressure?Paint("FFC36C"):Accent;
        Get<TextBlock>("Source").Text=run==null?"Estimated VRAM":legacy?"Similar run":"Recorded VRAM";
        var estimate=Get<TextBlock>("Estimate");
        estimate.FontSize=25;
        estimate.Text=run==null?String.Format("≈ {0:F1} GB",cost/1024.0):(cost/1024.0).ToString("F2")+" GB";
        Get<TextBlock>("Budget").Text=budget>0?"/ "+(budget/1024.0).ToString("F1")+" GB budget":"";
        string draw=Format(Value("draw_scale")),crowd=Format(Value("crowd_density")),traffic=Format(Value("traffic_density"));
        string unmeasured=crowd==traffic?"Unmeasured  •  "+draw+" draw, "+crowd+" density":"Unmeasured  •  "+draw+" draw, "+crowd+" peds, "+traffic+" cars";
        Get<TextBlock>("Context").Text=run==null?unmeasured:String.Format("Peak shown  •  Median {0:F2} GB",run.medianUsedMb/1024.0);
        var bar=Get<Border>("Meter");
        bar.Width=budget>0?274*Math.Min(1.0,(double)cost/budget):0;
        bar.Background=fit.Foreground;
        Get<Border>("VramCard").ToolTip=run==null?
            "The graphics model estimates rendering costs. Play with this setup to measure the effect of distance and population."+
            (observations.Exists(SameCard)?"\nBudget uses the last recorded Windows allowance on this GPU and driver.":"\nBudget reserves part of GPU memory for Windows."):
            (legacy?"This older run did not record every graphics or mod setting. Play again for a matching measurement.":"Latest run matching the GPU, driver, rendering settings, distance, population and mod mode.")+
            String.Format("\n{0:N0} samples in {1} windows. Budget is the median Windows allowance. Scenes and installed mods can change the next run.",run.totalSamples,run.windows);
        Get<TextBlock>("Device").Text=totalMiB>0?gpu+"   •   "+(totalMiB/1024.0).ToString("F1")+" GB":gpu=="your GPU"?"GPU memory estimate":gpu;
        Get<TextBlock>("Memory").Text=liveMiB<0?"Unavailable":String.Format("{0:F1} of {1:F1} GB",liveMiB/1024.0,totalMiB/1024.0);
    }
    // DXGI_ADAPTER_DESC1, x64. Keep the LUID to query only this adapter's
    // dedicated memory on hybrid PCs. Never add a second GPU's free space.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AdapterInfo {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,SubSys,Revision;
        public ulong Dedicated,SystemBytes,Shared,Luid;
        public uint Flags;
    }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    delegate int EnumPreferred(IntPtr self,uint index,uint preference,ref Guid iid,out IntPtr adapter);
    delegate int GetInfo(IntPtr self,out AdapterInfo info);
    static Delegate Method(IntPtr self,int slot,Type type){
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),slot*IntPtr.Size),type);
    }
    static AdapterInfo? Preferred(){
        Guid factoryId=new Guid("c1b6694f-ff09-44a9-b03c-77900a0a1d17");
        Guid adapterId=new Guid("29038f61-3839-4626-91fd-086879011a05");
        IntPtr factory;
        if(CreateDXGIFactory1(ref factoryId,out factory)<0)return null;
        try{
            // IDXGIFactory6::EnumAdapterByGpuPreference, HIGH_PERFORMANCE.
            var next=(EnumPreferred)Method(factory,29,typeof(EnumPreferred));
            AdapterInfo? fallback=null;
            for(uint i=0;i<64;i++){
                IntPtr adapter;
                if(next(factory,i,2,ref adapterId,out adapter)<0)break;
                try{
                    AdapterInfo info;
                    // IDXGIAdapter1::GetDesc1. Skip remote and software devices.
                    if(((GetInfo)Method(adapter,10,typeof(GetInfo)))(adapter,out info)<0 ||
                       (info.Flags&3)!=0 || String.IsNullOrWhiteSpace(info.Name))continue;
                    if(info.Dedicated>=1024UL*1024*1024)return info;
                    if(!fallback.HasValue)fallback=info;
                }finally{Marshal.Release(adapter);}
            }
            return fallback;
        }finally{Marshal.Release(factory);}
    }
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQuery(string source,IntPtr data,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query,string path,IntPtr data,out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,IntPtr type,out CounterValue value);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Explicit)]
    struct CounterValue { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public long Bytes; }
    static int DedicatedUsage(ulong luid){
        IntPtr query,counter;
        if(PdhOpenQuery(null,IntPtr.Zero,out query)!=0)return -1;
        try{
            var path=String.Format(@"\GPU Adapter Memory(luid_0x{0:X8}_0x{1:X8}_phys_0)\Dedicated Usage",luid>>32,(uint)luid);
            CounterValue value;
            if(PdhAddEnglishCounter(query,path,IntPtr.Zero,out counter)!=0 || PdhCollectQueryData(query)!=0 ||
               PdhGetFormattedCounterValue(counter,0x400,IntPtr.Zero,out value)!=0 || value.Status>1 || value.Bytes<0)return -1;
            return checked((int)(value.Bytes>>20));
        }finally{PdhCloseQuery(query);}
    }
    ulong adapterLuid;
    void Adapter(){
        try{
            var preferred=Preferred();
            if(preferred.HasValue){
                var info=preferred.Value;
                gpu=info.Name.Trim().Replace("NVIDIA GeForce ","");
                nvidia=info.Vendor==0x10de;amd=info.Vendor==0x1002;
                totalMiB=(int)(info.Dedicated>>20);
                adapterLuid=info.Luid;
            }
        }catch(Exception){}
        try{
            using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
                if(root==null)return;
                foreach(string id in root.GetSubKeyNames()){
                    int index;
                    if(!Int32.TryParse(id,out index))continue;
                    using(var key=root.OpenSubKey(id)){
                        if(key==null)continue;
                        var name=key.GetValue("DriverDesc") as string;
                        if(adapterLuid!=0){
                            if(name!=null && String.Equals(name.Trim().Replace("NVIDIA GeForce ",""),gpu,StringComparison.OrdinalIgnoreCase)){
                                adapterDriver=key.GetValue("DriverVersion") as string;
                                return;
                            }
                            continue;
                        }
                        object bytes=key.GetValue("HardwareInformation.qwMemorySize");
                        if(name==null || !(bytes is long) || (long)bytes/1048576<=totalMiB)continue;
                        totalMiB=(int)((long)bytes/1048576);
                        gpu=name.Replace("NVIDIA GeForce ","");adapterDriver=key.GetValue("DriverVersion") as string;
                        nvidia=name.ToUpperInvariant().Contains("NVIDIA");
                        amd=name.ToUpperInvariant().Contains("RADEON");
                    }
                }
            }
        }catch(Exception){}
    }
    sealed class Sample {public string Name,Driver; public int Used,Total;}
    Sample ReadGpu(){
        if(adapterLuid!=0){
            try{
                int used=DedicatedUsage(adapterLuid);
                if(used>=0 && totalMiB>0)return new Sample{Name=gpu,Used=used,Total=totalMiB,Driver=adapterDriver};
            }catch(Exception){}
        }
        if(!nvidia && gpu!="your GPU")return null;
        try{
            string exe=Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
            if(!File.Exists(exe))return null;
            using(var p=Process.Start(new ProcessStartInfo(exe,"--query-gpu=name,memory.used,memory.total,driver_version --format=csv,noheader,nounits"){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true})){
                if(!p.WaitForExit(2200)||p.ExitCode!=0)return null;
                string row;
                Sample best=null;
                while((row=p.StandardOutput.ReadLine())!=null){
                    var fields=row.Split(',');
                    int used,total;
                    if(fields.Length==4 && Int32.TryParse(fields[1],out used) && Int32.TryParse(fields[2],out total) && total>0 && used>=0 && (best==null || total>best.Total))
                        best=new Sample{Name=fields[0].Trim().Replace("NVIDIA GeForce ",""),Used=used,Total=total,Driver=fields[3].Trim()};
                }
                return best!=null && (gpu=="your GPU" || String.Equals(gpu,best.Name,StringComparison.OrdinalIgnoreCase))?best:null;
            }
        }catch(Exception){return null;}
    }
    void AcceptGpu(Sample sample){
        liveMiB=-1;
        if(sample!=null){
            if(gpu=="your GPU")nvidia=true;
            adapterDriver=sample.Driver;gpu=sample.Name;liveMiB=sample.Used;totalMiB=sample.Total;
        }
    }
    async void RefreshGpu(){
        if(refreshing || w.WindowState==WindowState.Minimized || !w.IsVisible || testing)return;
        refreshing=true;
        try{
            var value=await System.Threading.Tasks.Task.Run((Func<Sample>)ReadGpu);
            if(!w.IsLoaded)return;
            AcceptGpu(value);MemoryView();
        }finally{refreshing=false;}
    }
    void Gpu(){
        Adapter();
        monitor.Tick+=delegate{RefreshGpu();};
        w.Loaded+=delegate{if(!testing){monitor.Start();RefreshGpu();}};
        w.Closed+=delegate{monitor.Stop();};
    }
}
