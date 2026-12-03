namespace NoMorePaper.Application.Contracts;

/// <summary>What putting a document on a contract came to (<see cref="IContractStore.LinkDocumentAsync"/>).</summary>
public enum DocumentLinkResult
{
    /// <summary>The document is on the contract now.</summary>
    Linked,

    /// <summary>It was on this contract already (or proposed for it, and is confirmed now).</summary>
    AlreadyLinked,

    /// <summary>No such document, or the viewer may not see it.</summary>
    DocumentNotFound,

    /// <summary>It belongs to another contract; a document belongs to at most one.</summary>
    LinkedElsewhere,
}
