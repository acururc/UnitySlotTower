# 実際の Core の戦闘コードを自動で遊ばせて、方針ごとのクリア率を出す（Unity Editor は起動しない）。
# 例: pwsh -NoProfile -File .agents/skills/game-analysis/scripts/playsim/Run-PlaySim.ps1 -Runs 100 -Filter 基準
#   -Filter start  … ステージ2を開始所持金ごとに試す   -Filter search -Seconds 50 … 方針の数値を探す（環境変数 UP=sword+archer で強化の順を固定）
#   -Filter stage6 … そのステージだけを決まった所持金で試す（マップやウェーブの変更前後の比較用）
#   -Filter human … 人の記録のステージ開始時の状態から、賭け方・強化1段・同じ費用の強化を比べる
#   -Tables <フォルダ> … 数値を変えた表の写しで試す（本物の表は書き換えない）
param([int]$Runs = 100, [string]$Filter = '', [int]$Seconds = 50, [string]$Tables = '')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../../../../..").Path
if (-not $Tables) { $Tables = "$repo/Assets/UnitySlotTower/Data/Tables" }
$version = (Select-String -Path "$repo/ProjectSettings/ProjectVersion.txt" -Pattern '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value
$dotnet = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Data/DotNetSdk/dotnet.exe"
$work = Join-Path ([IO.Path]::GetTempPath()) 'unityslottower-playsim'
New-Item -ItemType Directory -Force $work | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>latest</LangVersion><InvariantGlobalization>true</InvariantGlobalization>
    <UseAppHost>false</UseAppHost><EnableDefaultCompileItems>false</EnableDefaultCompileItems><ServerGarbageCollection>true</ServerGarbageCollection>
  </PropertyGroup>
  <ItemGroup><Compile Include="$PSScriptRoot/PlaySim.cs" /><Compile Include="$repo/Assets/UnitySlotTower/Core/**/*.cs" /></ItemGroup>
</Project>
"@ | Set-Content "$work/playsim.csproj"
$log = & $dotnet build "$work/playsim.csproj" -c Release -o "$work/out" 2>&1
if ($LASTEXITCODE -ne 0) { $log | Select-String 'error' | Select-Object -First 10; exit 1 }
& $dotnet "$work/out/playsim.dll" $Tables $Runs $Filter $Seconds
exit $LASTEXITCODE
