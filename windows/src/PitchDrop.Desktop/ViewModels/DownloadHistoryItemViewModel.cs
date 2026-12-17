using System.Globalization;
using PitchDrop.Core.Models;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// Elemento de presentación para mostrar un registro del historial de descargas.
/// </summary>
public sealed class DownloadHistoryItemViewModel
{
    /// <summary>
    /// Inicializa una nueva instancia de <see cref="DownloadHistoryItemViewModel"/>.
    /// </summary>
    /// <param name="model">Entidad de dominio del historial.</param>
    public DownloadHistoryItemViewModel(DownloadHistoryItem model)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
    }

    /// <summary>
    /// Entidad subyacente del historial.
    /// </summary>
    public DownloadHistoryItem Model { get; }

    /// <summary>
    /// Título mostrado en el historial.
    /// </summary>
    public string Title => string.IsNullOrWhiteSpace(Model.Title) ? Model.Url : Model.Title;

    /// <summary>
    /// Artista o canal mostrado en el historial.
    /// </summary>
    public string ArtistDisplay => string.IsNullOrWhiteSpace(Model.Artist)
        ? "Origen desconocido"
        : Model.Artist;

    /// <summary>
    /// URL original de la descarga.
    /// </summary>
    public string Url => Model.Url;

    /// <summary>
    /// Ruta al archivo descargado, si existe.
    /// </summary>
    public string? FilePath => Model.FilePath;

    /// <summary>
    /// Mensaje de error cuando la descarga falló.
    /// </summary>
    public string? ErrorMessage => Model.ErrorMessage;

    /// <summary>
    /// Estado de la descarga.
    /// </summary>
    public DownloadStatus Status => Model.Status;

    /// <summary>
    /// Fecha formateada en hora local.
    /// </summary>
    public string DateText => Model.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// Texto legible del estado de la descarga.
    /// </summary>
    public string StatusText => Model.Status switch
    {
        DownloadStatus.Completed => "Completada",
        DownloadStatus.Failed => "Fallida",
        DownloadStatus.Cancelled => "Cancelada",
        _ => "En curso"
    };

    /// <summary>
    /// Indica si la descarga finalizó correctamente y tiene ruta de archivo.
    /// </summary>
    public bool IsCompleted => Model.Status == DownloadStatus.Completed && !string.IsNullOrWhiteSpace(Model.FilePath);

    /// <summary>
    /// Indica si la descarga puede reintentarse (fallida o cancelada).
    /// </summary>
    public bool CanRetry => Model.Status is DownloadStatus.Failed or DownloadStatus.Cancelled;

    /// <summary>
    /// Indica si existe un mensaje de error para mostrar.
    /// </summary>
    public bool HasError => Model.Status == DownloadStatus.Failed && !string.IsNullOrWhiteSpace(Model.ErrorMessage);
}
