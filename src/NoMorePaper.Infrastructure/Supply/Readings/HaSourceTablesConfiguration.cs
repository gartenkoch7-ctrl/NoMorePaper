using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Infrastructure.Accounts;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>
/// Maps <c>ha_sources</c> and <c>ha_sensor_mappings</c> (M6, ADR-0029). A source goes with its account, an assignment
/// with its account and its contract. Names are spelled out because stores may use plain SQL.
/// </summary>
internal sealed class HaSourceTablesConfiguration :
    IEntityTypeConfiguration<HaSourceRow>,
    IEntityTypeConfiguration<HaMappingRow>
{
    private const int StatusLength = 16;

    public void Configure(EntityTypeBuilder<HaSourceRow> builder)
    {
        builder.ToTable("ha_sources");
        builder.HasKey(row => row.AccountId);
        builder.Property(row => row.AccountId).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(row => row.BaseAddress).HasColumnName("base_address").HasMaxLength(Application.Supply.Readings.HomeAssistant.HaRules.MaxAddressLength);
        builder.Property(row => row.Token).HasColumnName("token");
        builder.Property(row => row.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne<AccountUser>().WithOne().HasForeignKey<HaSourceRow>(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<HaMappingRow> builder)
    {
        builder.ToTable("ha_sensor_mappings");
        builder.HasKey(row => row.ContractId);
        builder.Property(row => row.ContractId).HasColumnName("contract_id").ValueGeneratedNever();
        builder.Property(row => row.AccountId).HasColumnName("account_id");
        builder.Property(row => row.Sensor).HasColumnName("sensor").HasMaxLength(Application.Supply.Readings.HomeAssistant.HaRules.MaxSensorLength);
        builder.Property(row => row.Status).HasColumnName("status").HasMaxLength(StatusLength);
        builder.Property(row => row.CheckedAt).HasColumnName("checked_at");
        builder.HasOne<UtilityContract>().WithOne().HasForeignKey<HaMappingRow>(row => row.ContractId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<HaSourceRow>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(row => row.AccountId);
    }
}
