using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Dorm.Tests.Housing;

/// <summary>Schema cua RoomFurniture (D-100) va backfill Contract.RoomId (D-98).</summary>
public class FurnitureSchemaTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private async Task<(AppDbContext Db, int RoomId)> DbWithRoomAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        var room = new Room
        {
            Building = new Building { Code = ContractData.NewCode(), Name = "Toa test" },
            RoomNumber = "F101", Floor = 1, Capacity = 4, MonthlyRentPerPerson = 1_000_000,
        };
        db.Add(room);
        await db.SaveChangesAsync();
        return (db, room.Id);
    }

    private static async Task<PostgresException> SqlErrorAsync(AppDbContext db, string sql)
    {
        var act = () => db.Database.ExecuteSqlRawAsync(sql);
        return (await act.Should().ThrowAsync<PostgresException>()).Which;
    }

    [DockerFact]
    public async Task Unique_index_ignores_case_but_distinguishes_status()
    {
        var (db, roomId) = await DbWithRoomAsync();
        await using var _ = db;
        db.Add(new RoomFurniture { RoomId = roomId, Name = "Desk", Quantity = 2, Status = FurnitureStatus.Available });
        await db.SaveChangesAsync();

        db.Add(new RoomFurniture { RoomId = roomId, Name = "DESK", Quantity = 1, Status = FurnitureStatus.Broken });
        await db.SaveChangesAsync(); // khac Status: duoc

        db.Add(new RoomFurniture { RoomId = roomId, Name = "dEsK", Quantity = 1, Status = FurnitureStatus.Available });
        var act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [DockerTheory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task Quantity_outside_1_to_999_is_rejected(int quantity)
    {
        var (db, roomId) = await DbWithRoomAsync();
        await using var _ = db;
        var ex = await SqlErrorAsync(db, $"""
            INSERT INTO "RoomFurniture" ("RoomId","Name","Quantity","Status","CreatedAt","UpdatedAt")
            VALUES ({roomId}, 'Bad', {quantity}, 'Available', now(), now())
            """);
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [DockerFact]
    public async Task Status_outside_available_or_broken_is_rejected()
    {
        var (db, roomId) = await DbWithRoomAsync();
        await using var _ = db;
        var ex = await SqlErrorAsync(db, $"""
            INSERT INTO "RoomFurniture" ("RoomId","Name","Quantity","Status","CreatedAt","UpdatedAt")
            VALUES ({roomId}, 'Bad', 1, 'Lost', now(), now())
            """);
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [DockerFact]
    public async Task Migration_backfills_contract_room_from_bed()
    {
        await using var db = pg.NewContext();
        // Tao schema o migration truoc do, chen mot hop dong bang SQL tho, roi len migration moi.
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261214055741_M1_ContractNoOverlap");
        await db.Database.ExecuteSqlRawAsync("""
            SET session_replication_role = replica;
            INSERT INTO "Buildings" ("Id","Code","Name","IsActive","CreatedAt","UpdatedAt") VALUES (9001,'BF9001','B',true,now(),now());
            INSERT INTO "Rooms" ("Id","BuildingId","RoomNumber","Floor","Capacity","MonthlyRentPerBed","IsActive","CreatedAt","UpdatedAt") VALUES (9001,9001,'9001',1,2,1,true,now(),now());
            INSERT INTO "Beds" ("Id","RoomId","BedCode","Status","CreatedAt","UpdatedAt") VALUES (9001,9001,'B1','Available',now(),now());
            -- D-103: phong 9002 (Capacity 5): 2 giuong tot + 1 Maintenance; phong 9003 (Capacity 3): khong giuong; phong 9004 (Capacity 1): 2 Maintenance.
            INSERT INTO "Rooms" ("Id","BuildingId","RoomNumber","Floor","Capacity","MonthlyRentPerBed","IsActive","CreatedAt","UpdatedAt") VALUES
                (9002,9001,'9002',1,5,1,true,now(),now()), (9003,9001,'9003',1,3,1,true,now(),now()), (9004,9001,'9004',1,1,1,true,now(),now());
            INSERT INTO "Beds" ("Id","RoomId","BedCode","Status","CreatedAt","UpdatedAt") VALUES
                (9002,9002,'A','Available',now(),now()), (9003,9002,'B','Available',now(),now()), (9004,9002,'C','Maintenance',now(),now()),
                (9005,9004,'A','Maintenance',now(),now()), (9006,9004,'B','Maintenance',now(),now());
            INSERT INTO "Contracts" ("Id","ResidentId","BedId","StartDate","EndDate","MonthlyRent","Status","CreatedAt","UpdatedAt")
                VALUES (9001,1,9001,'2026-01-01','2026-06-30',1,'Active',now(),now());
            SET session_replication_role = DEFAULT;
            """);

        await migrator.MigrateAsync();

        var roomId = await db.Database.SqlQueryRaw<int>("""SELECT "RoomId" AS "Value" FROM "Contracts" WHERE "Id" = 9001""")
            .SingleAsync();
        roomId.Should().Be(9001);

        // D-103: dong Bed theo giuong cu, Maintenance -> Broken, roi bu Available cho du Capacity.
        var beds = (await db.Database.SqlQueryRaw<string>("""
            SELECT "RoomId" || ':' || "Status" || '=' || "Quantity" AS "Value" FROM "RoomFurniture"
            WHERE "RoomId" BETWEEN 9001 AND 9004 AND "Name" = 'Bed' ORDER BY "RoomId", "Status"
            """).ToListAsync());
        beds.Should().Equal(
            "9001:Available=2",                       // 1 giuong + bu 1 cho du Capacity 2
            "9002:Available=4", "9002:Broken=1",      // 2 tot + bu 2; 1 Maintenance
            "9003:Available=3",                       // khong giuong: bu het
            "9004:Broken=2");                         // 2 Maintenance, tong 2 >= Capacity 1: khong can bu
    }
}
