using Coworking.Api.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Coworking.Api.Infrastructure;

public sealed class CoworkingDbContext(DbContextOptions<CoworkingDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Space> Spaces => Set<Space>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Tariff> Tariffs => Set<Tariff>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingSlot> BookingSlots => Set<BookingSlot>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<RoomTable> RoomTables => Set<RoomTable>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<EventType> EventTypes => Set<EventType>();
    public DbSet<CoworkingEvent> Events => Set<CoworkingEvent>();
    public DbSet<EventRegistration> EventRegistrations => Set<EventRegistration>();
    public DbSet<ExtraService> ExtraServices => Set<ExtraService>();
    public DbSet<BookingExtra> BookingExtras => Set<BookingExtra>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationChannel> NotificationChannels => Set<NotificationChannel>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<IdentityRole>().ToTable("Roles");
        builder.Entity<Space>(e => { e.ToTable("Rooms"); e.Property(x => x.Name).HasMaxLength(160); e.Property(x => x.Kind).HasMaxLength(40); e.HasOne(x => x.RoomType).WithMany(x => x.Rooms).HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<RoomType>(e => { e.ToTable("Room_Types"); e.Property(x => x.Name).HasMaxLength(80); e.HasIndex(x => x.Name).IsUnique(); });
        builder.Entity<RoomTable>(e => { e.ToTable("RoomTables"); e.Property(x => x.Name).HasMaxLength(120); e.HasOne(x => x.Room).WithMany(x => x.Tables).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<Resource>(e => { e.Property(x => x.Name).HasMaxLength(120); e.Property(x => x.Kind).HasMaxLength(40); e.HasOne(x => x.Tariff).WithMany(x => x.Resources).HasForeignKey(x => x.TariffId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.Room).WithMany(x => x.Resources).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade); e.HasOne(x => x.Table).WithMany(x => x.Resources).HasForeignKey(x => x.TableId).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.TableId, x.SeatNumber }).IsUnique(); });
        builder.Entity<Booking>(e => { e.Property(x => x.Status).HasMaxLength(20); e.Property(x => x.StartUtc).HasConversion(UtcConverter); e.Property(x => x.EndUtc).HasConversion(UtcConverter); e.HasOne(x => x.Resource).WithMany(x => x.Bookings).HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.UserId, x.StartUtc }); });
        builder.Entity<BookingSlot>(e => { e.Property(x => x.StartUtc).HasConversion(UtcConverter); e.HasIndex(x => new { x.ResourceId, x.StartUtc }).IsUnique(); e.HasOne(x => x.Booking).WithMany(x => x.Slots).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade); e.HasOne<Resource>().WithMany().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<Review>(e => { e.ToTable("Reviews"); e.Property(x => x.CreatedUtc).HasConversion(UtcConverter); e.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.SetNull); e.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull); });
        builder.Entity<EventType>(e => { e.ToTable("Event_Types"); e.Property(x => x.Name).HasMaxLength(100); });
        builder.Entity<CoworkingEvent>(e => { e.ToTable("Events"); e.Property(x => x.Name).HasMaxLength(160); e.Property(x => x.StartUtc).HasConversion(UtcConverter); e.Property(x => x.EndUtc).HasConversion(UtcConverter); e.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.EventType).WithMany(x => x.Events).HasForeignKey(x => x.EventTypeId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.Organizer).WithMany().HasForeignKey(x => x.OrganizerId).OnDelete(DeleteBehavior.SetNull); });
        builder.Entity<EventRegistration>(e => { e.ToTable("Event_Registrations"); e.Property(x => x.RegisteredUtc).HasConversion(UtcConverter); e.HasIndex(x => new { x.EventId, x.UserId }).IsUnique(); e.HasOne(x => x.Event).WithMany(x => x.Registrations).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade); e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<ExtraService>(e => { e.ToTable("Extra_Services"); e.Property(x => x.Name).HasMaxLength(120); });
        builder.Entity<BookingExtra>(e => { e.ToTable("Booking_Extras"); e.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade); e.HasOne(x => x.ExtraService).WithMany(x => x.BookingExtras).HasForeignKey(x => x.ExtraServiceId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<NotificationChannel>(e => { e.ToTable("Notification_Channels"); e.Property(x => x.Name).HasMaxLength(80); e.HasIndex(x => x.Name).IsUnique(); });
        builder.Entity<Notification>(e => { e.ToTable("Notifications"); e.Property(x => x.CreatedUtc).HasConversion(UtcConverter); e.Property(x => x.ReadUtc).HasConversion(UtcConverter); e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.NotificationChannel).WithMany(x => x.Notifications).HasForeignKey(x => x.NotificationChannelId).OnDelete(DeleteBehavior.Restrict); });
    }

    private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
        value => value.ToUniversalTime(),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
