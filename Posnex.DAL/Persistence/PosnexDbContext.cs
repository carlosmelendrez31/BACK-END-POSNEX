using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Posnex.Entities;

namespace Posnex.DAL.Persistence;

public sealed class PosnexDbContext(DbContextOptions<PosnexDbContext> options)
    : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BusinessMembership> BusinessMemberships => Set<BusinessMembership>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Business>(entity =>
        {
            entity.ToTable("businesses");
            entity.HasKey(business => business.Id);
            entity.Property(business => business.Id).HasColumnName("id");
            entity.Property(business => business.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            entity.Property(business => business.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(business => business.PrimaryColor).HasColumnName("primary_color").HasMaxLength(7).IsRequired();
            entity.Property(business => business.SecondaryColor).HasColumnName("secondary_color").HasMaxLength(7).IsRequired();
            entity.Property(business => business.LogoUrl).HasColumnName("logo_url").HasMaxLength(2048);
            entity.Property(business => business.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(business => business.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(business => business.IsDeleted).HasColumnName("is_deleted").IsRequired();
            entity.HasQueryFilter(business => !business.IsDeleted);
            entity.HasIndex(business => business.Name);
        });

        builder.Entity<BusinessMembership>(entity =>
        {
            entity.ToTable("business_memberships");
            entity.HasKey(membership => new { membership.BusinessId, membership.UserId });
            entity.Property(membership => membership.BusinessId).HasColumnName("business_id");
            entity.Property(membership => membership.UserId).HasColumnName("user_id");
            entity.Property(membership => membership.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(32);
            entity.Property(membership => membership.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(membership => membership.IsActive).HasColumnName("is_active").IsRequired();
            entity.HasQueryFilter(membership => !membership.Business.IsDeleted);
            entity.HasOne(membership => membership.Business)
                .WithMany(business => business.Memberships)
                .HasForeignKey(membership => membership.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser<Guid>>()
                .WithMany()
                .HasForeignKey(membership => membership.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(membership => new { membership.UserId, membership.IsActive });
        });

        builder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Id).HasColumnName("id");
            entity.Property(category => category.BusinessId).HasColumnName("business_id").IsRequired();
            entity.Property(category => category.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
            entity.Property(category => category.Description).HasColumnName("description").HasMaxLength(500);
            entity.Property(category => category.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(category => category.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(category => category.IsDeleted).HasColumnName("is_deleted").IsRequired();
            entity.HasQueryFilter(category => !category.IsDeleted);
            entity.HasOne<Business>().WithMany().HasForeignKey(category => category.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(category => new { category.BusinessId, category.Name })
                .IsUnique().HasFilter("is_deleted = FALSE");
        });

        builder.Entity<Product>(entity =>
        {
            entity.ToTable("products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Id).HasColumnName("id");
            entity.Property(product => product.BusinessId).HasColumnName("business_id").IsRequired();
            entity.Property(product => product.CategoryId).HasColumnName("category_id").IsRequired();
            entity.Property(product => product.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
            entity.Property(product => product.Brand).HasColumnName("brand").HasMaxLength(120).IsRequired();
            entity.Property(product => product.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
            entity.Property(product => product.Barcode).HasColumnName("barcode").HasMaxLength(64);
            entity.Property(product => product.Cost).HasColumnName("cost").HasPrecision(12, 2).IsRequired();
            entity.Property(product => product.Price).HasColumnName("price").HasPrecision(12, 2).IsRequired();
            entity.Property(product => product.Stock).HasColumnName("stock").IsRequired();
            entity.Property(product => product.MinimumStock).HasColumnName("minimum_stock").IsRequired();
            entity.Property(product => product.ImageUrl).HasColumnName("image_url").HasMaxLength(2048);
            entity.Property(product => product.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(product => product.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(product => product.IsDeleted).HasColumnName("is_deleted").IsRequired();
            entity.Property(product => product.ClientRequestId).HasColumnName("client_request_id");
            entity.HasQueryFilter(product => !product.IsDeleted);
            entity.HasOne<Business>().WithMany().HasForeignKey(product => product.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(product => product.Category).WithMany().HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(product => new { product.BusinessId, product.Sku })
                .IsUnique().HasFilter("is_deleted = FALSE");
            entity.HasIndex(product => new { product.BusinessId, product.Barcode })
                .IsUnique().HasFilter("barcode IS NOT NULL AND is_deleted = FALSE");
            entity.HasIndex(product => new { product.BusinessId, product.CategoryId });
            entity.HasIndex(product => new { product.BusinessId, product.ClientRequestId })
                .IsUnique().HasFilter("client_request_id IS NOT NULL");
        });

        builder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("stock_movements");
            entity.HasKey(movement => movement.Id);
            entity.Property(movement => movement.Id).HasColumnName("id");
            entity.Property(movement => movement.BusinessId).HasColumnName("business_id").IsRequired();
            entity.Property(movement => movement.ProductId).HasColumnName("product_id").IsRequired();
            entity.Property(movement => movement.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(movement => movement.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(movement => movement.QuantityDelta).HasColumnName("quantity_delta").IsRequired();
            entity.Property(movement => movement.StockBefore).HasColumnName("stock_before").IsRequired();
            entity.Property(movement => movement.StockAfter).HasColumnName("stock_after").IsRequired();
            entity.Property(movement => movement.Note).HasColumnName("note").HasMaxLength(250);
            entity.Property(movement => movement.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(movement => movement.ClientRequestId).HasColumnName("client_request_id");
            entity.HasOne<Business>().WithMany().HasForeignKey(movement => movement.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(movement => movement.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(movement => movement.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(movement => new { movement.BusinessId, movement.ProductId, movement.CreatedAt });
            entity.HasIndex(movement => new { movement.BusinessId, movement.ClientRequestId })
                .IsUnique().HasFilter("client_request_id IS NOT NULL");
        });
    }
}
