using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Posnex.Entities;

namespace Posnex.DAL.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.BusinessId).HasColumnName("business_id").IsRequired();
        builder.Property(p => p.CategoryId).HasColumnName("category_id").IsRequired();
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        builder.Property(p => p.Brand).HasColumnName("brand").HasMaxLength(120).IsRequired();
        builder.Property(p => p.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
        builder.Property(p => p.Barcode).HasColumnName("barcode").HasMaxLength(64);
        builder.Property(p => p.Cost).HasColumnName("cost").HasPrecision(12, 2).IsRequired();
        builder.Property(p => p.Price).HasColumnName("price").HasPrecision(12, 2).IsRequired();
        builder.Property(p => p.Stock).HasColumnName("stock").IsRequired();
        builder.Property(p => p.MinimumStock).HasColumnName("minimum_stock").IsRequired();
        builder.Property(p => p.ImageUrl).HasColumnName("image_url").HasMaxLength(2048);
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(p => p.IsDeleted).HasColumnName("is_deleted").IsRequired();
        builder.Property(p => p.ClientRequestId).HasColumnName("client_request_id");

        builder.HasQueryFilter(p => !p.IsDeleted);
        builder.HasOne<Business>().WithMany().HasForeignKey(p => p.BusinessId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.BusinessId, p.UpdatedAt }).HasDatabaseName("ix_products_business_updated");
        builder.HasIndex(p => new { p.BusinessId, p.Sku })
            .IsUnique().HasFilter("is_deleted = FALSE");
        builder.HasIndex(p => new { p.BusinessId, p.Barcode })
            .IsUnique().HasFilter("barcode IS NOT NULL AND is_deleted = FALSE");
        builder.HasIndex(p => new { p.BusinessId, p.CategoryId });
        builder.HasIndex(p => new { p.BusinessId, p.ClientRequestId })
            .IsUnique().HasFilter("client_request_id IS NOT NULL");
    }
}