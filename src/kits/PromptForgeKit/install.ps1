# prompt-forge kit installer — merge-safe: the skill lands in its kit-owned subpath,
# foreign content in the destination skills homes survives. No settings or hooks touched.
param(
    [string]$BaseHome,
    [ValidateSet('claude', 'qwen', 'all')]
    [string]$Runtime = 'all',
    [switch]$Uninstall,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$manifest = Get-Content (Join-Path $root 'manifest.json') -Raw | ConvertFrom-Json

if (-not $BaseHome) { $BaseHome = $env:HOME }
if (-not $BaseHome) { $BaseHome = $env:USERPROFILE }
if (-not $BaseHome) { Write-Host 'No HOME resolved; pass -BaseHome DIR'; exit 1 }

$realHome = $env:HOME
if (-not $realHome) { $realHome = $env:USERPROFILE }
$sandbox = ($BaseHome -ne $realHome)

function HomeDir([string]$name) {
    switch ($name) {
        'claude' { Join-Path $BaseHome '.claude' }
        'qwen'   { Join-Path $BaseHome '.qwen' }
    }
}

function HomeActive([string]$name) {
    $hp = HomeDir $name
    if ($sandbox) {
        if (-not $DryRun) { New-Item -ItemType Directory -Force -Path $hp | Out-Null }
        return $true
    }
    Test-Path $hp
}

function MirrorDir([string]$src, [string]$dst) {
    if ($DryRun) { Write-Host "Would sync $src -> $dst"; return }
    if (Test-Path $src -PathType Leaf) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
        Copy-Item $src $dst -Force
    } else {
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        if (Get-Command robocopy -ErrorAction SilentlyContinue) {
            robocopy $src $dst '/MIR' '/NFL' '/NDL' '/NJH' '/NJS' | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE) for $src -> $dst" }
        } else {
            Write-Host 'robocopy not found - falling back to additive Copy-Item (stale kit files are NOT removed)'
            Copy-Item (Join-Path $src '*') $dst -Recurse -Force
        }
    }
}

foreach ($e in $manifest.entries) {
    if ($Runtime -ne 'all' -and $e.home -ne $Runtime) { continue }
    if (-not (HomeActive $e.home)) { Write-Host "Home $((HomeDir $e.home)) not found, skipping its entries."; continue }
    $hp = HomeDir $e.home
    $src = Join-Path $root $e.source
    if (-not (Test-Path $src)) { Write-Host "Missing kit source $src"; exit 1 }
    $dst = Join-Path $hp ($e.dest -replace '/', '\')

    if ($Uninstall) {
        foreach ($child in Get-ChildItem $src) {
            $t = Join-Path $dst $child.Name
            if ($DryRun) { if (Test-Path $t) { Write-Host "Would remove $t" } }
            elseif (Test-Path $t) { Remove-Item -Recurse -Force $t; Write-Host "Removed $t" }
        }
        continue
    }

    if ($e.mode -eq 'merge') {
        foreach ($child in Get-ChildItem $src) {
            MirrorDir $child.FullName (Join-Path $dst $child.Name)
        }
    } else {
        MirrorDir $src $dst
    }
}

if ($Uninstall) { Write-Host 'prompt-forge kit removed.' }
elseif ($DryRun) { Write-Host 'Dry run complete.' }
else { Write-Host 'prompt-forge kit installed.' }
