# PitchDrop (Windows)

Aplicación de escritorio para Windows desarrollada en **C# (.NET 9)** con **WPF** y **WPF-UI (Fluent Design)** para descargar pistas de audio, practicar con cambios independientes de tono, velocidad y balance estéreo en tiempo real, organizar playlists y exportar audio procesado offline.

> Especificación técnica completa: [doc/SPEC.md](doc/SPEC.md)

---

## Características Principales

- **Reproductor DSP en tiempo real (`NAudio` + `SoundTouch.Net`)**:
  - Ajuste independiente de **Tono (Pitch)** de `-12` a `+12` semitonos (pasos de `0.5` y ajuste fino `±0.5 st`).
  - Ajuste de **Velocidad (Tempo)** de `50%` a `150%` (ajuste fino `±5%`).
  - Control de **Balance estéreo (Pan L / C / R)** para aislar o silenciar el canal izquierdo o derecho (con conversión automática de pistas mono a estéreo).
  - **Loop A-B** interactivo y barra de progreso con *seek* directo mediante clic o arrastre.
  - Mini-reproductor global fijo en la parte inferior al navegar por otras pestañas.
- **Descargas (`yt-dlp` vía `CliWrap`)**:
  - Previsualización de metadatos (`--dump-json`), descarga de audio en MP3 con progreso en vivo y cancelación segura.
  - **Historial de descargas persistente** con estado, reintento de descargas fallidas/canceladas y reproducción directa.
- **Biblioteca Local y Presets (`SQLite` + `EF Core`)**:
  - Registro automático de pistas abiertas o descargadas en `%LocalAppData%\PitchDrop\pitchdrop.db`.
  - Guardado y restauración automática del preset de cada canción (`Pitch`, `Tempo`, `Pan` y `Loop A-B`).
  - Buscador instantáneo, filtro de favoritos, edición de metadatos (título y artista) y eliminación con opción de borrar el archivo en disco.
- **Playlists y Reproducción Continua**:
  - Creación, renombrado, eliminación y reordenamiento de pistas.
  - Carga directa de archivos desde la vista de Playlists mediante selección múltiple o **Drag & Drop**.
  - Avance automático al finalizar cada pista (cuando el Loop A-B está desactivado).
- **Exportación Offline**:
  - Renderizado a `.wav` o `.mp3` (vía `ffmpeg.exe`) aplicando tono, velocidad y balance activos sin bloquear la interfaz.
- **Productividad**:
  - Atajos globales: `Space` (Play/Pause), `← / →` (-5s / +5s), `Ctrl + ↑ / ↓` (±1 semitono), `A / B` (marcar loop).
  - **Drag & Drop** global de archivos de audio y URLs.
  - Actualización de `yt-dlp -U` y carpeta de descargas configurable desde **Configuración**.

---

## Requisitos Previos

- **SDK de .NET 9** (o superior compatible con `net9.0-windows`).
- **Binarios externos** (no incluidos en el repositorio por su tamaño):
  1. `yt-dlp.exe` — [Releases oficiales de yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/latest)
  2. `ffmpeg.exe` — [Builds para Windows desde ffmpeg.org](https://ffmpeg.org/download.html#build-windows)

Coloca ambos ejecutables en:

```text
windows/tools/
├── yt-dlp.exe
└── ffmpeg.exe
```

Al compilar, MSBuild los copia automáticamente a la carpeta de salida `tools/`. Si faltan al iniciar la aplicación, se mostrará un aviso indicando dónde colocarlos.

---

## Arquitectura de la Solución

```text
windows/
├── PitchDrop.sln
├── src/
│   ├── PitchDrop.Core/        # Modelos de dominio, interfaces y cola de reproducción (sin dependencias)
│   ├── PitchDrop.Audio/       # Motor NAudio + SoundTouchWaveProvider + AudioExporter
│   ├── PitchDrop.Downloader/  # Wrapper de yt-dlp con CliWrap
│   ├── PitchDrop.Data/        # EF Core DbContext (SQLite), migraciones y repositorios
│   └── PitchDrop.Desktop/     # Aplicación WPF (MVVM, DI, Vistas XAML y ViewModels)
├── tools/                     # yt-dlp.exe y ffmpeg.exe (ignorados en git)
└── publish-win-x64.ps1        # Script de publicación self-contained
```

---

## Compilación, Ejecución y Publicación

Desde la carpeta `windows/`:

```powershell
# Compilar toda la solución
dotnet build PitchDrop.sln

# Ejecutar la aplicación
dotnet run --project src/PitchDrop.Desktop

# Publicar ejecutable self-contained para Windows x64 (genera publish/win-x64/)
.\publish-win-x64.ps1
```
