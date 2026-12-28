# Integration tests

The suite boots the real API in-process against a real SQL Server database.

## Local run (default)

Leave `SECTIONHUB_TEST_CONNECTION` unset. Each run creates
`SectionHub_IntegrationTests_<guid>` on the local SQL Server (`Server=.`), applies the
migrations and the demo seed, and drops the database when the run ends.

    dotnet test Tests/SectionHub.IntegrationTests

## Run against a hosted test database

Set `SECTIONHUB_TEST_CONNECTION` to the full connection string of a **test** database. The run
uses it as it is, never drops it, and never touches the website's own database.

    SECTIONHUB_TEST_CONNECTION='Server=...;Database=...;User Id=...;Password=...;Encrypt=False;MultipleActiveResultSets=True' \
      dotnet test Tests/SectionHub.IntegrationTests

Rules for that database:

- It is a test database, never the one the live site uses.
- The run only ever applies forward migrations to it; nothing here drops or restores it.
- It stays in place between runs, so the suite is runnable again without setting anything up.
