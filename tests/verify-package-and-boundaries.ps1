param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $PSScriptRoot "DSPModCompat.Tests/bin/$Configuration"
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Mono.Cecil.dll'))
$resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($bin)
$params = [Mono.Cecil.ReaderParameters]::new()
$params.AssemblyResolver = $resolver
$manifest = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'manifest.json') | ConvertFrom-Json
$version = $manifest.version_number
if ($manifest.name -cne 'DSPModCompat' -or $version -notmatch '^\d+\.\d+\.\d+$' -or
    $manifest.dependencies -isnot [array] -or $manifest.dependencies.Count -ne 1 -or
    $manifest.dependencies[0] -cne 'xiaoye97-BepInEx-5.4.17') { throw 'Invalid manifest name, version or dependencies' }

$files = @{'manifest.json'='manifest.json'; 'README.md'='artifacts/thunderstore/README.md'; 'LICENSE'='LICENSE'; 'icon.png'='icon.png'}
foreach ($project in 'DSPModCompat.Preloader','DSPModCompat','DSPModCompat.DspCoreBridge','DSPModCompat.NebulaBridge') {
    $folder = if ($project -eq 'DSPModCompat.Preloader') { 'patchers' } else { 'plugins/DSPModCompat' }
    $files["$folder/$project.dll"] = "$project/bin/$Configuration/$project.dll"
}

function Assert-Assembly($module, $file) {
    $name = [IO.Path]::GetFileNameWithoutExtension($file)
    if ($module.Assembly.Name.Name -cne $name) { throw "Unexpected assembly in $file" }
    $attributes = @($module.GetTypes() | ForEach-Object { $_.CustomAttributes })
    $plugins = @($attributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' })
    $refs = @($module.AssemblyReferences | ForEach-Object { $_.Name })
    if ($name -eq 'DSPModCompat') {
        if ($plugins.Count -ne 1 -or $plugins[0].ConstructorArguments[0].Value -cne 'org.dspmodding.dspmodcompat' -or
            $plugins[0].ConstructorArguments[1].Value -cne 'DSPModCompat' -or $plugins[0].ConstructorArguments[2].Value -cne $version) {
            throw 'Main BepInPlugin metadata does not match the package'
        }
        $deps = @($attributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInDependency' })
        foreach ($dep in $deps) {
            $arguments = $dep.ConstructorArguments
            if ($arguments.Count -ne 2 -or $arguments[1].Type.Name -ne 'DependencyFlags' -or $arguments[1].Value -ne 2) {
                throw "Expected SoftDependency for $($arguments[0].Value)"
            }
        }
        $allowed = 'mscorlib','System','System.Core','BepInEx','0Harmony','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule'
        $extra = @($refs | Where-Object { $_ -notin $allowed })
        if ($extra.Count) { throw "Unexpected main assembly reference: $extra" }
        Write-Output "PASS main plugin, $($deps.Count) soft dependencies, references: $refs"
    } else {
        if ($plugins.Count) { throw "Unexpected BepInPlugin in $name" }
        if ($refs -match '^(Nebula|ModFixerOne)' -or ($name -ne 'DSPModCompat.DspCoreBridge' -and $refs -match '^DSPCore')) {
            throw "Unexpected optional dependency in $name"
        }
        Write-Output "PASS $name has no plugin entry point"
    }
}

$path = Join-Path $root "artifacts/thunderstore/DSPModding-DSPModCompat-$version.zip"
$archive = [IO.Compression.ZipFile]::OpenRead($path)
try {
    if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP entry count' }
    foreach ($name in $files.Keys) {
        $entry = $archive.GetEntry($name)
        if (!$entry -or !$entry.Length) { throw "Missing or empty ZIP entry $name" }
        $stream = $entry.Open()
        $memory = [IO.MemoryStream]::new()
        try {
            $stream.CopyTo($memory)
            $memory.Position = 0
            $expected = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $root $files[$name])).Hash
            if ((Get-FileHash -Algorithm SHA256 -InputStream $memory).Hash -ne $expected) { throw "Stale ZIP entry $name" }
            $memory.Position = 0
            if ($name -eq 'README.md') {
                $text = [Text.Encoding]::UTF8.GetString($memory.ToArray())
                if ($text -match '<!-- thunderstore:|\]\(#' -or ([regex]::Matches($text, '<summary>.+?</summary>')).Count -ne 2) {
                    throw 'Expected a bilingual store README with absolute section links'
                }
                foreach ($source in 'README.md','README-EN.md') {
                    $lines = Get-Content -Encoding UTF8 -LiteralPath (Join-Path $root $source)
                    $start = [array]::IndexOf($lines, '<!-- thunderstore:start -->')
                    $end = [array]::IndexOf($lines, '<!-- thunderstore:end -->')
                    if ($start -lt 0 -or $end -le $start + 1) { throw "Invalid store section in $source" }
                    foreach ($line in $lines[($start + 1)..($end - 1)]) {
                        if ($line -and $line -notmatch '\]\(' -and !$text.Contains($line)) { throw "Stale store text from $source" }
                    }
                }
            } elseif ($name -eq 'icon.png') {
                $image = [Drawing.Image]::FromStream($memory)
                try {
                    if ($image.Width -ne 256 -or $image.Height -ne 256 -or $image.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) {
                        throw 'Expected a 256x256 PNG icon'
                    }
                } finally { $image.Dispose() }
            } elseif ($name.EndsWith('.dll')) {
                $module = [Mono.Cecil.ModuleDefinition]::ReadModule($memory, $params)
                try { Assert-Assembly $module $name } finally { $module.Dispose() }
            }
        } finally { $memory.Dispose(); $stream.Dispose() }
    }
    Write-Output "PASS all $($files.Count) ZIP entries match $Configuration, 256x256 PNG, BepInEx-only manifest"
} finally { $archive.Dispose(); $resolver.Dispose() }
