using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Billing.Configurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("Invoices", t =>
        {
            t.HasCheckConstraint("ck_invoice_amounts", "\"TotalAmount\" >= 0 AND \"PaidAmount\" >= 0 AND \"PaidAmount\" <= \"TotalAmount\"");
            t.HasCheckConstraint("ck_invoice_dates", "\"DueDate\" >= \"IssueDate\"");
            t.HasCheckConstraint("ck_invoice_month_first_day", "EXTRACT(DAY FROM \"Month\") = 1");
        });
        b.Property(x => x.InvoiceNo).HasMaxLength(30).IsRequired();
        b.Property(x => x.Month).HasColumnType("date");
        b.Property(x => x.IssueDate).HasColumnType("date");
        b.Property(x => x.DueDate).HasColumnType("date");
        b.Property(x => x.TotalAmount).HasColumnType("numeric(18,0)");
        b.Property(x => x.PaidAmount).HasColumnType("numeric(18,0)");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.HasIndex(x => x.InvoiceNo).IsUnique();
        // BR-30: moi hop dong chi 1 hoa don chua huy moi thang
        b.HasIndex(x => new { x.ContractId, x.Month }).IsUnique()
            .HasFilter("\"Status\" <> 'Cancelled'")
            .HasDatabaseName("ux_invoice_contract_month_active");
        b.HasIndex(x => new { x.Month, x.Status });
        b.HasIndex(x => x.ResidentId);
        b.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Resident).WithMany().HasForeignKey(x => x.ResidentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
    }
}
