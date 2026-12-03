using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NoMorePaper.Infrastructure.Accounts;

/// <summary>Maps <c>account_postal_addresses</c>; a row goes with its account (<c>ON DELETE CASCADE</c>).</summary>
internal sealed class AccountPostalAddressConfiguration : IEntityTypeConfiguration<AccountPostalAddressRow>
{
    public void Configure(EntityTypeBuilder<AccountPostalAddressRow> builder)
    {
        builder.ToTable("account_postal_addresses");
        builder.HasKey(row => row.AccountId);
        builder.Property(row => row.AccountId).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(row => row.Secret).HasColumnName("secret");
        builder.Property(row => row.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne<AccountUser>().WithOne().HasForeignKey<AccountPostalAddressRow>(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
