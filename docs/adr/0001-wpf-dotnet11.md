# ADR-0001: Selección de WPF sobre .NET 11 (STS) como interfaz de escritorio

- **Estado:** Aceptada
- **Fecha:** 2026-12-26

## Contexto
Cámara Chanchan es una aplicación nativa de Windows 11 con fuerte interacción con APIs de sistema (atajos globales Win32, diálogos nativos de cámara, cámara virtual y telemetría de GPU) y con proyección a distribución comercial con instalador propio.

## Decisión
Utilizar **WPF sobre .NET 11 (STS)** junto con el patrón **MVVM** (`CommunityToolkit.Mvvm`) y tema Fluent moderno en Visual Studio 2026.

## Alternativas descartadas
- **WinUI 3 (Windows App SDK):** Carece de diseñador visual XAML en Visual Studio, requiere más código puente para integraciones Win32 clásicas y resulta más rígido para empaquetado comercial fuera de MSIX.
- **Python (PySide6):** Mayor consumo de memoria, empaquetado más pesado y menor rendimiento en procesamiento de baja latencia frente a C#/.NET.

## Consecuencias
- Curva de aprendizaje más rápida gracias al diseñador XAML y al ecosistema maduro de WPF.
- Libertad total para empaquetar en el futuro mediante instalador tradicional (EXE/MSI) o Microsoft Store (MSIX).