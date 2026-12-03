using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>The result of <see cref="ContractFormValues.Check"/>: the request, or the first field that is wrong or missing.</summary>
public sealed record ContractFormCheck(ContractSaveDto? Save, string? Field)
{
    public static ContractFormCheck Right(ContractSaveDto save) => new(save, null);

    public static ContractFormCheck Wrong(string field) => new(null, field);
}
