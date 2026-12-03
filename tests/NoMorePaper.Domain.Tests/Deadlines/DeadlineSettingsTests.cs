using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Domain.Tests.Deadlines;

/// <summary>Factory settings (ADR-0028, F1), an account's own settings, and the titles in calendar and reminders (F9).</summary>
public sealed class DeadlineSettingsTests
{
    [Theory]
    [InlineData(DeadlineKind.Payment, 3)]
    [InlineData(DeadlineKind.Cancellation, 14)]
    [InlineData(DeadlineKind.Appointment, 1)]
    [InlineData(DeadlineKind.Expiry, 30)]
    [InlineData(DeadlineKind.Objection, 7)]
    [InlineData(DeadlineKind.Submission, 7)]
    [InlineData(DeadlineKind.Other, 3)]
    public void Defaults_AfterConfirmation_WithTheLeadTimeOfTheKind(DeadlineKind kind, int leadDays) =>
        Assert.Equal(new DeadlineKindSetting(kind, DeadlineAdoption.AfterConfirmation, leadDays), DeadlineDefaults.For(kind));

    [Fact]
    public void Complete_HasEveryKindOnce_OwnSettingsWin_TheLaterOneOfAKind()
    {
        var own = new DeadlineKindSetting(DeadlineKind.Expiry, DeadlineAdoption.Never, 0);

        var settings = DeadlineDefaults.Complete(
        [
            new DeadlineKindSetting(DeadlineKind.Expiry, DeadlineAdoption.Automatic, 60),
            own,
        ]);

        Assert.Equal(Enum.GetValues<DeadlineKind>(), settings.Select(setting => setting.Kind));
        Assert.Equal(own, settings.Single(setting => setting.Kind == DeadlineKind.Expiry));
        Assert.Equal(DeadlineDefaults.For(DeadlineKind.Payment), settings.Single(setting => setting.Kind == DeadlineKind.Payment));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public void Setting_RejectsLeadTimesOutOfRange(int leadDays) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, leadDays));

    [Fact]
    public void Setting_RejectsUnknownValues_AndAcceptsTheLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineKindSetting((DeadlineKind)42, DeadlineAdoption.Automatic, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineKindSetting(DeadlineKind.Payment, (DeadlineAdoption)42, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => DeadlineDefaults.For((DeadlineKind)42));
        Assert.Equal(DeadlineKindSetting.MaxLeadDays, new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Never, 90).LeadDays);
    }

    [Theory]
    [InlineData(DeadlineKind.Cancellation, "Kfz-Versicherung", "Kündigung: Kfz-Versicherung")]
    [InlineData(DeadlineKind.Payment, "  Stadtwerke ", "Zahlung: Stadtwerke")]
    [InlineData(DeadlineKind.Appointment, null, "Termin")]
    [InlineData(DeadlineKind.Expiry, "   ", "Ablauf")]
    [InlineData(DeadlineKind.Objection, "Finanzamt", "Widerspruch: Finanzamt")]
    [InlineData(DeadlineKind.Submission, "Krankenkasse", "Einreichen: Krankenkasse")]
    [InlineData(DeadlineKind.Other, "Verein", "Sonstige: Verein")]
    public void Title_IsKindAndCorrespondent(DeadlineKind kind, string? correspondent, string expected) =>
        Assert.Equal(expected, DeadlineTitle.For(kind, correspondent));

    [Fact]
    public void Title_HasANameForEveryKind() =>
        Assert.All(Enum.GetValues<DeadlineKind>(), kind => Assert.False(string.IsNullOrWhiteSpace(DeadlineTitle.KindName(kind))));
}
