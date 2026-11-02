$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $env:DOTNET_CLI_HOME = Join-Path $root '.tmp\dotnet'
    $env:NUGET_PACKAGES = Join-Path $root '.tmp\nuget'
    $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $env:MSBuildEnableWorkloadResolver = 'false'
    $env:MSBUILDDISABLENODEREUSE = '1'

    New-Item -ItemType Directory -Force -Path $env:DOTNET_CLI_HOME | Out-Null
    New-Item -ItemType Directory -Force -Path $env:NUGET_PACKAGES | Out-Null

    Write-Host 'Building TaskPupu...'
    & dotnet build 'TaskPupu.sln' -c Release -v:minimal
    if ($LASTEXITCODE -ne 0) {
        throw 'Build failed.'
    }

    $source = Join-Path $root 'src\TaskPupu\bin\Release\net472\TaskPupu.exe'
    if (-not (Test-Path -LiteralPath $source)) {
        throw "Executable not found: $source"
    }

    $sourceDir = Split-Path -Parent $source
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    $target = Join-Path $dist '任务噗噗.exe'
    Copy-Item -LiteralPath $source -Destination $target -Force
    Get-ChildItem -LiteralPath $sourceDir -Filter '*.dll' -File |
        Copy-Item -Destination $dist -Force
    $config = Join-Path $sourceDir 'TaskPupu.exe.config'
    if (Test-Path -LiteralPath $config) {
        Copy-Item -LiteralPath $config -Destination $dist -Force
    }
    $web = Join-Path $sourceDir 'web'
    if (Test-Path -LiteralPath $web) {
        Copy-Item -LiteralPath $web -Destination $dist -Recurse -Force
    }
    Write-Host ''
    Write-Host "Build complete: $target"
}
finally {
    Pop-Location
}
