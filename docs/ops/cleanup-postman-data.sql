-- =====================================================================
-- cleanup-postman-data.sql  (M1 - Housing & Access)
--
-- MUC DICH
--   Xoa dung du lieu test do collection postman/Dorm_Housing_M1.postman_collection.json
--   tao ra tren DB that (Azure) de demo khong con thay du lieu Postman.
--   Schema ap dung: Beds + Contracts.BedId (nhanh main, hop dong theo giuong).
--
-- CHI CHAY SAU KHI DA BACKUP (pg_dump), xem docs/ops/README.md.
--
-- CACH CHAY (can psql; script dung \set nen khong chay duoc trong GUI khong phai psql)
--   psql "host=... dbname=... user=... sslmode=require" -f docs/ops/cleanup-postman-data.sql
--   Lan dau: de nguyen cuoi file la ROLLBACK -> chi in so dong se bi anh huong, khong doi gi.
--   Doc ket qua, neu dung thi doi dong cuoi "ROLLBACK;" thanh "COMMIT;" va chay lai.
--
-- QUY UOC NHAN DIEN (chi dung cac dieu kien nay, khong xoa theo dieu kien rong hon)
--   Buildings : Code LIKE 'PM-%'        (Postman: PM-<run>)
--   Rooms/Beds: thuoc cac Building tren
--   Residents : StudentCode ~ '^PM[0-9]+[A-Z]$'  VA  user co NormalizedEmail LIKE 'PM-%@DORM.TEST'
--   Users     : user cua cac Resident tren (AspNetUsers + UserRoles/Claims/Logins/Tokens)
--   Contracts : hop dong cua cac Bed hoac cac Resident tren
--   AuditLogs : (EntityName, EntityId) = cac dong tren, hoac UserId = user Postman
--
-- AN TOAN
--   * Mot transaction duy nhat; bang tam ON COMMIT DROP.
--   * Neu bang khac (Invoices, Payments, UtilityReadings, MaintenanceRequests,
--     Assignments, RequestStatusHistories ...) tro vao dong test, script DUNG LAI
--     (RAISE EXCEPTION) va khong doi gi; FK (ON DELETE RESTRICT) la lop bao ve thu hai.
--   * Hop dong "lai" (chi mot ben la du lieu Postman) cung lam script dung lai.
--   * Chay lan 2 an toan (khong con dong nao khop -> xoa 0 dong).
-- =====================================================================

\set ON_ERROR_STOP on

BEGIN;

-- ---------- 1. Chon dong du lieu Postman vao bang tam ----------
CREATE TEMP TABLE pm_buildings ON COMMIT DROP AS
SELECT "Id" FROM "Buildings" WHERE "Code" LIKE 'PM-%';

CREATE TEMP TABLE pm_rooms ON COMMIT DROP AS
SELECT "Id" FROM "Rooms" WHERE "BuildingId" IN (SELECT "Id" FROM pm_buildings);

CREATE TEMP TABLE pm_beds ON COMMIT DROP AS
SELECT "Id" FROM "Beds" WHERE "RoomId" IN (SELECT "Id" FROM pm_rooms);

CREATE TEMP TABLE pm_residents ON COMMIT DROP AS
SELECT r."Id", r."UserId"
FROM "Residents" r
JOIN "AspNetUsers" u ON u."Id" = r."UserId"
WHERE r."StudentCode" ~ '^PM[0-9]+[A-Z]$'
  AND u."NormalizedEmail" LIKE 'PM-%@DORM.TEST';

CREATE TEMP TABLE pm_users ON COMMIT DROP AS
SELECT DISTINCT "UserId" AS "Id" FROM pm_residents;

CREATE TEMP TABLE pm_contracts ON COMMIT DROP AS
SELECT "Id" FROM "Contracts"
WHERE "BedId" IN (SELECT "Id" FROM pm_beds)
   OR "ResidentId" IN (SELECT "Id" FROM pm_residents);

-- EntityId la varchar(64) = khoa chinh dang chuoi (AuditSaveChangesInterceptor)
CREATE TEMP TABLE pm_audit ON COMMIT DROP AS
SELECT a."Id" FROM "AuditLogs" a
WHERE (a."EntityName" = 'Building' AND a."EntityId" IN (SELECT "Id"::text FROM pm_buildings))
   OR (a."EntityName" = 'Room'     AND a."EntityId" IN (SELECT "Id"::text FROM pm_rooms))
   OR (a."EntityName" = 'Bed'      AND a."EntityId" IN (SELECT "Id"::text FROM pm_beds))
   OR (a."EntityName" = 'Resident' AND a."EntityId" IN (SELECT "Id"::text FROM pm_residents))
   OR (a."EntityName" = 'Contract' AND a."EntityId" IN (SELECT "Id"::text FROM pm_contracts))
   OR (a."EntityName" = 'AppUser'  AND a."EntityId" IN (SELECT "Id"::text FROM pm_users))
   OR a."UserId" IN (SELECT "Id" FROM pm_users);

-- ---------- 2. So dong se bi anh huong (TRUOC khi xoa) ----------
SELECT 'AuditLogs' AS "bang", count(*) AS "se_xoa" FROM pm_audit
UNION ALL SELECT 'Contracts',  count(*) FROM pm_contracts
UNION ALL SELECT 'Beds',       count(*) FROM pm_beds
UNION ALL SELECT 'Rooms',      count(*) FROM pm_rooms
UNION ALL SELECT 'Buildings',  count(*) FROM pm_buildings
UNION ALL SELECT 'Residents',  count(*) FROM pm_residents
UNION ALL SELECT 'AspNetUserRoles',  count(*) FROM "AspNetUserRoles"  WHERE "UserId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'AspNetUserClaims', count(*) FROM "AspNetUserClaims" WHERE "UserId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'AspNetUserLogins', count(*) FROM "AspNetUserLogins" WHERE "UserId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'AspNetUserTokens', count(*) FROM "AspNetUserTokens" WHERE "UserId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'AspNetUsers', count(*) FROM pm_users;

