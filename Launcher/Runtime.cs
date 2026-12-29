using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Launcher {
    static readonly string RuntimeFolder=Path.Combine(Home,"Runtime","1.4");
    static readonly string BuiltIn=Path.Combine(RuntimeFolder,"madge.exe");
    static string runtimeHash;
    static string Digest(string file){
        using(var input=File.OpenRead(file))
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
    }
    static void CheckDirectory(string path){
        if((Directory.CreateDirectory(path).Attributes & FileAttributes.ReparsePoint)!=0)
            throw new IOException("Madge needs a regular runtime folder. Extract the launcher in a new writable folder.");
    }
    // Only the embedded archive supplies executable files. Repair individual
    // missing or damaged members without replacing the user's settings.
    static void PrepareRuntime(){
        CheckDirectory(Path.Combine(Home,"Runtime"));
        CheckDirectory(RuntimeFolder);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Runtime.zip"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
        using(var manifest=new StreamReader(zip.GetEntry("contents.sha256").Open())){
            string line;
            while((line=manifest.ReadLine())!=null){
                string name=line.Substring(66),hash=line.Substring(0,64);
                string target=Path.GetFullPath(Path.Combine(RuntimeFolder,name));
                if(!target.StartsWith(RuntimeFolder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) ||
                   name.Contains("..") || name.Contains(":"))throw new InvalidDataException("Invalid runtime file.");
                CheckDirectory(Path.GetDirectoryName(target));
                var entry=zip.GetEntry(name);
                if(entry==null)throw new InvalidDataException("Incomplete runtime package.");
                if(name=="madge.exe")runtimeHash=hash;
                if(File.Exists(target)){
                    var local=new FileInfo(target);
                    if((local.Attributes & FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected linked runtime file.");
                    if(local.Length==entry.Length && Digest(target)==hash)continue;
                }
                string tmp=target+"."+Guid.NewGuid().ToString("N")+".part";
                try{
                    using(var src=entry.Open())
                    using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dst);
                    if(Digest(tmp)!=hash)throw new InvalidDataException("Runtime verification failed for "+name);
                    if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
        }
        if(runtimeHash==null || !File.Exists(BuiltIn))throw new InvalidDataException("Missing built-in runtime.");
    }
    static void InitializeRuntime(Application app,bool test){
        try{
            if(File.Exists(BuiltIn)){PrepareRuntime();return;}
            var splash=new Window {
                Title=Title,Width=390,Height=136,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Paint("101925")
            };
            if(test){splash.Opacity=0;splash.ShowInTaskbar=false;splash.ShowActivated=false;}
            var box=new StackPanel{Margin=new Thickness(24,18,24,16)};
            box.Children.Add(new TextBlock{Text="Preparing Madge for first launch…",Foreground=Paint("F2F6FB"),FontSize=17});
            box.Children.Add(new ProgressBar{Height=5,Margin=new Thickness(0,16,0,0),Foreground=Paint("61E2CC"),IsIndeterminate=true});
            splash.Content=box;
            Exception failure=null;bool done=false;
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            splash.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=!done;};
            splash.ContentRendered+=async delegate{
                try{await Task.Run((Action)PrepareRuntime);}catch(Exception e){failure=e;}
                done=true;splash.Close();
            };
            splash.ShowDialog();
            app.ShutdownMode=ShutdownMode.OnLastWindowClose;
            if(failure!=null)throw failure;
        }catch(Exception e){
            throw new IOException("Madge could not prepare its built-in files. Extract the launcher to a writable folder with enough free space.\n\n"+e.Message,e);
        }
    }
}