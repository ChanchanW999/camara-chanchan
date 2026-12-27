# Changelog — Cámara Chanchan

Todos los cambios relevantes de este proyecto se documentan en este archivo siguiendo [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [Versionado Semántico](https://semver.org/lang/es/).

## [1.0.0] - 2026-12-27

### Agregado
- **Interfaz Studio Dark (WPF / .NET 11 / MVVM):** Navegación lateral por secciones (`Cámara`, `Efectos`, `Archivos`, `Sistema`), indicadores de estado en vivo y `ScrollBar` personalizado.
- **Captura de cámara y telemetría:** Selección de cámara física por DirectShow, presets 720p/1080p a 30/60 FPS, ajustes nativos de dispositivo y medidor universal de GPU/VRAM mediante DXGI.
- **Pipeline modular de video e IA multi-GPU:** Suavizado de piel ligero (filtro bilateral en YCrCb) y reemplazo de fondo por imagen o video MP4 en bucle usando ONNX Runtime + DirectML con controles de umbral y suavizado de borde.
- **Cámara Virtual nativa de Windows 11:** Proveedor COM Media Foundation en C++ (`CamaraChanchan.VirtualCam.dll`), puente de memoria compartida con doble búfer BGRA32 → NV12, activación vía `MFCreateVirtualCamera` y script de registro `scripts/registrar-vcam.ps1`.
- **Herramientas de estudio y persistencia:** Comparador dividido antes/después, modo espejo, captura rápida en PNG/JPG, reconexión automática ante cámara ocupada/desconectada y persistencia atómica de perfil en `%LocalAppData%\CamaraChanchan\perfil.json`.
- **Procesador de archivos MP4:** Exportación offline aplicando la cadena activa de efectos e IA con H.264 y conservación de la pista de audio original mediante FFmpeg (con respaldo automático en OpenCV).
- **Atajos globales y automatización local:** Registro de atajos de teclado en segundo plano (`RegisterHotKey`), servidor HTTP local en `127.0.0.1` y suite de pruebas automatizadas en xUnit.