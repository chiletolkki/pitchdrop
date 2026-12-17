using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PitchDrop.Core.Models;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// Elemento observable que representa una pista dentro de la lista de biblioteca.
/// </summary>
public partial class TrackListItem : ObservableObject
{
    [ObservableProperty]
    private bool _isFavorite;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="TrackListItem"/>.
    /// </summary>
    /// <param name="track">Entidad de pista asociada.</param>
    public TrackListItem(Track track)
    {
        Track = track ?? throw new ArgumentNullException(nameof(track));
        _isFavorite = track.IsFavorite;
    }

    /// <summary>
    /// Entidad de dominio subyacente.
    /// </summary>
    public Track Track { get; }

    /// <summary>
    /// Título de la pista.
    /// </summary>
    public string Title => Track.Title;

    /// <summary>
    /// Artista o texto alternativo cuando no está disponible.
    /// </summary>
    public string ArtistDisplay => string.IsNullOrWhiteSpace(Track.Artist)
        ? "Artista desconocido"
        : Track.Artist;

    /// <summary>
    /// Ruta del archivo de audio en disco.
    /// </summary>
    public string FilePath => Track.FilePath;

    /// <summary>
    /// Duración formateada de la pista.
    /// </summary>
    public string DurationText
    {
        get
        {
            if (Track.DurationSeconds <= 0)
            {
                return "--:--";
            }

            TimeSpan time = TimeSpan.FromSeconds(Track.DurationSeconds);
            return time.TotalHours >= 1
                ? time.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
                : time.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
        }
    }
}
