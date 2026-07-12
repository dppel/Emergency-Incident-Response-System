using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kartes.Migrations
{
    /// <inheritdoc />
    public partial class AutoPatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserIdentityMappings",
                columns: table => new
                {
                    Email = table.Column<string>(type: "text", nullable: false),
                    PersistentId = table.Column<string>(type: "text", nullable: false),
                    FullName = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserIdentityMappings", x => x.Email);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserIdentityMappings");
        }
    }
}
