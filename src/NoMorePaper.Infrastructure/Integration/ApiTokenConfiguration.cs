using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Application.Integration;
using NoMorePaper.Infrastructure.Accounts;

namespace NoMorePaper.Infrastructure.Integration;

/// <summary>
/// Maps <c>api_tokens</c>. Tokens go with their account (<c>ON DELETE CASCADE</c>), so a removed member's
/// tokens stop working. Names are spelled out because the store uses plain SQL.
/// </summary>
internal sealed class ApiTokenConfiguration : IEntityTypeConfiguration<ApiTokenRow>
{
    public void Configure(EntityTypeBuilder<ApiTokenRow> builder)
    {
        builder.ToTable("api_tokens", table => table.HasCheckConstraint(
            "ck_api_tokens_hash_length", $"octet_length(hash) = {ApiTokenRow.HashLength}"));
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.AccountId).HasColumnName("account_id");
        builder.Property(row => row.Name).HasColumnName("name").HasMaxLength(ApiTokenRow.MaxNameLength);
        builder.Property(row => row.Hash).HasColumnName("hash");
        builder.Property(row => row.IncludePrivate).HasColumnName("include_private");

        // M6: tokens from before (and plain SQL that leaves it out) are read-only.
        builder.Property(row => row.Scope)
            .HasColumnName("scope")
            .HasMaxLength(ApiTokenRow.ScopeLength)
            .HasDefaultValue(nameof(ApiTokenScope.Read));
        builder.Property(row => row.CreatedAt).HasColumnName("created_at");
        builder.Property(row => row.LastUsedAt).HasColumnName("last_used_at");
        builder.HasOne<AccountUser>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);

        // Every request of the integration looks its token up by hash.
        builder.HasIndex(row => row.Hash).IsUnique();
    }
}
