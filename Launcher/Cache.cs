using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Launcher {
    // All profiles and launch modes share this cache. A blank choice follows
    // the installation, while a user-selected drive stays fixed across moves.
    string cacheOverride="";
    bool packing;
    void PackCache(){
        if(child!=null || Running()){Error("Close the game before packing shaders.");return;}
        var root=CacheFolder;
        if(!Directory.Exists(Path.Combine(root,"shaders")) && !Directory.Exists(Path.Combine(root,"pipelines","blobs"))){
            Error("Play once to create the shader cache first.");return;
        }
        if(MessageBox.Show(w,"Speed up repeated loads on hard drives by grouping cached shaders and pipelines into two files. This uses up to 1.25 GiB of extra disk space. The original files stay in place.\n\n"+root,Title,MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
        try{
            CheckCache(root);
            if(!File.Exists(BuiltIn) || Digest(BuiltIn)!=runtimeHash)throw new IOException("Restart Madge to restore the runtime.");
            var start=new System.Diagnostics.ProcessStartInfo(BuiltIn,"pack-cache \""+root+"\""){
                WorkingDirectory=RuntimeFolder,UseShellExecute=false,CreateNoWindow=true
            };
            child=System.Diagnostics.Process.Start(start);
        }catch(Exception e){Error(e.Message);return;}
        packing=true;
        Get<Button>("UpdateButton").IsEnabled=Get<Button>("Check").IsEnabled=Get<Button>("Play").IsEnabled=false;
        Get<Button>("Setup").IsEnabled=Get<UniformGrid>("Modes").IsEnabled=Get<Grid>("Body").IsEnabled=false;
        Get<UniformGrid>("Presets").IsEnabled=Get<Button>("Mode").IsEnabled=Get<Button>("Arrow").IsEnabled=false;
        Get<TextBlock>("PlayLabel").Text="Packing…";
        Status("Packing shader cache…",true);
        poll.Start();
    }
    string DefaultCache {get{return Path.Combine(Root,"cache");}}
    string CacheFolder {get{return cacheOverride==""?DefaultCache:CacheLocation(cacheOverride);}}
    static string CacheLocation(string raw){
        string path=raw.Trim().Trim('"').Replace('/','\\');
        if(path.Length==2 && path[1]==':')path+="\\";
        string root=Path.GetPathRoot(path);
        if(String.IsNullOrEmpty(root) || root.Length<3 || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\"))
            throw new ArgumentException("Enter a full folder path or select a drive.");
        string full=Path.GetFullPath(path).TrimEnd('\\');
        return full.Equals(root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)?Path.Combine(root,"MadgeCache"):full;
    }
    static bool Inside(string path,string parent){
        return (Path.GetFullPath(path).TrimEnd('\\')+"\\").StartsWith(Path.GetFullPath(parent).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }
    void CheckCache(string folder){
        if(Inside(Data,folder) || Inside(folder,Data) || Inside(Home,folder) ||
           Inside(folder,RuntimeFolder) || paths[0]!="" && Inside(paths[0],folder) ||
           paths[1]!="" && Inside(paths[1],folder))
            throw new IOException("Choose a dedicated cache folder separate from your game, launcher and save data.");
        Directory.CreateDirectory(folder);
        string probe=Path.Combine(folder,".madge-write-"+Guid.NewGuid().ToString("N"));
        using(var file=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){
            file.WriteByte(0);
        }
    }
    void CacheRow(Panel rows){
        var box=new Border{Background=Paint("182637"),BorderBrush=Paint("2B4156"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),Padding=new Thickness(14,11,12,11),Margin=new Thickness(0,7,0,6)};
        var layout=new DockPanel();
        var change=Btn("Change…",()=>EditCache(true));
        change.Background=Mint;change.Foreground=Ink;change.Height=35;change.Width=98;
        DockPanel.SetDock(change,Dock.Right);layout.Children.Add(change);
        var pack=Btn("Pack cache",PackCache);
        pack.Height=35;pack.Width=112;pack.Margin=new Thickness(0,0,8,0);
        pack.ToolTip="Group existing shaders for faster loading from a hard drive. Repack after changing graphics drivers or settings.";
        DockPanel.SetDock(pack,Dock.Right);layout.Children.Add(pack);
        var title=Label("Shader cache folder",16,White);
        var path=Label(cacheOverride==""?DefaultCache:cacheOverride,13,Dim);
        path.ToolTip=path.Text;path.Margin=new Thickness(0,4,0,0);path.TextTrimming=TextTrimming.CharacterEllipsis;
        var labels=new StackPanel{Margin=new Thickness(0,0,12,0)};
        labels.Children.Add(title);labels.Children.Add(path);layout.Children.Add(labels);
        box.Child=layout;rows.Children.Add(box);
    }
    void CacheHint(){
        var hint=Get<TextBlock>("CacheHint");
        hint.Foreground=Dim;
        try{
            string value=Get<TextBox>("CachePath").Text;
            if(String.IsNullOrWhiteSpace(value))value=DefaultCache;
            string dest=CacheLocation(value);
            hint.Text=String.Equals(dest,value.Trim().Trim('"').TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
                ?"A new folder may require recompiling shaders on the next launch. Existing files stay in the previous folder."
                :"Madge will use "+dest;
        }catch(Exception e){CacheError(e);}
    }
    void CacheError(Exception e){
        var hint=Get<TextBlock>("CacheHint");
        hint.Foreground=Paint("FFAD96");
        hint.Text="Cannot use this folder. "+e.Message;
    }
    void EditCache(bool show){
        Get<StackPanel>("Tools").IsEnabled=!show;
        Get<Grid>("Main").IsEnabled=!show;
        Get<Border>("Footer").IsEnabled=!show;
        Get<Grid>("CachePanel").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Get<Button>("Play").IsDefault=!show;
        Get<Button>("SaveCache").IsDefault=show;
        if(show){
            var field=Get<TextBox>("CachePath");
            field.Text=cacheOverride==""?DefaultCache:cacheOverride;
            CacheHint();field.Focus();field.SelectAll();
        }
    }
    void SaveCache(){
        try{
            string raw=Get<TextBox>("CachePath").Text;
            string folder=String.IsNullOrWhiteSpace(raw)?DefaultCache:CacheLocation(raw);
            CheckCache(folder);
            string choice=String.Equals(folder,DefaultCache,StringComparison.OrdinalIgnoreCase)?"":folder;
            Write(paths,choice);
            cacheOverride=choice;
            EditCache(false);Studio();
        }catch(Exception e){CacheError(e);}
    }
    void InitCache(){
        var field=Get<TextBox>("CachePath");
        field.TextChanged+=delegate{CacheHint();};
        Get<Grid>("CachePanel").PreviewKeyDown+=delegate(object src,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape){EditCache(false);e.Handled=true;}
        };
        Click("BrowseCache",delegate{
            using(var dlg=new System.Windows.Forms.FolderBrowserDialog()){
                dlg.Description="Choose a shader cache folder. Selecting a drive creates a MadgeCache folder on it.";
                if(Directory.Exists(field.Text))dlg.SelectedPath=field.Text;
                if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK)field.Text=CacheLocation(dlg.SelectedPath);
            }
        });
        Click("DefaultCache",delegate{field.Text=DefaultCache;CacheHint();});
        Click("CancelCache",()=>EditCache(false));
        Click("SaveCache",SaveCache);
    }

    // Exercise the real controls and serializer against a disposable INI.
    void TestCacheFolder(){
        if(!testing)throw new InvalidOperationException();
        string config=Config,prior=cacheOverride,data=Data;
        string folder=Path.Combine(Home,".cache-test-"+Guid.NewGuid().ToString("N"));
        string target=Path.Combine(folder,"Shader cache");
        Directory.CreateDirectory(folder);
        Config=Path.Combine(folder,"test.ini");
        try{
            SelectTab(4);Preview("cache-settings.png");
            EditCache(true);
            var input=Get<TextBox>("CachePath");
            var save=Get<Button>("SaveCache");
            Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!save.IsDefault || Get<Button>("Play").IsDefault || input.Text!=CacheFolder)
                throw new InvalidDataException("Cache editor did not open.");
            input.Text=target;click(Get<Button>("CancelCache"));
            if(cacheOverride!=prior || File.Exists(Config))throw new InvalidDataException("Cancel changed configuration.");
            EditCache(true);input.Text=target;click(save);
            if(!File.Exists(Config) || !Directory.Exists(target) || Get<Grid>("CachePanel").IsVisible)
                throw new InvalidDataException("Saving cache folder failed.");
            cacheOverride="";Load();
            if(CacheFolder!=target || Command(false).EnvironmentVariables["LARP_CACHE_DIR"]!=target ||
               Command(true).EnvironmentVariables["LARP_CACHE_DIR"]!=target || Data!=data)
                throw new InvalidDataException("Custom cache folder did not persist.");
            EditCache(true);
            foreach(string invalid in new[]{Config,Data,"relative"}){
                input.Text=invalid;click(save);
                if(!Get<Grid>("CachePanel").IsVisible || CacheFolder!=target || Setting(File.ReadAllLines(Config),"ShaderCache")!=target)
                    throw new InvalidDataException("Invalid cache folder was accepted.");
            }
            click(Get<Button>("DefaultCache"));click(save);Load();
            if(CacheFolder!=DefaultCache || File.ReadAllText(Config).Contains("ShaderCache="))
                throw new InvalidDataException("Cache default did not reset.");
            string original=paths[1];
            try{
                string incoming=original==""?paths[0]:"";
                File.WriteAllLines(Config,File.ReadAllLines(Config).Select(line=>line.StartsWith("ModGame=")?"ModGame="+incoming:line));
                Write(paths);
                if(paths[1]!=incoming || Full(Setting(File.ReadAllLines(Config),"ModGame"))!=incoming)
                    throw new InvalidDataException("External mod selection was lost.");
            }finally{
                paths[1]=original;savedModPath=Portable(original);LocateLocalFiles();
            }
            EditCache(true);Preview("cache-picker.png");EditCache(false);
        }finally{
            string fixture=Config;Config=config;cacheOverride=prior;
            File.Delete(fixture);
            if(Directory.Exists(target))Directory.Delete(target);
            Directory.Delete(folder);
            SelectTab(0);
        }
    }
}
