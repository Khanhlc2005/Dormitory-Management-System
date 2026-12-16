using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dorm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M1_DropBeds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // D-103: khong xoa bang Beds neu con phong chua co du dong noi that "Bed" (tong >= Capacity).
            migrationBuilder.Sql("""
                DO $$
                DECLARE bad integer;
                BEGIN
                    SELECT count(*) INTO bad FROM "Rooms" r
                    WHERE r."Capacity" > COALESCE((SELECT SUM(f."Quantity") FROM "RoomFurniture" f
                                                   WHERE f."RoomId" = r."Id" AND lower(f."Name") = 'bed'), 0);
                    IF bad > 0 THEN
                        RAISE EXCEPTION 'D-103: % room(s) have fewer Bed items than Capacity; refusing to drop Beds', bad;
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Contracts_Beds_BedId",
                table: "Contracts");

            migrationBuilder.DropTable(
                name: "Beds");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_BedId",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "BedId",
                table: "Contracts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BedId",
                table: "Contracts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Beds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoomId = table.Column<int>(type: "integer", nullable: false),
                    BedCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Beds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Beds_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_BedId",
                table: "Contracts",
                column: "BedId");

            migrationBuilder.CreateIndex(
                name: "IX_Beds_RoomId_BedCode",
                table: "Beds",
                columns: new[] { "RoomId", "BedCode" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Contracts_Beds_BedId",
                table: "Contracts",
                column: "BedId",
                principalTable: "Beds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
