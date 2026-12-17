# PitchDrop (Windows) — Especificación Técnica (SPEC.md)

## 1. Visión General
**PitchDrop** es una aplicación de escritorio para Windows desarrollada en C# (.NET 9) orientada a descargar pistas de audio desde YouTube y otras plataformas de streaming, reproducirlas localmente y modificar su **tono (pitch)** y **velocidad (tempo)** de forma independiente en tiempo real, con soporte para loops A-B, presets por canción y exportación offline.

### Alcance de la v1.0
* **Incluido:** Descarga de audio vía `yt-dlp`, reproductor local con DSP en tiempo real (`NAudio` + `SoundTouch.Net`), loop A-B, biblioteca local en SQLite, presets guardados por canción, exportación a `.mp3`/`.wav`, atajos de teclado y drag & drop.
* **Fuera de alcance (v1.0):** Versión Android, separación de stems (voz/instrumentos), ecualizador paramétrico, sincronización en la nube o cuentas de usuario.

---

## 2. Stack Tecnológico y Dependencias
* **Framework:** .NET 9 (`net9.0-windows`)
* **UI:** WPF + `WPF-UI` (Fluent Design / Tema oscuro por defecto) + `CommunityToolkit.Mvvm`
* **Inyección de Dependencias:** `Microsoft.Extensions.DependencyInjection`
* **Motor de Audio y DSP:** `NAudio` + `SoundTouch.Net` + `SoundTouch.Net.NAudioSupport`
* **Descarga y Conversión:** `CliWrap` invocando binarios externos `yt-dlp.exe` y `ffmpeg.exe`
* **Base de Datos:** `Microsoft.EntityFrameworkCore.Sqlite` (Code First)

### Binarios Externos
Los ejecutables `yt-dlp.exe` y `ffmpeg.exe` se ubicarán en la carpeta `/tools` de la solución y deben copiarse al directorio de salida (`CopyToOutputDirectory = PreserveNewest`) bajo `tools/`. La aplicación debe validar su existencia al iniciar y mostrar un aviso claro si faltan.

---

## 3. Arquitectura de la Solución (`PitchDrop.sln`)

La solución debe dividirse en 5 proyectos con dependencias estrictamente unidireccionales:

```text
PitchDrop.sln
├── src/
│   ├── PitchDrop.Core/        # Modelos de dominio, DTOs e interfaces. Sin dependencias externas.
│   ├── PitchDrop.Audio/       # Implementación de NAudio + SoundTouch.Net (reproducción y exportación).
│   ├── PitchDrop.Downloader/  # Wrapper de yt-dlp y ffmpeg usando CliWrap.
│   ├── PitchDrop.Data/        # EF Core DbContext (SQLite) y repositorios.
│   └── PitchDrop.Desktop/     # App WPF, Vistas XAML, ViewModels y composición de DI.
└── tools/                     # yt-dlp.exe y ffmpeg.exe (ignorados en git, copiados en build).
```

### Reglas de Dependencia
* `PitchDrop.Core` no referencia a ningún otro proyecto.
* `PitchDrop.Audio`, `PitchDrop.Downloader` y `PitchDrop.Data` solo referencian a `PitchDrop.Core`.
* `PitchDrop.Desktop` referencia a todos para registrar servicios en el contenedor de DI, pero sus **ViewModels solo consumen interfaces de `PitchDrop.Core`**.

---

## 4. Contratos e Interfaces (`PitchDrop.Core`)

### Modelos de Dominio
* **`Track`**: `Id` (int, PK), `Title` (string), `Artist` (string), `SourceUrl` (string?), `FilePath` (string), `DurationSeconds` (double), `ThumbnailPath` (string?), `IsFavorite` (bool), `CreatedAt` (DateTime).
* **`TrackPreset`**: `Id` (int, PK), `TrackId` (int, FK), `Name` (string), `PitchSemitones` (double, rango `-12.0` a `+12.0`), `TempoPercent` (double, rango `50.0` a `150.0`), `LoopStartSeconds` (double?), `LoopEndSeconds` (double?), `UpdatedAt` (DateTime).

### Interfaces Obligatorias
* **`IAudioEngine : IDisposable`**:
  * `Load(string filePath)`
  * `Play()`, `Pause()`, `Stop()`, `Seek(TimeSpan position)`
  * Propiedades: `PitchSemitones`, `TempoPercent`, `Volume`, `CurrentTime`, `TotalTime`, `IsPlaying`, `LoopStart`, `LoopEnd`, `IsLoopEnabled`
  * Evento: `PlaybackStopped`
* **`IMediaDownloader`**:
  * `Task<MediaMetadata> GetMetadataAsync(string url, CancellationToken ct)`
  * `Task<string> DownloadAudioAsync(string url, string outputDirectory, IProgress<double> progress, CancellationToken ct)`
  * `Task<string> UpdateYtDlpAsync(CancellationToken ct)`
