using Microsoft.EntityFrameworkCore;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;

namespace PitchDrop.Data;

/// <summary>
/// Repositorio SQLite para gestionar el historial de descargas mediante <see cref="IDbContextFactory{TContext}"/>.
/// </summary>
public sealed class DownloadHistoryRepository(IDbContextFactory<PitchDropDbContext> contextFactory)
    : IDownloadHistoryRepository
{
    private readonly IDbContextFactory<PitchDropDbContext> _contextFactory =
        contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));

    /// <inheritdoc />
    public async Task<IReadOnlyList<DownloadHistoryItem>> GetAllAsync(CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.DownloadHistory
            .AsNoTracking()
            .OrderByDescending(h => h.CreatedAt)
            .ThenByDescending(h => h.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DownloadHistoryItem> AddAsync(DownloadHistoryItem item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.CreatedAt == default)
        {
            item.CreatedAt = DateTime.UtcNow;
        }

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.DownloadHistory.Add(item);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return item;
    }

    /// <inheritdoc />
    public async Task UpdateAsync(DownloadHistoryItem item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        DownloadHistoryItem? existing = await db.DownloadHistory.FindAsync([item.Id], ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        existing.Url = item.Url;
        existing.Title = item.Title;
        existing.Artist = item.Artist;
        existing.Status = item.Status;
        existing.ErrorMessage = item.ErrorMessage;
        existing.FilePath = item.FilePath;

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ClearAsync(CancellationToken ct = default)
    {
        await using PitchDropDbContext db = await _contextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await db.DownloadHistory.ExecuteDeleteAsync(ct).ConfigureAwait(false);
    }
}
