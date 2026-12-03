using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AkilliSulama.Data.Migrations
{
    /// <inheritdoc />
    public partial class UyariModulu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Uyarilar_SulamaPlaniId",
                table: "Uyarilar");

            migrationBuilder.AddColumn<DateTime>(
                name: "OlayZamani",
                table: "Uyarilar",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tur",
                table: "Uyarilar",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Sulama");

            migrationBuilder.CreateTable(
                name: "BildirimTercihleri",
                columns: table => new
                {
                    KullaniciId = table.Column<int>(type: "int", nullable: false),
                    SulamaHatirlatma = table.Column<bool>(type: "bit", nullable: false),
                    GubreHatirlatma = table.Column<bool>(type: "bit", nullable: false),
                    YagisUyarisi = table.Column<bool>(type: "bit", nullable: false),
                    KacSaatOnce = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BildirimTercihleri", x => x.KullaniciId);
                    table.CheckConstraint("CK_Tercih_Saat", "[KacSaatOnce] BETWEEN 1 AND 24");
                    table.ForeignKey(
                        name: "FK_BildirimTercihleri_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "KullaniciId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Uyarilar",
                keyColumn: "UyariId",
                keyValue: 1,
                columns: new[] { "OlayZamani", "Tur" },
                values: new object[] { null, "Sulama" });

            migrationBuilder.UpdateData(
                table: "Uyarilar",
                keyColumn: "UyariId",
                keyValue: 2,
                columns: new[] { "OlayZamani", "Tur" },
                values: new object[] { null, "Sulama" });

            migrationBuilder.UpdateData(
                table: "Uyarilar",
                keyColumn: "UyariId",
                keyValue: 3,
                columns: new[] { "OlayZamani", "Tur" },
                values: new object[] { null, "Sulama" });

            migrationBuilder.CreateIndex(
                name: "IX_Uyarilar_SulamaPlaniId_Tur_OlayZamani",
                table: "Uyarilar",
                columns: new[] { "SulamaPlaniId", "Tur", "OlayZamani" },
                unique: true,
                filter: "[OlayZamani] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Uyari_Tur",
                table: "Uyarilar",
                sql: "[Tur] IN (N'Sulama', N'Gübreleme', N'Yağış')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BildirimTercihleri");

            migrationBuilder.DropIndex(
                name: "IX_Uyarilar_SulamaPlaniId_Tur_OlayZamani",
                table: "Uyarilar");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Uyari_Tur",
                table: "Uyarilar");

            migrationBuilder.DropColumn(
                name: "OlayZamani",
                table: "Uyarilar");

            migrationBuilder.DropColumn(
                name: "Tur",
                table: "Uyarilar");

            migrationBuilder.CreateIndex(
                name: "IX_Uyarilar_SulamaPlaniId",
                table: "Uyarilar",
                column: "SulamaPlaniId");
        }
    }
}
