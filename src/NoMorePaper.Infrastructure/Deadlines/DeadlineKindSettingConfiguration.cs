using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Infrastructure.Accounts;

namespace NoMorePaper.Infrastructure.Deadlines;

/// <summary>Maps <c>deadline_kind_settings</c>; the settings go with their account (<c>ON DELETE CASCADE</c>).</summary>
internal sealed class DeadlineKindSettingConfiguration : IEntityTypeConfiguration<DeadlineKindSettingRow>
{
    private const int KindLength = 16;

    // "AfterConfirmation" has 17 characters.
    private const int AdoptionLength = 24;

    public void Configure(EntityTypeBuilder<DeadlineKindSettingRow> builder)
    {
        builder.ToTable("deadline_kind_settings");
        builder.HasKey(row => new { row.AccountId, row.Kind });
        builder.Property(row => row.AccountId).HasColumnName("account_id");
        builder.Property(row => row.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(KindLength);
        builder.Property(row => row.Adoption).HasColumnName("adoption").HasConversion<string>().HasMaxLength(AdoptionLength);
        builder.Property(row => row.LeadDays).HasColumnName("lead_days");
        builder.HasOne<AccountUser>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
