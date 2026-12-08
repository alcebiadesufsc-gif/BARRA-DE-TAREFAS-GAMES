<#
.SYNOPSIS
  Compila o GlassCarousel e gera o instalador.

.EXAMPLE
  .\build.ps1                       # self-contained (não exige .NET instalado no PC do usuário) + instalador
  .\build.ps1 -FrameworkDependent   # menor, mas exige o .NET 10 Desktop Runtime
  .\build.ps1 -SkipInstaller        # só publica o executável

Requisitos no PC de build: Windows 10/11, .NET 10 SDK e Inno Setup 6.
  winget install Microsoft.DotNet.SDK.10
  winget install JRSoftware.InnoSetup
#>
param(
    [string]$Version = "1.0.0",
    [ValidateSet("win-x64", "win-arm64")] [string]$Runtime = "win-x64",
    [switch]$FrameworkDependent,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root    = $PSScriptRoot
$project = Join-Path $root "src\GlassCarousel\GlassCarousel.csproj"
$publish = Join-Path $root "publish\$Runtime"
$dist    = Join-Path $root "dist"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK não encontrado. Instale com: winget install Microsoft.DotNet.SDK.10"
}

Write-Host "==> Publicando ($Runtime, v$Version)..." -ForegroundColor Cyan
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
$selfContained = if ($FrameworkDependent) { "false" } else { "true" }
dotnet publish $project -c Release -r $Runtime --self-contained $selfContained `
    -p:Version=$Version -p:DebugType=none -p:DebugSymbols=false -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou." }

$exe = Join-Path $publish "GlassCarousel.exe"
if (-not (Test-Path $exe)) { throw "GlassCarousel.exe não foi gerado." }
Write-Host "    Executável: $exe" -ForegroundColor Green

if ($SkipInstaller) { return }

Write-Host "==> Gerando instalador..." -ForegroundColor Cyan
$candidates = @(
    (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
    (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)
$iscc = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    throw "Inno Setup 6 não encontrado. Instale com: winget install JRSoftware.InnoSetup"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
& $iscc (Join-Path $root "installer\GlassCarousel.iss") "/DAppVersion=$Version" "/DPublishDir=$publish"
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o instalador." }

Write-Host "==> Pronto! Instalador em: $dist" -ForegroundColor Green
Get-ChildItem $dist -Filter *.exe | ForEach-Object { Write-Host "    $($_.FullName)" }
