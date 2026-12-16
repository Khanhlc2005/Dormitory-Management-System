-- cleanup-postman-data.sql
-- Xoa du lieu test do Postman collection `Dorm_Housing_M1` de lai (schema sau D-98: hop dong gan Room, khong con Beds).
--
-- CHI chay tren DB local (Docker) hoac DB test. TUYET DOI KHONG chay tren Azure hay DB that.
-- Cach chay (psql, ket noi toi DB local):  psql -h localhost -U <user> -d <db> -f docs/ops/cleanup-postman-data.sql
--
-- Mac dinh script ket thuc bang ROLLBACK: chi in so dong se bi xoa, khong doi gi.
-- Muon xoa that: xem lai so dong in ra, roi doi dong `ROLLBACK;` cuoi file thanh `COMMIT;`.
--
-- Chi dung dung nhung gi Postman tao ra, nhan dien bang quy uoc dat ten:
--   * Building co Code bat dau bang 'PM-'                (va moi Room cua no, cung RoomFurniture)
--   * Contract thuoc cac Room do, bat dau trong nam 2000
--   * Resident co StudentCode dang 'PM<so><chu hoa>' (vi du PM12345A) VA user dang nhap co email 'pm-%@dorm.test'
--   * AuditLog cua cac thuc the tren, va cua cac user test do
-- Neu co Invoice/UtilityReading/MaintenanceRequest tro toi cac Room/Contract/Resident test thi khoa ngoai
-- (RESTRICT) lam script bao loi va transaction bi huy: khong xoa gi ca. Khi do hay dung lai va xem du lieu.

BEGIN;

CREATE TEMP TABLE pm_buildings ON COMMIT DROP AS
  SELECT "Id" FROM "Buildings" WHERE "Code" LIKE 'PM-%';

CREATE TEMP TABLE pm_rooms ON COMMIT DROP AS
  SELECT "Id" FROM "Rooms" WHERE "BuildingId" IN (SELECT "Id" FROM pm_buildings);

CREATE TEMP TABLE pm_residents ON COMMIT DROP AS
  SELECT r."Id", r."UserId" FROM "Residents" r
  JOIN "AspNetUsers" u ON u."Id" = r."UserId"
  WHERE r."StudentCode" ~ '^PM[0-9]+[A-Z]$' AND u."NormalizedEmail" LIKE 'PM-%@DORM.TEST';

CREATE TEMP TABLE pm_users ON COMMIT DROP AS
  SELECT "Id" FROM "AspNetUsers"
  WHERE "Id" IN (SELECT "UserId" FROM pm_residents);

CREATE TEMP TABLE pm_contracts ON COMMIT DROP AS
  SELECT "Id" FROM "Contracts"
  WHERE ("RoomId" IN (SELECT "Id" FROM pm_rooms) AND "StartDate" >= DATE '2000-01-01' AND "StartDate" < DATE '2001-01-01')
     OR "ResidentId" IN (SELECT "Id" FROM pm_residents);

CREATE TEMP TABLE pm_furniture ON COMMIT DROP AS
  SELECT "Id" FROM "RoomFurniture" WHERE "RoomId" IN (SELECT "Id" FROM pm_rooms);

-- Truoc khi xoa: bao nhieu dong se bi anh huong.
SELECT 'Buildings' AS "table", count(*) AS rows FROM pm_buildings
UNION ALL SELECT 'Rooms', count(*) FROM pm_rooms
UNION ALL SELECT 'RoomFurniture', count(*) FROM pm_furniture
UNION ALL SELECT 'Contracts', count(*) FROM pm_contracts
UNION ALL SELECT 'Residents', count(*) FROM pm_residents
UNION ALL SELECT 'AspNetUsers', count(*) FROM pm_users;

-- Nhat ky: dong cua thuc the test, va moi dong do user test thuc hien (UserId tro toi AspNetUsers, RESTRICT).
DELETE FROM "AuditLogs"
WHERE "UserId" IN (SELECT "Id" FROM pm_users)
   OR ("EntityName" = 'Building'      AND "EntityId" IN (SELECT "Id"::text FROM pm_buildings))
   OR ("EntityName" = 'Room'          AND "EntityId" IN (SELECT "Id"::text FROM pm_rooms))
   OR ("EntityName" = 'RoomFurniture' AND "EntityId" IN (SELECT "Id"::text FROM pm_furniture))
   OR ("EntityName" = 'Contract'      AND "EntityId" IN (SELECT "Id"::text FROM pm_contracts))
   OR ("EntityName" = 'Resident'      AND "EntityId" IN (SELECT "Id"::text FROM pm_residents))
   OR ("EntityName" = 'AppUser'       AND "EntityId" IN (SELECT "Id"::text FROM pm_users));

DELETE FROM "Contracts"     WHERE "Id" IN (SELECT "Id" FROM pm_contracts);
DELETE FROM "RoomFurniture" WHERE "Id" IN (SELECT "Id" FROM pm_furniture);
DELETE FROM "Rooms"         WHERE "Id" IN (SELECT "Id" FROM pm_rooms);
DELETE FROM "Buildings"     WHERE "Id" IN (SELECT "Id" FROM pm_buildings);
DELETE FROM "Residents"     WHERE "Id" IN (SELECT "Id" FROM pm_residents);
DELETE FROM "AspNetUserRoles"  WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserClaims" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserLogins" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserTokens" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUsers"      WHERE "Id" IN (SELECT "Id" FROM pm_users);

-- Mac dinh KHONG ghi gi. De xoa that, doi dong duoi thanh COMMIT;
ROLLBACK;
-- COMMIT;
