param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$paths = ([xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root DefaultPath.props))).Project.PropertyGroup
$bin = Join-Path $PSScriptRoot "DSPModCompat.Tests/bin/$Configuration"
$profile = Join-Path $paths.ProfileDir BepInEx
$game = Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed/Assembly-CSharp.dll'
$coreBin = Join-Path $paths.ModSourcesRootDir 'DSPCore/DSPCore/bin'
$core = @($Configuration, 'Debug', 'Release') | ForEach-Object { Join-Path $coreBin "$_/DSPCore.dll" } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$core) { throw "Build DSPCore in $coreBin before validating local APIs" }

# Use the exact Cecil version shipped with the installed BepInEx patcher host.
[void][Reflection.Assembly]::LoadFrom((Join-Path $profile 'core/Mono.Cecil.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'DSPModCompat.Preloader.dll'))
$resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory((Split-Path -Parent $game))
$params = [Mono.Cecil.ReaderParameters]::new()
$params.AssemblyResolver = $resolver
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($game, $params)
try {
    foreach ($name in 'RefreshTrafficFix','StringTranslateFix') {
        $type = [DSPModCompat.Preloader.Preloader].Assembly.GetType("DSPModCompat.Preloader.$name", $true)
        $fix = [Activator]::CreateInstance($type, $true)
        if (!$fix.Apply($assembly.MainModule) -or $fix.Apply($assembly.MainModule)) { throw "Unexpected $name behavior on $game" }
    }
    $memory = [IO.MemoryStream]::new()
    try { $assembly.Write($memory) } finally { $memory.Dispose() }
    Write-Output 'PASS both legacy methods added once to the in-memory game assembly'
} finally { $assembly.Dispose(); $resolver.Dispose() }

foreach ($name in 'BepInEx','0Harmony','UnityEngine','UnityEngine.CoreModule','DSPModCompat','DSPModCompat.DspCoreBridge','DSPModCompat.NebulaBridge') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll"))
}
[void][Reflection.Assembly]::LoadFrom($game)
[void][Reflection.Assembly]::LoadFrom($core)
$plugins = [Collections.Generic.Dictionary[string,Version]]::new()
$plugins.Add('org.dspmodding.dspcore', '0.1.0')
$plugins.Add('me.xiaoye97.plugin.Dyson.LDBTool', '3.0.3')
$context = [DSPModCompat.CompatPatchContext]::new($plugins, [Action[string]]{ param($message) Write-Verbose $message })
try {
    foreach ($rule in [DSPModCompat.DspCoreBridge.Module]::new().Rules) { $rule.Apply.Invoke($context) }
    $context.Report([DSPModCompat.PatchResult]::new('success','Applied','ok',$null))
    $context.Report([DSPModCompat.PatchResult]::new('failure','Failed','test',[Exception]::new('sample')))
    $logger = [BepInEx.Logging.Logger]::CreateLogSource('LDBTool')
    $logger.LogWarning('Duplicate RecipeId:42 Name:test')
    $issues = [DSPCore.Diagnostics]::GetIssues()
    foreach ($code in 'compat.success','compat.failure','compat.ldbtool.proto') {
        if ($issues.Code -notcontains $code) { throw "DSPCore diagnostic missing: $code" }
    }
    if ([DSPCore.Errors]::GetReports().Message -notcontains 'sample') { throw 'Missing exception report' }
    Write-Output 'PASS DSPCore diagnostic status, exception and LDBTool log forwarding'

    $api = Join-Path $profile 'plugins/nebula-NebulaMultiplayerModApi/NebulaAPI.dll'
    [void][Reflection.Assembly]::LoadFrom($api)
    $plugins.Add('dsp.nebula-multiplayer', '0.9.27.52')
    $plugins.Add('dsp.nebula-multiplayer-api', '2.1.0.7')
    [NebulaAPI.NebulaModAPI]::NebulaIsInstalled = $true
    $guard = [DSPModCompat.NebulaBridge.Module]::new().Rules | Select-Object -First 1
    if ($guard.Apply.Invoke($context) -notlike '*multiplayer active = False*') { throw 'Unexpected Nebula API session state' }
    Write-Output 'PASS Nebula API session flags in an offline process'
} finally { $context.Dispose() }