* **`IAudioExporter`**:
  * `Task ExportAsync(string inputPath, string outputPath, double pitchSemitones, double tempoPercent, IProgress<double> progress, CancellationToken ct)`
* **`ITrackRepository`**:
  * CRUD de `Track` y `TrackPreset`, búsqueda por título/artista y obtención del último preset usado por `TrackId`.

---

## 5. Reglas Estrictas de Implementación (Para el Agente)
1. **Prohibido `Process.Start` crudo:** Toda ejecución de `yt-dlp.exe` o `ffmpeg.exe` debe hacerse con `CliWrap` soportando `CancellationToken` para evitar procesos huérfanos.
2. **Gestión de memoria de audio:** `PitchDrop.Audio` debe liberar (`Dispose`) correctamente `IWavePlayer` y `AudioFileReader` cada vez que se cargue una nueva pista o se cierre la aplicación.
3. **MVVM estricto:** Usar `[ObservableProperty]` y `[RelayCommand]` de `CommunityToolkit.Mvvm`. No colocar lógica de negocio ni llamadas a servicios en los archivos `.xaml.cs`.
4. **Hilos de UI:** Toda actualización de progreso (descarga, exportación o posición del reproductor) debe propagarse de forma segura al hilo de UI.
5. **Convenciones de Base de Datos:** Tablas y columnas en `PascalCase`, claves primarias llamadas estrictamente `Id`, y migraciones aplicadas automáticamente al iniciar (`Database.Migrate()`).
6. **Ejecución controlada:** Implementar **una sola fase por iteración**. Antes de dar por terminada una fase, ejecutar `dotnet build` y verificar que no existan errores de compilación.

---

## 6. Plan de Fases y Criterios de Aceptación

### Fase 0: Scaffolding y Base de la Solución
* Crear la solución `PitchDrop.sln` y los 5 proyectos con sus referencias y paquetes NuGet.
* Configurar DI en `App.xaml.cs` y ventana principal con `WPF-UI` (tema oscuro, barra de navegación lateral).
* Crear las interfaces y modelos en `PitchDrop.Core`.
* **Criterio de aceptación:** `dotnet build` pasa sin errores y la ventana principal abre con estética Fluent Design.

### Fase 1: Reproductor Local y Motor DSP
* Implementar `NAudioEngine` encadenando `AudioFileReader` -> `SoundTouchWaveProvider` -> `WaveOutEvent`.
* Implementar controles en la UI: abrir archivo local (`.mp3`/`.m4a`/`.wav`), Play/Pause/Stop, barra de progreso (*seek*), slider de **Pitch** (`-12` a `+12` semitonos, pasos de `0.5`, botón reset), slider de **Tempo** (`50%` a `150%`, botón reset) y controles de **Loop A-B**.
* **Criterio de aceptación:** Un archivo local se reproduce y permite modificar tono y velocidad en tiempo real de forma independiente sin bloquear la UI ni dejar recursos abiertos al cambiar de archivo.

### Fase 2: Módulo de Descarga (`yt-dlp`)
* Implementar `YtDlpDownloader` con `CliWrap`:
  * Previsualización con `--dump-json` (título, canal, duración, miniatura).
  * Descarga de audio con `-x --audio-format mp3 --audio-quality 0` parseando el porcentaje de progreso en tiempo real.
* Agregar vista/panel de descargas con campo de URL, botón de previsualizar, barra de progreso y botón de cancelar.
* Guardar archivos en `%LocalAppData%\PitchDrop\Library` (configurable).
* **Criterio de aceptación:** Pegar una URL válida descarga el audio con progreso en vivo y permite cargarlo directamente en el reproductor.

### Fase 3: Biblioteca Local y Presets (SQLite)
* Configurar `PitchDropDbContext` y `TrackRepository` en `PitchDrop.Data`.
* Registrar automáticamente cada canción descargada o importada.
* Guardar y cargar automáticamente el preset (`PitchSemitones`, `TempoPercent`, `LoopStartSeconds`, `LoopEndSeconds`) asociado a cada pista.
* Vista de Biblioteca con buscador instantáneo, filtro de favoritos y eliminación de pistas (con opción de borrar el archivo físico).
* **Criterio de aceptación:** Al cerrar y reabrir la app, la biblioteca persiste y al seleccionar una canción se restauran su tono, velocidad y loop A-B guardados.

### Fase 4: Exportación Offline
* Implementar `AudioExporter` procesando el archivo original a través de `SoundTouchWaveProvider` y codificando la salida a `.wav` o `.mp3` (vía `ffmpeg`).
* Integrar `SaveFileDialog` sugiriendo nombre descriptivo (ej. `Titulo (-2st 85%).mp3`) con indicador de progreso y cancelación.
* **Criterio de aceptación:** El archivo exportado suena idéntico a la configuración activa en el reproductor y no congela la interfaz durante el renderizado.

