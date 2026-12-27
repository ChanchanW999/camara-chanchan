# Arquitectura del Sistema — Cámara Chanchan

## 1. Estilo arquitectónico

La solución aplica **Arquitectura en Capas con Principio de Inversión de Dependencias** y el patrón **MVVM** (`CommunityToolkit.Mvvm`) en la capa de presentación.

Las reglas de dependencia son estrictas:
- `Core` no depende de ningún otro proyecto ni de librerías gráficas o de Windows.
- Los motores (`Video`, `Audio`) y la capa de `Infrastructure` implementan interfaces definidas en `Core`.
- `Desktop` (WPF) actúa como raíz de composición (inyección de dependencias) y solo se comunica con los motores a través de contratos de `Core`.

```mermaid
flowchart TD
    UI[CamaraChanchan.Desktop<br/>WPF .NET 11 + MVVM] --> CORE[CamaraChanchan.Core<br/>Contratos, Modelos y Reglas]
    UI --> VID[CamaraChanchan.Video<br/>Pipeline, DirectML, VCam, MP4]
    UI --> AUD[CamaraChanchan.Audio<br/>v1.1: WASAPI, DSP, Botonera]
    UI --> INF[CamaraChanchan.Infrastructure<br/>JSON, DXGI, Hotkeys, API Local]

    VID --> CORE
    AUD --> CORE
    INF --> CORE