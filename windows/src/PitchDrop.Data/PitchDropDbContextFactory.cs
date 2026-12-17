using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PitchDrop.Data;

/// <summary>
/// Fábrica en tiempo de diseño para generar migraciones de <see cref="PitchDropDbContext"/>.
/// </summary>
public sealed class PitchDropDbContextFactory : IDesignTimeDbContextFactory<PitchDropDbContext>
{
    /// <inheritdoc />
    public PitchDropDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PitchDropDbContext>();
        optionsBuilder.UseSqlite("Data Source=pitchdrop_design.db");
        return new PitchDropDbContext(optionsBuilder.Options);
    }
}
