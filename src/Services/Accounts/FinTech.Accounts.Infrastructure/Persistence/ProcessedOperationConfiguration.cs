using FinTech.Accounts.Application.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTech.Accounts.Infrastructure.Persistence;

internal sealed class ProcessedOperationConfiguration : IEntityTypeConfiguration<ProcessedOperation>
{
    public void Configure(EntityTypeBuilder<ProcessedOperation> builder)
    {
        builder.ToTable("ProcessedOperations");

        // The primary key is what stops two copies of an operation that arrive at the same moment.
        builder.HasKey(o => o.OperationId);
        builder.Property(o => o.OperationId).ValueGeneratedNever();

        builder.Property(o => o.Fingerprint).HasMaxLength(200).IsUnicode(false);
        builder.Property(o => o.ErrorCode).HasMaxLength(100).IsUnicode(false);
        builder.Property(o => o.ErrorMessage).HasMaxLength(500);
        builder.Property(o => o.ErrorType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
    }
}
