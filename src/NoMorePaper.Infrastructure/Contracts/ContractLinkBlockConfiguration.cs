using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>Maps <c>contract_link_blocks</c>: one row per document, gone with it.</summary>
internal sealed class ContractLinkBlockConfiguration : IEntityTypeConfiguration<ContractLinkBlockRow>
{
    public void Configure(EntityTypeBuilder<ContractLinkBlockRow> builder)
    {
        builder.ToTable("contract_link_blocks");
        builder.HasKey(row => row.DocumentId);
        builder.Property(row => row.DocumentId).HasColumnName("document_id").ValueGeneratedNever();
        builder.Property(row => row.BlockedAt).HasColumnName("blocked_at");
        builder.HasOne<Document>().WithOne().HasForeignKey<ContractLinkBlockRow>(row => row.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}
