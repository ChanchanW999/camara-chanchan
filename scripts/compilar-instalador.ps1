$ErrorActionPreference = "Stop"

$raiz = "A:\CamaraChanchan"
$carpetaPublish = Join-Path $raiz "publish\CamaraChanchan-v1.0.0"
$scriptIss = Join-Path $raiz "installer\CamaraChanchan.iss"

$dll = Get-ChildItem -Path $raiz -Filter "CamaraChanchan.VirtualCam.dll" -Recurse |
    Where-Object { $_.FullName -match "x64\\Release" } |
    Select-Object -First 1

if (-not $dll) {
    throw "No se encontro CamaraChanchan.VirtualCam.dll en Release x64. Compila CamaraChanchan.VirtualCam en Release x64 desde Visual Studio primero."
}

Write-Host "Publicando CamaraChanchan.Desktop (Release win-x64 self-contained)..." -ForegroundColor Cyan
if (Test-Path $carpetaPublish) {
    try {
        Remove-Item -Path $carpetaPublish -Recurse -Force -ErrorAction Stop
    }
    catch {
        $carpetaVieja = "${carpetaPublish}_old_$(Get-Date -Format 'yyyyMMddHHmmss')"
        Write-Host "Carpeta en uso; moviendo temporalmente a $carpetaVieja..." -ForegroundColor Yellow
        Move-Item -Path $carpetaPublish -Destination $carpetaVieja -ErrorAction SilentlyContinue
    }
}

dotnet publish (Join-Path $raiz "src\CamaraChanchan.Desktop\CamaraChanchan.Desktop.csproj") `
    -c Release -r win-x64 --self-contained true -o $carpetaPublish

if ($LASTEXITCODE -ne 0) {
    throw "Error en dotnet publish."
}

Copy-Item -Path $dll.FullName -Destination $carpetaPublish -Force
Write-Host "DLL de Camara Virtual copiada desde: $($dll.FullName)" -ForegroundColor Cyan

$rutasIscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)
$iscc = $rutasIscc | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if (-not $iscc) {
    throw "No se encontro ISCC.exe (Inno Setup 6). Cierra y reabre PowerShell tras instalarlo con winget."
}

Write-Host "Compilando instalador con Inno Setup..." -ForegroundColor Cyan
& $iscc $scriptIss
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup fallo con codigo $LASTEXITCODE"
}

$instalador = Join-Path $raiz "installer\output\CamaraChanchan-Setup-v1.0.0.exe"
Write-Host "Instalador generado exitosamente:" -ForegroundColor Green
Write-Host "  $instalador" -ForegroundColor Yellow
