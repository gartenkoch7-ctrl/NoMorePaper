using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Deadlines;
using Xunit;
using static NoMorePaper.Web.Client.Tests.Deadlines.DeadlineSamples;

namespace NoMorePaper.Web.Client.Tests.Deadlines;

public sealed class DeadlineDuplicatesTests
{
    private static readonly DateOnly Day = Today.AddDays(5);

    private static DeadlineFormValues Entered(string? what = null, TimeOnly? time = null, DeadlineKindDto kind = DeadlineKindDto.Payment, int days = 5) =>
        new(kind, Today.AddDays(days), time, what);

    [Fact]
    public void SameKindDayTimeAndDescription_IsIdentical_NotSimilar()
    {
        DeadlineDto[] items = [Deadline(Day, automatic: true, what: "Rechnung")];

        Assert.NotNull(DeadlineDuplicates.Identical(items, Entered("  rechnung ")));
        Assert.Null(DeadlineDuplicates.Similar(items, Entered("  rechnung ")));
    }

    [Fact]
    public void NoDescriptionOnBothSides_IsIdentical_BlankCountsAsNone()
    {
        DeadlineDto[] items = [Deadline(Day, automatic: true)];

        Assert.NotNull(DeadlineDuplicates.Identical(items, Entered("   ")));
    }

    [Theory]
    [InlineData("Mahnung", null)]
    [InlineData(null, "Rechnung")]
    public void OtherDescription_IsSimilar_NotIdentical(string? entered, string? recognized)
    {
        DeadlineDto[] items = [Deadline(Day, automatic: true, what: recognized)];

        Assert.NotNull(DeadlineDuplicates.Similar(items, Entered(entered)));
        Assert.Null(DeadlineDuplicates.Identical(items, Entered(entered)));
    }

    [Fact]
    public void OtherTime_IsSimilar()
    {
        DeadlineDto[] items = [Deadline(Day, DeadlineKindDto.Appointment, automatic: true, time: new TimeOnly(9, 0))];

        Assert.NotNull(DeadlineDuplicates.Similar(items, Entered(kind: DeadlineKindDto.Appointment, time: new TimeOnly(10, 0))));
    }

    [Fact]
    public void OtherKind_OtherDay_ConfirmedDoneOrDismissed_AreIgnored()
    {
        DeadlineDto[] items =
        [
            Deadline(Day, DeadlineKindDto.Expiry, automatic: true),
            Deadline(Day.AddDays(1), automatic: true),
            Deadline(Day, automatic: false),
            Deadline(Day, automatic: true, state: DeadlineStateDto.Done),
            Deadline(Day, automatic: true, state: DeadlineStateDto.Dismissed),
        ];

        Assert.Null(DeadlineDuplicates.Similar(items, Entered("Mahnung")));
        Assert.Null(DeadlineDuplicates.Identical(items, Entered()));
    }
}
