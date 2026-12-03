using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts;

/// <summary>Creating and changing a contract: who may, which steps fit which state, what each does.</summary>
public sealed class ChangeContractTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeContractStore _store = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<ChangeContract> _log = new();
    private readonly ChangeContract _change;

    public ChangeContractTests() => _change = new ChangeContract(_store, new ContractGuard(_store, _current, new RecordingLogger<ContractGuard>()), _current, new FixedClock(s_now), _log);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ContractEdit Edit(string provider = "Stadtwerke", Commodity commodity = Commodity.Electricity, ContractTerm? term = null) =>
        new(commodity, provider, null, false, term, null, null, null);

    [Fact]
    public async Task Create_AddsAnActiveContract_WithItsMeter()
    {
        var create = new CreateContract(_store, _current, new FixedClock(s_now), new RecordingLogger<CreateContract>());

        var created = await create.CreateAsync(Edit(commodity: Commodity.Gas), Ct);

        Assert.Equal(ChangeOutcome.Changed, created.Outcome);
        var contract = Assert.Single(_store.Contracts);
        Assert.Equal((created.ContractId, ContractState.Active, _current.Id, 1), (contract.Id, contract.State, contract.OwnerId, _store.Saves));
    }

    [Fact]
    public async Task Create_RejectsAnInvalidValue_AndAGoneAccount()
    {
        var create = new CreateContract(_store, _current, new FixedClock(s_now), new RecordingLogger<CreateContract>());

        Assert.Equal(ChangeOutcome.Invalid, (await create.CreateAsync(Edit(provider: " "), Ct)).Outcome);
        _current.Exists = false;
        Assert.Equal(ChangeOutcome.AccountGone, (await create.CreateAsync(Edit(), Ct)).Outcome);
        Assert.Empty(_store.Contracts);
    }

    [Fact]
    public async Task Edit_ChangesTheValues_ButNeverTheCommodity()
    {
        var contract = Own(isPrivate: false);

        Assert.Equal(ChangeOutcome.Changed, await _change.EditAsync(contract.Id, Edit("Neue Stadtwerke"), Ct));
        Assert.Equal("Neue Stadtwerke", contract.Provider);
        Assert.Equal(ChangeOutcome.Invalid, await _change.EditAsync(contract.Id, Edit(commodity: Commodity.Gas), Ct));
        Assert.Equal(ChangeOutcome.Invalid, await _change.EditAsync(contract.Id, Edit(" "), Ct));
        Assert.Equal([6102, 6107, 6107], _log.EventIds);
    }

    [Fact]
    public async Task AnotherAccount_SeesASharedContract_ButMayNotChangeIt_AndNeverFindsAPrivateOne()
    {
        var shared = Own(isPrivate: false);
        var secret = Own(isPrivate: true);
        _current.Id = Guid.CreateVersion7();

        Assert.Equal(ChangeOutcome.Forbidden, await _change.EditAsync(shared.Id, Edit(), Ct));
        Assert.Equal(ChangeOutcome.Forbidden, await _change.EndAsync(shared.Id, new DateOnly(2026, 12, 31), Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _change.EditAsync(secret.Id, Edit(), Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _change.DiscardAsync(secret.Id, Ct));
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task Confirm_ActivatesASuggestion_GivesItAMeter_AndKeepsItsDocuments()
    {
        var suggestion = _store.Add(UtilityContract.Suggest(_current.Id, false, Commodity.Water, "Wasserwerk", null, s_now));
        _store.HasMeter = false;

        Assert.Equal(ChangeOutcome.Changed, await _change.ConfirmAsync(suggestion.Id, Ct));

        Assert.Equal((ContractState.Active, true, true), (suggestion.State, _store.MeterAdded, _store.ConfirmedLinks));
        Assert.Equal(ChangeOutcome.Conflict, await _change.ConfirmAsync(suggestion.Id, Ct));
    }

    [Fact]
    public async Task End_NeedsAnActiveContract_AndADayNotBeforeItsStart()
    {
        var contract = Own(isPrivate: false, term: new ContractTerm(new DateOnly(2026, 6, 1), 12, 12));

        Assert.Equal(ChangeOutcome.Invalid, await _change.EndAsync(contract.Id, new DateOnly(2026, 5, 31), Ct));
        Assert.Equal(ChangeOutcome.Changed, await _change.EndAsync(contract.Id, new DateOnly(2026, 12, 31), Ct));
        Assert.Equal((ContractState.Ended, (DateOnly?)new DateOnly(2026, 12, 31)), (contract.State, contract.EndedOn));
        Assert.Equal(ChangeOutcome.Conflict, await _change.EndAsync(contract.Id, new DateOnly(2027, 1, 31), Ct));
    }

    [Fact]
    public async Task Discard_RemovesOnlyASuggestion()
    {
        var suggestion = _store.Add(UtilityContract.Suggest(_current.Id, false, Commodity.Gas, "Gas AG", null, s_now));
        var active = Own(isPrivate: false);

        Assert.Equal(ChangeOutcome.Conflict, await _change.DiscardAsync(active.Id, Ct));
        Assert.Equal(ChangeOutcome.Changed, await _change.DiscardAsync(suggestion.Id, Ct));
        Assert.Equal([active], _store.Contracts);
    }

    [Fact]
    public async Task Documents_AreLinked_Refused_AndUnlinked()
    {
        var contract = Own(isPrivate: false);
        var documents = new ChangeContractDocuments(
            _store, new ContractGuard(_store, _current, new RecordingLogger<ContractGuard>()), _current, new FixedClock(s_now), new RecordingLogger<ChangeContractDocuments>());
        var document = Guid.CreateVersion7();
        var taken = Guid.CreateVersion7();
        var gone = Guid.CreateVersion7();
        _store.LinkResults[taken] = DocumentLinkResult.LinkedElsewhere;
        _store.LinkResults[gone] = DocumentLinkResult.DocumentNotFound;

        Assert.Equal(ChangeOutcome.Changed, await documents.LinkAsync(contract.Id, document, Ct));
        Assert.Equal(ChangeOutcome.Conflict, await documents.LinkAsync(contract.Id, taken, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await documents.LinkAsync(contract.Id, gone, Ct));
        Assert.Equal(ChangeOutcome.Changed, await documents.UnlinkAsync(contract.Id, document, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await documents.UnlinkAsync(contract.Id, document, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await documents.LinkAsync(Guid.CreateVersion7(), document, Ct));
    }

    private UtilityContract Own(bool isPrivate, ContractTerm? term = null)
    {
        var contract = UtilityContract.Create(_current.Id, isPrivate, Commodity.Electricity, "Stadtwerke", null, s_now);
        contract.SetTerm(term, null, s_now);
        return _store.Add(contract);
    }
}
