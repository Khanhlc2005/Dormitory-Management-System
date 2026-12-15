using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dorm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M1_ContractNoOverlap : Migration
    {
        // Lop chan thu hai cho BR-11/BR-12 (D-91): DB tu choi hai hop dong trung ngay du code sai. Tinh ca hop dong
        // Terminated (D-90). Azure Flexible Server: BTREE_GIST phai co trong azure.extensions truoc khi chay.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_contract_dates",
                table: "Contracts");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contract_dates",
                table: "Contracts",
                sql: "\"EndDate\" > \"StartDate\" OR (\"Status\" = 'Terminated' AND \"EndDate\" = \"StartDate\")");

            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
            migrationBuilder.Sql("""
                ALTER TABLE "Contracts" ADD CONSTRAINT ex_contracts_bed_period
                    EXCLUDE USING gist ("BedId" WITH =, daterange("StartDate", "EndDate", '[]') WITH &&);
                ALTER TABLE "Contracts" ADD CONSTRAINT ex_contracts_resident_period
                    EXCLUDE USING gist ("ResidentId" WITH =, daterange("StartDate", "EndDate", '[]') WITH &&);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Giu lai extension btree_gist: co the bang khac dang dung.
            migrationBuilder.Sql("""
                ALTER TABLE "Contracts" DROP CONSTRAINT ex_contracts_bed_period;
                ALTER TABLE "Contracts" DROP CONSTRAINT ex_contracts_resident_period;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_contract_dates",
                table: "Contracts");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contract_dates",
                table: "Contracts",
                sql: "\"EndDate\" > \"StartDate\"");
        }
    }
}
