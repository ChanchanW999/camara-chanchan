# Ejecutar en PowerShell como Administrador
$ErrorActionPreference = "Stop"

$candidatas = @(
    "A:\CamaraChanchan\x64\Release\CamaraChanchan.VirtualCam.dll",
    "A:\CamaraChanchan\src\CamaraChanchan.VirtualCam\x64\Release\CamaraChanchan.VirtualCam.dll"
)

$origen = $candidatas | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $origen) {
    $encontrada = Get-ChildItem -Path "A:\CamaraChanchan" -Filter "CamaraChanchan.VirtualCam.dll" -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "x64\\Release" } |
        Select-Object -First 1
    if ($encontrada) {
        $origen = $encontrada.FullName
    }
}

if (-not $origen) {
    throw "No se encontro CamaraChanchan.VirtualCam.dll compilada en Release x64 dentro de A:\CamaraChanchan. Verifica en Visual Studio que arriba diga Release y x64 y compila CamaraChanchan.VirtualCam."
}

$carpetaDestino = "C:\ProgramData\CamaraChanchan"
$destino = Join-Path $carpetaDestino "CamaraChanchan.VirtualCam.dll"

Write-Host "DLL encontrada en: $origen" -ForegroundColor Cyan

New-Item -ItemType Directory -Force -Path $carpetaDestino | Out-Null
Copy-Item -Path $origen -Destination $destino -Force

# Conceder lectura y ejecucion a Windows Camera Frame Server (LOCAL SERVICE) y apps UWP/Store
icacls $carpetaDestino /grant "*S-1-5-19:(OI)(CI)RX" /grant "*S-1-15-2-1:(OI)(CI)RX" /T | Out-Null

# Registrar el proveedor COM en el sistema
& regsvr32.exe /s $destino
if ($LASTEXITCODE -ne 0) {
    throw "regsvr32 fallo con codigo $LASTEXITCODE"
}

Write-Host "Camara Chanchan Virtual registrada correctamente en: $destino" -ForegroundColor Green