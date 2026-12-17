using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PitchDrop.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPresetPan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "Pan",
                table: "TrackPresets",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Pan",
                table: "TrackPresets");
        }
    }
}