-- Thong tin them: user co email Postman nhung KHONG khop Resident Postman -> script KHONG xoa
SELECT u."Id", u."Email" AS "user_email_postman_khong_xoa"
FROM "AspNetUsers" u
WHERE u."NormalizedEmail" LIKE 'PM-%@DORM.TEST'
  AND u."Id" NOT IN (SELECT "Id" FROM pm_users);

-- ---------- 3. Pre-check: bang khac co tro vao dong test khong? ----------
-- Moi dong co so > 0 la mot tham chieu ngoai; neu co, script dung o DO block ben duoi.
CREATE TEMP TABLE pm_refs ON COMMIT DROP AS
SELECT 'Invoices.ContractId' AS "tham_chieu", count(*) AS "so_dong" FROM "Invoices" WHERE "ContractId" IN (SELECT "Id" FROM pm_contracts)
UNION ALL SELECT 'Invoices.ResidentId', count(*) FROM "Invoices" WHERE "ResidentId" IN (SELECT "Id" FROM pm_residents)
UNION ALL SELECT 'Invoices.RoomId', count(*) FROM "Invoices" WHERE "RoomId" IN (SELECT "Id" FROM pm_rooms)
UNION ALL SELECT 'UtilityReadings.RoomId', count(*) FROM "UtilityReadings" WHERE "RoomId" IN (SELECT "Id" FROM pm_rooms)
UNION ALL SELECT 'UtilityReadings.ReaderId', count(*) FROM "UtilityReadings" WHERE "ReaderId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'Payments.RecordedBy', count(*) FROM "Payments" WHERE "RecordedBy" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'MaintenanceRequests.RoomId', count(*) FROM "MaintenanceRequests" WHERE "RoomId" IN (SELECT "Id" FROM pm_rooms)
UNION ALL SELECT 'MaintenanceRequests.ResidentId', count(*) FROM "MaintenanceRequests" WHERE "ResidentId" IN (SELECT "Id" FROM pm_residents)
UNION ALL SELECT 'MaintenanceRequests.CreatedBy', count(*) FROM "MaintenanceRequests" WHERE "CreatedBy" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'Assignments.StaffId', count(*) FROM "Assignments" WHERE "StaffId" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'Assignments.AssignedBy', count(*) FROM "Assignments" WHERE "AssignedBy" IN (SELECT "Id" FROM pm_users)
UNION ALL SELECT 'RequestStatusHistories.ChangedBy', count(*) FROM "RequestStatusHistories" WHERE "ChangedBy" IN (SELECT "Id" FROM pm_users)
-- cu dan KHONG phai Postman duoc duyet boi user Postman
UNION ALL SELECT 'Residents.ReviewedBy (cu dan khac)', count(*) FROM "Residents"
          WHERE "ReviewedBy" IN (SELECT "Id" FROM pm_users) AND "Id" NOT IN (SELECT "Id" FROM pm_residents)
-- hop dong lai: chi mot ben (giuong HOAC cu dan) la du lieu Postman
UNION ALL SELECT 'Contracts lai (giuong/cu dan khong cung la Postman)', count(*) FROM "Contracts"
          WHERE ("BedId" IN (SELECT "Id" FROM pm_beds)) <> ("ResidentId" IN (SELECT "Id" FROM pm_residents));

SELECT * FROM pm_refs ORDER BY "so_dong" DESC, "tham_chieu";

DO $$
DECLARE n bigint;
BEGIN
  SELECT coalesce(sum("so_dong"), 0) INTO n FROM pm_refs;
  IF n > 0 THEN
    RAISE EXCEPTION 'DUNG: % tham chieu tu du lieu khac vao dong test (xem bang tren). Khong xoa gi.', n;
  END IF;
END $$;

-- ---------- 4. Xoa theo thu tu an toan FK (so dong thuc te in sau moi lenh) ----------
DELETE FROM "AuditLogs" WHERE "Id" IN (SELECT "Id" FROM pm_audit);
DELETE FROM "Contracts" WHERE "Id" IN (SELECT "Id" FROM pm_contracts);
DELETE FROM "Beds"      WHERE "Id" IN (SELECT "Id" FROM pm_beds);
DELETE FROM "Rooms"     WHERE "Id" IN (SELECT "Id" FROM pm_rooms);
DELETE FROM "Buildings" WHERE "Id" IN (SELECT "Id" FROM pm_buildings);
DELETE FROM "Residents" WHERE "Id" IN (SELECT "Id" FROM pm_residents);
DELETE FROM "AspNetUserRoles"  WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserClaims" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserLogins" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUserTokens" WHERE "UserId" IN (SELECT "Id" FROM pm_users);
DELETE FROM "AspNetUsers"      WHERE "Id" IN (SELECT "Id" FROM pm_users);

-- ---------- 5. Kiem tra con sot (phai la 0 het) ----------
SELECT 'Buildings Postman con lai' AS "kiem_tra", count(*) AS "so_dong" FROM "Buildings" WHERE "Id" IN (SELECT "Id" FROM pm_buildings)
UNION ALL SELECT 'Residents Postman con lai', count(*) FROM "Residents" WHERE "Id" IN (SELECT "Id" FROM pm_residents)
UNION ALL SELECT 'Users Postman con lai', count(*) FROM "AspNetUsers" WHERE "Id" IN (SELECT "Id" FROM pm_users);

-- MAC DINH: ROLLBACK (chi bao cao). Doi thanh COMMIT de xoa that.
ROLLBACK;
-- COMMIT;
