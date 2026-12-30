using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

partial class Launcher {
    // All values here come from the runtime's windowed DXGI observations.
    // Do not store paths, player identifiers, filenames of mods or save data.
    sealed class Observation {
        public int schema,windows,medianUsedMb,peakUsedMb,medianBudgetMb,maxPressureLevel;
        public long totalSamples,overTargetSamples,streamBudget,cardBudget,keptMipsMb;
        public string gpu,driverVersion,console,resolution,upscaler,upscalerMode,textureDetail,
            scalingMode,frameGenerator,frameGeneration,rayReconstruction,frameWarp,
            neuralRendering,neuralRenderingScale,neuralRenderingPasses,bvhQuality,
            vehicleMaxTextureQuality,rrPreset,dlssPreset,dlssInt8,drawScale,crowdDensity,trafficDensity,
            anisotropicFiltering,fullReflections,shadowSmoothing;
        public bool? modsEnabled;
        public bool Valid(){
            if(schema!=1 || windows<3 || totalSamples<windows || overTargetSamples<0 || overTargetSamples>totalSamples ||
               medianUsedMb<1536 || peakUsedMb<medianUsedMb || peakUsedMb>1048576 ||
               medianBudgetMb<512 || medianBudgetMb>1048576 || maxPressureLevel<0 ||
               String.IsNullOrWhiteSpace(gpu) || String.IsNullOrWhiteSpace(driverVersion))return false;
            return !String.IsNullOrEmpty(console) && !String.IsNullOrEmpty(resolution) &&
                !String.IsNullOrEmpty(upscaler) && !String.IsNullOrEmpty(upscalerMode) &&
                !String.IsNullOrEmpty(textureDetail) && !String.IsNullOrEmpty(frameGeneration);
        }
        public string Key(){
            return String.Join("|",new[]{gpu,driverVersion,console,resolution,upscaler,upscalerMode,textureDetail,
                scalingMode,frameGenerator,frameGeneration,rayReconstruction,frameWarp,neuralRendering,neuralRenderingScale,
                neuralRenderingPasses,bvhQuality,vehicleMaxTextureQuality,rrPreset,dlssPreset,dlssInt8,
                drawScale,crowdDensity,trafficDensity,modsEnabled.ToString(),cardBudget.ToString(),streamBudget.ToString(),keptMipsMb.ToString(),
                anisotropicFiltering,fullReflections,shadowSmoothing});
        }
    }
    readonly List<Observation> observations=new List<Observation>();
    string adapterDriver="",historyFolder="",lastStamp="";
    static string ReadSmall(string file,int limit){
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(stream.Length==0 || stream.Length>limit)throw new InvalidDataException();
            using(var reader=new StreamReader(stream))return reader.ReadToEnd();
        }
    }
    static void WriteHistory(string file,string json){
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,json);
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void ReadObservations(string folder,bool archive){
        // Refresh on activation and after play. Keep one completed run per
        // settings combination. Never relabel a previous run with today's UI.
        var serializer=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=6};
        string history=Path.Combine(folder,"madge-vram-history.json");
        if(historyFolder!=folder){
            historyFolder=folder;lastStamp="";observations.Clear();
            if(File.Exists(history)){
                try{
                    var prior=serializer.Deserialize<Observation[]>(ReadSmall(history,262144));
                    if(prior!=null)observations.AddRange(prior.Where(o=>o!=null && o.Valid()).Take(48));
                }catch(Exception){/* Corrupt history must not prevent startup. */}
            }
        }
        string latest=Path.Combine(folder,"vram-observed.json");
        if(!File.Exists(latest))return;
        try{
            var info=new FileInfo(latest);
            var stamp=info.LastWriteTimeUtc.Ticks+"-"+info.Length;
            if(stamp==lastStamp)return;
            var obs=serializer.Deserialize<Observation>(ReadSmall(latest,16384));
            if(obs==null || !obs.Valid())return;
            lastStamp=stamp;
            int idx=observations.FindIndex(o=>o.Key()==obs.Key());
            if(idx==0 && serializer.Serialize(observations[0])==serializer.Serialize(obs))return;
            if(idx>=0)observations.RemoveAt(idx);
            observations.Insert(0,obs);
            if(observations.Count>48)observations.RemoveRange(48,observations.Count-48);
            if(archive)WriteHistory(history,serializer.Serialize(observations));
        }catch(Exception){/* Missing, malformed or read-only data falls back to the model. */}
    }
    static string Normal(string text){
        return String.IsNullOrWhiteSpace(text)||text=="auto"||text=="default"?"default":text.ToLowerInvariant();
    }
    bool SameCard(Observation o){
        if(totalMiB<=0 || String.IsNullOrWhiteSpace(adapterDriver))return false;
        string device=o.gpu.Replace("NVIDIA GeForce ","").Trim();
        if(!String.Equals(device,gpu,StringComparison.OrdinalIgnoreCase))return false;
        string version=o.driverVersion;
        return version==adapterDriver || version.StartsWith(adapterDriver+" (",StringComparison.Ordinal)
            || (nvidia && version.EndsWith("(NVIDIA "+adapterDriver+")",StringComparison.Ordinal));
    }
    bool SameGraphics(Observation o){
        if(Overrides.ContainsKey("fps_target"))return false;
        if(!SameCard(o) || o.console!=Value("console") || o.resolution!=OutputResolution() ||
            o.cardBudget!=0 || o.streamBudget!=0 || o.keptMipsMb!=0)return false;
        if(o.modsEnabled.HasValue && o.modsEnabled.Value!=(mode!=2))return false;
        if(Normal(o.dlssPreset)!=Normal(Environment.GetEnvironmentVariable("LARP_DLSS_PRESET")) ||
           Normal(o.rrPreset)!=Normal(Environment.GetEnvironmentVariable("LARP_RR_PRESET")) ||
           (o.dlssInt8??"off")!=(Environment.GetEnvironmentVariable("LARP_DLSS_INT8")??"off"))return false;
        string passes=Value("neural_rendering_passes");
        if((o.neuralRenderingPasses??"1x")!=(passes=="2x"||passes=="3x"?passes:"1x"))return false;
        return Normal(o.upscaler)==Normal(Value("upscaler")) &&
            Normal(o.upscalerMode)==Normal(Value("upscaler_mode")) &&
            Normal(o.textureDetail)==Normal(Value("texture_detail")) &&
            Normal(o.anisotropicFiltering)==Normal(Value("anisotropic_filtering")) &&
            Normal(o.fullReflections)==Normal(Value("full_reflections")) &&
            Normal(o.shadowSmoothing)==Normal(Value("shadow_smoothing")) &&
            Normal(o.frameGenerator)==Normal(Value("frame_generator")) &&
            Normal(o.frameGeneration)==Normal(Value("frame_generation")) &&
            Normal(o.scalingMode)==Normal(Value("scaling_mode")) &&
            Normal(o.rayReconstruction)==Normal(Value("ray_reconstruction")) &&
            Normal(o.frameWarp)==Normal(Value("frame_warp")) &&
            Normal(o.neuralRendering)==Normal(Value("neural_rendering")) &&
            Normal(o.neuralRenderingScale)==Normal(Value("neural_rendering_scale")) &&
            Normal(o.bvhQuality)==Normal(Value("bvh_quality")) &&
            Normal(o.vehicleMaxTextureQuality)==Normal(Value("vehicle_max_texture_quality"));
    }
    Observation FindRun(out bool legacy){
        Observation partial=null;
        foreach(var obs in observations){
            if(!SameGraphics(obs))continue;
            if(String.IsNullOrEmpty(obs.drawScale) && String.IsNullOrEmpty(obs.crowdDensity) &&
                String.IsNullOrEmpty(obs.trafficDensity) && !obs.modsEnabled.HasValue){
                if(partial==null)partial=obs;
                continue;
            }
            if(obs.modsEnabled.HasValue && !String.IsNullOrEmpty(obs.drawScale) && !String.IsNullOrEmpty(obs.crowdDensity) &&
               !String.IsNullOrEmpty(obs.trafficDensity) && Normal(obs.drawScale)==Normal(Value("draw_scale")) &&
               Normal(obs.crowdDensity)==Normal(Value("crowd_density")) && Normal(obs.trafficDensity)==Normal(Value("traffic_density"))){
                if(String.IsNullOrEmpty(obs.anisotropicFiltering) || String.IsNullOrEmpty(obs.fullReflections) ||
                   String.IsNullOrEmpty(obs.shadowSmoothing)){
                    if(partial==null)partial=obs;
                    continue;
                }
                legacy=false;return obs;
            }
        }
        legacy=partial!=null;return partial;
    }
}
