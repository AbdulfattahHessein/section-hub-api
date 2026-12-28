# Integration tests

The suite boots the real API in-process (real pipeline, real handlers) against a **real SQL
Server database**. It is server-only on purpose: the app's model and queries use SQL Server
features that SQLite cannot carry, and changing production code to make the tests convenient
is the wrong trade.

A red run in an environment without a reachable SQL Server means nothing about the code. Do not
read it as a regression, and do not treat "the suite passes here" as verification for a feature:
verification is the live site plus the targeted checks for that feature.

## What a run needs

1. A reachable SQL Server (any host: local instance, a container, a hosted server).
2. The full connection string in `SECTIONHUB_TEST_CONNECTION`.
3. The database in that string must be a **test** database.

    SECTIONHUB_TEST_CONNECTION='Server=...;Database=...;User Id=...;Password=...;Encrypt=False;MultipleActiveResultSets=True' \
      dotnet test Tests/SectionHub.IntegrationTests

Leave the variable unset and the run tries the local SQL Server (`Server=.`) on a throwaway
database it creates and drops itself.

## Rules for the database a run points at

- It is a test database. **Never** the database the live site uses.
- The run only ever applies forward migrations to it. Nothing here drops, restores or rewrites
  the schema of an existing database.
- The database stays in place between runs, so the suite is runnable again without setting
  anything up.
- The seeded demo accounts are the ones the tests sign in with; a database that has been
  hand-edited can fail tests for reasons that have nothing to do with the code.

## Why not SQLite

Tried, and it does not reach the first test. The schema build and the seed hit, in order:
`nvarchar(max)` declared as a column type, `NEWSEQUENTIALID()` as the default for every entity
id, `DateTimeOffset` in `ORDER BY`, filtered indexes declared with SQL Server syntax, and raw
`ALTER TABLE ... NOCHECK CONSTRAINT` in the demo reset. Making the model provider-agnostic is a
project of its own; it is not test plumbing.
