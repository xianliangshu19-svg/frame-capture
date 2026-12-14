$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (!(Test-Path -LiteralPath $csc)) { throw '.NET Framework C# compiler not found.' }
Push-Location $PSScriptRoot
try {
   $sources = @(Get-ChildItem -LiteralPath . -Filter '*.cs' | Where-Object { $_.Name -ne 'Geometry.cs' } | ForEach-Object { $_.FullName })
 & $csc /nologo /target:winexe /platform:anycpu /optimize+ /unsafe+ /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:Frame.ico /win32manifest:Frame.manifest /out:Frame.exe @sources
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)." }
    Write-Host 'Built Frame.exe'
} finally { Pop-Location }
