using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Launcher {
    const string Project="farzadmk/Madge-Launcher";
    const string ReleaseApi="https://api.github.com/repos/"+Project+"/releases/latest";
    const string DownloadRoot="https://github.com/"+Project+"/releases/download/";
    const string WindowsZip="Madge-Launcher-Windows-x64.zip";
    const long MaxDownload=768L*1024*1024;
    static readonly Version Installed=Assembly.GetExecutingAssembly().GetName().Version;
    static readonly string Current="v"+Installed.ToString(3);
    sealed class Asset { public string name,digest; public long size; }
    sealed class Release { public string tag_name; public bool draft,prerelease; public Asset[] assets; }
    sealed class Available { public Version Version;public string Tag,Hash; public long Size; }
    Available available;
    bool fetching,installing;
    readonly DispatcherTimer updateTimer=new DispatcherTimer{Interval=TimeSpan.FromHours(6)};
    static Available ParseRelease(string json,Version current){
        var info=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=14}.Deserialize<Release>(json);
        if(info==null || info.prerelease || info.draft || !Regex.IsMatch(info.tag_name??"",@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))return null;
        Version v;
        if(!Version.TryParse(info.tag_name.Substring(1)+".0",out v) || v<=current)return null;
        var asset=(info.assets??new Asset[0]).SingleOrDefault(a=>a!=null && a.name==WindowsZip);
        if(asset==null || asset.size<=0 || asset.size>MaxDownload || !Regex.IsMatch(asset.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"))
            throw new InvalidDataException("A verified Windows package is not available yet.");
        return new Available{Version=v,Tag=info.tag_name,Hash=asset.digest.Substring(7).ToUpperInvariant(),Size=asset.size};
    }
    static HttpClient Client(int seconds){
        if((int)ServicePointManager.SecurityProtocol!=0)ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var client=new HttpClient(new HttpClientHandler{UseCookies=false,MaxAutomaticRedirections=4});
        client.Timeout=TimeSpan.FromSeconds(seconds);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MadgeLauncher/"+Installed.ToString(3));
        return client;
    }
    static async Task<Available> Latest(Version version){
        using(var client=Client(12)){
            client.MaxResponseContentBufferSize=262144;
            using(var response=await client.GetAsync(ReleaseApi).ConfigureAwait(false)){
                response.EnsureSuccessStatusCode();
                if(response.RequestMessage.RequestUri.Host!="api.github.com" || response.RequestMessage.RequestUri.Scheme!="https")throw new InvalidDataException();
                return ParseRelease(await response.Content.ReadAsStringAsync().ConfigureAwait(false),version);
            }
        }
    }
    void ShowUpdate(string state=null){
        var b=Get<Button>("UpdateButton");
        b.Content=state??(available==null?Current+"   ·   Check for updates":"Update to "+available.Tag);
        b.IsEnabled=!fetching && !installing && child==null;
        b.Foreground=available==null?White:Ink;
        b.Background=available==null?Dark:Mint;
    }
    async void CheckUpdates(bool manual){
        if(fetching || installing || child!=null || testing)return;
        fetching=true;ShowUpdate(manual?"Checking…":null);
        string state=null;
        try{
            available=await Latest(Installed);
            if(manual && available==null)state=Current+"   ·   Up to date";
        }catch(Exception){
            if(manual)state="Check failed   ·   Retry";
        }finally{fetching=false;ShowUpdate(state);}
    }
    static async Task Download(Available release,string file,IProgress<int> progress){
        using(var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15)))
        using(var client=Client(60))
        using(var response=await client.GetAsync(DownloadRoot+release.Tag+"/"+WindowsZip,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
            response.EnsureSuccessStatusCode();
            var uri=response.RequestMessage.RequestUri;
            if(uri.Scheme!="https" || (uri.Host!="github.com" && !uri.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Unexpected download location.");
            using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true)){
                var buffer=new byte[131072];long bytes=0;int last=-1,read;
                while((read=await input.ReadAsync(buffer,0,buffer.Length,timeout.Token).ConfigureAwait(false))>0){
                    bytes+=read;
                    if(bytes>release.Size)throw new InvalidDataException("Package is too large.");
                    await output.WriteAsync(buffer,0,read,timeout.Token).ConfigureAwait(false);
                    int pct=(int)(bytes*100/release.Size);
                    if(pct!=last){progress.Report(pct);last=pct;}
                }
                if(bytes!=release.Size)throw new InvalidDataException("Incomplete download.");
            }
        }
    }
    static void StageUpdate(Available release,string archive,string stage){
        using(var stream=File.OpenRead(archive)){
            if(stream.Length!=release.Size || Digest(archive)!=release.Hash)
                throw new InvalidDataException("The update checksum did not match GitHub.");
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                var exe=zip.Entries.SingleOrDefault(e=>e.FullName=="Madge Launcher.exe");
                if(exe==null || exe.Length<1 || exe.Length>MaxDownload)throw new InvalidDataException("Invalid launcher package.");
                using(var input=exe.Open())
                using(var destination=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var bytes=new byte[131072];int read;
                    while((read=input.Read(bytes,0,bytes.Length))>0){
                        if(destination.Length+read>exe.Length)throw new InvalidDataException();
                        destination.Write(bytes,0,read);
                    }
                    if(destination.Length!=exe.Length)throw new InvalidDataException();
                }
            }
        }
        var product=FileVersionInfo.GetVersionInfo(stage);
        if(product.ProductName!="Madge" || new Version(product.FileMajorPart,product.FileMinorPart,product.FileBuildPart,product.FilePrivatePart)!=release.Version)
            throw new InvalidDataException("The launcher version does not match the release.");
    }
    static void RemoveStage(string path){
        try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    async void InstallUpdate(){
        if(installing || fetching || child!=null || available==null)return;
        if(Running()){Error("Close the game before updating Madge.");return;}
        var release=available;
        if(MessageBox.Show(w,"Download "+release.Tag+" from GitHub ("+Math.Ceiling(release.Size/1048576d)+" MB) and restart Madge?\n\nYour settings, pictures, saves, mods and cache stay in place.",
            "Update Madge Launcher",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        string file=Assembly.GetExecutingAssembly().Location;
        string temp=Full(".madge-"+Guid.NewGuid().ToString("N"));
        string archive=temp+".zip",stage=temp+".exe",backup=file+".previous";
        installing=true;ShowUpdate("Downloading 0%");
        Get<Button>("Play").IsEnabled=Get<Button>("Check").IsEnabled=false;
        try{
            await Download(release,archive,new Progress<int>(p=>{if(installing)ShowUpdate("Downloading "+p+"%");}));
            ShowUpdate("Verifying…");
            await Task.Run(()=>StageUpdate(release,archive,stage));
            if(Running())throw new IOException("Close the game and retry.");
            File.Replace(stage,file,backup);
            try{
                var next=Process.Start(new ProcessStartInfo(file,"--relaunch"){UseShellExecute=false,WorkingDirectory=Home});
                if(next==null)throw new IOException("Could not restart Madge.");
            }catch{File.Replace(backup,file,null);throw;}
            installing=false;w.Close();
        }catch(Exception e){
            installing=false;Update();ShowUpdate("Retry "+release.Tag);
            Error("Update failed. Your current launcher is still available.\n"+e.Message);
        }finally{RemoveStage(archive);RemoveStage(stage);}
    }
    void InitUpdates(){
        ShowUpdate();
        Click("UpdateButton",delegate{if(available==null)CheckUpdates(true);else InstallUpdate();});
        w.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(installing)e.Cancel=true;};
        w.Loaded+=delegate{if(!testing){CheckUpdates(false);updateTimer.Start();}};
        updateTimer.Tick+=delegate{CheckUpdates(false);};
        w.Closed+=delegate{updateTimer.Stop();};
    }
    int TestUpdates(){
        string prefix="{\"tag_name\":\"v99.1.0\",\"assets\":[{\"name\":\""+WindowsZip+"\",\"size\":20,\"digest\":\"sha256:";
        string json=prefix+new string('a',64)+"\"}]}";
        if(ParseRelease(json,Installed)==null || ParseRelease(json,new Version(99,1,0,0))!=null ||
           ParseRelease(json.Replace("99.1.0","1.0.0"),Installed)!=null || ParseRelease(json.Replace("99.1.0","99.1.0-beta"),Installed)!=null ||
           ParseRelease(json.Replace("{\"tag_name\"","{\"prerelease\":true,\"tag_name\""),Installed)!=null)return 110;
        try{ParseRelease(json.Replace("sha256:","none:"),Installed);return 111;}catch(InvalidDataException){}
        if(Environment.GetEnvironmentVariable("MADGE_TEST_LIVE_RELEASE")=="1"){
            var remote=Latest(new Version(0,0,0,0)).GetAwaiter().GetResult();
            if(remote==null || remote.Version<Installed)return 114;
            File.WriteAllText(Full("update-check.txt"),remote.Tag+" "+remote.Size+" "+remote.Hash);
        }
        string zip=Full(WindowsZip);
        if(!File.Exists(zip))return 0;
        var info=new Available{Hash="",Size=new FileInfo(zip).Length,Version=Installed};
        string stage=Full(".verify-"+Guid.NewGuid().ToString("N")+".exe");
        try{
            try{StageUpdate(info,zip,stage);return 112;}catch(InvalidDataException){}
            info.Hash=Digest(zip);StageUpdate(info,zip,stage);
            if(Digest(stage)!=Digest(Assembly.GetExecutingAssembly().Location))return 113;
        }finally{RemoveStage(stage);}
        return 0;
    }
}
