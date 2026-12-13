using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PubQuizMaster.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeamIsRegistered : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRegistered",
                table: "Teams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Existing teams may have been entered on purpose, keep all of them
            migrationBuilder.Sql("UPDATE \"Teams\" SET \"IsRegistered\" = TRUE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRegistered",
                table: "Teams");
        }
    }
}
