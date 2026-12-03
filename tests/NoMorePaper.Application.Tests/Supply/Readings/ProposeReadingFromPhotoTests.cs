using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>The proposal from the OCR text of an invented meter photo; never a stored value.</summary>
public sealed class ProposeReadingFromPhotoTests
{
    private readonly FakeReadingStore _store = new();
    private readonly FakeDocumentTextReader _documents = new();
    private readonly Guid _photo = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WhileTheOcrRuns_ItIsPending()
    {
        _documents.Texts[_photo] = null;

        Assert.Equal(PhotoProposalStatus.Pending, (await Propose()).Status);
    }

    [Fact]
    public async Task TheDisplayValue_ContinuingTheLastOne_IsProposed()
    {
        _store.Readings.Add(Reading.Record(_store.Meter.Id, new DateOnly(2026, 11, 1), 12800m, ReadingSource.Manual, null, DateTimeOffset.UtcNow));
        _documents.Texts[_photo] = "1ISK0047118293\n012874 kWh";

        var proposal = await Propose();

        Assert.Equal(new PhotoProposal(PhotoProposalStatus.Found, 12874m), proposal);
        Assert.Single(_store.Readings);
    }

    [Fact]
    public async Task WithoutANumber_NothingIsFound()
    {
        _documents.Texts[_photo] = "unscharf";

        Assert.Equal(PhotoProposalStatus.NotFound, (await Propose()).Status);
    }

    [Fact]
    public async Task AnUnknownPhotoOrContract_IsUnknown()
    {
        Assert.Equal(PhotoProposalStatus.Unknown, (await Propose()).Status);
        _documents.Texts[_photo] = "012874";
        var other = await new ProposeReadingFromPhoto(
            _store, _documents, new FakeCurrentAccount(), new RecordingLogger<ProposeReadingFromPhoto>()).ProposeAsync(Guid.CreateVersion7(), _photo, Ct);
        Assert.Equal(PhotoProposalStatus.Unknown, other.Status);
    }

    private Task<PhotoProposal> Propose() =>
        new ProposeReadingFromPhoto(_store, _documents, new FakeCurrentAccount { Id = _store.Owner }, new RecordingLogger<ProposeReadingFromPhoto>())
            .ProposeAsync(_store.Contract.Id, _photo, Ct);
}
