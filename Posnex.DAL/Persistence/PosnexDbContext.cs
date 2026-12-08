
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Posnex.Entities;

namespace Posnex.DAL.Persistence;

public sealed class PosnexDbContext(DbContextOptions<PosnexDbContext> options)
    : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RestaurantWaiter> RestaurantWaiters => Set<RestaurantWaiter>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BusinessMembership> BusinessMemberships => Set<BusinessMembership>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderPayment> OrderPayments => Set<OrderPayment>();
    public DbSet<PaymentReceipt> PaymentReceipts => Set<PaymentReceipt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Business>(entity =>
        {
            entity.ToTable("businesses");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            entity.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.PrimaryColor).HasColumnName("primary_color").HasMaxLength(7).IsRequired();
            entity.Property(x => x.SecondaryColor).HasColumnName("secondary_color").HasMaxLength(7).IsRequired();
            entity.Property(x => x.LogoUrl).HasColumnName("logo_url").HasMaxLength(2048);
            entity.Property(x => x.AccentColor).HasColumnName("accent_color").HasMaxLength(7).IsRequired()
                .HasDefaultValue(Business.DefaultAccentColor);
            entity.Property(x => x.Theme).HasColumnName("theme").HasMaxLength(8).IsRequired()
                .HasDefaultValue(Business.DefaultTheme);
            entity.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(x => x.IsDeleted).HasColumnName("is_deleted").IsRequired();

            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => x.Name);
            entity.Property(x => x.OrderLinkCode).HasColumnName("order_link_code").HasMaxLength(32);
            entity.HasIndex(x => x.OrderLinkCode).IsUnique();
            entity.Property(x => x.AcceptsTransfers).HasColumnName("accepts_transfers").HasDefaultValue(false);
            entity.Property(x => x.AcceptsPickup).HasColumnName("accepts_pickup").HasDefaultValue(false);
            entity.Property(x => x.WaitersCanCharge).HasColumnName("waiters_can_charge").HasDefaultValue(false);
            entity.Property(x => x.PickupAddress).HasColumnName("pickup_address").HasMaxLength(250);
            entity.Property(x => x.TransferAccount).HasColumnName("transfer_account").HasColumnType("jsonb")
                .HasConversion(
                    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
                    value => JsonSerializer.Deserialize<TransferAccount>(value, (JsonSerializerOptions?)null));
        });

        builder.Entity<BusinessMembership>(entity =>
        {
            entity.ToTable("business_memberships");
            entity.HasKey(x => new { x.BusinessId, x.UserId });

            entity.Property(x => x.BusinessId).HasColumnName("business_id");
            entity.Property(x => x.UserId).HasColumnName("user_id");
            entity.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();

            entity.HasQueryFilter(x => !x.Business.IsDeleted);

            entity.HasOne(x => x.Business)
                .WithMany(x => x.Memberships)
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<IdentityUser<Guid>>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.UserId, x.IsActive });
        });

        builder.Entity<RestaurantWaiter>(entity =>
        {
            entity.ToTable("restaurant_waiters");
            entity.HasKey(x => x.Id).HasName("PK_restaurant_waiters");

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.BusinessId).HasColumnName("business_id");
            entity.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(32);
            entity.Property(x => x.IsActive).HasColumnName("is_active");
            entity.Property(x => x.UserId).HasColumnName("user_id");
            entity.Property(x => x.Username).HasColumnName("username").HasMaxLength(30);
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            entity.HasOne<Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);

            // Una cuenta es de un solo mesero.
            entity.HasOne<IdentityUser<Guid>>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => x.UserId).IsUnique();

            entity.HasIndex(x => new { x.BusinessId, x.Name });
            entity.HasIndex(x => new { x.BusinessId, x.IsActive });
        });

        builder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.BusinessId).HasColumnName("business_id");
            entity.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
            entity.Property(x => x.CreatedBy).HasColumnName("created_by");

            entity.Property(x => x.Folio)
                .HasColumnName("folio")
                .HasMaxLength(40)
                .IsRequired();

            entity.Property(x => x.Kind)
                .HasColumnName("kind")
                .HasMaxLength(16)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasColumnName("status")
                .HasMaxLength(24)
                .IsRequired();

            entity.Property(x => x.Subtotal)
                .HasColumnName("subtotal")
                .HasPrecision(12, 2);

            entity.Property(x => x.Discount)
                .HasColumnName("discount")
                .HasPrecision(12, 2);

            entity.Property(x => x.Total)
                .HasColumnName("total")
                .HasPrecision(12, 2);

            entity.Property(x => x.CustomerName)
                .HasColumnName("customer_name")
                .HasMaxLength(120);

            entity.Property(x => x.CustomerPhone)
                .HasColumnName("customer_phone")
                .HasMaxLength(32);

            entity.Property(x => x.TableName)
                .HasColumnName("table_name")
                .HasMaxLength(40);

            entity.Property(x => x.WaiterId)
                .HasColumnName("waiter_id");

            entity.Property(x => x.WaiterName)
                .HasColumnName("waiter_name")
                .HasMaxLength(120);

            entity.Property(x => x.KitchenNote)
                .HasColumnName("kitchen_note")
                .HasMaxLength(500);

            entity.Property(x => x.DropoffAddress)
                .HasColumnName("dropoff_address")
                .HasColumnType("jsonb")
                .HasConversion(
                    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
                    value => JsonSerializer.Deserialize<DeliveryAddress>(value, (JsonSerializerOptions?)null));

            entity.Property(x => x.GuestToken).HasColumnName("guest_token");
            entity.Property(x => x.AcceptedAt).HasColumnName("accepted_at");
            entity.HasIndex(x => x.GuestToken).IsUnique();

            entity.Property(x => x.Fulfillment).HasColumnName("fulfillment").HasMaxLength(16).IsRequired()
                .HasDefaultValue(Fulfillment.Delivery);
            entity.Property(x => x.PickupAddress).HasColumnName("pickup_address").HasMaxLength(250);
            entity.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(16).IsRequired()
                .HasDefaultValue(OnlinePayment.Cash);
            entity.Property(x => x.PaymentStatus).HasColumnName("payment_status").HasMaxLength(16).IsRequired()
                .HasDefaultValue(OnlinePayment.OnDelivery);
            entity.Property(x => x.TransferAccount).HasColumnName("transfer_account").HasColumnType("jsonb")
                .HasConversion(
                    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
                    value => JsonSerializer.Deserialize<TransferAccount>(value, (JsonSerializerOptions?)null));
            entity.Property(x => x.PaymentRejectionReason).HasColumnName("payment_rejection_reason").HasMaxLength(250);
            entity.Property(x => x.PaymentReviewedAt).HasColumnName("payment_reviewed_at");

            entity.Property(x => x.Origin)
                .HasColumnName("origin")
                .HasMaxLength(16)
                .IsRequired();

            entity.Property(x => x.HasConflict).HasColumnName("has_conflict");
            entity.Property(x => x.CapturedAt).HasColumnName("captured_at");
            entity.Property(x => x.SyncedAt).HasColumnName("synced_at");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            entity.HasOne<Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<IdentityUser<Guid>>()
                .WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<RestaurantWaiter>()
                .WithMany()
                .HasForeignKey(x => x.WaiterId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.BusinessId, x.ClientRequestId })
                .IsUnique()
                .HasDatabaseName("IX_orders_business_id_client_request_id");

            entity.HasIndex(x => new { x.BusinessId, x.Folio })
                .IsUnique()
                .HasDatabaseName("IX_orders_business_id_folio");

            entity.HasIndex(x => new { x.BusinessId, x.CreatedAt })
                .HasDatabaseName("ix_orders_business_created")
                .IsDescending(false, true);

            entity.HasIndex(x => new { x.BusinessId, x.WaiterId })
                .HasDatabaseName("IX_orders_business_id_waiter_id");

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Payments)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.ProductId).HasColumnName("product_id");
            entity.Property(x => x.ProductName).HasColumnName("product_name").HasMaxLength(160).IsRequired();
            entity.Property(x => x.Quantity).HasColumnName("quantity");
            entity.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasColumnName("line_total").HasPrecision(12, 2);

            entity.HasOne<Product>()
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(x => x.OrderId)
                .HasDatabaseName("ix_order_items_order");
        });

        builder.Entity<OrderPayment>(entity =>
        {
            entity.ToTable("order_payments");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.Method).HasColumnName("method").HasMaxLength(16).IsRequired();
            entity.Property(x => x.Amount).HasColumnName("amount").HasPrecision(12, 2);
            entity.Property(x => x.Reference).HasColumnName("reference");
            entity.Property(x => x.CollectedByWaiterId).HasColumnName("collected_by_waiter_id");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");

            entity.HasIndex(x => x.OrderId);
        });

        builder.Entity<PaymentReceipt>(entity =>
        {
            entity.ToTable("payment_receipts");
            entity.HasKey(x => x.OrderId);
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(40).IsRequired();
            entity.Property(x => x.Content).HasColumnName("content").IsRequired();
            entity.Property(x => x.Size).HasColumnName("size");
            entity.Property(x => x.UploadedAt).HasColumnName("uploaded_at");
            entity.HasOne<Order>().WithOne().HasForeignKey<PaymentReceipt>(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PushSubscription>(entity =>
        {
            entity.ToTable("push_subscriptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.UserId).HasColumnName("user_id");
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.Channel).HasColumnName("channel").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Endpoint).HasColumnName("endpoint").HasMaxLength(2048).IsRequired();
            entity.Property(x => x.PublicKey).HasColumnName("public_key").HasMaxLength(256);
            entity.Property(x => x.AuthSecret).HasColumnName("auth_secret").HasMaxLength(128);
            entity.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.Endpoint).IsUnique();
            entity.HasIndex(x => x.UserId);
            entity.HasIndex(x => x.OrderId);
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
            entity.Property(product => product.TrackStock).HasColumnName("track_stock");
            entity.Property(product => product.IsActive).HasColumnName("is_active");
            entity.Property(product => product.Stock).HasColumnName("stock").IsRequired();
            entity.Property(product => product.MinimumStock).HasColumnName("minimum_stock").IsRequired();
            entity.Property(product => product.ImageUrl).HasColumnName("image_url").HasMaxLength(2048);
            entity.Property(product => product.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(product => product.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(product => product.IsDeleted).HasColumnName("is_deleted").IsRequired();
            entity.Property(product => product.ClientRequestId).HasColumnName("client_request_id");
            entity.HasQueryFilter(product => !product.IsDeleted);
            entity.HasOne<Business>().WithMany().HasForeignKey(product => product.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(product => product.Category).WithMany().HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(product => new { product.BusinessId, product.UpdatedAt }).HasDatabaseName("ix_products_business_updated");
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

        builder.Entity<Purchase>(entity =>
        {
            entity.ToTable("purchases");
            entity.HasKey(purchase => purchase.Id);
            entity.Property(purchase => purchase.Id).HasColumnName("id");
            entity.Property(purchase => purchase.BusinessId).HasColumnName("business_id").IsRequired();
            entity.Property(purchase => purchase.ClientRequestId).HasColumnName("client_request_id").IsRequired();
            entity.Property(purchase => purchase.CreatedBy).HasColumnName("created_by").IsRequired();
            entity.Property(purchase => purchase.Folio).HasColumnName("folio").HasMaxLength(40).IsRequired();
            entity.Property(purchase => purchase.SupplierName).HasColumnName("supplier_name").HasMaxLength(120).IsRequired();
            entity.Property(purchase => purchase.Note).HasColumnName("note").HasMaxLength(250);
            entity.Property(purchase => purchase.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(purchase => purchase.Total).HasColumnName("total").HasPrecision(12, 2).IsRequired();
            entity.Property(purchase => purchase.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(purchase => purchase.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.HasOne<Business>().WithMany().HasForeignKey(purchase => purchase.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(purchase => purchase.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(purchase => purchase.Items).WithOne().HasForeignKey(item => item.PurchaseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(purchase => new { purchase.BusinessId, purchase.ClientRequestId })
                .IsUnique().HasDatabaseName("IX_purchases_business_id_client_request_id");
            entity.HasIndex(purchase => new { purchase.BusinessId, purchase.Folio }).IsUnique();
            entity.HasIndex(purchase => new { purchase.BusinessId, purchase.CreatedAt }).IsDescending(false, true);
        });

        builder.Entity<PurchaseItem>(entity =>
        {
            entity.ToTable("purchase_items");
            entity.HasKey(item => item.Id);
            // El identificador se genera en la entidad, no en la base.
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(item => item.PurchaseId).HasColumnName("purchase_id").IsRequired();
            entity.Property(item => item.ProductId).HasColumnName("product_id").IsRequired();
            entity.Property(item => item.ProductName).HasColumnName("product_name").HasMaxLength(160).IsRequired();
            entity.Property(item => item.Quantity).HasColumnName("quantity").IsRequired();
            entity.Property(item => item.UnitCost).HasColumnName("unit_cost").HasPrecision(12, 2).IsRequired();
            entity.Property(item => item.LineTotal).HasColumnName("line_total").HasPrecision(12, 2).IsRequired();
            entity.Property(item => item.StockApplied).HasColumnName("stock_applied").IsRequired();
            entity.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => item.PurchaseId);
        });
    }
}
