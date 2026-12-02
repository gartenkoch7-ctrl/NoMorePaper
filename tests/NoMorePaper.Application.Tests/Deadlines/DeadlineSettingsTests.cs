using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Classification;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

/// <summary>The per-kind settings of an account: complete with factory values, and only complete lists are accepted.</summary>
public sealed class DeadlineSettingsTests
{
    private readonly FakeDeadlineStore _deadlines = new(new FakeDocumentFieldsStore());
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<ChangeDeadlineSettings> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutOwnSettings_EveryKindHasItsFactorySetting()
    {
        var settings = await new GetDeadlineSettings(_deadlines, _current).GetAsync(Ct);

        Assert.Equal(Enum.GetValues<DeadlineKind>(), settings.Select(setting => setting.Kind));
        Assert.All(settings, setting => Assert.Equal(DeadlineDefaults.For(setting.Kind), setting));
    }

    [Fact]
    public async Task AChange_IsStoredPerAccount_AndOnlyWhatDiffersFromTheFactory()
    {
        var wanted = DeadlineDefaults.Complete([])
            .Select(setting => setting.Kind == DeadlineKind.Payment ? new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Never, 10) : setting)
            .ToList();

        Assert.Equal(ChangeOutcome.Changed, await Change().ChangeAsync(wanted, Ct));

        var stored = Assert.Single(_deadlines.Settings[_current.Id]);
        Assert.Equal(new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Never, 10), stored);
        Assert.Equal(stored, (await new GetDeadlineSettings(_deadlines, _current).GetAsync(Ct))[(int)DeadlineKind.Payment]);
        Assert.Equal([5837], _log.EventIds);
    }

    [Fact]
    public async Task AListThatMissesOrDoublesAKind_IsInvalid()
    {
        var missing = DeadlineDefaults.Complete([]).Skip(1).ToList();
        var doubled = DeadlineDefaults.Complete([]).Append(DeadlineDefaults.For(DeadlineKind.Payment)).ToList();

        Assert.Equal(ChangeOutcome.Invalid, await Change().ChangeAsync(missing, Ct));
        Assert.Equal(ChangeOutcome.Invalid, await Change().ChangeAsync(doubled, Ct));
        Assert.Equal(ChangeOutcome.Invalid, await Change().ChangeAsync([], Ct));
        Assert.Empty(_deadlines.Settings);
    }

    [Fact]
    public async Task ARemovedAccount_IsToldItsSessionIsOver()
    {
        _current.Exists = false;

        Assert.Equal(ChangeOutcome.AccountGone, await Change().ChangeAsync(DeadlineDefaults.Complete([]), Ct));
    }

    [Fact]
    public async Task AnAccountRemovedWhileSaving_IsToldItsSessionIsOver_AndNothingCountsAsSaved()
    {
        _deadlines.AccountRemovedWhileSaving = true;

        Assert.Equal(ChangeOutcome.AccountGone, await Change().ChangeAsync(DeadlineDefaults.Complete([]), Ct));
        Assert.DoesNotContain(5837, _log.EventIds);
    }

    [Fact]
    public void ALeadTimeOutsideZeroToNinety_IsRefusedByTheSettingItself()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, 91));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, -1));
    }

    private ChangeDeadlineSettings Change() => new(_deadlines, _current, _log);
}
