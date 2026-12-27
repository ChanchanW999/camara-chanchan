# Especificación de Requisitos de Software (SRS) — Cámara Chanchan

- **Versión del documento:** 1.0
- **Producto:** Cámara Chanchan
- **Plataforma objetivo:** Windows 11 (x64)
- **Modelo de distribución:** Open Core (núcleo público bajo Apache 2.0)

## 1. Propósito y visión

**Cámara Chanchan** es una aplicación nativa de escritorio para Windows 11 que centraliza el procesamiento de video en tiempo real (reemplazo de fondo por IA, suavizado de piel ligero, controles avanzados de cámara y procesamiento de archivos) y, a partir de su versión 1.1, un motor de audio con modulador de voz y botonera de sonidos nativos.

Resuelve la fragmentación y el alto consumo de recursos que provoca ejecutar simultáneamente múltiples aplicaciones independientes de cámara virtual, filtros faciales y efectos de voz durante videollamadas, clases o grabaciones.

## 2. Alcance por versiones

| Versión | Módulos incluidos | Estado |
| :--- | :--- | :--- |
| **v1.0** | Motor de video en tiempo real, cámara virtual nativa, vista previa avanzada, procesador de MP4, telemetría multi-GPU, atajos globales, automatización local y persistencia. | En diseño |
| **v1.1** | Motor de audio en baja latencia, modificador de voz en vivo y botonera de sonidos nativos locales. | Planificada |

### Fuera del alcance inicial (v1.x)
- Efectos de desenfoque, contacto visual o iluminación virtual por IA.
- Máscaras 3D, filtros de realidad aumentada o maquillaje digital complejo.
- Editor de video no lineal (línea de tiempo, cortes o transiciones).
- Desarrollo de controladores de núcleo firmados desde cero.
- Soporte para macOS o Linux.
- Cuentas de usuario o sincronización en la nube.

## 3. Requisitos funcionales (RF)

### 3.1 Módulo de video y cámara (v1.0)
- **RF-VID-01 (Selección y señal):** Permitir seleccionar la cámara física, resolución, fotogramas por segundo (FPS) y abrir los ajustes nativos del dispositivo (brillo, contraste, exposición, balance de blancos).
- **RF-VID-02 (Reemplazo de fondo):** Segmentar la silueta del usuario en tiempo real y sustituir el fondo por una imagen local (PNG, JPG) o un video en bucle (MP4).
- **RF-VID-03 (Suavizado de piel):** Aplicar un suavizado facial ligero con deslizador de intensidad (0–100) preservando la nitidez en ojos, cejas y bordes.
- **RF-VID-04 (Cadena modular de efectos):** Activar, desactivar y combinar efectos en caliente sin reiniciar la captura de cámara.
- **RF-VID-05 (Cámara virtual nativa):** Exponer la señal procesada como cámara virtual del sistema (`MFCreateVirtualCamera`) compatible con Zoom, Teams, Meet, OBS y navegadores.
- **RF-VID-06 (Vista previa avanzada):** Incluir comparador dividido antes/después, modo espejo horizontal y botón de captura rápida en imagen (PNG/JPG).
- **RF-VID-07 (Aviso de cámara ocupada):** Detectar si otro proceso tiene tomada la cámara física, emitir una pantalla de aviso limpia y reintentar la conexión automáticamente.
- **RF-VID-08 (Procesador de archivos):** Cargar un archivo MP4 grabado, aplicarle la cadena de efectos activa y exportarlo conservando la pista de audio original.

### 3.2 Sistema, telemetría y automatización (v1.0)
- **RF-SIS-01 (Medidor universal de GPU):** Mostrar en tiempo real el porcentaje de uso de GPU y la memoria VRAM ocupada, compatible con tarjetas NVIDIA, AMD y gráficos integrados compatibles con DirectX 12.
- **RF-SIS-02 (Atajos globales):** Configurar combinaciones de teclas que operen en segundo plano para cambiar fondos, activar/desactivar efectos o disparar acciones.
- **RF-SIS-03 (Automatización local):** Exponer una API local en `localhost` (HTTP/WebSocket) para controlar escenas y efectos desde scripts o dispositivos en la misma red local.
- **RF-SIS-04 (Persistencia):** Guardar perfiles, rutas de fondos, intensidad de filtros y atajos en archivos JSON locales.

### 3.3 Módulo de audio y sonidos nativos (v1.1)
- **RF-AUD-01 (Dispositivos):** Seleccionar micrófono físico, dispositivo de salida virtual (ej. cable de audio virtual instalado por el usuario) y dispositivo de monitoreo para audífonos.
- **RF-AUD-02 (Modulador de voz):** Aplicar perfiles en tiempo real (ardilla, grave, robótica, radio/teléfono y eco) con activación instantánea.
- **RF-AUD-03 (Botonera de sonidos):** Cargar archivos locales (WAV, MP3) en botones configurables con control de volumen independiente y botón de detención inmediata.
- **RF-AUD-04 (Mezcla y monitoreo):** Mezclar voz procesada y botonera en una sola salida, permitiendo monitoreo local sin generar retroalimentación.

## 4. Requisitos no funcionales (RNF)

- **RNF-01 (Rendimiento de video):** Mantener al menos 30 FPS estables en 1080p (objetivo: 60 FPS) con reemplazo de fondo y suavizado activos.
- **RNF-02 (Compatibilidad multi-GPU y eficiencia):** Ejecutar la inferencia de IA sobre GPU NVIDIA o AMD (vía DirectML) con un diseño optimizado de bajo consumo: inferencia en resolución reducida con reescalado de máscara, reutilización de búferes de memoria (buffer pooling) y un techo objetivo conservador para tarjetas desde 4 GB de VRAM.
- **RNF-03 (Latencia de audio — v1.1):** Mantener la latencia total percibida por debajo de 30 ms.
- **RNF-04 (Tolerancia a fallos):** Ante desconexión física de cámara o micrófono, no cerrar la aplicación; notificar el estado y recuperar la señal al reconectar.
- **RNF-05 (Desacoplamiento y mantenibilidad):** Separar estrictamente interfaz (WPF/MVVM), dominio, motores multimedia e infraestructura para permitir reemplazar modelos de IA o librerías sin reescribir la UI.
- **RNF-06 (Privacidad):** Procesamiento 100 % local, sin telemetría externa ni envío de video o audio a servidores remotos.