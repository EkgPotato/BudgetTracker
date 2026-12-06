using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetPlanning;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Notifications;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace Finance.Tests;

public sealed class NotificationTests
{
    private static readonly CancellationToken Token = CancellationToken.None;
    private static readonly DateOnly Today = new(2026, 2, 28);
    private static readonly DateTimeOffset Morning = new(2026, 2, 28, 8, 0, 0, TimeSpan.Zero);
    private static readonly ReminderRule OnDueDate = new(0, false, true, false);

    [Fact]
    public async Task Settings_and_personal_reminders_belong_to_the_user()
    {
        await using var database = new FinanceDbContext(CreateOptions());
        database.Users.AddRange(User("owner"), User("editor"));
        await database.SaveChangesAsync(Token);
        var notifications = new NotificationsService(database, new FrozenTime(Morning), PushOptions());

        var defaults = await notifications.GetAsync("owner", Token);
        Assert.False(defaults.Settings.Email);
        Assert.False(defaults.Settings.Push);
        Assert.Equal(new TimeOnly(9, 0), defaults.Settings.SendTime);
        await notifications.SetSettingsAsync("owner", new(true, false, new TimeOnly(10, 0), "pl"), Token);
        var saved = await notifications.SavePersonalAsync("owner", null,
            new("  Car insurance  ", Today, [OnDueDate]), Token);
        Assert.Equal("Car insurance", saved.Name);
        Assert.Equal("owner@example.test", (await notifications.GetAsync("owner", Token)).EmailAddress);
        Assert.Empty((await notifications.GetAsync("editor", Token)).Reminders);
        var denied = await Assert.ThrowsAsync<ApiProblemException>(() => notifications.DeletePersonalAsync("editor", saved.Id, Token));
        Assert.Equal(404, denied.StatusCode);

        var schedule = new ReminderSchedule(database, PushOptions());
        Assert.Empty(await schedule.DueAsync(Today, Morning, Token));
        var target = Assert.Single(await schedule.DueAsync(Today, Morning.AddHours(1), Token));
        Assert.Equal("owner@example.test", target.Email);
        await notifications.DeletePersonalAsync("owner", saved.Id, Token);
        Assert.Empty(await schedule.DueAsync(Today, Morning.AddHours(1), Token, target));
    }

    [Fact]
    public async Task Bill_reminders_follow_calendar_months_and_stop_on_resolution_or_access_loss()
    {
        await using var database = new FinanceDbContext(CreateOptions(preferSql: true));
        var owner = User(Guid.NewGuid().ToString());
        var editor = User(Guid.NewGuid().ToString());
        database.Users.AddRange(owner, editor);
        var wallet = BudgetSpaceFixture.Create(owner.Id, "Household");
        var membership = new BudgetSpaceMember { BudgetSpace = wallet, UserId = editor.Id, Role = BudgetSpaceRole.Editor };
        wallet.Members.Add(membership);
        var account = new Account { BudgetSpace = wallet, Name = "Bank" };
        var category = new Category { BudgetSpace = wallet, Name = "Bills", AppliesTo = TransactionKind.Expense };
        database.Accounts.Add(account);
        database.Categories.Add(category);
        await database.SaveChangesAsync(Token);

        var time = new FrozenTime(Morning);
        var bills = new RecurringBillsService(database, new BudgetSpaceAccess(database), time);
        var dueOn = new DateOnly(2026, 3, 31);
        await bills.CreateAsync(owner.Id, wallet.Id, new("Internet", 50m, account.Id, category.Id,
            dueOn, BillFrequency.Monthly), Token);
        var bill = Assert.Single(database.RecurringBills.Where(item => item.BudgetSpaceId == wallet.Id));
        var push = PushOptions();
        var notifications = new NotificationsService(database, time, push);
        await notifications.SetSettingsAsync(owner.Id, new(true, true, new TimeOnly(9, 0), "pl"), Token);
        await notifications.SetSettingsAsync(editor.Id, new(true, true, new TimeOnly(9, 0), "en"), Token);
        var rules = new BillReminderRequest([new(0, true, true, false), new(31, false, true, false), new(3, false, false, true)]);
        await notifications.SetBillAsync(owner.Id, bill.Id, rules, Token);
        Assert.Empty(Assert.Single((await notifications.GetAsync(editor.Id, Token)).Bills).Rules);
        await notifications.SetBillAsync(editor.Id, bill.Id, rules, Token);
        var device = new NotificationDevice { UserId = owner.Id, Label = "Test device", EndpointHash = Guid.NewGuid().ToString(),
            Endpoint = "https://fcm.googleapis.com/fcm/send/testing", PublicKey = push.Value.PublicKey, Auth = "AAAAAAAAAAAAAAAAAAAAAA" };
        database.NotificationDevices.Add(device);
        await database.SaveChangesAsync(Token);

        var schedule = new ReminderSchedule(database, push);
        var targets = await schedule.DueAsync(Today, Morning, Token);
        Assert.Equal(2, targets.Count);
        Assert.All(targets, target => { Assert.Equal(dueOn, target.Source.DueOn); Assert.Null(target.Device); });

        database.BudgetSpaceMembers.Remove(membership);
        await database.SaveChangesAsync(Token);
        var ownerTarget = Assert.Single(await schedule.DueAsync(Today, Morning, Token));
        Assert.Equal(owner.Id, ownerTarget.Source.UserId);
        Assert.Empty((await notifications.GetAsync(editor.Id, Token)).Bills);

        time.Now = Morning.AddDays(28);
        var threeDaysBefore = dueOn.AddDays(-3);
        var pushTarget = Assert.Single(await schedule.DueAsync(threeDaysBefore, time.Now, Token));
        Assert.Equal(device.Id, pushTarget.Device!.Id);
        var due = Assert.Single((await bills.ListAsync(owner.Id, wallet.Id, Token)).Occurrences);
        await bills.ResolveAsync(owner.Id, wallet.Id, bill.Id, dueOn,
            new(BillOccurrenceStatus.Skipped, due.Version, null, null), Token);
        Assert.Empty(await schedule.DueAsync(threeDaysBefore, time.Now, Token, pushTarget));
    }

