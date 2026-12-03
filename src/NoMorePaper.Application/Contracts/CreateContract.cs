using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// An account adds a contract by hand: it belongs to the account, counts at once and starts with its meter (ADR-0029:
/// one meter per contract). A value the domain refuses is <see cref="ChangeOutcome.Invalid"/>.
/// </summary>
public sealed class CreateContract(IContractStore contracts, ICurrentAccount current, TimeProvider time, ILogger<CreateContract> logger)
{
    private const string Action = "create-contract";

    public async Task<CreatedContract> CreateAsync(ContractEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, Action);
            return new CreatedContract(ChangeOutcome.AccountGone, null);
        }

        var now = time.GetUtcNow();
        UtilityContract contract;
        Meter meter;
        try
        {
            contract = edit.CreateFor(current.Id, now);
            meter = Meter.Create(contract.Id, contract.Commodity, ContractEdit.MeterUnit(contract.Commodity), null, null, now);
        }
        catch (ArgumentException)
        {
            logger.ContractChangeRefused(current.Id, ChangeOutcome.Invalid, Action, Guid.Empty);
            return new CreatedContract(ChangeOutcome.Invalid, null);
        }

        await contracts.AddAsync(contract, meter, cancellationToken).ConfigureAwait(false);
        await contracts.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractCreated(contract.Id, current.Id, contract.Commodity);
        return new CreatedContract(ChangeOutcome.Changed, contract.Id);
    }
}
