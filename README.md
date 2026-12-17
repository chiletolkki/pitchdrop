# PitchDrop

**PitchDrop** es una aplicación orientada a músicos y estudiantes para descargar pistas de audio desde YouTube u otras plataformas compatibles, reproducirlas localmente y modificar en tiempo real su **tono (pitch)**, **velocidad (tempo)** y **balance estéreo (pan L/R)** de forma independiente, con soporte para loops A-B, biblioteca local con presets por canción, playlists y exportación offline.

---

## Plataformas

| Plataforma | Estado | Documentación |
| :--- | :--- | :--- |
| **Windows** (WPF / .NET 9) | Implementada (v1.0) | [windows/README.md](windows/README.md) |
| **Android** | Pendiente / No implementada | [android/README.md](android/README.md) |

---

## Estructura del Repositorio

```text
pitchdrop/
├── windows/                 # Aplicación de escritorio para Windows (.NET 9 + WPF)
│   ├── doc/SPEC.md          # Especificación técnica y plan de fases
│   ├── src/                 # Solución PitchDrop.sln (5 proyectos)
│   ├── tools/               # Binarios externos (yt-dlp.exe y ffmpeg.exe, ignorados en git)
│   └── publish-win-x64.ps1  # Script de publicación self-contained
└── android/                 # Futura aplicación Android (aún no implementada)
```

---

## Inicio Rápido (Windows)

1. Consulta los requisitos y pasos de configuración (incluyendo `yt-dlp.exe` y `ffmpeg.exe`) en [windows/README.md](windows/README.md).
2. Compila y ejecuta desde la carpeta `windows/`:

```powershell
cd windows
dotnet build PitchDrop.sln
dotnet run --project src/PitchDrop.Desktop
```
