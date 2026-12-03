using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Classification;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Tests.Accounts;
using NoMorePaper.Infrastructure.Tests.Classification;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The change use cases and the settings against Postgres: what is saved, and who may still change it.</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineChangeStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AConfirmation_IsSaved_AndAnAddedDeadlineIsReadBack_UnlessItWasRecognizedAlready()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_change");
        var admin = await database.AddAdminAsync();
        var document = await Seed.DocumentAsync(database.Db(), admin.Id, isPrivate: false);
        var recognized = Deadline.Recognize(document.Id, DeadlineKind.Payment, new DateOnly(2026, 12, 15), null, "Rechnung", null, s_now);
        var automatic = Deadline.Recognize(document.Id, DeadlineKind.Objection, new DateOnly(2026, 12, 20), null, "Widerspruch", null, s_now);
        var seeding = database.Db();
        seeding.Deadlines.AddRange(recognized, automatic);
        await seeding.SaveChangesAsync(Ct);

        Assert.Equal(ChangeOutcome.Changed, await Change(database, admin.Id).ConfirmAsync(recognized.Id, Ct));
        var added = await Add(database, admin.Id).AddAsync(document.Id, new DeadlineEdit(DeadlineKind.Other, new DateOnly(2027, 1, 1), null, "Neujahr"), Ct);
        var known = await Add(database, admin.Id).AddAsync(document.Id, new DeadlineEdit(DeadlineKind.Objection, new DateOnly(2026, 12, 20), null, "Widerspruch"), Ct);

        Assert.Equal((ChangeOutcome.Changed, (Guid?)automatic.Id, "Widerspruch"), (known.Outcome, known.Deadline?.Deadline.Id, known.Deadline?.Deadline.What));
        var stored = await new EfDeadlineStore(database.Db()).ForDocumentAsync(document.Id, admin.Id, Ct);
        Assert.Equal(3, stored?.Count);
        Assert.False(stored!.Single(view => view.Deadline.Id == automatic.Id).Deadline.IsAutomatic);
        Assert.False(stored!.Single(view => view.Deadline.Id == recognized.Id).Deadline.IsAutomatic);
        Assert.Equal((ChangeOutcome.Changed, added.Deadline?.Deadline.Id), (added.Outcome, stored!.Single(view => view.Deadline.Source == DeadlineSource.Manual).Deadline.Id));
        Assert.True(added.Deadline?.CanEdit);
    }

    [Fact]
    public async Task AnEditor_LosesTheRightToChange_WhenTheDocumentTurnsPrivate()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_editor_lost");
        var admin = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(admin.Id, "bob");
        var document = await Seed.DocumentAsync(database.Db(), admin.Id, isPrivate: false);
        var setting = database.Db();
        (await setting.Documents.FindAsync([document.Id], Ct))!.SetEditors(admin.Id, [bob.Id]);
        var deadline = Deadline.Recognize(document.Id, DeadlineKind.Payment, new DateOnly(2026, 12, 15), null, null, null, s_now);
        setting.Deadlines.Add(deadline);
        await setting.SaveChangesAsync(Ct);

        Assert.Equal(ChangeOutcome.Changed, await Change(database, bob.Id).MarkDoneAsync(deadline.Id, Ct));
        var turning = database.Db();
        (await turning.Documents.FindAsync([document.Id], Ct))!.MakePrivate(admin.Id);
        await turning.SaveChangesAsync(Ct);

        Assert.Equal(ChangeOutcome.NotFound, await Change(database, bob.Id).ReopenAsync(deadline.Id, Ct));
        Assert.Equal(ChangeOutcome.NotFound, (await Add(database, bob.Id).AddAsync(document.Id, new DeadlineEdit(DeadlineKind.Other, new DateOnly(2027, 1, 1), null, null), Ct)).Outcome);
        Assert.Equal(DeadlineState.Done, (await database.Db().Deadlines.FindAsync([deadline.Id], Ct))!.State);
    }

    [Fact]
    public async Task Settings_AreStoredPerAccount_OnlyWhereTheyDifferFromTheFactory_AndCanBeReset()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_settings");
        var admin = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(admin.Id, "bob");
        var custom = new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Never, 0);

        Assert.Empty(await new EfDeadlineStore(database.Db()).GetSettingsAsync(admin.Id, Ct));
        await new EfDeadlineStore(database.Db()).SetSettingsAsync(admin.Id, With(custom), Ct);
        var changed = new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, 90);
        await new EfDeadlineStore(database.Db()).SetSettingsAsync(admin.Id, With(changed, new DeadlineKindSetting(DeadlineKind.Other, DeadlineAdoption.Never, 5)), Ct);

        Assert.Equal([changed, new DeadlineKindSetting(DeadlineKind.Other, DeadlineAdoption.Never, 5)], await new EfDeadlineStore(database.Db()).GetSettingsAsync(admin.Id, Ct));
        Assert.Empty(await new EfDeadlineStore(database.Db()).GetSettingsAsync(bob.Id, Ct));
        await new EfDeadlineStore(database.Db()).SetSettingsAsync(admin.Id, DeadlineDefaults.Complete([]), Ct);
        Assert.Empty(await new EfDeadlineStore(database.Db()).GetSettingsAsync(admin.Id, Ct));
    }

    [Fact]
    public async Task SettingsSavedAtOnce_RunOneAfterTheOther_AndAMissingAccountKeepsNone()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_settings_race");
        var admin = await database.AddAdminAsync();
        var settings = With(new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Never, 0));

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => new EfDeadlineStore(database.Db()).SetSettingsAsync(admin.Id, settings, Ct)));
        var missing = Guid.CreateVersion7();
        Assert.False(await new EfDeadlineStore(database.Db()).SetSettingsAsync(missing, settings, Ct));

        Assert.Single(await new EfDeadlineStore(database.Db()).GetSettingsAsync(admin.Id, Ct));
        Assert.Empty(await new EfDeadlineStore(database.Db()).GetSettingsAsync(missing, Ct));
    }

    private static IReadOnlyList<DeadlineKindSetting> With(params DeadlineKindSetting[] own) => DeadlineDefaults.Complete(own);

    // One scope per use case call, like one request: the stores share its context and so its change.
    private static ChangeDeadline Change(AccountDatabase database, Guid account)
    {
        var db = database.Db();
        return new ChangeDeadline(
            new EfDeadlineStore(db), new EfDocumentFieldsStore(db), new FakeCurrentAccount(account), TimeProvider.System, NullLogger<ChangeDeadline>.Instance);
    }

    private static AddDeadline Add(AccountDatabase database, Guid account)
    {
        var db = database.Db();
        return new AddDeadline(
            new EfDeadlineStore(db), new EfDocumentFieldsStore(db), new FakeCurrentAccount(account), TimeProvider.System, NullLogger<AddDeadline>.Instance);
    }
}
