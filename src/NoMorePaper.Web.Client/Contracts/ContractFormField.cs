namespace NoMorePaper.Web.Client.Contracts;

/// <summary>The fields of the contract form that can be wrong; each is also the end of the field's element id and of its error text key.</summary>
public static class ContractFormField
{
    public const string Provider = "provider";

    public const string Number = "number";

    public const string Start = "start";

    public const string Initial = "initial";

    public const string Renewal = "renewal";

    public const string Notice = "notice";

    public const string Prepayment = "prepayment";

    public const string Target = "target";

    /// <summary>The resource key of the error text of a field, e.g. <c>CtErrorProvider</c>.</summary>
    public static string ErrorKey(string field) => "CtFormError" + char.ToUpperInvariant(field[0]) + field[1..];
}
