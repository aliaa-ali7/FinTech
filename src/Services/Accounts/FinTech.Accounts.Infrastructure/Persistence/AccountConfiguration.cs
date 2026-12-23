using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTech.Accounts.Infrastructure.Persistence;

/// <summary>Maps the aggregate from the outside, so the Domain does not know about EF Core.</summary>
internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        // Last line of defence; the aggregate already refuses to go below zero.
        builder.ToTable("Accounts", table => table.HasCheckConstraint("CK_Accounts_Balance", "[Balance] >= 0"));

        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Iban)
            .HasConversion(iban => iban.Value, value => Iban.Create(value).Value)
            .HasMaxLength(Iban.Length).IsFixedLength().IsUnicode(false);

        builder.Property(a => a.Currency)
            .HasConversion(currency => currency.Code, code => Currency.FromCode(code).Value)
            .HasMaxLength(3).IsFixedLength().IsUnicode(false);

        // Balance (Money) is stored as this amount plus the Currency column. A separate Money mapping
        // would store the currency twice, and could not be part of the unique index below.
        builder.Ignore(a => a.Balance);
        builder.Property<decimal>("_balanceAmount").HasColumnName("Balance").HasPrecision(19, 4);

        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(10).IsUnicode(false);

        // SQL Server does not store the DateTime kind; without this, JSON dates would lose their "Z".
        builder.Property(a => a.CreatedAtUtc)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        // SQL Server changes this value on every update; EF Core adds it to the WHERE clause.
        builder.Property<byte[]>("RowVersion").IsRowVersion().IsRequired();

        builder.Ignore(a => a.DomainEvents);

        builder.HasIndex(a => a.Iban).IsUnique();

        // One open account per owner and currency, also if two requests pass the domain check together.
        builder.HasIndex(a => new { a.OwnerId, a.Currency })
            .IsUnique()
            .HasFilter($"[Status] <> '{nameof(AccountStatus.Closed)}'");
    }
}
