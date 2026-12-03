using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Infrastructure.Accounts;

namespace NoMorePaper.Infrastructure.Supply.Alerts;

/// <summary>Maps <c>alert_settings</c>; a row goes with its account (<c>ON DELETE CASCADE</c>). Names are spelled out because stores may use plain SQL.</summary>
internal sealed class AlertSettingsConfiguration : IEntityTypeConfiguration<AlertSettingsRow>
{
    private const int Precision = 8;

    private const int Scale = 2;

    public void Configure(EntityTypeBuilder<AlertSettingsRow> builder)
    {
        builder.ToTable("alert_settings");
        builder.HasKey(row => row.AccountId);
        builder.Property(row => row.AccountId).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(row => row.PriceIncrease).HasColumnName("price_increase");
        builder.Property(row => row.HighUsage).HasColumnName("high_usage");
        builder.Property(row => row.Prepayment).HasColumnName("prepayment");
        builder.Property(row => row.HighUsageFactor).HasColumnName("high_usage_factor").HasPrecision(Precision, Scale);
        builder.Property(row => row.PrepaymentThreshold).HasColumnName("prepayment_threshold").HasPrecision(Precision, Scale);
        builder.Property(row => row.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne<AccountUser>().WithOne().HasForeignKey<AlertSettingsRow>(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
