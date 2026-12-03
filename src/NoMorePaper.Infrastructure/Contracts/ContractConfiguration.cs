using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// Maps <see cref="UtilityContract"/> to <c>contracts</c> (M6, ADR-0014, ADR-0029). Like a document's owner, the owner
/// has no foreign key: a contract outlives a removed member (a private one stays hidden). Names are spelled out
/// because stores may use plain SQL.
/// </summary>
internal sealed class ContractConfiguration : IEntityTypeConfiguration<UtilityContract>
{
    private const int EnumLength = 16;
    private const int CurrencyLength = 3;

    // Same precision as a document's amount and a working price.
    private const int AmountPrecision = 18;

    public void Configure(EntityTypeBuilder<UtilityContract> builder)
    {
        builder.ToTable("contracts");
        builder.HasKey(contract => contract.Id);
        builder.Property(contract => contract.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(contract => contract.OwnerId).HasColumnName("owner_id");
        builder.Property(contract => contract.IsPrivate).HasColumnName("is_private");
        builder.Property(contract => contract.Commodity).HasColumnName("commodity").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(contract => contract.Provider).HasColumnName("provider").HasMaxLength(UtilityContract.MaxProviderLength);
        builder.Property(contract => contract.ContractNumber).HasColumnName("contract_number").HasMaxLength(UtilityContract.MaxContractNumberLength);
        builder.Property(contract => contract.State).HasColumnName("state").HasConversion<string>().HasMaxLength(EnumLength);
        builder.ComplexProperty(contract => contract.Term, term =>
        {
            term.Property(value => value.Start).HasColumnName("term_start");
            term.Property(value => value.InitialMonths).HasColumnName("term_initial_months");
            term.Property(value => value.RenewalMonths).HasColumnName("term_renewal_months");
        });
        builder.ComplexProperty(contract => contract.Notice, notice =>
        {
            notice.Property(value => value.Value).HasColumnName("notice_value");
            notice.Property(value => value.Unit).HasColumnName("notice_unit").HasConversion<string>().HasMaxLength(EnumLength);
        });
        builder.ComplexProperty(contract => contract.MonthlyPrepayment, prepayment =>
        {
            prepayment.Property(money => money.Value).HasColumnName("monthly_prepayment").HasPrecision(AmountPrecision, Money.MaxDecimalPlaces);
            prepayment.Property(money => money.Currency).HasColumnName("prepayment_currency").HasMaxLength(CurrencyLength).IsFixedLength();
        });
        builder.Property(contract => contract.TargetPrice).HasColumnName("target_price").HasPrecision(AmountPrecision, PriceComponent.MaxDecimalPlaces);
        builder.Property(contract => contract.EndedOn).HasColumnName("ended_on");
        builder.Property(contract => contract.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(contract => contract.ChangedAt).HasColumnName("changed_at");

        // The contracts page lists an account's contracts and the household's shared ones.
        builder.HasIndex(contract => contract.OwnerId);
    }
}
