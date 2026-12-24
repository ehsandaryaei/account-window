param([switch]$Package)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $compiler)){throw 'Build on Windows with .NET Framework 4.8.'}
$out=Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($out)
$version=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()
if($version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$'){throw 'Invalid release version.'}
$versionSource=Join-Path $out 'BuildVersion.cs'
@"
[assembly: System.Reflection.AssemblyVersion("$version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$version.0")]
"@ | Set-Content -LiteralPath $versionSource -Encoding Ascii
$sources=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$sources+= $versionSource
$compression=@('/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll')
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Management.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll @compression /win32manifest:"$PSScriptRoot\app.manifest" /win32icon:"$PSScriptRoot\assets\account-window.ico" /out:"$out\AccountWindow.exe" $sources
if($LASTEXITCODE -ne 0){throw 'Build failed.'}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AccountWindow.exe.config') -Destination $out
Write-Output 'Built bin/AccountWindow.exe'
if($Package){
 $dist=Join-Path $PSScriptRoot 'dist';[void][IO.Directory]::CreateDirectory($dist)
 $zip=Join-Path $dist "AccountWindow-$version-windows-x64.zip"
 $stage=Join-Path $dist 'portable';[void][IO.Directory]::CreateDirectory($stage)
 foreach($name in @('AccountWindow.exe','AccountWindow.exe.config')){Copy-Item -LiteralPath (Join-Path $out $name) -Destination $stage -Force}
 $docs=@('README.md','README.fa.md','LICENSE','PRIVACY.md','SECURITY.md','CHANGELOG.md')
 foreach($name in $docs){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $stage -Force}
 $packageFiles=@((Join-Path $stage 'AccountWindow.exe'),(Join-Path $stage 'AccountWindow.exe.config'))+@($docs | ForEach-Object {Join-Path $stage $_})
 $images=Join-Path $stage 'assets';[void][IO.Directory]::CreateDirectory($images)
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'assets\preview.png') -Destination $images -Force
 $packageFiles+=,$images
 Compress-Archive -LiteralPath $packageFiles -DestinationPath $zip -Force
 $hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant();[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'),$hash+'  '+[IO.Path]::GetFileName($zip)+[Environment]::NewLine)
 Write-Output 'Packaged portable release with SHA-256 checksum.'
}
