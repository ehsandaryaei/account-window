$ErrorActionPreference='Stop'
$compiler=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($out)
& $compiler /nologo /target:exe /out:"$out\CoreTests.exe" "$PSScriptRoot\src\Core.cs" "$PSScriptRoot\tests\CoreTests.cs"
if($LASTEXITCODE -ne 0){throw 'Test compilation failed.'}
& "$out\CoreTests.exe"
if($LASTEXITCODE -ne 0){throw 'Tests failed.'}
& $compiler /nologo /target:exe /reference:System.Management.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /out:"$out\AdapterTests.exe" "$PSScriptRoot\src\Core.cs" "$PSScriptRoot\src\Models.cs" "$PSScriptRoot\src\IdentityReader.cs" "$PSScriptRoot\src\WindowsRuntime.cs" "$PSScriptRoot\src\ReleaseCheck.cs" "$PSScriptRoot\src\ChatArchive.cs" "$PSScriptRoot\tests\AdapterTests.cs"
if($LASTEXITCODE -ne 0){throw 'Adapter test compilation failed.'}
& "$out\AdapterTests.exe"
if($LASTEXITCODE -ne 0){throw 'Adapter tests failed.'}
