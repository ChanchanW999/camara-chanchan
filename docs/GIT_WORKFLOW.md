# Flujo de trabajo en Git — Cámara Chanchan

## 1. Estrategia de ramas

- `main`: Rama estable. Solo recibe código probado y versiones etiquetadas (`v1.0.0`, `v1.1.0`).
- `develop`: Rama de integración donde se unen las funcionalidades completadas antes de pasar a `main`.
- Ramas temporales desde `develop`:
  - `feature/<nombre>`: Nueva funcionalidad (ej. `feature/captura-camara`).
  - `fix/<nombre>`: Corrección de errores (ej. `fix/reconexion-camara`).
  - `docs/<nombre>`: Cambios exclusivos de documentación.
  - `refactor/<nombre>`: Mejoras internas sin cambiar comportamiento externo.

## 2. Convención de commits (Conventional Commits)

Formato: `<tipo>(<alcance>): <descripción breve en imperativo>`

Tipos permitidos:
- `feat`: Nueva funcionalidad.
- `fix`: Corrección de error.
- `docs`: Documentación.
- `refactor`: Refactorización de código.
- `perf`: Mejora de rendimiento u optimización de GPU/memoria.
- `test`: Pruebas unitarias o de integración.
- `chore`: Configuración, dependencias o estructura del proyecto.

Ejemplos:
- `docs(arquitectura): definir SRS, arquitectura base y ADRs iniciales`
- `chore(solucion): crear estructura de proyectos .NET 10 en capas`
- `feat(video): implementar captura de cámara física y controles nativos`
- `perf(video): reutilizar búferes de fotogramas para reducir asignaciones`

## 3. Versionado semántico (SemVer)

Se utiliza el formato `MAJOR.MINOR.PATCH`:
- `v1.0.0`: Entrega inicial completa del módulo de video y sistema.
- `v1.1.0`: Incorporación del módulo de audio y botonera de sonidos.