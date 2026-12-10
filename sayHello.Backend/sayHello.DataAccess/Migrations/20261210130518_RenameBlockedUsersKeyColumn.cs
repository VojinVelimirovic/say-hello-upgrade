using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sayHello.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RenameBlockedUsersKeyColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "BlockedUserId",
                table: "BlockedUsers",
                newName: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Id",
                table: "BlockedUsers",
                newName: "BlockedUserId");
        }
    }
}
