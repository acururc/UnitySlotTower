[CmdletBinding()]
param([string]$PlayerPath = 'Builds/Windows/UnitySlotTower.exe', [int]$TimeoutSeconds = 90, [switch]$ShowWindow,
    [ValidateRange(64, 7680)][int]$Width = 1280, [ValidateRange(64, 4320)][int]$Height = 720,
    [ValidatePattern('^[A-Za-z0-9_]*$')][string]$Scene = '', [ValidateSet('', 'Battle', 'Entrances')][string]$Tour = '')
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (-not [IO.Path]::IsPathRooted($PlayerPath)) { $PlayerPath = Join-Path $projectRoot $PlayerPath }
if (-not (Test-Path -LiteralPath $PlayerPath)) { throw "Player does not exist: $PlayerPath" }
$runDirectory = Join-Path $projectRoot ('Artifacts/Automation/Player/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + "-$PID")
New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null
$screenshot = Join-Path $runDirectory 'player.png'
$playerLog = Join-Path $runDirectory 'player.log'
$windowStyle = if ($ShowWindow) { 'Normal' } else { 'Hidden' }
$playerArguments = @('-screen-fullscreen','0','-screen-width',"$Width",'-screen-height',"$Height",'-logFile',('"' + $playerLog + '"'),$(if ($Tour) { '-automationTour' } else { '-automationScreenshot' }),('"' + $screenshot + '"'))
# Optional: play through part of the game (PlayerTour). The parts are independent and can run at the same time.
if ($Tour -eq 'Entrances') { $playerArguments += '-automationTourEntrances' }
# Optional: start from another build scene (by name) so it can be captured, e.g. -Scene Game for the battle field.
if ($Scene) { $playerArguments += @('-automationScene', $Scene) }
$player = Start-Process -FilePath $PlayerPath -ArgumentList $playerArguments -WorkingDirectory (Split-Path $PlayerPath) -WindowStyle $windowStyle -PassThru
$completed = $player.WaitForExit($TimeoutSeconds * 1000)
if (-not $completed) {
    # Only stop the process started by this verification run.
    $player.Kill()
    $player.WaitForExit()
}
$pngValid = $false
if (Test-Path -LiteralPath $screenshot) {
    $bytes = [IO.File]::ReadAllBytes($screenshot)
    $pngValid = $bytes.Length -gt 24 -and [BitConverter]::ToString($bytes,0,8) -eq '89-50-4E-47-0D-0A-1A-0A'
}
$result = [ordered]@{ completed=$completed; exitCode=$player.ExitCode; pngValid=$pngValid; scene=$Scene; screenshot=$screenshot; log=$playerLog; player=$PlayerPath }
$result | ConvertTo-Json | Set-Content (Join-Path $runDirectory 'result.json') -Encoding UTF8
$result | ConvertTo-Json
if (-not $completed -or $player.ExitCode -ne 0 -or -not $pngValid) { throw "Player verification failed. See $runDirectory" }
