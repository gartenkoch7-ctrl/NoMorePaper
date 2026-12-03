using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Supply;

/// <summary>
/// Maps <see cref="Meter"/> to <c>meters</c>, <see cref="Reading"/> to <c>readings</c> and <see cref="Tariff"/> to
/// <c>tariffs</c> (M6, ADR-0029). Meters and tariffs go with their contract, readings with their meter. A reading or
/// tariff only loses the document it was read from when that is deleted for good: the history stays. Names are
/// spelled out because stores may use plain SQL.
/// </summary>
internal sealed class UtilityTablesConfiguration :
    IEntityTypeConfiguration<Meter>,
    IEntityTypeConfiguration<Reading>,
    IEntityTypeConfiguration<Tariff>
{
    private const int EnumLength = 16;
    private const int CurrencyLength = 3;
    private const int PricePrecision = 18;

    public void Configure(EntityTypeBuilder<Meter> builder)
    {
        builder.ToTable("meters");
        builder.HasKey(meter => meter.Id);
        builder.Property(meter => meter.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(meter => meter.ContractId).HasColumnName("contract_id");
        builder.Property(meter => meter.Commodity).HasColumnName("commodity").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(meter => meter.Unit).HasColumnName("unit").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(meter => meter.Number).HasColumnName("number").HasMaxLength(Meter.MaxNumberLength);
        builder.Property(meter => meter.KilowattHoursPerCubicMetre)
            .HasColumnName("kilowatt_hours_per_cubic_metre")
            .HasPrecision(2 + Meter.FactorDecimalPlaces, Meter.FactorDecimalPlaces);
        builder.HasOne<UtilityContract>().WithMany().HasForeignKey(meter => meter.ContractId).OnDelete(DeleteBehavior.Cascade);

        // One meter per contract (ADR-0029).
        builder.HasIndex(meter => meter.ContractId).IsUnique();
    }

    public void Configure(EntityTypeBuilder<Reading> builder)
    {
        builder.ToTable("readings");
        builder.HasKey(reading => reading.Id);
        builder.Property(reading => reading.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(reading => reading.MeterId).HasColumnName("meter_id");
        builder.Property(reading => reading.Day).HasColumnName("day");
        builder.Property(reading => reading.Value).HasColumnName("value").HasPrecision(9 + Reading.MaxDecimalPlaces, Reading.MaxDecimalPlaces);
        builder.Property(reading => reading.Source).HasColumnName("source").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(reading => reading.NeedsReview).HasColumnName("needs_review");
        builder.Property(reading => reading.DocumentId).HasColumnName("document_id");
        builder.Property(reading => reading.RecordedAt).HasColumnName("recorded_at");
        builder.HasOne<Meter>().WithMany().HasForeignKey(reading => reading.MeterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Document>().WithMany().HasForeignKey(reading => reading.DocumentId).OnDelete(DeleteBehavior.SetNull);

        // One value per meter and day (ADR-0029); the history reads a meter's values by day.
        builder.HasIndex(reading => new { reading.MeterId, reading.Day }).IsUnique();
        builder.HasIndex(reading => reading.DocumentId);
    }

    public void Configure(EntityTypeBuilder<Tariff> builder)
    {
        builder.ToTable("tariffs");
        builder.HasKey(tariff => tariff.Id);
        builder.Property(tariff => tariff.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(tariff => tariff.ContractId).HasColumnName("contract_id");
        builder.Property(tariff => tariff.ValidFrom).HasColumnName("valid_from");
        builder.Property(tariff => tariff.ValidTo).HasColumnName("valid_to");
        builder.Property(tariff => tariff.Unit).HasColumnName("unit").HasConversion<string>().HasMaxLength(EnumLength);
        builder.ComplexProperty(tariff => tariff.WorkingPrice, price =>
        {
            price.Property(value => value.Amount).HasColumnName("working_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
            price.Property(value => value.Basis).HasColumnName("working_basis").HasConversion<string>().HasMaxLength(EnumLength);
        });
        builder.ComplexProperty(tariff => tariff.BasePrice, price =>
        {
            price.Property(value => value.Amount).HasColumnName("base_price").HasPrecision(PricePrecision, PriceComponent.MaxDecimalPlaces);
            price.Property(value => value.Basis).HasColumnName("base_basis").HasConversion<string>().HasMaxLength(EnumLength);
        });
        builder.Ignore(tariff => tariff.Prices);
        builder.Property(tariff => tariff.Currency).HasColumnName("currency").HasMaxLength(CurrencyLength).IsFixedLength();
        builder.Property(tariff => tariff.IncludesVat).HasColumnName("includes_vat");
        builder.Property(tariff => tariff.VatRate).HasColumnName("vat_rate").HasPrecision(1 + TariffPrices.VatRateDecimalPlaces, TariffPrices.VatRateDecimalPlaces);
        builder.Property(tariff => tariff.BonusNote).HasColumnName("bonus_note").HasMaxLength(Tariff.MaxBonusNoteLength);
        builder.Property(tariff => tariff.NeedsReview).HasColumnName("needs_review");
        builder.Property(tariff => tariff.DocumentId).HasColumnName("document_id");
        builder.Property(tariff => tariff.ChangedAt).HasColumnName("changed_at");
        builder.HasOne<UtilityContract>().WithMany().HasForeignKey(tariff => tariff.ContractId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Document>().WithMany().HasForeignKey(tariff => tariff.DocumentId).OnDelete(DeleteBehavior.SetNull);

        // One tariff per contract and first day: a bill recognized again updates it instead of adding a second one.
        // The history reads a contract's tariffs in order.
        builder.HasIndex(tariff => new { tariff.ContractId, tariff.ValidFrom }).IsUnique();
        builder.HasIndex(tariff => tariff.DocumentId);
    }
}
