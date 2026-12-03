using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply;

public sealed class ReadingTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(1));
    private static readonly Guid s_meter = Guid.CreateVersion7();
    private static readonly Guid s_bill = Guid.CreateVersion7();
    private static readonly DateOnly s_day = new(2026, 12, 31);

    [Fact]
    public void Record_FromABill_CountsAtOnce_ButNeedsReview()
    {
        var reading = Reading.Record(s_meter, s_day, 12345.678m, ReadingSource.Invoice, s_bill, s_at);

        Assert.Equal((s_meter, s_day, 12345.678m, ReadingSource.Invoice, true, (Guid?)s_bill), (reading.MeterId, reading.Day, reading.Value, reading.Source, reading.NeedsReview, reading.DocumentId));
        Assert.Equal((TimeSpan.Zero, 7), (reading.RecordedAt.Offset, reading.Id.Version));
    }

    [Theory]
    [InlineData(ReadingSource.Manual)]
    [InlineData(ReadingSource.HomeAssistant)]
    public void Record_ByHandOrFromHomeAssistant_NeedsNoReview_AndHasNoDocument(ReadingSource source)
    {
        var reading = Reading.Record(s_meter, s_day, 0m, source, null, s_at);

        Assert.Equal((false, (Guid?)null), (reading.NeedsReview, reading.DocumentId));
        Assert.Throws<ArgumentException>(() => Reading.Record(s_meter, s_day, 1m, source, s_bill, s_at));
    }

    [Fact]
    public void Record_FromAPhoto_MayKeepItsDocument()
    {
        Assert.Null(Reading.Record(s_meter, s_day, 1m, ReadingSource.Photo, null, s_at).DocumentId);
        Assert.Equal(s_bill, Reading.Record(s_meter, s_day, 1m, ReadingSource.Photo, s_bill, s_at).DocumentId);
        Assert.Throws<ArgumentException>(() => Reading.Record(s_meter, s_day, 1m, ReadingSource.Photo, Guid.Empty, s_at));
    }

    [Theory]
    [InlineData("-0.001")]
    [InlineData("1.0001")]
    [InlineData("1000000000")]
    public void Record_RejectsValuesOutOfRange(string value) =>
        Assert.Throws<ArgumentException>(() => Reading.Record(
            s_meter, s_day, decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), ReadingSource.Manual, null, s_at));

    [Fact]
    public void Record_RejectsAMissingMeter_ABillWithoutDocument_AndUnknownSources()
    {
        Assert.Throws<ArgumentException>(() => Reading.Record(Guid.Empty, s_day, 1m, ReadingSource.Manual, null, s_at));
        Assert.Throws<ArgumentException>(() => Reading.Record(s_meter, s_day, 1m, ReadingSource.Invoice, null, s_at));
        Assert.Throws<ArgumentException>(() => Reading.Record(s_meter, s_day, 1m, ReadingSource.Invoice, Guid.Empty, s_at));
        Assert.ThrowsAny<ArgumentException>(() => Reading.Record(s_meter, s_day, 1m, (ReadingSource)99, null, s_at));
        _ = Reading.Record(s_meter, s_day, Reading.MaxValue, ReadingSource.Manual, null, s_at);
    }

    [Fact]
    public void Replace_TakesASameOrStrongerSource_AndAskForReviewOnlyForABill()
    {
        var reading = Reading.Record(s_meter, s_day, 100m, ReadingSource.HomeAssistant, null, s_at);

        reading.Replace(101m, ReadingSource.HomeAssistant, null, false, s_at.AddHours(5));
        Assert.Equal((101m, false, s_at.AddHours(5)), (reading.Value, reading.NeedsReview, reading.RecordedAt));

        reading.Replace(102m, ReadingSource.Invoice, s_bill, false, s_at);
        Assert.Equal((102m, ReadingSource.Invoice, true, (Guid?)s_bill), (reading.Value, reading.Source, reading.NeedsReview, reading.DocumentId));

        reading.Replace(103m, ReadingSource.Manual, null, false, s_at);
        Assert.Equal((103m, ReadingSource.Manual, false, (Guid?)null), (reading.Value, reading.Source, reading.NeedsReview, reading.DocumentId));

        reading.Replace(150m, ReadingSource.Manual, null, conflict: true, s_at);
        Assert.True(reading.NeedsReview);
    }

    [Fact]
    public void Replace_RefusesAWeakerSource()
    {
        var reading = Reading.Record(s_meter, s_day, 100m, ReadingSource.Invoice, s_bill, s_at);

        Assert.Throws<InvalidOperationException>(() => reading.Replace(1m, ReadingSource.Photo, null, false, s_at));
        Assert.Throws<InvalidOperationException>(() => reading.Replace(1m, ReadingSource.HomeAssistant, null, false, s_at));
        Assert.Throws<ArgumentException>(() => reading.Replace(-1m, ReadingSource.Manual, null, false, s_at));
        Assert.Equal(100m, reading.Value);
    }

    [Fact]
    public void ConfirmAndMarkForReview_SwitchTheMark()
    {
        var reading = Reading.Record(s_meter, s_day, 100m, ReadingSource.Invoice, s_bill, s_at);

        reading.Confirm();
        Assert.False(reading.NeedsReview);
        reading.MarkForReview();
        Assert.True(reading.NeedsReview);
    }

    [Theory]
    [InlineData(ReadingSource.Manual, ReadingSource.Invoice, true)]
    [InlineData(ReadingSource.Invoice, ReadingSource.Photo, true)]
    [InlineData(ReadingSource.Photo, ReadingSource.HomeAssistant, true)]
    [InlineData(ReadingSource.HomeAssistant, ReadingSource.HomeAssistant, true)]
    [InlineData(ReadingSource.HomeAssistant, ReadingSource.Photo, false)]
    [InlineData(ReadingSource.Photo, ReadingSource.Invoice, false)]
    [InlineData(ReadingSource.Invoice, ReadingSource.Manual, false)]
    public void Priority_IsManual_Invoice_Photo_HomeAssistant(ReadingSource incoming, ReadingSource existing, bool replaces) =>
        Assert.Equal(replaces, ReadingPriority.Replaces(incoming, existing));
}
