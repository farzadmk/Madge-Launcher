param(
    [string]$OutputName="Madge Launcher.exe",
    [string]$RuntimeBundle="$PSScriptRoot\Runtime.zip",
    [switch]$ReuseBundle
)
$ErrorActionPreference = 'Stop'
if($ReuseBundle){
    # Rebuild just the UI from an extracted, trusted release.
    $existing=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PSScriptRoot\..\Madge Launcher.exe"))
    $src=$existing.GetManifestResourceStream("Runtime.zip")
    if(!$src){throw 'This launcher has no built-in runtime'}
    try{
        $dst=[IO.File]::Create($RuntimeBundle)
        try{$src.CopyTo($dst)}finally{$dst.Dispose()}
    }finally{$src.Dispose()}
}
if(!(Test-Path -LiteralPath $RuntimeBundle -PathType Leaf)){throw 'Build the runtime bundle with MakeRuntime.ps1 or use -ReuseBundle with an extracted release.'}
$RuntimeBundle=(Resolve-Path -LiteralPath $RuntimeBundle).Path
Push-Location -LiteralPath $PSScriptRoot
try {
    Add-Type -AssemblyName System.Drawing
    $bitmap = [System.Drawing.Bitmap]::new(128,128)
    $canvas = [System.Drawing.Graphics]::FromImage($bitmap)
    $canvas.SmoothingMode = 'AntiAlias'
    $canvas.FillEllipse([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(15,27,42)),0,0,127,127)
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Point]::new(60,30),[System.Drawing.Point]::new(60,100),[System.Drawing.Color]::FromArgb(123,245,210),[System.Drawing.Color]::FromArgb(58,217,214))
    $canvas.FillPolygon($brush,[System.Drawing.Point[]]@('20,96','20,32','39,32','64,64','89,32','108,32','108,96','89,96','89,61','64,91','39,61','39,96'))
    $canvas.Dispose()
    $brush.Dispose()
    $icon = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $out = [System.IO.File]::Create("$PSScriptRoot\Madge.ico")
    try { $icon.Save($out) } finally { $out.Dispose(); $icon.Dispose(); $bitmap.Dispose() }
    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:..\$OutputName" /win32icon:Madge.ico /resource:Window.xaml,Window.xaml "/lib:$fx\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll Launcher.cs Loader.cs Studio.cs Artwork.cs Customize.cs Updates.cs /r:System.Net.Http.dll /r:System.Drawing.dll Memory.cs Calibration.cs Reference.cs Cache.cs Runtime.cs /r:System.IO.Compression.dll "/resource:$RuntimeBundle,Runtime.zip" /resource:vram-model.json,vram-model.json /r:System.Web.Extensions.dll /nowarn:0649 /r:System.Windows.Forms.dll
    if ($LASTEXITCODE -ne 0) {throw 'Launcher build failed'}
} finally { Pop-Location }
