using Microsoft.EntityFrameworkCore;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;

namespace PitchDrop.Data;

/// <summary>
/// Repositorio SQLite para gestionar playlists y sus pistas ordenadas mediante <see cref="IDbContextFactory{TContext}"/>.
/// </summary>
public sealed class PlaylistRepository(IDbContextFactory<PitchDropDbContext> contextFactory) : IPlaylistRepository
{
    private readonly IDbContextFactory<PitchDropDbContext> _contextFactory =
        contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Playlist>> GetAllAsync(CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        List<Playlist> playlists = await db.Playlists
            .AsNoTracking()
            .Include(p => p.Tracks)
                .ThenInclude(pt => pt.Track)
            .OrderBy(p => p.Name)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (Playlist playlist in playlists)
        {
            playlist.Tracks = playlist.Tracks
                .OrderBy(pt => pt.OrderIndex)
                .ToList();
        }

        return playlists;
    }

    /// <inheritdoc />
    public async Task<Playlist?> GetByIdWithTracksAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        Playlist? playlist = await db.Playlists
            .AsNoTracking()
            .Include(p => p.Tracks)
                .ThenInclude(pt => pt.Track)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            .ConfigureAwait(false);

        if (playlist is not null)
        {
            playlist.Tracks = playlist.Tracks
                .OrderBy(pt => pt.OrderIndex)
                .ToList();
        }

        return playlist;
    }

    /// <inheritdoc />
    public async Task<Playlist> AddAsync(string name, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var playlist = new Playlist
        {
            Name = name.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return playlist;
    }

    /// <inheritdoc />
    public async Task RenameAsync(int id, string newName, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        Playlist? existing = await db.Playlists.FindAsync([id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        existing.Name = newName.Trim();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        Playlist? existing = await db.Playlists.FindAsync([id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        db.Playlists.Remove(existing);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AddTrackAsync(int playlistId, int trackId, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        bool alreadyExists = await db.PlaylistTracks
            .AnyAsync(pt => pt.PlaylistId == playlistId && pt.TrackId == trackId, ct)
            .ConfigureAwait(false);

        if (alreadyExists)
        {
            return;
        }

        int nextOrder = await db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlistId)
            .Select(pt => (int?)pt.OrderIndex)
            .MaxAsync(ct)
            .ConfigureAwait(false) ?? -1;

        db.PlaylistTracks.Add(new PlaylistTrack
        {
            PlaylistId = playlistId,
            TrackId = trackId,
            OrderIndex = nextOrder + 1
        });

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RemoveTrackAsync(int playlistId, int trackId, CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        List<PlaylistTrack> entries = await db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlistId)
            .OrderBy(pt => pt.OrderIndex)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        PlaylistTrack? toRemove = entries.FirstOrDefault(pt => pt.TrackId == trackId);
        if (toRemove is null)
        {
            return;
        }

        db.PlaylistTracks.Remove(toRemove);
        entries.Remove(toRemove);

        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].OrderIndex = i;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ReorderTracksAsync(int playlistId, IReadOnlyList<int> orderedTrackIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(orderedTrackIds);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        List<PlaylistTrack> entries = await db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlistId)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var indexMap = new Dictionary<int, int>(orderedTrackIds.Count);
        for (int i = 0; i < orderedTrackIds.Count; i++)
        {
            indexMap[orderedTrackIds[i]] = i;
        }

        int fallbackIndex = orderedTrackIds.Count;
        foreach (PlaylistTrack entry in entries.OrderBy(e => e.OrderIndex))
        {
            entry.OrderIndex = indexMap.TryGetValue(entry.TrackId, out int newIndex)
                ? newIndex
                : fallbackIndex++;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
