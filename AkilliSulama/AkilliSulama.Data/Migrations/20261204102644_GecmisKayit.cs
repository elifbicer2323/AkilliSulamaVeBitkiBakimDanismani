using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AkilliSulama.Data.Migrations
{
    /// <inheritdoc />
    public partial class GecmisKayit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SulamaKayitlari",
                columns: table => new
                {
                    SulamaKaydiId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SulamaPlaniId = table.Column<int>(type: "int", nullable: false),
                    Tarih = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PlanlananMiktar = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    GerceklesenMiktar = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    Not = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    KayitZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SulamaKayitlari", x => x.SulamaKaydiId);
                    table.CheckConstraint("CK_Kayit_Miktar", "[PlanlananMiktar] >= 0 AND [GerceklesenMiktar] >= 0");
                    table.CheckConstraint("CK_Kayit_Tur", "[Tur] IN (N'Sulama', N'Gübreleme', N'Atlandı')");
                    table.ForeignKey(
                        name: "FK_SulamaKayitlari_SulamaPlanlari_SulamaPlaniId",
                        column: x => x.SulamaPlaniId,
                        principalTable: "SulamaPlanlari",
                        principalColumn: "SulamaPlaniId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SulamaKayitlari_SulamaPlaniId_Tarih_Tur",
                table: "SulamaKayitlari",
                columns: new[] { "SulamaPlaniId", "Tarih", "Tur" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SulamaKayitlari");
        }
    }
}
