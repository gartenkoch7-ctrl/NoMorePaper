using NoMorePaper.Application.Processing;
using Xunit;

namespace NoMorePaper.Application.Tests.Processing;

/// <summary>
/// The stages are stored by name in <c>processing_jobs.stage</c> (at most 16 characters): names never change, new
/// stages are added at the end. M6 adds <see cref="JobStage.Contracts"/> behind <see cref="JobStage.Deadlines"/>.
/// </summary>
public sealed class JobStageTests
{
    private const int StoredLength = 16;

    [Fact]
    public void TheStages_KeepTheirNames_AndContractsComesLast() =>
        Assert.Equal(
            ["Ocr", "Recognition", "Edit", "Separation", "Deadlines", "Contracts"],
            Enum.GetNames<JobStage>());

    [Fact]
    public void Contracts_FollowsDeadlines() =>
        Assert.Equal((int)JobStage.Deadlines + 1, (int)JobStage.Contracts);

    [Fact]
    public void EveryName_FitsTheColumn() =>
        Assert.All(Enum.GetNames<JobStage>(), name => Assert.InRange(name.Length, 1, StoredLength));
}
