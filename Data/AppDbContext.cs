using Microsoft.EntityFrameworkCore;
using ShopAPI.Models;
using System.Linq;

namespace ShopAPI.Data
{
    public class AppDbContext : DbContext
    {
        private readonly StoreContext _storeContext;
        public int? CurrentStoreId => _storeContext.StoreId;

        public AppDbContext(DbContextOptions<AppDbContext> options)
            : this(options, new StoreContext())
        {
        }

        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            StoreContext storeContext)
            : base(options)
        {
            _storeContext = storeContext;
        }

        public DbSet<Store> Stores { get; set; }
        public DbSet<Product> Products { get; set; }

        public DbSet<Category> Categories { get; set; }
        public DbSet<ProductCatalogItem> ProductCatalogItems { get; set; }

       public DbSet<Sale> Sales { get; set; }

public DbSet<SaleItem> SaleItems { get; set; }

        public DbSet<Notification> Notifications { get; set; }

        // Uncomment this
        public DbSet<User> Users { get; set; }

        public DbSet<ProductRequest> ProductRequests { get; set; }
        public DbSet<ProductReservation> ProductReservations { get; set; }
        public DbSet<Pending> Pendings { get; set; }
        public DbSet<DeviceToken> DeviceTokens { get; set; }
        public DbSet<NotificationOutboxMessage> NotificationOutboxMessages { get; set; }
        public DbSet<FestivalSchedule> FestivalSchedules { get; set; }
        public DbSet<StoreMembership> StoreMemberships { get; set; }
        public DbSet<StoreJoinRequest> StoreJoinRequests { get; set; }
        public DbSet<AdminAuditLog> AdminAuditLogs { get; set; }
        public DbSet<Udhari> Udharis { get; set; }

