# VoiceQuill.exe をビルドする（1 ファイルの exe を dist\ に出す）
# 必要なもの：Windows に標準で入っている .NET Framework 4.8 だけ（SDK は不要）
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$out = Join-Path $dist 'VoiceQuill.exe'

& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    "/r:$fw\WPF\UIAutomationClient.dll" "/r:$fw\WPF\UIAutomationTypes.dll" "/r:$fw\WPF\WindowsBase.dll" `
    "/out:$out" (Join-Path $root 'src\*.cs')
if ($LASTEXITCODE -ne 0) { throw 'build failed' }
Write-Host "OK: $out"
