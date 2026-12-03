using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Infrastructure.Deadlines;

/// <summary>
/// Maps <see cref="Deadline"/> to <c>deadlines</c>. A deadline goes with its document (cascade). It has no trash
/// filter of its own: whoever reads deadlines joins <c>documents</c> and leaves out the trash (<c>TrashSql</c>).
/// Names are spelled out because the stores and the queue use plain SQL.
/// </summary>
internal sealed class DeadlineConfiguration : IEntityTypeConfiguration<Deadline>
{
    private const int EnumLength = 16;
    private const int CurrencyLength = 3;

    // Same precision as the document's amount, so a recognized amount is never rounded on the way in.
    private const int AmountPrecision = 18;

    public void Configure(EntityTypeBuilder<Deadline> builder)
    {
        builder.ToTable("deadlines");
        builder.HasKey(deadline => deadline.Id);
        builder.Property(deadline => deadline.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(deadline => deadline.DocumentId).HasColumnName("document_id");
        builder.Property(deadline => deadline.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(deadline => deadline.DueDate).HasColumnName("due_date");
        builder.Property(deadline => deadline.DueTime).HasColumnName("due_time");
        builder.Property(deadline => deadline.What).HasColumnName("what").HasMaxLength(Deadline.MaxWhatLength);
        builder.ComplexProperty(deadline => deadline.Amount, amount =>
        {
            amount.Property(money => money.Value).HasColumnName("amount").HasPrecision(AmountPrecision, Money.MaxDecimalPlaces);
            amount.Property(money => money.Currency).HasColumnName("currency").HasMaxLength(CurrencyLength).IsFixedLength();
        });
        builder.Property(deadline => deadline.State).HasColumnName("state").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(deadline => deadline.Source).HasColumnName("source").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(deadline => deadline.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(deadline => deadline.DoneAt).HasColumnName("done_at");

        // No foreign key to users: like the document's owner, who checked it off outlives a removed member.
        builder.Property(deadline => deadline.DoneBy).HasColumnName("done_by");
        builder.Property(deadline => deadline.ChangedAt).HasColumnName("changed_at");
        builder.Property(deadline => deadline.OriginalKind).HasColumnName("original_kind").HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(deadline => deadline.OriginalDue).HasColumnName("original_due");

        builder.HasOne<Document>().WithMany().HasForeignKey(deadline => deadline.DocumentId).OnDelete(DeleteBehavior.Cascade);

        // The viewer lists a document's deadlines; the deadlines page, the start page and the calendar
        // look for open ones by date.
        builder.HasIndex(deadline => deadline.DocumentId);
        builder.HasIndex(deadline => new { deadline.State, deadline.DueDate });
    }
}
