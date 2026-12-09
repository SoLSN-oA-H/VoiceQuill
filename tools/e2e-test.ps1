# 通しテスト：新しい一時プロファイルの Edge でローカルのテストページを開き、Win+H を送って、
# 「入力欄のカーソル位置に文字が入る・貼り付けも Enter も送信も起きない・IME の状態が元に戻る」を確かめる。
#
#   .\tools\e2e-test.ps1                      決まった文章を認識結果として使う（マイクも音声入力も使わない）
#   .\tools\e2e-test.ps1 -ImeOn               テストページの IME（日本語入力など）をオンにしてから行う
#   .\tools\e2e-test.ps1 -ImeOn -NoImeFix     IME 対策を切って、文章が崩れることを再現する
#   .\tools\e2e-test.ps1 -Real -Seconds 4     本物の録音を使う（マイクがオンになり、音声が Anthropic に送られる。その間に自分で話す）
#
# 注意：テスト用の Edge が前面に出て、数秒のあいだキー入力を受け取る。前面に出せなかったときは、何も送らずに失敗で終わる。
# 普段使っている VoiceQuill が起動していても動く（そちらはプログラムが送ったキーに反応しない）。
param([string]$Exe, [string]$Text = '保護者の方があった。以下などである。範囲内', [switch]$ImeOn, [switch]$NoImeFix, [switch]$Real, [int]$Seconds = 4)
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $Exe) { $Exe = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\VoiceQuill.exe' }
if (-not (Test-Path $Exe)) { throw "not found: $Exe (run build.ps1 first)" }

Add-Type @'
using System;using System.Runtime.InteropServices;using System.Text;
public static class VqTest{
 [DllImport("user32")]static extern void keybd_event(byte vk,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32")]public static extern IntPtr GetForegroundWindow();
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,IntPtr p);
 [DllImport("kernel32")]static extern uint GetCurrentThreadId();
 [DllImport("user32")]static extern bool AttachThreadInput(uint a,uint b,bool f);
 [DllImport("imm32")]static extern IntPtr ImmGetDefaultIMEWnd(IntPtr h);
 [DllImport("user32")]static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 public static string Title(IntPtr h){var s=new StringBuilder(8192);GetWindowText(h,s,8192);return s.ToString();}
 static void Tap(byte vk,bool down){keybd_event(vk,0,down?0u:2u,UIntPtr.Zero);System.Threading.Thread.Sleep(60);}
 public static void WinH(){Tap(0x5B,true);Tap(0x48,true);Tap(0x48,false);Tap(0x5B,false);}
 [DllImport("user32")]static extern void SwitchToThisWindow(IntPtr h,bool alt);
 [DllImport("user32")]static extern bool ShowWindow(IntPtr h,int c);
 [DllImport("user32")]static extern bool BringWindowToTop(IntPtr h);
 // ほかのアプリが前面を握っていても出せるよう、回数に応じて方法を変える
 public static void Front(IntPtr h,int attempt){
  uint me=GetCurrentThreadId(),fg=GetWindowThreadProcessId(GetForegroundWindow(),IntPtr.Zero);
  if(attempt%3==1){SwitchToThisWindow(h,true);return;}
  if(attempt%3==2){ShowWindow(h,6);System.Threading.Thread.Sleep(200);ShowWindow(h,9);}
  AttachThreadInput(me,fg,true);keybd_event(0x12,0,0,UIntPtr.Zero);BringWindowToTop(h);SetForegroundWindow(h);keybd_event(0x12,0,2,UIntPtr.Zero);AttachThreadInput(me,fg,false);}
 public static long Ime(IntPtr h,int set){var w=ImmGetDefaultIMEWnd(h);if(set>=0)SendMessage(w,0x283,new IntPtr(6),new IntPtr(set));return SendMessage(w,0x283,new IntPtr(5),IntPtr.Zero).ToInt64();}
}
'@

$tmp = Join-Path $env:TEMP ('voicequill-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
$log = Join-Path $tmp 'test.log'; $prof = Join-Path $tmp 'edge'; $page = Join-Path $tmp 't.html'
@'
<!doctype html><meta charset="utf-8"><title>VQT</title><form id=f><input id=i type=text size=80 value="前後"></form>
<script>const s={paste:0,enter:0,submit:0,comp:0};const i=document.getElementById('i');
function up(){document.title='VQT'+JSON.stringify({v:i.value,f:document.activeElement===i,...s})+'#';}
addEventListener('paste',()=>{s.paste++},true);addEventListener('keydown',e=>{if(e.key==='Enter')s.enter++},true);addEventListener('compositionstart',()=>{s.comp++},true);
f.addEventListener('submit',e=>{e.preventDefault();s.submit++});i.focus();i.setSelectionRange(1,1);setInterval(up,200);</script>
'@ | Set-Content -Path $page -Encoding UTF8

function WaitLog($pat, $sec) {
    $end = (Get-Date).AddSeconds($sec)
    while ((Get-Date) -lt $end) { if ((Test-Path $log) -and (Select-String -Path $log -Pattern $pat -Quiet -Encoding UTF8)) { return $true }; Start-Sleep -Milliseconds 150 }
    return $false
}

if ($NoImeFix) { $env:VOICEQUILL_NOIMEFIX = '1' } else { Remove-Item env:VOICEQUILL_NOIMEFIX -ErrorAction SilentlyContinue }
$appArgs = @('--test', "`"$log`""); if (-not $Real) { $appArgs += "`"$Text`"" }
$app = Start-Process $Exe -ArgumentList $appArgs -PassThru
$pass = $false
try {
    if (-not (WaitLog 'state Idle' 60)) { throw 'the app did not become ready' }
    $edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
    Start-Process $edge -ArgumentList "--user-data-dir=`"$prof`"", '--no-first-run', '--no-default-browser-check', '--disable-sync', '--new-window', "`"file:///$($page -replace '\\','/')`""
    $h = [IntPtr]::Zero
    for ($n = 0; $n -lt 100 -and $h -eq [IntPtr]::Zero; $n++) { Start-Sleep -Milliseconds 200; Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like 'VQT*' } | ForEach-Object { $h = $_.MainWindowHandle } }
    if ($h -eq [IntPtr]::Zero) { throw 'the test Edge window was not found' }
    for ($n = 0; $n -lt 15 -and [VqTest]::GetForegroundWindow() -ne $h; $n++) { [VqTest]::Front($h, $n); Start-Sleep -Milliseconds 500 }
    Start-Sleep -Milliseconds 1500
    $imeWant = 0; if ($ImeOn) { $imeWant = [VqTest]::Ime($h, 1) }
    Start-Sleep -Milliseconds 400
    # テスト用の Edge が前面にないときは、ほかのアプリにキーを送らないように止める
    if ([VqTest]::GetForegroundWindow() -ne $h) { throw 'the test window is not in front; nothing was sent' }
    [VqTest]::WinH()
    if (-not (WaitLog 'state Recording' 15)) { throw 'recording did not start' }
    if ($Real) { Write-Host "Speak now ($Seconds s)..."; Start-Sleep -Seconds $Seconds } else { Start-Sleep -Milliseconds 1000 }
    if ([VqTest]::GetForegroundWindow() -ne $h) { throw 'the test window lost focus; the stop key was not sent' }
    [VqTest]::WinH()
    [void](WaitLog 'session-end' 40); Start-Sleep -Milliseconds 1500
    $title = [VqTest]::Title($h); $imeAfter = [VqTest]::Ime($h, -1)
    $json = if ($title -match '^VQT(\{.*\})#') { $Matches[1] | ConvertFrom-Json } else { $null }
    "page: " + ($json | ConvertTo-Json -Compress)
    "ime before=$imeWant after=$imeAfter"
    if ($json) {
        $clean = $json.paste -eq 0 -and $json.enter -eq 0 -and $json.submit -eq 0
        if ($Real) { $pass = $clean -and $json.v.StartsWith('前') -and $json.v.EndsWith('後') -and $json.v.Length -gt 2 -and $imeAfter -eq $imeWant }
        else { $pass = $clean -and $json.v -eq ('前' + $Text + '後') -and $json.comp -eq 0 -and $imeAfter -eq $imeWant }
    }
}
finally {
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -like "*$prof*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    if (-not $app.HasExited) { [void]$app.CloseMainWindow(); if (-not $app.WaitForExit(4000)) { $app.Kill() } }
    Start-Sleep -Milliseconds 800
    "--- log"; if (Test-Path $log) { Get-Content $log -Encoding UTF8 }
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($pass) { 'RESULT: PASS'; exit 0 } else { 'RESULT: FAIL'; exit 1 }
