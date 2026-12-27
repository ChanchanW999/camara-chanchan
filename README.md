# Cámara Chanchan

Aplicación nativa de escritorio para Windows 11 desarrollada en **C# / .NET 11 (WPF)** y **C++ (Media Foundation)** para procesamiento de video en tiempo real acelerado por GPU (NVIDIA, AMD e Intel DX12), cámara virtual nativa de Windows 11 y procesamiento de archivos MP4, con módulo de audio y botonera planificado para la v1.1.

## Características principales

### Versión 1.0.0 (Disponible)
- **Reemplazo de fondo por IA (multi-GPU):** Sustituye tu fondo por imágenes (PNG/JPG) o videos en bucle (MP4) utilizando ONNX Runtime + DirectML con ajuste fino de umbral y suavizado de borde.
- **Suavizado de piel ligero:** Filtro facial bilateral en espacio YCrCb con control de intensidad (0–100) que preserva la nitidez de ojos, gafas y labios.
- **Cámara virtual nativa de Windows 11 (`MFCreateVirtualCamera`):** Proveedor COM nativo en C++ (`CamaraChanchan.VirtualCam.dll`) alimentado mediante doble búfer en memoria compartida, compatible con Zoom, Microsoft Teams, Google Meet, OBS y la app Cámara de Windows.
- **Herramientas de estudio:** Controles nativos del dispositivo, vista previa dividida antes/después, modo espejo, captura rápida (PNG/JPG) y reconexión automática cuando la cámara física está ocupada o desconectada.
- **Procesador de archivos MP4:** Aplica la misma cadena de efectos e IA a videos grabados y exporta en H.264 conservando la pista de audio original mediante FFmpeg.
- **Telemetría, atajos y automatización:** Medidor universal de GPU/VRAM (DXGI), atajos globales de teclado en segundo plano (`RegisterHotKey`), servidor HTTP local (`127.0.0.1:48123`) y persistencia de perfil en JSON.

### Versión 1.1 (Planificada)
- Modulador de voz en baja latencia (ardilla, grave, robótica, radio y eco).
- Botonera de sonidos nativos locales (WAV/MP3) con mezclador y monitoreo sin eco.

## Requisitos del sistema
- **Sistema operativo:** Windows 11 (64 bits).
- **Entorno de desarrollo:** Visual Studio 2026 con SDK de **.NET 11** y carga de trabajo **Desarrollo para el escritorio con C++** (SDK de Windows 11).
- **Hardware:** GPU compatible con DirectX 12 (NVIDIA, AMD o gráficos integrados modernos).
- **Opcional recomendado:** **FFmpeg** en `PATH` (o en `tools/ffmpeg.exe`) para exportar videos MP4 en H.264 conservando el audio original.

## Puesta en marcha rápida
1. **Modelo ONNX:** Coloca `selfie_segmenter.onnx` (MediaPipe Selfie Segmentation, Apache 2.0) dentro de `models/` en la raíz del proyecto (se copia automáticamente al compilar).
2. **Registrar Cámara Virtual (una sola vez):** Compila `CamaraChanchan.VirtualCam` en **`Release | x64`** y ejecuta `scripts/registrar-vcam.ps1` desde PowerShell como Administrador.
3. **Ejecutar:** Compila y ejecuta `CamaraChanchan.Desktop` desde Visual Studio 2026 o con `dotnet run --project src/CamaraChanchan.Desktop`.

## Automatización local (API HTTP)
Al activar el servidor local en la pestaña **Sistema** (por defecto en `http://127.0.0.1:48123`):
- `GET /api/status` — Estado completo en JSON (cámara, FPS, VCAM, efectos, GPU/VRAM).
- `POST /api/toggle/fondo` | `piel` | `vcam` | `comparador` | `espejo` | `camara`
- `POST /api/captura` — Captura silenciosa en `Imágenes\CamaraChanchan\`.
- `POST /api/action` — Control paramétrico JSON, ej. `{"accion":"piel","valor":"on","numero":70}`.

## Documentación técnica
- [Registro de cambios (CHANGELOG)](CHANGELOG.md)
- [Especificación de Requisitos (SRS)](docs/SRS.md)
- [Arquitectura del Sistema](docs/ARCHITECTURE.md)
- [Decisiones de Arquitectura (ADRs)](docs/adr/)
- [Flujo de trabajo Git](docs/GIT_WORKFLOW.md)

## Licencia
Este proyecto sigue un modelo **Open Core**. El código fuente de este repositorio público se distribuye bajo la licencia **Apache 2.0** (consulta el archivo [LICENSE](LICENSE)).