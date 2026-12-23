<#
Runs Unity without a window, at low priority, at most two at a time on this machine.
  .\unity.ps1 -Project C:\...\Game                                      open + compile, report errors
  .\unity.ps1 -Project C:\...\Game -Method PrototypeBuilder.SetupAll    run an editor method
  .\unity.ps1 -Project C:\...\Game -Tests EditMode [-Filter CarBench]   run tests, print failures
  .\unity.ps1 -Project C:\...\Game -Method PlayCaptureMenu.Run -NoQuit -Extra '-capture,C:\...\play.json'
Prints compile errors, exceptions and lines with [Tags]; the full log is in <Project>\Logs\<Log>.log
#>
param(
  [Parameter(Mandatory=$true)][string]$Project,
  [string]$Method = '', [string]$Tests = '', [string]$Filter = '',
  [string]$Log = 'run', [string[]]$Extra = @(),
  [switch]$NoQuit, [switch]$Alone, [int]$TimeoutMin = 45, [int]$MaxLines = 60
)
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe'
$Project = (Resolve-Path $Project).Path
$Extra = @($Extra | ForEach-Object { $_ -split ',' })     # 'powershell -File' passes 'a,b' as one string
New-Item -ItemType Directory -Force "$Project\Logs" | Out-Null
$logFile = "$Project\Logs\$Log.log"; $xml = "$Project\Logs\$Log.xml"
if (Test-Path $logFile) { Clear-Content $logFile }

# One of two slots. A slot whose owner died is taken over.
# The main project goes first: while it waits, runs of the helper copies under .work hold back.
$main = $Project -notmatch '\\\.work\\'; $flag = "$env:TEMP\gtauz_main_waits"
$slot = $null; $t0 = Get-Date
while (-not $slot) {
  if ($main) { Set-Content $flag 'waiting' }
  $hold = -not $main -and (Test-Path $flag) -and ((Get-Item $flag).LastWriteTime -gt (Get-Date).AddSeconds(-20))
  if (-not $hold) { foreach ($i in 1, 2) {
    $m = New-Object System.Threading.Mutex($false, "gtauz_unity_slot_$i")
    try { $got = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $got = $true }
    if ($got) { $slot = $m; $mine = $i; break } else { $m.Dispose() }
  } }
  if (-not $slot) {
    if (((Get-Date) - $t0).TotalMinutes -gt 60) { 'gave up waiting for a Unity slot'; exit 90 }
    Start-Sleep 3
  }
}
if ($Alone) {                                        # building the app needs all the memory: wait until the other slot is free too
  $other = $null
  while (-not $other) {
    Set-Content $flag 'waiting'
    foreach ($i in 1, 2) {
      $m = New-Object System.Threading.Mutex($false, "gtauz_unity_slot_$i")
      if ($i -eq $mine) { $m.Dispose(); continue }
      try { $got = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $got = $true }
      if ($got) { $other = $m } else { $m.Dispose() }
    }
    if (-not $other) { Start-Sleep 3 }
  }
}
if ($main) { Set-Content $flag 'running'; (Get-Item $flag).LastWriteTime = (Get-Date).AddHours(-1) }
try {
  $a = @('-batchmode', '-projectPath', "`"$Project`"", '-buildTarget', 'Android', '-logFile', "`"$logFile`"")
  if ($Tests) { $a += @('-runTests', '-testPlatform', $Tests, '-testResults', "`"$xml`""); if ($Filter) { $a += @('-testFilter', $Filter) } }
  else { if ($Method) { $a += @('-executeMethod', $Method) }; if (-not $NoQuit) { $a += '-quit' } }
  foreach ($e in $Extra) { $a += $(if ($e -match '\s') { "`"$e`"" } else { $e }) }
  $p = Start-Process -FilePath $unity -ArgumentList $a -PassThru
  $null = $p.Handle
  try { $p.PriorityClass = 'BelowNormal' } catch {}
  if (-not $p.WaitForExit($TimeoutMin * 60000)) { $p.Kill(); "TIMEOUT after $TimeoutMin min" }
  $code = $p.ExitCode
  $hits = Select-String -Path $logFile -Pattern 'error CS\d+', 'Shader error', 'Exception:', '^\[[A-Za-z]+\] ', '^\s+at .*Assets[\\/]', 'Aborting batchmode', 'No valid Unity Editor license' |
    Where-Object { $_.Line -notmatch '^\[(Licensing|UnityMemory|Package Manager|Subsystems|Collab|ScriptCompilation|usbmuxd|Performance|MODES|Physics::Module)' } | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique
  $hits | Select-Object -First $MaxLines
  if (@($hits).Count -gt $MaxLines) { "... $(@($hits).Count - $MaxLines) more lines in $logFile" }
  if ($Tests -and (Test-Path $xml)) {
    [xml]$r = Get-Content $xml
    $s = $r.'test-run'; "TESTS total=$($s.total) passed=$($s.passed) failed=$($s.failed) skipped=$($s.skipped)"
    $r.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { "FAILED $($_.fullname): " + ($_.failure.message.InnerText -replace '\s+', ' ') }
  }
  "EXIT $code  ($([math]::Round(((Get-Date)-$t0).TotalMinutes,1)) min)"
  exit $code
} finally { $slot.ReleaseMutex(); $slot.Dispose(); if ($other) { $other.ReleaseMutex(); $other.Dispose() } }
