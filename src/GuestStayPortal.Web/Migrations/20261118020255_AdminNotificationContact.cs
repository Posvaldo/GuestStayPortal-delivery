using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GuestStayPortal.Web.Migrations
{
    /// <inheritdoc />
    public partial class AdminNotificationContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NotificationCc",
                table: "AdminUser",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotificationEmail",
                table: "AdminUser",
                type: "nvarchar(320)",
                maxLength: 320,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotificationCc",
                table: "AdminUser");

            migrationBuilder.DropColumn(
                name: "NotificationEmail",
                table: "AdminUser");
        }
    }
}
