using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.API.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "DiaChiGiao",
                table: "Orders",
                newName: "SoNhaTenDuongGiao");

            migrationBuilder.AddColumn<int>(
                name: "PhuongXaId",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SoNhaTenDuong",
                table: "Users",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TinhId",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HinhAnh",
                table: "Reviews",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BaoHanhThang",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "HanSuDung",
                table: "Products",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HuongDanSuDung",
                table: "Products",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PhuongXaId",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TinhId",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "XacNhanChinhChu",
                table: "Orders",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Events",
                columns: table => new
                {
                    EventId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenSuKien = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HinhAnh = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DuongDan = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NgayBatDau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayKetThuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrangThai = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Events", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "Tinh",
                columns: table => new
                {
                    TinhId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenTinh = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tinh", x => x.TinhId);
                });

            migrationBuilder.CreateTable(
                name: "PhuongXa",
                columns: table => new
                {
                    PhuongXaId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenPhuongXa = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TinhId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhuongXa", x => x.PhuongXaId);
                    table.ForeignKey(
                        name: "FK_PhuongXa_Tinh_TinhId",
                        column: x => x.TinhId,
                        principalTable: "Tinh",
                        principalColumn: "TinhId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_PhuongXaId",
                table: "Users",
                column: "PhuongXaId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TinhId",
                table: "Users",
                column: "TinhId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_PhuongXaId",
                table: "Orders",
                column: "PhuongXaId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TinhId",
                table: "Orders",
                column: "TinhId");

            migrationBuilder.CreateIndex(
                name: "IX_PhuongXa_TinhId",
                table: "PhuongXa",
                column: "TinhId");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_PhuongXa_PhuongXaId",
                table: "Orders",
                column: "PhuongXaId",
                principalTable: "PhuongXa",
                principalColumn: "PhuongXaId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Tinh_TinhId",
                table: "Orders",
                column: "TinhId",
                principalTable: "Tinh",
                principalColumn: "TinhId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_PhuongXa_PhuongXaId",
                table: "Users",
                column: "PhuongXaId",
                principalTable: "PhuongXa",
                principalColumn: "PhuongXaId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Tinh_TinhId",
                table: "Users",
                column: "TinhId",
                principalTable: "Tinh",
                principalColumn: "TinhId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_PhuongXa_PhuongXaId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Tinh_TinhId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_PhuongXa_PhuongXaId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Tinh_TinhId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Events");

            migrationBuilder.DropTable(
                name: "PhuongXa");

            migrationBuilder.DropTable(
                name: "Tinh");

            migrationBuilder.DropIndex(
                name: "IX_Users_PhuongXaId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TinhId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Orders_PhuongXaId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TinhId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PhuongXaId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SoNhaTenDuong",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TinhId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "HinhAnh",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "BaoHanhThang",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "HanSuDung",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "HuongDanSuDung",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PhuongXaId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TinhId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "XacNhanChinhChu",
                table: "Orders");

            migrationBuilder.RenameColumn(
                name: "SoNhaTenDuongGiao",
                table: "Orders",
                newName: "DiaChiGiao");
        }
    }
}
