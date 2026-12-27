# ADR-0002: Soporte multi-GPU (NVIDIA y AMD) mediante DirectML, DXGI y Media Foundation

- **Estado:** Aceptada
- **Fecha:** 2026-12-26

## Contexto
El proyecto requiere aceleración por GPU con bajo consumo de recursos, sin restringir a los usuarios a una sola marca de tarjeta gráfica.

## Decisión
1. Usar **ONNX Runtime con proveedor DirectML** (DirectX 12) para la segmentación de fondo por IA.
2. Usar **DXGI y contadores de rendimiento de Windows** para el medidor de uso de GPU y VRAM.
3. Usar **Media Foundation** para decodificación y codificación de archivos MP4 acelerada por hardware.

## Alternativas descartadas
- **CUDA + NVML:** Exclusivos de NVIDIA; excluyen tarjetas AMD e incrementan drásticamente el peso de distribución.

## Consecuencias
- Compatibilidad nativa con tarjetas NVIDIA, AMD e Intel compatibles con DirectX 12 sin pedir controladores adicionales al usuario.
- Se asume la responsabilidad de optimizar el pipeline (inferencia a resolución reducida y reutilización de búferes) para garantizar fluidez incluso en tarjetas con 4 GB de VRAM.