using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRManagement.API.Migrations
{
    /// <inheritdoc />
    public partial class AddAIMessageMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Metadata",
                table: "AIMessages",
                type: "nvarchar(max)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Metadata",
                table: "AIMessages");
        }
    }
}