    [Theory]
    [InlineData(2, 2026, 4, 30)]
    [InlineData(12, 2027, 2, 28)]
    public async Task Bill_reminders_find_advance_dates_beyond_31_days(int lead, int year, int month, int day)
    {
        await using var database = new FinanceDbContext(CreateOptions());
        var owner = User("owner");
        database.Users.Add(owner);
        var wallet = BudgetSpaceFixture.Create(owner.Id, "Household");
        var account = new Account { BudgetSpace = wallet, Name = "Bank" };
        var category = new Category { BudgetSpace = wallet, Name = "Bills", AppliesTo = TransactionKind.Expense };
        database.Accounts.Add(account);
        database.Categories.Add(category);
        await database.SaveChangesAsync(Token);

        var time = new FrozenTime(Morning);
        var push = PushOptions();
        var bills = new RecurringBillsService(database, new BudgetSpaceAccess(database), time);
        var dueOn = new DateOnly(year, month, day);
        await bills.CreateAsync(owner.Id, wallet.Id, new("Insurance", 50m, account.Id, category.Id,
            dueOn, BillFrequency.Yearly), Token);
        var bill = Assert.Single(database.RecurringBills);
        var notifications = new NotificationsService(database, time, push);
        await notifications.SetSettingsAsync(owner.Id, new(true, false, new TimeOnly(9, 0), "pl"), Token);
        var rule = new ReminderRule(0, false, true, false, MonthsBefore: lead);
        var request = new BillReminderRequest([rule]);
        Assert.Empty(request.Validate(new ValidationContext(request)));
        await notifications.SetBillAsync(owner.Id, bill.Id, request, Token);
        Assert.Equal(rule, Assert.Single(Assert.Single((await notifications.GetAsync(owner.Id, Token)).Bills).Rules));

        var schedule = new ReminderSchedule(database, push);
        var target = Assert.Single(await schedule.DueAsync(Today, Morning, Token));
        Assert.Equal(dueOn, target.Source.DueOn);
        Assert.Equal("owner@example.test", target.Email);
    }

    [Fact]
    public void Equivalent_legacy_and_explicit_months_are_duplicate_rules()
    {
        var request = new BillReminderRequest([new(0, true, true, false), new(0, false, false, true, MonthsBefore: 1)]);
        Assert.Single(request.Validate(new ValidationContext(request)));
    }

    [Theory]
    [InlineData(2026, 3, 29, 0, 59, false)]
    [InlineData(2026, 3, 29, 1, 0, true)]
    [InlineData(2026, 10, 25, 0, 29, false)]
    [InlineData(2026, 10, 25, 0, 30, true)]
    public async Task Daylight_saving_gap_and_overlap_resolve_to_the_first_eligible_time(
        int year, int month, int day, int hour, int minute, bool expectDue)
    {
        var date = new DateOnly(year, month, day);
        var now = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
        await using var database = new FinanceDbContext(CreateOptions());
        database.Users.Add(User("owner"));
        await database.SaveChangesAsync(Token);
        var push = PushOptions();
        var notifications = new NotificationsService(database, new FrozenTime(now), push);
        await notifications.SetSettingsAsync("owner", new(true, false, new TimeOnly(2, 30), "pl"), Token);
        await notifications.SavePersonalAsync("owner", null, new("Personal", date, [OnDueDate]), Token);

        var targets = await new ReminderSchedule(database, push).DueAsync(date, now, Token);
        Assert.Equal(expectDue, targets.Count == 1);
    }

