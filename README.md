# Cámara Chanchan

Aplicación nativa de escritorio para Windows 11 desarrollada en **C# / .NET 11 (WPF)** para procesamiento de video en tiempo real acelerado por GPU (NVIDIA y AMD), cámara virtual nativa y procesamiento de archivos MP4, con módulo de efectos de voz y botonera de sonidos planificado para la v1.1.

## Características principales

### Versión 1.0 (Video y sistema)
- **Reemplazo de fondo por IA (multi-GPU):** Sustituye tu fondo por imágenes o videos en bucle utilizando ONNX Runtime + DirectML (compatible con NVIDIA, AMD e Intel DX12).
- **Suavizado de piel ligero:** Filtro facial con control de intensidad que preserva la nitidez de rasgos.
- **Cámara virtual nativa de Windows 11:** Integración directa con Zoom, Microsoft Teams, Google Meet, OBS y navegadores.
- **Herramientas avanzadas de cámara:** Controles nativos del dispositivo, vista previa dividida (antes/después), espejo, captura rápida y aviso automático de cámara ocupada con reconexión.
- **Procesador de archivos MP4:** Aplica la misma cadena de efectos a videos grabados con codificación acelerada por hardware.
- **Telemetría y automatización:** Medidor universal de GPU/VRAM (DXGI), atajos globales de teclado y servidor local de automatización.

### Versión 1.1 (Audio — Planificada)
- Modulador de voz en baja latencia (ardilla, grave, robótica, radio y eco).
- Botonera de sonidos nativos locales (WAV/MP3) con mezclador y monitoreo sin eco.

## Requisitos del sistema
- **Sistema operativo:** Windows 11 (64 bits).
- **Entorno de desarrollo:** Visual Studio 2026 con SDK de .NET 11 (LTS).
- **Hardware:** GPU compatible con DirectX 12 (NVIDIA, AMD o gráficos integrados modernos; optimizado para tarjetas desde 4 GB de VRAM).

## Documentación técnica
- [Especificación de Requisitos (SRS)](docs/SRS.md)
- [Arquitectura del Sistema](docs/ARCHITECTURE.md)
- [Decisiones de Arquitectura (ADRs)](docs/adr/)
- [Flujo de trabajo Git](docs/GIT_WORKFLOW.md)

## Licencia
Este proyecto sigue un modelo **Open Core**. El código fuente de este repositorio público se distribuye bajo la licencia **Apache 2.0** (consulta el archivo [LICENSE](LICENSE)).