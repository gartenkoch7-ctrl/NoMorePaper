using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Readings;

public sealed class ReadingStatusRuleTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_meter = Guid.CreateVersion7();

    [Fact]
    public void AConfirmedValue_IsChecked()
    {
        var manual = Make(1, 100m, ReadingSource.Manual);

        Assert.Equal(ReadingStatus.Checked, ReadingStatusRule.Of(manual, [manual, Make(2, 50m, ReadingSource.Manual)], out var day));
        Assert.Null(day);
    }

    [Fact]
    public void ABillValue_IsToCheck_UntilConfirmed()
    {
        var invoice = Make(5, 100m, ReadingSource.Invoice, Guid.CreateVersion7());

        Assert.Equal(ReadingStatus.ToCheck, ReadingStatusRule.Of(invoice, [invoice, Make(1, 50m, ReadingSource.Manual)], out _));
        invoice.Confirm();
        Assert.Equal(ReadingStatus.Checked, ReadingStatusRule.Of(invoice, [invoice], out _));
    }

    [Fact]
    public void AValueThatAnotherDayContradicts_ShowsTheContradiction()
    {
        var invoice = Make(5, 12790m, ReadingSource.Invoice, Guid.CreateVersion7());
        var later = Make(9, 12874m, ReadingSource.Photo);
        var earlier = Make(1, 12800m, ReadingSource.Manual);

        Assert.Equal(ReadingStatus.Contradiction, ReadingStatusRule.Of(invoice, [earlier, invoice, later], out var day));
        Assert.Equal(earlier.Day, day);
    }

    private static Reading Make(int dayOfMonth, decimal value, ReadingSource source, Guid? document = null) =>
        Reading.Record(s_meter, new DateOnly(2026, 11, dayOfMonth), value, source, document, s_at);
}
