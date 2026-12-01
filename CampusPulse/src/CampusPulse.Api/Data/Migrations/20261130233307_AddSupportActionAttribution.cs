using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusPulse.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSupportActionAttribution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecordedBySubject",
                table: "SupportActions",
                type: "text",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "SupportActions"
                SET "RecordedBySubject" = 'legacy-unattributed'
                WHERE "RecordedBySubject" IS NULL;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "RecordedBySubject",
                table: "SupportActions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordedBySubject",
                table: "SupportActions");
        }
    }
}