### Fase 5: Pulido de UX y Empaquetado
* Atajos de teclado en la ventana principal: `Space` (Play/Pause), `Left/Right` (-5s/+5s), `Ctrl+Up/Down` (+/-1 semitono), `A`/`B` (marcar loop).
* Soporte de **Drag & Drop** para archivos de audio locales y URLs.
* Opción en Configuración para ejecutar `yt-dlp -U` y cambiar la carpeta de descargas.
* Script/perfil de publicación *self-contained* (`win-x64`).
* **Criterio de aceptación:** Todos los atajos y drag & drop funcionan sin conflictos con cajas de texto, y `dotnet publish -c Release -r win-x64 --self-contained` genera el ejecutable funcional.

### Fase 6: Mejora del Reproductor y Seek con el Mouse
* **Seek interactivo:** Habilitar `IsMoveToPointEnabled="True"` en el `Slider` de progreso y manejar el estado `IsUserDragging` (`PreviewMouseLeftButtonDown` / `PreviewMouseLeftButtonUp`) para pausar las actualizaciones del `DispatcherTimer` mientras se arrastra y ejecutar `IAudioEngine.Seek(...)` al soltar o hacer clic en cualquier punto.
* **Rediseño de la cabecera del reproductor:** Mostrar la miniatura de la pista (con ícono por defecto si no existe), título, artista y *badges* con el pitch/tempo activos. Ocultar la ruta física completa detrás de un botón/ícono de "Abrir ubicación en el Explorador".
* **Ajuste fino de DSP:** Agregar botones `-` y `+` junto a los sliders de Tono (`±0.5 st`) y Velocidad (`±5%`).
* **Mini-reproductor global:** Agregar una barra compacta fija en la parte inferior de `MainWindow` (visible cuando no se está en la vista Reproductor) con título, Play/Pause, progreso y botones Anterior/Siguiente.
* **Criterio de aceptación:** Se puede hacer clic o arrastrar en cualquier punto de la barra de progreso sin saltos, ajustar tono/velocidad con botones de precisión y controlar la reproducción desde cualquier pestaña.

### Fase 7: Historial de Descargas Persistente
* **Modelo y BD (`PitchDrop.Core` / `PitchDrop.Data`):** Crear la entidad `DownloadHistoryItem` (`Id`, `Url`, `Title`, `Artist`, `Status`, `ErrorMessage`, `FilePath`, `CreatedAt`), agregar el `DbSet` y su migración en SQLite.
* **Lógica (`DownloadViewModel`):** Registrar automáticamente cada intento de descarga actualizando su estado final (`Completed`, `Failed`, `Cancelled`).
* **UI (`Descargas`):** Agregar debajo de la tarjeta de carpeta una lista scrollable de **Historial de descargas** con ícono de estado, fecha, botón **Reproducir** (si completó), botón **Reintentar** (si falló o se canceló) y botón **Limpiar historial**.
* **Criterio de aceptación:** El historial persiste al reiniciar la app, refleja descargas exitosas y fallidas, y permite reintentar o cargar una pista directamente en el reproductor.

### Fase 8: Playlists y Reproducción Continua
* **Modelos y BD:** Crear las entidades `Playlist` (`Id`, `Name`, `CreatedAt`) y `PlaylistTrack` (`Id`, `PlaylistId`, `TrackId`, `OrderIndex`) con relación en EF Core y su repositorio `IPlaylistRepository`.
* **Cola de reproducción:** Implementar `IPlaybackQueueService` en `PitchDrop.Core` para gestionar la lista activa, el índice actual, los comandos `Next()` / `Previous()` y el avance automático al dispararse `PlaybackStopped` (siempre que el Loop A-B no esté activo).
* **UI:**
  * Agregar sección **Playlists** en el menú lateral para crear, renombrar, eliminar y reordenar listas.
  * En cada pista de la Biblioteca, agregar acciones de **"Agregar a playlist"** y **"Editar metadatos"** (título y artista).
  * Al reproducir una playlist completa, cargar automáticamente el preset guardado de cada canción al cambiar de pista.
* **Criterio de aceptación:** Se pueden crear múltiples playlists, agregar/quitar pistas, reproducir en secuencia pasando automáticamente a la siguiente canción con su preset aplicado y navegar con Anterior/Siguiente.

### Fase 9: Pulido Visual Final
* **Notificaciones no intrusivas (`Snackbar` de `WPF-UI`):** Mostrar avisos breves al exportar con éxito, guardar un preset, agregar una pista a una playlist o actualizar `yt-dlp`.
* **Estados vacíos (*Empty States*):** Agregar mensajes e íconos claros cuando la biblioteca, el historial de descargas o una playlist estén vacíos.
* **Criterio de aceptación:** Todas las acciones clave ofrecen feedback visual mediante `Snackbar` sin `MessageBox` invasivos y `dotnet build` compila limpio.