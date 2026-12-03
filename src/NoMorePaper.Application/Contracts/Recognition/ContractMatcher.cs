using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Contracts;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Finds the contract a utility document belongs to (M6, ADR-0029): the one it hangs on already; else, among the
/// contracts of its commodity, the one with its contract number, its meter number or its provider; else a new
/// contract is suggested ("neuer Vertrag"). Several equally good contracts are no match: guessing would put prices on
/// the wrong contract. Pure logic.
/// </summary>
public static class ContractMatcher
{
    /// <param name="reading">The checked reading (<see cref="ContractChecks"/>).</param>
    /// <param name="context">The contracts the document may be matched to.</param>
    public static ContractMatch Match(ContractReading reading, ContractContext context)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(context);

        // Somebody (or an earlier run) put it on a contract: it stays there.
        if (context.LinkedContractId is { } linked)
        {
            var contract = context.Candidates.FirstOrDefault(candidate => candidate.Id == linked);
            return contract is null ? ContractMatch.None : new ContractMatch(contract, IsNew: false, "linked");
        }

        // Taken off a contract or its suggestion thrown away: asking again every run would bring the same suggestion back.
        if (context.LinkBlocked)
        {
            return new ContractMatch(null, IsNew: false, "blocked");
        }

        if (!reading.IsUtilityDocument)
        {
            return ContractMatch.None;
        }

        var sameCommodity = context.Candidates.Where(candidate => candidate.Commodity == reading.Commodity).ToList();
        if (ByNumber(sameCommodity, reading.ContractNumber, candidate => candidate.ContractNumber) is { } byContract)
        {
            return Found(byContract, "contract-number");
        }

        if (ByNumber(sameCommodity, reading.MeterNumber, candidate => candidate.MeterNumber) is { } byMeter)
        {
            return Found(byMeter, "meter-number");
        }

        if (reading.Provider is not { } provider)
        {
            return ContractMatch.None;
        }

        // Same provider, unless both numbers are known and differ: then it is another contract of that provider.
        var number = reading.ContractNumber is null ? null : ContractChecks.CompactNumber(reading.ContractNumber);
        var byProvider = sameCommodity
            .Where(candidate => SameProvider(candidate.Provider, provider)
                && (number is null || candidate.ContractNumber is null || ContractChecks.CompactNumber(candidate.ContractNumber) == number))
            .ToList();
        return byProvider.Count == 0 ? new ContractMatch(null, IsNew: true, "new") : Found(byProvider, "provider");
    }

    /// <summary>Whether two provider names mean the same: every longer word of one stands in the other.</summary>
    public static bool SameProvider(string one, string other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);
        return new NormalizedText(one).Mentions(other, 4) || new NormalizedText(other).Mentions(one, 4);
    }

    private static List<ContractCandidate>? ByNumber(List<ContractCandidate> candidates, string? number, Func<ContractCandidate, string?> numberOf)
    {
        if (number is null)
        {
            return null;
        }

        var key = ContractChecks.CompactNumber(number);
        var found = candidates.Where(candidate => numberOf(candidate) is { } own && ContractChecks.CompactNumber(own) == key).ToList();
        return found.Count == 0 ? null : found;
    }

    // One contract, or one running among several: an active one before a suggestion before an ended one.
    private static ContractMatch Found(List<ContractCandidate> found, string by)
    {
        var best = found.GroupBy(candidate => Rank(candidate.State)).OrderBy(group => group.Key).First().ToList();
        return best.Count == 1 ? new ContractMatch(best[0], IsNew: false, by) : new ContractMatch(null, IsNew: false, "ambiguous");
    }

    private static int Rank(ContractState state) => state switch
    {
        ContractState.Active => 0,
        ContractState.Suggested => 1,
        _ => 2,
    };
}