        public override int SaveChanges()
        {
            AssignStoreToNewEntities();
            return base.SaveChanges();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            AssignStoreToNewEntities();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            AssignStoreToNewEntities();
            return base.SaveChangesAsync(cancellationToken);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            AssignStoreToNewEntities();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ProductCatalogItem>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_ProductCatalogItems_ImagePath_NotEmpty",
                    "\"ImagePath\" <> ''"));

            modelBuilder.Entity<ProductCatalogItem>()
                .HasData(ProductCatalogSeed.Items);

            modelBuilder.Entity<User>()
                .HasIndex(user => user.Email)
                .IsUnique();

            modelBuilder.Entity<Store>()
                .HasIndex(store => store.StoreCode)
                .IsUnique();

            modelBuilder.Entity<Store>()
                .HasIndex(store => store.RegistrationIdempotencyKey)
                .IsUnique()
                .HasFilter("\"RegistrationIdempotencyKey\" IS NOT NULL");

            modelBuilder.Entity<Store>()
                .HasOne(store => store.OwnerUser)
                .WithMany()
                .HasForeignKey(store => store.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StoreMembership>()
                .HasIndex(membership => new { membership.UserId, membership.StoreId })
                .IsUnique();

            modelBuilder.Entity<StoreMembership>()
                .HasOne(membership => membership.User)
                .WithMany()
                .HasForeignKey(membership => membership.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StoreMembership>()
                .HasOne(membership => membership.Store)
                .WithMany(store => store.Memberships)
                .HasForeignKey(membership => membership.StoreId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StoreJoinRequest>()
                .HasIndex(request => new { request.UserId, request.StoreId })
                .IsUnique()
                .HasFilter("\"Status\" = 'Pending'");

            modelBuilder.Entity<StoreJoinRequest>()
                .HasOne(request => request.User)
                .WithMany()
                .HasForeignKey(request => request.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StoreJoinRequest>()
                .HasOne(request => request.Store)
                .WithMany(store => store.JoinRequests)
                .HasForeignKey(request => request.StoreId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<User>()
                .HasQueryFilter(user => user.StoreId == CurrentStoreId);
            modelBuilder.Entity<Category>()
                .HasQueryFilter(category => category.StoreId == CurrentStoreId);
            modelBuilder.Entity<Product>()
                .HasQueryFilter(product => product.StoreId == CurrentStoreId);
            modelBuilder.Entity<Sale>()
                .HasQueryFilter(sale => sale.StoreId == CurrentStoreId);
            modelBuilder.Entity<SaleItem>()
                .HasQueryFilter(item => item.StoreId == CurrentStoreId);
            modelBuilder.Entity<ProductRequest>()
                .HasQueryFilter(request => request.StoreId == CurrentStoreId);
            modelBuilder.Entity<ProductReservation>()
                .HasQueryFilter(reservation => reservation.StoreId == CurrentStoreId);
            modelBuilder.Entity<Pending>()
                .HasQueryFilter(pending => pending.StoreId == CurrentStoreId);
            modelBuilder.Entity<FestivalSchedule>()
                .HasQueryFilter(festival => festival.StoreId == CurrentStoreId);
            modelBuilder.Entity<Notification>()
                .HasQueryFilter(notification => notification.StoreId == CurrentStoreId);

            modelBuilder.Entity<Store>()
                .HasIndex(store => store.Code)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(user => user.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Category>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(category => category.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Product>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(product => product.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Sale>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(sale => sale.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<SaleItem>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(item => item.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ProductRequest>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(request => request.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Pending>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(pending => pending.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<FestivalSchedule>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(festival => festival.StoreId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Notification>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(notification => notification.StoreId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Product>()
        .Property(x => x.CreatedDate)
        .HasColumnType("timestamp with time zone")
        .HasConversion(
            v => v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc)
        );

            modelBuilder.Entity<ProductRequest>()
                .HasOne(pr => pr.User)
                .WithMany()
                .HasForeignKey(pr => pr.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductReservation>()
                .HasOne(reservation => reservation.User)
                .WithMany()
                .HasForeignKey(reservation => reservation.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductReservation>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(reservation => reservation.StoreId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductReservation>()
                .HasIndex(reservation => new { reservation.StoreId, reservation.Status });

            modelBuilder.Entity<ProductReservation>()
                .HasIndex(reservation => new { reservation.UserId, reservation.CreatedAt });

            modelBuilder.Entity<Notification>()
                .HasIndex(notification => new
                {
                    notification.StoreId,
                    notification.EventKey
                })
                .HasDatabaseName("IX_Notifications_StoreId_EventKey")
                .IsUnique();

            modelBuilder.Entity<ProductRequest>()
                .HasIndex(request => new
                {
                    request.StoreId,
                    request.IdempotencyKey
                })
                .HasDatabaseName("IX_ProductRequests_StoreId_IdempotencyKey")
                .IsUnique();

            modelBuilder.Entity<DeviceToken>()
                .HasIndex(deviceToken => deviceToken.TokenHash)
                .IsUnique();

            modelBuilder.Entity<DeviceToken>()
                .HasOne<User>()
                .WithMany()
                .HasForeignKey(deviceToken => deviceToken.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<NotificationOutboxMessage>()
                .HasIndex(message => new { message.NotificationId, message.DeviceTokenId })
                .IsUnique();

            modelBuilder.Entity<NotificationOutboxMessage>()
                .HasOne(message => message.Notification)
                .WithMany()
                .HasForeignKey(message => message.NotificationId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<NotificationOutboxMessage>()
                .HasOne(message => message.DeviceToken)
                .WithMany()
                .HasForeignKey(message => message.DeviceTokenId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);

            modelBuilder.Entity<NotificationOutboxMessage>()
                .HasIndex(message => new { message.NotificationId, message.Topic })
                .IsUnique()
                .HasFilter("\"Topic\" IS NOT NULL");

            modelBuilder.Entity<FestivalSchedule>()
                .HasIndex(festival => new
                {
                    festival.StoreId,
                    festival.Name,
                    festival.FestivalDate
                })
                .IsUnique();

            modelBuilder.Entity<Sale>()
                .HasIndex(sale => sale.CustomerId);

            modelBuilder.Entity<Sale>()
                .HasIndex(sale => sale.CustomerPhone);

            modelBuilder.Entity<AdminAuditLog>()
                .HasIndex(log => log.ActorUserId);

            modelBuilder.Entity<AdminAuditLog>()
                .HasIndex(log => log.CreatedAtUtc);

            modelBuilder.Entity<Sale>()
                .HasIndex(sale => sale.UserId);

            modelBuilder.Entity<Sale>()
                .HasIndex(sale => new { sale.StoreId, sale.IdempotencyKey })
                .HasDatabaseName("IX_Sales_StoreId_IdempotencyKey")
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");

            modelBuilder.Entity<Sale>()
                .HasOne(sale => sale.User)
                .WithMany()
                .HasForeignKey(sale => sale.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Udhari>()
                .HasIndex(udhari => udhari.SaleId)
                .IsUnique();

            modelBuilder.Entity<Udhari>()
                .HasIndex(udhari => new { udhari.UserId, udhari.DueDate });

            modelBuilder.Entity<Udhari>()
                .HasOne(udhari => udhari.User)
                .WithMany()
                .HasForeignKey(udhari => udhari.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Udhari>()
                .HasOne(udhari => udhari.Sale)
                .WithOne(sale => sale.Udhari)
                .HasForeignKey<Udhari>(udhari => udhari.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>().HasIndex(user => user.StoreId);
            modelBuilder.Entity<Category>().HasIndex(category => category.StoreId);
            modelBuilder.Entity<Product>().HasIndex(product => product.StoreId);
            modelBuilder.Entity<SaleItem>().HasIndex(item => item.StoreId);
            modelBuilder.Entity<ProductRequest>().HasIndex(request => request.StoreId);
            modelBuilder.Entity<ProductReservation>().HasIndex(reservation => reservation.StoreId);
            modelBuilder.Entity<Pending>().HasIndex(pending => pending.StoreId);
            modelBuilder.Entity<FestivalSchedule>().HasIndex(festival => festival.StoreId);
            modelBuilder.Entity<Notification>().HasIndex(notification => notification.StoreId);
        }

        private void AssignStoreToNewEntities()
        {
            foreach (var entry in ChangeTracker.Entries<IStoreScoped>()
                         .Where(entry => entry.State == EntityState.Added))
            {
                if (_storeContext.StoreId is int storeId)
                {
                    entry.Entity.StoreId = storeId;
                }
                else if (entry.Entity.StoreId <= 0)
                {
                    throw new InvalidOperationException(
                        "A store must be selected before creating store-scoped data.");
                }
            }
        }
    }
}
