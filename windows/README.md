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
  - Controles de **Anterior / Siguiente** canción directamente en la pantalla del reproductor.
  - Mini-reproductor global fijo en la parte inferior al navegar por otras pestañas.
- **Descargas (`yt-dlp` vía `CliWrap`)**:
  - Previsualización de metadatos (`--dump-json`) con limpieza automática al cambiar la URL para evitar títulos desactualizados.
  - **Descarga de playlists completas de YouTube y por lotes** (una URL por línea), con casilla opcional para expandir enlaces que incluyan `list=`, progreso global `[i/N]`, cancelación segura y tolerancia a fallos individuales.
  - Detección automática de **JavaScript runtimes** (`--js-runtimes` para `deno`, `node`, `bun` y `quickjs`, tanto en `tools/` como en `PATH`) para resolver los retos de YouTube y evitar errores `HTTP 403`.
  - **Historial de descargas persistente** con estado, reintento de descargas fallidas/canceladas y reproducción directa.
- **Biblioteca Local y Presets (`SQLite` + `EF Core`)**:
  - Registro automático de pistas abiertas o descargadas en `%LocalAppData%\PitchDrop\pitchdrop.db`.
  - Guardado y restauración automática del preset de cada canción (`Pitch`, `Tempo`, `Pan` y `Loop A-B`).
  - Buscador instantáneo, filtro de favoritos, edición de metadatos (título y artista) y eliminación con opción de borrar el archivo en disco.
- **Playlists y Reproducción Continua**:
  - Creación, renombrado, eliminación y **reordenamiento con Drag & Drop** (con indicador visual de destino y auto-scroll en los bordes), además de botones ↑/↓.
  - **Scroll fluido con la rueda del ratón** incluso al pasar el cursor sobre las canciones.
  - **Indicador en vivo de pista activa**: resalta la canción actual con borde cyan, insignia `Reproduciendo` / `En pausa` y botón Play/Pause sincronizado.
  - Carga directa de archivos desde la vista de Playlists mediante selección múltiple o **Drag & Drop**.
  - Avance automático al finalizar cada pista (cuando el Loop A-B está desactivado).
- **Exportación Offline**:
  - Renderizado a `.wav` o `.mp3` (vía `ffmpeg.exe`) aplicando tono, velocidad y balance activos sin bloquear la interfaz.
- **Productividad e Interfaz**:
  - **Atajos estilo YouTube**: `0–9` (saltar al `0%`–`90%`), `Inicio / Fin`, `Space / K` (Play/Pause), `J / L` (-10s / +10s), `← / →` (-5s / +5s), `↑ / ↓` (volumen ±5%), `M` (silenciar), `Shift + . / ,` (velocidad ±5%), `Shift + N / P` (siguiente/anterior), `Ctrl + ↑ / ↓` (tono ±1 semitono), `A / B` (marcar loop).
  - **Teclas multimedia del teclado** (`Play/Pause`, `Stop`, `Anterior` y `Siguiente`), activas tanto con la ventana enfocada como en segundo plano mientras haya una pista cargada.
  - Icono personalizado en el ejecutable, la barra de tareas y la barra de título.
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

- **Runtime de JavaScript (recomendado para YouTube)**: las versiones recientes de `yt-dlp` requieren un runtime de JS para resolver los retos de firma de YouTube y evitar errores `HTTP 403`. PitchDrop detecta automáticamente **Deno**, **Node.js**, **Bun** o **QuickJS** si están instalados en el sistema (`PATH`) o colocados dentro de `windows/tools/`.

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
