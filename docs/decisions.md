# Decisions

Where the implementation departs from the SRS, or settles a question the SRS left open.
Each entry says what was decided, why, and where the code lives. The SRS is a living document;
the code is the source of truth for what actually runs.

## Adopted

### SQL Server instead of PostgreSQL
The SRS proposed PostgreSQL; the solution is EF Core on SQL Server (`Database/`). The model is
provider-neutral enough that this is a deployment choice, not an architecture one.

### Row scoping by relationship, never by role name
`Application/Database/Extensions/DataScopeExtensions.cs`, `SectionAccessExtensions.cs`.
A user reaches the sections they staff, are enrolled in, or lead. Unknown roles fail closed.
Write handlers that touch a scoped aggregate check the same thing (`CanTeachSectionAsync`,
`CanAccessOfferingAsync`, `WhereAccessible`).

### One attendance row per student per course week
`Mark.cs`, `SaveSessionAttendance.cs`. Guest attendance and home-section attendance cannot
coexist in the same week, and cancelled sessions do not occupy the week. Guest weeks count in
rates and are attributed to the student's home section (`AttendanceQueries.cs`).

### Attendance sign-off
`ActualSectionSession.AttendanceClosedAt/By/EditReason`, `CloseSessionAttendance.cs`,
`ReopenSessionAttendance.cs`. Added beyond the SRS: a signed sheet is frozen until reopened with
a written reason, and a sheet with an unmarked enrolled student cannot be signed off.

### Notification channels
In-system delivery is implemented (outbox + SignalR). Email rides the same intent: the
notification handler stages a mail for each recipient who opted in
(`UserNotificationSettings.SendViaEmail`, off by default and off for everyone in a seeded or
imported account), `EmailPushes` holds it until the batch commits, and only then does
`MailKitEmailService` send it. An address is the recipient's own `NotificationEmail`, falling
back to the login address only when that is a real mailbox - the roster import's
generated `code@sectionhub.local` login is a placeholder, and a mail sent there would be a
silent bounce. Every mail leaves in one wrapper (`NotificationEmailTemplate`): Arabic, right to
left, under the faculty's header. SMS has a toggle in `UserNotificationSettings` and nothing
delivers it.

### PDF service
`PdfService` is implemented and registered but no endpoint uses it. Either wire it to an export
or remove it with its package.

### Tests
Integration tests boot the real API against a throwaway SQL Server database per run
(`Tests/SectionHub.IntegrationTests`). Architecture tests read the compiled IL and pin the
module graph and table read/write matrix (`Tests/SectionHub.ArchitectureTests`).

## Removed from the SRS scope

### Academic calendar exceptions
Implemented, then removed (`Migrations/20261005120000_RemoveCalendarExceptions.cs`).
`SessionStatus` keeps the gap at value 4 so persisted values stay stable.

### Curriculum resource `TargetAudience`
Replaced by `IsPublic` (`Migrations/20261010000000_ReplaceTargetAudienceWithIsPublic.cs`).

### Curriculum assignments
Not implemented; resources and weeks are.

## Open

- Reopen/sign-off approval level (TA or lead) is not restricted beyond the permission.
- Warning thresholds are the SRS proposal (15% warning), pending academic approval
  (`Application/Common/Attendance/AttendancePolicy.cs`).
- JWT lifetime is long (30 days by default) and a password change does not revoke issued
  tokens; a token version or security stamp would fix it.
- Cookie is `SameSite=None; Partitioned` in production; if the SPA is served from the same
  origin, `Lax` would be tighter (and removes the need for CSRF tokens).
