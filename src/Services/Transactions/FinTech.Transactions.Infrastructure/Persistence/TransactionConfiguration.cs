using FinTech.Transactions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTech.Transactions.Infrastructure.Persistence;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Ignore(t => t.DomainEvents);

        builder.Property(t => t.IdempotencyKey).HasMaxLength(100);
        builder.Property(t => t.RequestHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(10).IsUnicode(false);
        builder.Property(t => t.FailureCode).HasMaxLength(100).IsUnicode(false);
        builder.Property(t => t.FailureReason).HasMaxLength(500);

        // Only one request can move a transaction out of Pending.
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(10).IsUnicode(false).IsConcurrencyToken();

        builder.ComplexProperty(t => t.Amount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("Amount");
            money.Property(m => m.Currency).HasColumnName("Currency");
        });

        builder.HasMany(t => t.LedgerEntries).WithOne().HasForeignKey(e => e.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Per user, so nobody can find out or block the keys of someone else.
        builder.HasIndex(t => new { t.UserId, t.IdempotencyKey }).IsUnique();

        builder.HasIndex(t => new { t.SourceAccountId, t.CreatedAtUtc }); // daily limit
        builder.HasIndex(t => new { t.UserId, t.CreatedAtUtc });          // history
        builder.HasIndex(t => new { t.RecipientId, t.CreatedAtUtc });     // history of received transfers
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries");
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.HasIndex(e => new { e.AccountId, e.CreatedAtUtc });
    }
}
