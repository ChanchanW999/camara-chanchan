# ADR-0003: Modelo Open Core y política de licencias de terceros

- **Estado:** Aceptada
- **Fecha:** 2026-12-26

## Contexto
El repositorio se publicará como proyecto de portafolio en GitHub, preservando la posibilidad de comercializar una edición cerrada o licenciada en el futuro.

## Decisión
1. Adoptar el modelo **Open Core**: el núcleo público en GitHub se licencia bajo **Apache 2.0**; eventuales módulos comerciales avanzados vivirán en un repositorio privado separado.
2. Evitar dependencias con licencias copyleft estrictas (GPL) en el núcleo:
   - Usar **MediaPipe Selfie Segmentation** (Apache 2.0) encapsulado tras la interfaz `ISegmentadorFondo`, en lugar de Robust Video Matting (GPL-3.0).
   - Para la v1.1 de audio, utilizar **SoundTouch** (LGPL 2.1, enlazado dinámicamente) y delegar la instalación del cable virtual de audio (p. ej. VB-CABLE) al usuario final.

## Consecuencias
- Cumplimiento legal limpio desde el primer commit, sin riesgo de tener que reescribir motores antes de una venta comercial.
- El desacoplamiento tras `ISegmentadorFondo` permite intercambiar modelos ONNX en el futuro sin modificar el pipeline principal.