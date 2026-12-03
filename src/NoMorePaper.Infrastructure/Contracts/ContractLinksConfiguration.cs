using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// Maps <c>contract_documents</c> and <c>contract_price_alerts</c>. Both go with their contract; a link goes with its
/// document, an alert only loses it (and its deadline). Readers leave out documents in the trash
/// (<c>TrashSql</c>). Names are spelled out because stores may use plain SQL.
/// </summary>
internal sealed class ContractLinksConfiguration :
    IEntityTypeConfiguration<ContractDocumentRow>,
    IEntityTypeConfiguration<ContractPriceAlertRow>
{
    private const int EnumLength = 16;
    private const int CurrencyLength = 3;
    private const int PricePrecision = 18;

    public void Configure(EntityTypeBuilder<ContractDocumentRow> builder)
    {
        builder.ToTable("contract_documents");

        // The document is the key: it belongs to at most one contract.
        builder.HasKey(row => row.DocumentId);
        builder.Property(row => row.DocumentId).HasColumnName("document_id").ValueGeneratedNever();
        builder.Property(row => row.ContractId).HasColumnName("contract_id");
        builder.Property(row => row.Suggested).HasColumnName("suggested");
        builder.Property(row => row.LinkedAt).HasColumnName("linked_at");
        builder.HasOne<Document>().WithOne().HasForeignKey<ContractDocumentRow>(row => row.DocumentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UtilityContract>().WithMany().HasForeignKey(row => row.ContractId).OnDelete(DeleteBehavior.Cascade);

        // A contract's page lists its documents.
        builder.HasIndex(row => row.ContractId);
    }

    public void Configure(EntityTypeBuilder<ContractPriceAlertRow> builder)
    {
        builder.ToTable("contract_price_alerts");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.ContractId).HasColumnName("contract_id");
        builder.Property(row => row.DocumentId).HasColumnName("document_id");
        builder.Property(row => row.EffectiveFrom).HasColumnName("effective_from");
        builder.Property(row => row.OldWorkingPrice).HasColumnName("old_working_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
        builder.Property(row => row.NewWorkingPrice).HasColumnName("new_working_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
        builder.Property(row => row.OldBasePrice).HasColumnName("old_base_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
        builder.Property(row => row.NewBasePrice).HasColumnName("new_base_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
        builder.Property(row => row.BaseBasis).HasColumnName("base_basis").HasMaxLength(EnumLength);
        builder.Property(row => row.Currency).HasColumnName("currency").HasMaxLength(CurrencyLength).IsFixedLength();
        builder.Property(row => row.DeadlineId).HasColumnName("deadline_id");
        builder.Property(row => row.CreatedAt).HasColumnName("created_at");
        builder.Property(row => row.DismissedAt).HasColumnName("dismissed_at");
        builder.HasOne<UtilityContract>().WithMany().HasForeignKey(row => row.ContractId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Document>().WithMany().HasForeignKey(row => row.DocumentId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Deadline>().WithMany().HasForeignKey(row => row.DeadlineId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(row => row.ContractId);
    }
}
