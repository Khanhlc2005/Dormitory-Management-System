using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dorm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M1_RoomFurnitureAndContractRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoomId",
                table: "Contracts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RoomFurniture",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoomId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomFurniture", x => x.Id);
                    table.CheckConstraint("ck_room_furniture_quantity", "\"Quantity\" BETWEEN 1 AND 999");
                    table.CheckConstraint("ck_room_furniture_status", "\"Status\" IN ('Available', 'Broken')");
                    table.ForeignKey(
                        name: "FK_RoomFurniture_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // D-98: backfill phong cua hop dong tu giuong hien tai.
            migrationBuilder.Sql("""
                UPDATE "Contracts" c SET "RoomId" = b."RoomId" FROM "Beds" b WHERE b."Id" = c."BedId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_RoomId_StartDate_EndDate",
                table: "Contracts",
                columns: new[] { "RoomId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomFurniture_RoomId",
                table: "RoomFurniture",
                column: "RoomId");

            // D-100: unique theo ten khong phan biet hoa thuong; EF khong mo ta duoc lower().
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX ux_room_furniture_room_name_status ON "RoomFurniture" ("RoomId", lower("Name"), "Status");
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Contracts_Rooms_RoomId",
                table: "Contracts",
                column: "RoomId",
                principalTable: "Rooms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // D-103: backfill dong "Bed" TRUOC khi migration sau xoa bang Beds. Giuong khong Maintenance -> Available,
            // Maintenance -> Broken (bo dong co so luong 0); sau do bu Available cho du Capacity.
            migrationBuilder.Sql("""
                INSERT INTO "RoomFurniture" ("RoomId","Name","Quantity","Status","CreatedAt","UpdatedAt")
                SELECT b."RoomId", 'Bed', count(*), 'Available', now(), now()
                FROM "Beds" b WHERE b."Status" <> 'Maintenance' GROUP BY b."RoomId";

                INSERT INTO "RoomFurniture" ("RoomId","Name","Quantity","Status","CreatedAt","UpdatedAt")
                SELECT b."RoomId", 'Bed', count(*), 'Broken', now(), now()
                FROM "Beds" b WHERE b."Status" = 'Maintenance' GROUP BY b."RoomId";

                UPDATE "RoomFurniture" f SET "Quantity" = f."Quantity" + d.deficit
                FROM (SELECT r."Id" AS room_id, r."Capacity" - COALESCE(SUM(x."Quantity"), 0) AS deficit
                      FROM "Rooms" r LEFT JOIN "RoomFurniture" x ON x."RoomId" = r."Id" AND lower(x."Name") = 'bed'
                      GROUP BY r."Id", r."Capacity") d
                WHERE d.deficit > 0 AND f."RoomId" = d.room_id AND lower(f."Name") = 'bed' AND f."Status" = 'Available';

                INSERT INTO "RoomFurniture" ("RoomId","Name","Quantity","Status","CreatedAt","UpdatedAt")
                SELECT d.room_id, 'Bed', d.deficit, 'Available', now(), now()
                FROM (SELECT r."Id" AS room_id, r."Capacity" - COALESCE(SUM(x."Quantity"), 0) AS deficit
                      FROM "Rooms" r LEFT JOIN "RoomFurniture" x ON x."RoomId" = r."Id" AND lower(x."Name") = 'bed'
                      GROUP BY r."Id", r."Capacity") d
                WHERE d.deficit > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contracts_Rooms_RoomId",
                table: "Contracts");

            migrationBuilder.DropTable(
                name: "RoomFurniture");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_RoomId_StartDate_EndDate",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "RoomId",
                table: "Contracts");
        }
    }
}
