using Microsoft.EntityFrameworkCore;
using PitchDrop.Core.Models;

namespace PitchDrop.Data;

/// <summary>
/// Contexto de Entity Framework Core para la biblioteca local de PitchDrop en SQLite.
/// </summary>
public class PitchDropDbContext(DbContextOptions<PitchDropDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Conjunto de pistas registradas en la biblioteca.
    /// </summary>
    public DbSet<Track> Tracks => Set<Track>();

    /// <summary>
    /// Conjunto de presets guardados por pista.
    /// </summary>
    public DbSet<TrackPreset> TrackPresets => Set<TrackPreset>();

    /// <summary>
    /// Conjunto de registros del historial de descargas.
    /// </summary>
    public DbSet<DownloadHistoryItem> DownloadHistory => Set<DownloadHistoryItem>();

    /// <summary>
    /// Conjunto de playlists creadas por el usuario.
    /// </summary>
    public DbSet<Playlist> Playlists => Set<Playlist>();

    /// <summary>
    /// Conjunto de asociaciones ordenadas entre playlists y pistas.
    /// </summary>
    public DbSet<PlaylistTrack> PlaylistTracks => Set<PlaylistTrack>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Track>(entity =>
        {
            entity.ToTable("Tracks");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Title).HasColumnName("Title").IsRequired().HasMaxLength(500);
            entity.Property(e => e.Artist).HasColumnName("Artist").IsRequired().HasMaxLength(300);
            entity.Property(e => e.SourceUrl).HasColumnName("SourceUrl").HasMaxLength(2048);
            entity.Property(e => e.FilePath).HasColumnName("FilePath").IsRequired().HasMaxLength(1024);
            entity.Property(e => e.DurationSeconds).HasColumnName("DurationSeconds");
            entity.Property(e => e.ThumbnailPath).HasColumnName("ThumbnailPath").HasMaxLength(1024);
            entity.Property(e => e.IsFavorite).HasColumnName("IsFavorite");
            entity.Property(e => e.CreatedAt).HasColumnName("CreatedAt");

            entity.HasIndex(e => e.FilePath).IsUnique();

            entity.HasMany(e => e.Presets)
                .WithOne(p => p.Track)
                .HasForeignKey(p => p.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrackPreset>(entity =>
        {
            entity.ToTable("TrackPresets");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
            entity.Property(e => e.TrackId).HasColumnName("TrackId");
            entity.Property(e => e.Name).HasColumnName("Name").IsRequired().HasMaxLength(200);
            entity.Property(e => e.PitchSemitones).HasColumnName("PitchSemitones");
            entity.Property(e => e.TempoPercent).HasColumnName("TempoPercent");
            entity.Property(e => e.Pan).HasColumnName("Pan").HasDefaultValue(0.0f);
            entity.Property(e => e.LoopStartSeconds).HasColumnName("LoopStartSeconds");
            entity.Property(e => e.LoopEndSeconds).HasColumnName("LoopEndSeconds");
            entity.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt");

            entity.HasIndex(e => new { e.TrackId, e.UpdatedAt });
        });

        modelBuilder.Entity<DownloadHistoryItem>(entity =>
        {
            entity.ToTable("DownloadHistory");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Url).HasColumnName("Url").IsRequired().HasMaxLength(2048);
            entity.Property(e => e.Title).HasColumnName("Title").IsRequired().HasMaxLength(500);
            entity.Property(e => e.Artist).HasColumnName("Artist").IsRequired().HasMaxLength(300);
            entity.Property(e => e.Status)
                .HasColumnName("Status")
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(32);
            entity.Property(e => e.ErrorMessage).HasColumnName("ErrorMessage").HasMaxLength(2000);
            entity.Property(e => e.FilePath).HasColumnName("FilePath").HasMaxLength(1024);
            entity.Property(e => e.CreatedAt).HasColumnName("CreatedAt").IsRequired();

            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<Playlist>(entity =>
        {
            entity.ToTable("Playlists");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Name).HasColumnName("Name").IsRequired().HasMaxLength(200);
            entity.Property(e => e.CreatedAt).HasColumnName("CreatedAt").IsRequired();

            entity.HasMany(e => e.Tracks)
                .WithOne(pt => pt.Playlist)
                .HasForeignKey(pt => pt.PlaylistId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlaylistTrack>(entity =>
        {
            entity.ToTable("PlaylistTracks");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
            entity.Property(e => e.PlaylistId).HasColumnName("PlaylistId");
            entity.Property(e => e.TrackId).HasColumnName("TrackId");
            entity.Property(e => e.OrderIndex).HasColumnName("OrderIndex");

            entity.HasIndex(e => new { e.PlaylistId, e.TrackId }).IsUnique();
            entity.HasIndex(e => new { e.PlaylistId, e.OrderIndex });

            entity.HasOne(e => e.Track)
                .WithMany()
                .HasForeignKey(e => e.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
