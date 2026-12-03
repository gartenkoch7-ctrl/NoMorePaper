namespace NoMorePaper.Application.Supply.Readings;

/// <summary>How far the proposal from a meter photo is.</summary>
public enum PhotoProposalStatus
{
    /// <summary>The OCR has not finished with the photo yet.</summary>
    Pending,

    /// <summary>A candidate value was found; the person has to check it.</summary>
    Found,

    /// <summary>The OCR found no number that could be the meter value.</summary>
    NotFound,

    /// <summary>The photo or the contract does not exist or is not visible.</summary>
    Unknown,
}
