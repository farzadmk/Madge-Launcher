param(
  [string]$Release = "$PSScriptRoot\..\Madge\target\release",
  [string]$Dependencies = "$PSScriptRoot\..\Dependencies",
  [string]$Output = "$PSScriptRoot\Runtime.zip"
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files=[ordered]@{'madge.exe'=(Join-Path $Release 'madge.exe')}
$shaders=Get-ChildItem -LiteralPath (Join-Path $Release 'shader-replace') -File | Sort-Object Name
if(!($shaders | Where-Object Extension -eq '.dxil')){throw 'Missing compiled shaders'}
foreach($shader in $shaders){
  if($shader.Name -cnotmatch '^[0-9a-f]{16}\.(compute|pixel)\.(dxil|cbvs|views|interface|srvs|tsrvs|tuavs)$'){throw "Unexpected shader filename $shader"}
  $files["shader-replace/$($shader.Name)"]=$shader.FullName
}
$sidecar='shader-replace/nvidia-od/191ecaed66eea3b1.compute.dxil'
$files[$sidecar]=Join-Path $Release $sidecar
foreach($line in Get-Content -LiteralPath "$PSScriptRoot\dependencies.sha256"){
  if($line -cnotmatch '^([0-9A-F]{64})  ([a-zA-Z0-9._/-]+)$'){throw 'Invalid dependency manifest'}
  $name=$Matches[2];$expected=$Matches[1]
  $path=Join-Path $Dependencies $name
  if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected){throw "Unexpected dependency version $name"}
  $files[$name]=$path
}
$temp=$Output+'.'+[guid]::NewGuid().ToString('N')+'.part'
$bundle=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
try {
  $manifest=foreach($name in $files.Keys){
    $item=Get-Item -LiteralPath $files[$name]
    if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Unexpected runtime input $name"}
    $hash=(Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
    $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($bundle,$item.FullName,$name,[IO.Compression.CompressionLevel]::Optimal)
    "$hash  $name"
  }
  $writer=[IO.StreamWriter]::new($bundle.CreateEntry('contents.sha256').Open())
  try{foreach($line in $manifest){$writer.WriteLine($line)}}finally{$writer.Dispose()}
}finally{$bundle.Dispose()}
if(Test-Path -LiteralPath $Output){[IO.File]::Replace($temp,$Output,[NullString]::Value)}else{[IO.File]::Move($temp,$Output)}
"Prepared $($files.Count) runtime files."