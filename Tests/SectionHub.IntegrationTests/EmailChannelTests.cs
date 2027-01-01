using Application.Common.Students;
using System.Net;
using System.Net.Http.Json;
using Domain.Modules.Notifications;
using Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// Email is a second reaction to a committed notification: staged in the same unit of work,
/// sent only after the batch is durable, and only to a recipient who opted in.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class EmailChannelTests(SectionHubFactory factory)
{
    [Fact]
    public async Task An_opted_in_recipient_gets_the_notification_email_after_the_commit()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);

        var address = await factory.DbAsync(async db =>
        {
            var settings = await db.UserNotificationSettings.SingleOrDefaultAsync(x =>
                x.UserId == scenario.EnrolledStudentId
            );
            if (settings is null)
            {
                settings = UserNotificationSettings.CreateDefault(scenario.EnrolledStudentId);
                db.UserNotificationSettings.Add(settings);
            }
            settings.Update(
                notifySession: true,
                notifyAttendance: true,
                notifyCurriculum: true,
                notifyGrades: true,
                sendInSystem: true,
                sendViaEmail: true,
                sendViaSms: false
            );
            await db.SaveChangesAsync();

            return await db
                .Users.Where(u => u.Id == scenario.EnrolledStudentId)
                .Select(u => u.Email)
                .SingleAsync();
        });

        var admin = await factory.LoginAsync();
        var reason = $"email channel {Guid.NewGuid():N}";
        var bonus = await admin.PostAsJsonAsync(
            "/api/gradebook/bonus",
            new
            {
                studentId = scenario.EnrolledStudentId,
                courseOfferingId = scenario.OfferingId,
                sessionId = (Guid?)null,
                points = 1,
                reason,
            }
        );
        Assert.Equal(HttpStatusCode.OK, bonus.StatusCode);

        // Pump deterministically instead of waiting on the background worker. If the worker
        // got there first the email is equally sent, so the assertion holds either way.
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync();

        Assert.Contains(
            factory.Emails.Sent,
            email => email.To == address && email.Body.Contains(reason)
        );
    }

    [Fact]
    public async Task A_recipient_who_did_not_opt_in_gets_no_email()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);

        var address = await factory.DbAsync(async db =>
        {
            // Tests share the database, so the opt-in another test may have left is cleared:
            // this test asserts the default (no row = no email), not the test order.
            var settings = await db.UserNotificationSettings.SingleOrDefaultAsync(x =>
                x.UserId == scenario.EnrolledStudentId
            );
            if (settings is not null)
            {
                db.UserNotificationSettings.Remove(settings);
                await db.SaveChangesAsync();
            }

            return await db
                .Users.Where(u => u.Id == scenario.EnrolledStudentId)
                .Select(u => u.Email)
                .SingleAsync();
        });

        var admin = await factory.LoginAsync();
        var reason = $"no opt-in {Guid.NewGuid():N}";
        var bonus = await admin.PostAsJsonAsync(
            "/api/gradebook/bonus",
            new
            {
                studentId = scenario.EnrolledStudentId,
                courseOfferingId = scenario.OfferingId,
                sessionId = (Guid?)null,
                points = 1,
                reason,
            }
        );
        Assert.Equal(HttpStatusCode.OK, bonus.StatusCode);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync();

        Assert.DoesNotContain(
            factory.Emails.Sent,
            email => email.To == address && email.Body.Contains(reason)
        );
    }

    [Fact]
    public async Task A_placeholder_login_is_never_emailed_even_when_the_recipient_opted_in()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);

        var address = await factory.DbAsync(async db =>
        {
            // The imported login is code@sectionhub.local - a placeholder no mailbox answers.
            // Opting in must not turn it into a bounce, so no address is named and none is used.
            var settings = await db.UserNotificationSettings.SingleOrDefaultAsync(x =>
                x.UserId == scenario.EnrolledStudentId
            );
            if (settings is null)
            {
                settings = UserNotificationSettings.CreateDefault(scenario.EnrolledStudentId);
                db.UserNotificationSettings.Add(settings);
            }
            settings.Update(
                notifySession: true,
                notifyAttendance: true,
                notifyCurriculum: true,
                notifyGrades: true,
                sendInSystem: true,
                sendViaEmail: true,
                sendViaSms: false
            );
            settings.SetNotificationEmail(null);
            await db.SaveChangesAsync();

            return await db
                .Users.Where(u => u.Id == scenario.EnrolledStudentId)
                .Select(u => u.Email)
                .SingleAsync();
        });

        Assert.EndsWith("@" + StudentRoster.EmailDomain, address, StringComparison.OrdinalIgnoreCase);

        var admin = await factory.LoginAsync();
        var reason = $"placeholder login {Guid.NewGuid():N}";
        var bonus = await admin.PostAsJsonAsync(
            "/api/gradebook/bonus",
            new
            {
                studentId = scenario.EnrolledStudentId,
                courseOfferingId = scenario.OfferingId,
                sessionId = (Guid?)null,
                points = 1,
                reason,
            }
        );
        Assert.Equal(HttpStatusCode.OK, bonus.StatusCode);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync();

        Assert.DoesNotContain(factory.Emails.Sent, email => email.To == address);
    }
}
