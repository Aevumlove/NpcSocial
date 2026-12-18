param(
    [string]$GameDir = $env:SFM_GAME_DIR,
    [string]$DotNetDir = $env:SFM_DOTNET6_DIR,
    [string]$CscPath = '',
    [string]$Lang = 'zh'
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($GameDir) -or -not (Test-Path -LiteralPath $GameDir)) {
    throw 'Game directory not found. Pass -GameDir "D:\Games\SecretFlasherManaka" or set environment variable SFM_GAME_DIR.'
}
$game = (Resolve-Path -LiteralPath $GameDir).Path

if ([string]::IsNullOrWhiteSpace($CscPath)) {
    $netFxCsc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (Test-Path -LiteralPath $netFxCsc) {
        $CscPath = $netFxCsc
    }
    else {
        $cmd = Get-Command 'csc.exe' -ErrorAction SilentlyContinue
        if ($cmd) { $CscPath = $cmd.Source }
    }
}
if ([string]::IsNullOrWhiteSpace($CscPath) -or -not (Test-Path -LiteralPath $CscPath)) {
    throw 'Could not locate csc.exe (.NET Framework v4.0.30319). Pass -CscPath explicitly.'
}
$csc = $CscPath

if ([string]::IsNullOrWhiteSpace($DotNetDir) -or -not (Test-Path -LiteralPath $DotNetDir)) {
    $sharedRoot = Join-Path $env:ProgramFiles 'dotnet\shared\Microsoft.NETCore.App'
    if (Test-Path -LiteralPath $sharedRoot) {
        $cand = Get-ChildItem -LiteralPath $sharedRoot -Directory | Where-Object { $_.Name -like '6.*' } | Sort-Object Name -Descending | Select-Object -First 1
        if ($cand) { $DotNetDir = $cand.FullName }
    }
}
if ([string]::IsNullOrWhiteSpace($DotNetDir) -or -not (Test-Path -LiteralPath $DotNetDir)) {
    $bundled = Join-Path $game 'dotnet'
    if (Test-Path -LiteralPath (Join-Path $bundled 'System.Private.CoreLib.dll')) {
        $DotNetDir = $bundled
    }
}
if ([string]::IsNullOrWhiteSpace($DotNetDir) -or -not (Test-Path -LiteralPath $DotNetDir)) {
    throw 'Could not locate .NET 6 shared runtime (6.*). Pass -DotNetDir "C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.0.x" or set SFM_DOTNET6_DIR.'
}
$fw = (Resolve-Path -LiteralPath $DotNetDir).Path

$outDir = Join-Path $PSScriptRoot 'bin'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }

$refs = @(
    (Join-Path $fw 'System.Runtime.dll'),
    (Join-Path $fw 'System.Private.CoreLib.dll'),
    (Join-Path $fw 'mscorlib.dll'),
    (Join-Path $fw 'netstandard.dll'),
    (Join-Path $fw 'System.Collections.dll'),
    (Join-Path $fw 'System.Collections.Concurrent.dll'),
    (Join-Path $fw 'System.Linq.dll'),
    (Join-Path $fw 'System.Net.Http.dll'),
    (Join-Path $fw 'System.Net.Primitives.dll'),
    (Join-Path $fw 'System.Net.Security.dll'),
    (Join-Path $fw 'System.Private.Uri.dll'),
    (Join-Path $fw 'System.Text.Json.dll'),
    (Join-Path $fw 'System.Text.Encodings.Web.dll'),
    (Join-Path $fw 'System.Memory.dll'),
    (Join-Path $fw 'System.Buffers.dll'),
    (Join-Path $fw 'System.Threading.dll'),
    (Join-Path $fw 'System.Threading.Tasks.dll'),
    (Join-Path $fw 'System.Runtime.Extensions.dll'),
    (Join-Path $fw 'System.Diagnostics.DiagnosticSource.dll'),
    (Join-Path $game 'BepInEx\core\BepInEx.Core.dll'),
    (Join-Path $game 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'),
    (Join-Path $game 'BepInEx\core\0Harmony.dll'),
    (Join-Path $game 'BepInEx\core\Il2CppInterop.Runtime.dll'),
    (Join-Path $game 'BepInEx\interop\Il2Cppmscorlib.dll'),
    (Join-Path $game 'BepInEx\interop\Assembly-CSharp.dll'),
    (Join-Path $game 'BepInEx\unity-libs\UnityEngine.CoreModule.dll'),
    (Join-Path $game 'BepInEx\interop\UnityEngine.IMGUIModule.dll'),
    (Join-Path $game 'BepInEx\interop\UnityEngine.UI.dll'),
    (Join-Path $game 'BepInEx\interop\UnityEngine.UIModule.dll'),
    (Join-Path $game 'BepInEx\interop\UnityEngine.ImageConversionModule.dll'),
    (Join-Path $game 'BepInEx\interop\UnityEngine.TextRenderingModule.dll'),
    (Join-Path $game 'BepInEx\interop\Unity.TextMeshPro.dll'),
    (Join-Path $game 'BepInEx\interop\Unity.InputSystem.dll'),
    (Join-Path $game 'BepInEx\unity-libs\UnityEngine.PhysicsModule.dll'),
    (Join-Path $game 'BepInEx\plugins\SFM_custom_mission_v2.dll')
)

$missing = @($refs | Where-Object { -not (Test-Path -LiteralPath $_) })
if ($missing.Count -gt 0) {
    throw ('Missing reference(s): ' + ($missing -join ', '))
}

$isEn = ($Lang -ne $null -and $Lang.Trim().ToLowerInvariant() -eq 'en')
$outName = if ($isEn) { 'NpcSocial_en.dll' } else { 'NpcSocial.dll' }
$outPath = Join-Path $outDir $outName

$args = @(
    '/nologo',
    '/noconfig',
    '/nostdlib',
    '/target:library',
    '/langversion:5',
    '/codepage:65001',
    '/warn:0',
    ('/out:"' + $outPath + '"')
)
if ($isEn) {
    $args += '/define:DEFAULT_LANG_EN'
}
foreach ($r in $refs) {
    $args += ('/reference:"' + $r + '"')
}

$sources = @(
    'Plugin.cs',
    'Loc.cs',
    'SocialModels.cs',
    'SocialStore.cs',
    'ActionFactories.cs',
    'UiKit.cs',
    'PhotoService.cs',
    'PhotoCameraDirector.cs',
    'VisualExposureBridge.cs',
    'ChatService.cs',
    'NpcPresenceManager.cs',
    'NpcBeaconHud.cs',
    'AmbientDirector.cs',
    'WitnessPaparazziDirector.cs',
    'SocialApp.cs',
    'SocialOverlay.cs',
    'SocialOverlayView.cs',
    'SocialOverlayView.Feed.cs',
    'SocialOverlayView.Chat.cs',
    'SocialOverlayView.Album.cs',
    'SocialOverlayView.Extras.cs',
    'SocialOverlayView.ProfileSettings.cs',
    'InputAndCursorPatch.cs',
    'TickPatch.cs'
)
foreach ($s in $sources) {
    $args += ('"' + (Join-Path $PSScriptRoot $s) + '"')
}

& $csc $args
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}

Get-Item $outPath | Select-Object FullName, Length, LastWriteTime