    [Fact]
    public async Task Only_one_worker_claims_a_delivery_and_restart_preserves_retry_and_completion()
    {
        var options = CreateOptions(preferSql: true);
        await using var first = new FinanceDbContext(options);
        await using var second = new FinanceDbContext(options);
        var firstQueue = new ReminderDeliveryQueue(first);
        var secondQueue = new ReminderDeliveryQueue(second);
        var id = Guid.NewGuid().ToString();
        var results = await Task.WhenAll(firstQueue.TryClaimAsync(id, Today, Morning, Token),
            secondQueue.TryClaimAsync(id, Today, Morning, Token));
        var delivery = Assert.Single(results, item => item is not null)!;
        var winner = results[0] is null ? secondQueue : firstQueue;
        await winner.CompleteAsync(delivery, DeliveryResult.Retry, Morning, Token);

        await using var restarted = new FinanceDbContext(options);
        var restartedQueue = new ReminderDeliveryQueue(restarted);
        Assert.Null(await restartedQueue.TryClaimAsync(id, Today, Morning, Token));
        Assert.Contains(id, await restartedQueue.UnavailableAsync(Today, Morning, Token));
        var retry = await restartedQueue.TryClaimAsync(id, Today, Morning.AddMinutes(1), Token);
        Assert.NotNull(retry);
        Assert.Equal(2, retry.Attempts);
        await restartedQueue.CompleteAsync(retry, DeliveryResult.Finished, Morning.AddMinutes(1), Token);
        Assert.Null(await restartedQueue.TryClaimAsync(id, Today, Morning.AddHours(7), Token));
    }

    [Fact]
    public async Task Push_uses_web_push_and_recognizes_expired_subscriptions()
    {
        var receiver = GenerateKeys();
        using var transport = new PushTransport();
        using var http = new HttpClient(transport);
        var sender = new NotificationPush(http, PushOptions());
        var device = new NotificationDevice
        {
            Endpoint = "https://fcm.googleapis.com/fcm/send/testing", PublicKey = receiver.PublicKey,
            Auth = "AAAAAAAAAAAAAAAAAAAAAA"
        };
        var deliveryId = new string('A', 64);
        Assert.Equal(PushResult.Expired, await sender.SendAsync(device, "pl", deliveryId, 60, Token));
        Assert.Equal(1, transport.Requests);
        device.Endpoint = "https://fcm.googleapis.com.example.test/private";
        Assert.Equal(PushResult.Expired, await sender.SendAsync(device, "pl", deliveryId, 60, Token));
        Assert.Equal(1, transport.Requests);
    }

    private static FinanceUser User(string id) => new() { Id = id, Email = id + "@example.test", EmailConfirmed = true };
    private static DbContextOptions<FinanceDbContext> CreateOptions(bool preferSql = false)
    {
        var builder = new DbContextOptionsBuilder<FinanceDbContext>();
        var sql = preferSql ? Environment.GetEnvironmentVariable("FINANCE_SHARING_TEST_SQL") : null;
        if (sql is null) return builder.UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        if (!new SqlConnectionStringBuilder(sql).InitialCatalog.StartsWith("Finance_Sharing_Verification", StringComparison.Ordinal))
            throw new InvalidOperationException("Use a dedicated Finance_Sharing_Verification database for SQL tests.");
        return builder.UseSqlServer(sql).Options;
    }

    private static IOptions<NotificationPushOptions> PushOptions()
    {
        var vapid = GenerateKeys();
        return Options.Create(new NotificationPushOptions
        {
            PublicKey = vapid.PublicKey, PrivateKey = vapid.PrivateKey, Subject = "mailto:ops@example.test"
        });
    }

    private static (string PublicKey, string PrivateKey) GenerateKeys()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(true);
        byte[] publicKey = [4, ..parameters.Q.X!, ..parameters.Q.Y!];
        return (WebEncoders.Base64UrlEncode(publicKey), WebEncoders.Base64UrlEncode(parameters.D!));
    }

    private sealed class FrozenTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class PushTransport : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Contains("60", request.Headers.GetValues("TTL"));
            Assert.NotNull(request.Content);
            Assert.Contains("aes128gcm", request.Content.Headers.ContentEncoding);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Gone) { Content = new StringContent("") });
        }
    }
}
