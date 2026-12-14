# Optional Windows test. Makes an animated pattern, never records your screen.
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path -Parent $PSScriptRoot) 'Frame.exe'
$out = Join-Path ([IO.Path]::GetTempPath()) ("Frame-test-" + [guid]::NewGuid().ToString() + ".mp4")
$p = Start-Process -FilePath $exe -ArgumentList ('--encoder-smoke "' + $out + '"') -Wait -PassThru
if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath $out)) { throw "Encoder did not produce an MP4." }
$bytes = [IO.File]::ReadAllBytes($out)
$container = [Text.Encoding]::ASCII.GetString($bytes)
if ($bytes.Length -lt 400 -or $container.Substring(4,4) -ne 'ftyp' -or !$container.Contains('moov') -or !$container.Contains('mdat')) { throw "Incomplete MP4: $out" }
Write-Host "MP4 packaging OK: $out"
Invoke-Item -LiteralPath $out
