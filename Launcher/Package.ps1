param([string]$LauncherName="Madge Launcher.exe")
# Copy only named build artifacts and source paths. Never package an installed game folder.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location -LiteralPath $root
try {
 $release=New-Item -ItemType Directory -Force -Path "$root\Share"
 $zip="$release\Madge-Launcher-Windows-x64.zip"
 $sources="$release\Madge-Source.zip"
 $src=@("Launcher.cs","Loader.cs","Studio.cs","Memory.cs","Calibration.cs","Reference.cs","Cache.cs","Runtime.cs","MakeRuntime.ps1","dependencies.sha256","Artwork.cs","Customize.cs","Updates.cs","vram-model.json","Window.xaml","Build.ps1")
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 function Add-MadgeEntry($Archive,[string]$Source,[string]$Entry) {
   $file=Get-Item -LiteralPath $Source -Force
   if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Not a regular package input $Source"}
   $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($Archive,$file.FullName,$Entry.Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal)
 }
 function New-MadgePackage($dest,$includeRuntimeSources) {
   $temp=$dest+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
   $archive=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
   try {
     if(!$includeRuntimeSources){
       Add-MadgeEntry $archive $LauncherName 'Madge Launcher.exe'
       Add-MadgeEntry $archive 'Madge\LICENSE' 'LICENSE'
       Add-MadgeEntry $archive 'Launcher\README.txt' 'README.txt'
       foreach($notice in @('Archivo-OFL.txt','D3D12MA-LICENSE.txt','D3D12MA-NOTICES.txt','NIS-LICENSE.txt','VI-Ultrawide-CREDITS.txt')){
         Add-MadgeEntry $archive "licenses\$notice" "licenses/$notice"
       }
       foreach($file in $src){Add-MadgeEntry $archive "Launcher\$file" "Source/$file"}
     }else{
       foreach($file in ($src+@('README.txt','Package.ps1'))){Add-MadgeEntry $archive "Launcher\$file" "Launcher/$file"}
       foreach($file in @('Cargo.lock','Cargo.toml','LICENSE','README.md','rust-toolchain.toml','rustfmt.toml','.larp-root','.cargo/config.toml','scripts/fetch-ffx.ps1','scripts/get-runtimes.ps1','launcher/src/theme.css','launcher/src/vram-model.json','launcher/src-tauri/icons/icon.ico','launcher/src/fonts/OFL.txt','launcher/src/fonts/outfit.ttf')){
         Add-MadgeEntry $archive "Madge/$file" "Madge/$file"
       }
       foreach($file in @('native/bridge.rs','scripts/evidence/proof.py','scripts/evidence/telemetry.py','scripts/evidence/v1.schema.json')){
         Add-MadgeEntry $archive "Madge/$file" "Madge/$file"
       }
       foreach($folder in @('apps','crates','shaders','patches','third-party')){
         foreach($file in Get-ChildItem -LiteralPath "Madge\$folder" -File -Recurse -Force){
           if($file.Extension -in '.exe','.zip','.dll','.pdb','.log','.ini','.sav'){throw "Unexpected file $file"}
           Add-MadgeEntry $archive $file.FullName $file.FullName.Substring($root.Length+1)
         }
       }
     }
   }finally{$archive.Dispose()}
   if(Test-Path -LiteralPath $dest){[IO.File]::Move($temp,$dest,$true)}else{[IO.File]::Move($temp,$dest)}
   $check=[IO.Compression.ZipFile]::OpenRead($dest)
   try{
     if($check.Entries.FullName -match '(^|/)(cache|data|mods|saves|profiles|target)/|\.ini$|\.log$'){throw 'Unexpected private content'}
     "$dest   $($check.Entries.Count) files"
   }finally{$check.Dispose()}
 }
 New-MadgePackage $zip $false
 New-MadgePackage $sources $true
 Get-FileHash -LiteralPath $zip,$sources | ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"} | Set-Content -LiteralPath "$release\SHA256SUMS.txt" -Encoding ascii
}finally{Pop-Location}
