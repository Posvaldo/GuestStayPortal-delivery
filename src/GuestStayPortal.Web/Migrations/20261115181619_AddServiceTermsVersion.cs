using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GuestStayPortal.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceTermsVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ServiceTermsVersion",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 200, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    PublishedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceTermsVersion", x => x.Id);
                    table.CheckConstraint("CK_ServiceTermsVersion_Number_Positive", "[VersionNumber] >= 1");
                    table.CheckConstraint("CK_ServiceTermsVersion_Sha256_Length", "LEN([Sha256]) = 64");
                    table.ForeignKey(
                        name: "FK_ServiceTermsVersion_Service_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Service",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceTermsVersion_ServiceId_Sha256",
                table: "ServiceTermsVersion",
                columns: new[] { "ServiceId", "Sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceTermsVersion_ServiceId_VersionNumber",
                table: "ServiceTermsVersion",
                columns: new[] { "ServiceId", "VersionNumber" },
                unique: true);

            // Append-only history: what a guest accepted must never be rewritten (D8).
            // EXEC keeps CREATE TRIGGER in a batch of its own, which the idempotent script (IF ... BEGIN ... END) requires.
            migrationBuilder.Sql(
                "EXEC(N'CREATE TRIGGER [TR_ServiceTermsVersion_Immutable] ON [ServiceTermsVersion] INSTEAD OF UPDATE, DELETE AS BEGIN THROW 51000, N''ServiceTermsVersion es append-only.'', 1; END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("EXEC(N'DROP TRIGGER [TR_ServiceTermsVersion_Immutable]')");

            migrationBuilder.DropTable(
                name: "ServiceTermsVersion");
        }
    }
}
