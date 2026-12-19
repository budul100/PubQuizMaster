using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PubQuizMaster.Data.Migrations;

/// <inheritdoc />
public partial class RoundTiebreakerCount
    : Migration
{
    #region Protected Methods

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TiebreakerCount",
            table: "Rounds");
    }

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "TiebreakerCount",
            table: "Rounds",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    #endregion Protected Methods
}
