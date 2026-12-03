using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NoMorePaper.Infrastructure.Accounts;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// Maps <c>calendar_connections</c> and <c>calendar_events</c>. A connection goes with its account, the events
/// with their connection (<c>ON DELETE CASCADE</c>). Events have no foreign key to <c>deadlines</c>: removing
/// an event from the calendar needs the row after the deadline is gone. Names are spelled out because the
/// stores use plain SQL.
/// </summary>
internal sealed class CalendarTablesConfiguration :
    IEntityTypeConfiguration<CalendarConnectionRow>,
    IEntityTypeConfiguration<CalendarEventRow>
{
    private const int StatusLength = 16;
    private const int ProblemLength = 32;

    /// <summary>Hex digits of a SHA-256.</summary>
    private const int HashLength = 64;

    public void Configure(EntityTypeBuilder<CalendarConnectionRow> builder)
    {
        builder.ToTable("calendar_connections");
        builder.HasKey(row => row.AccountId);
        builder.Property(row => row.AccountId).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(row => row.CalendarUrl).HasColumnName("calendar_url");
        builder.Property(row => row.Status).HasColumnName("status").HasMaxLength(StatusLength);
        builder.Property(row => row.Problem).HasColumnName("problem").HasMaxLength(ProblemLength);
        builder.Property(row => row.LastSyncAt).HasColumnName("last_sync_at");
        builder.Property(row => row.LastFullSyncAt).HasColumnName("last_full_sync_at");
        builder.Property(row => row.Secret).HasColumnName("secret");
        builder.Property(row => row.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne<AccountUser>().WithOne().HasForeignKey<CalendarConnectionRow>(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<CalendarEventRow> builder)
    {
        builder.ToTable("calendar_events");
        builder.HasKey(row => new { row.AccountId, row.DeadlineId });
        builder.Property(row => row.AccountId).HasColumnName("account_id");
        builder.Property(row => row.DeadlineId).HasColumnName("deadline_id");
        builder.Property(row => row.Href).HasColumnName("href");
        builder.Property(row => row.ETag).HasColumnName("etag");
        builder.Property(row => row.ContentHash).HasColumnName("content_hash").HasMaxLength(HashLength).IsFixedLength();
        builder.Property(row => row.SyncedAt).HasColumnName("synced_at");
        builder.HasOne<CalendarConnectionRow>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);

        // "In the calendar" asks by account and deadline (the key); the events of a deleted deadline are found
        // by deadline across accounts.
        builder.HasIndex(row => row.DeadlineId);
    }
}
