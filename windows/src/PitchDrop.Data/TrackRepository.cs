using Microsoft.EntityFrameworkCore;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;

namespace PitchDrop.Data;

/// <summary>
/// Repositorio SQLite para gestionar pistas y presets mediante <see cref="IDbContextFactory{TContext}"/>.
/// </summary>
public sealed class TrackRepository(IDbContextFactory<PitchDropDbContext> contextFactory) : ITrackRepository
{
    private readonly IDbContextFactory<PitchDropDbContext> _contextFactory =
        contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Track>> GetAllTracksAsync(CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.Tracks
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Track?> GetTrackByIdAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.Tracks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Track?> GetTrackByFilePathAsync(string filePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.Tracks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.FilePath == filePath, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Track>> SearchTracksAsync(
        string query,
        bool favoritesOnly = false,
        CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        IQueryable<Track> tracksQuery = db.Tracks.AsNoTracking();

        if (favoritesOnly)
        {
            tracksQuery = tracksQuery.Where(t => t.IsFavorite);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            string pattern = $"%{query.Trim()}%";
            tracksQuery = tracksQuery.Where(t =>
                EF.Functions.Like(t.Title, pattern) ||
                EF.Functions.Like(t.Artist, pattern));
        }

        return await tracksQuery
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Track> AddTrackAsync(Track track, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (track.CreatedAt == default)
        {
            track.CreatedAt = DateTime.UtcNow;
        }

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.Tracks.Add(track);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return track;
    }

    /// <inheritdoc />
    public async Task UpdateTrackAsync(Track track, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(track);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        Track? existing = await db.Tracks.FindAsync([track.Id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        existing.Title = track.Title;
        existing.Artist = track.Artist;
        existing.SourceUrl = track.SourceUrl;
        existing.FilePath = track.FilePath;
        existing.DurationSeconds = track.DurationSeconds;
        existing.ThumbnailPath = track.ThumbnailPath;
        existing.IsFavorite = track.IsFavorite;

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task DeleteTrackAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        Track? existing = await db.Tracks.FindAsync([id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        db.Tracks.Remove(existing);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TrackPreset>> GetPresetsByTrackIdAsync(int trackId, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.TrackPresets
            .AsNoTracking()
            .Where(p => p.TrackId == trackId)
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TrackPreset?> GetPresetByIdAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.TrackPresets
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TrackPreset?> GetLatestPresetByTrackIdAsync(int trackId, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.TrackPresets
            .AsNoTracking()
            .Where(p => p.TrackId == trackId)
            .OrderByDescending(p => p.UpdatedAt)
            .ThenByDescending(p => p.Id)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TrackPreset> AddPresetAsync(TrackPreset preset, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(preset);

        preset.UpdatedAt = DateTime.UtcNow;

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.TrackPresets.Add(preset);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return preset;
    }

    /// <inheritdoc />
    public async Task UpdatePresetAsync(TrackPreset preset, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(preset);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        TrackPreset? existing = await db.TrackPresets.FindAsync([preset.Id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        existing.Name = preset.Name;
        existing.PitchSemitones = preset.PitchSemitones;
        existing.TempoPercent = preset.TempoPercent;
        existing.Pan = preset.Pan;
        existing.LoopStartSeconds = preset.LoopStartSeconds;
        existing.LoopEndSeconds = preset.LoopEndSeconds;
        existing.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task DeletePresetAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        TrackPreset? existing = await db.TrackPresets.FindAsync([id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        db.TrackPresets.Remove(existing);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
