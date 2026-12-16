# docs/ops

## Cleaning Postman data

`cleanup-postman-data.sql` removes only the rows created by `postman/Dorm_Housing_M1.postman_collection.json`
(Building `Code` `PM-<run>` with its rooms/beds, Residents `PM<run><letter>` with login `pm-<run>-<letter>@dorm.test`,
their contracts and audit logs). Every other row is left alone. It needs `psql` (it uses `\set ON_ERROR_STOP`).

1. **Backup first** (never skip this on Azure):
   `pg_dump "host=<server>.postgres.database.azure.com port=5432 dbname=<db> user=<user> sslmode=require" -Fc -f dorm-before-cleanup.dump`
   (enter the password when asked; do not put it in the command line or commit it).
2. **Dry run** (file ends with `ROLLBACK;`, nothing changes):
   `psql "host=... dbname=... user=... sslmode=require" -f docs/ops/cleanup-postman-data.sql`
   Local DB example: `docker exec -i dorm-db psql -U dorm -d dorm < docs/ops/cleanup-postman-data.sql`
3. **Read the output**: the first table is the number of rows per table that will be deleted. Check the pre-check
   table: every reference count must be 0. If it is not, the script aborts with `DUNG: ...` and changes nothing.
4. **Delete for real**: in the file, comment out `ROLLBACK;`, uncomment `-- COMMIT;`, run the same command again.
   The `DELETE n` lines are the real counts; the last table must be all 0.
5. Running it again is safe (0 rows match).

Look-alikes that do not match the full convention (building `PM1`, resident without the `pm-...@dorm.test` login,
a lone `pm-...@dorm.test` user) are kept on purpose; the dry run lists such users.
