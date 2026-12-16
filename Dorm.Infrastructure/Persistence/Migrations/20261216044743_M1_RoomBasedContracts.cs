using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dorm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M1_RoomBasedContracts : Migration
    {
        /// <inheritdoc />
        // D-98/D-99: hop dong gan Room, bo constraint chong trung theo giuong (BR-11 gio dem theo Capacity, khoa dong Room).
        // Giu constraint theo cu dan (BR-12). BedId con nullable den migration bo bang Beds.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Contracts" DROP CONSTRAINT IF EXISTS ex_contracts_bed_period;
                UPDATE "Contracts" c SET "RoomId" = b."RoomId" FROM "Beds" b WHERE b."Id" = c."BedId" AND c."RoomId" IS NULL;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_room_rent",
                table: "Rooms");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_BedId_StartDate_EndDate",
                table: "Contracts");

            migrationBuilder.RenameColumn(
                name: "MonthlyRentPerBed",
                table: "Rooms",
                newName: "MonthlyRentPerPerson");

            migrationBuilder.AlterColumn<int>(
                name: "RoomId",
                table: "Contracts",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "BedId",
                table: "Contracts",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddCheckConstraint(
                name: "ck_room_rent",
                table: "Rooms",
                sql: "\"MonthlyRentPerPerson\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_BedId",
                table: "Contracts",
                column: "BedId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_room_rent",
                table: "Rooms");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_BedId",
                table: "Contracts");

            migrationBuilder.RenameColumn(
                name: "MonthlyRentPerPerson",
                table: "Rooms",
                newName: "MonthlyRentPerBed");

            migrationBuilder.AlterColumn<int>(
                name: "RoomId",
                table: "Contracts",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<int>(
                name: "BedId",
                table: "Contracts",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_room_rent",
                table: "Rooms",
                sql: "\"MonthlyRentPerBed\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_BedId_StartDate_EndDate",
                table: "Contracts",
                columns: new[] { "BedId", "StartDate", "EndDate" });

            // Chi dung duoc khi moi hop dong con BedId (AlterColumn NOT NULL o tren se loi neu da co hop dong khong giuong).
            migrationBuilder.Sql("""
                ALTER TABLE "Contracts" ADD CONSTRAINT ex_contracts_bed_period
                    EXCLUDE USING gist ("BedId" WITH =, daterange("StartDate", "EndDate", '[]') WITH &&);
                """);
        }
    }
}
