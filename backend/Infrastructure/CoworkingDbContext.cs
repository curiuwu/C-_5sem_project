using Coworking.Api.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Space>(e => { e.Property(x => x.Name).HasMaxLength(160); e.Property(x => x.Kind).HasMaxLength(40); });
        builder.Entity<Resource>(e => { e.Property(x => x.Name).HasMaxLength(120); e.Property(x => x.Kind).HasMaxLength(40); e.HasOne(x => x.Tariff).WithMany(x => x.Resources).HasForeignKey(x => x.TariffId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<Booking>(e => { e.Property(x => x.Status).HasMaxLength(20); e.Property(x => x.StartUtc).HasConversion(UtcConverter); e.Property(x => x.EndUtc).HasConversion(UtcConverter); e.HasOne(x => x.Resource).WithMany(x => x.Bookings).HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict); e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.UserId, x.StartUtc }); });
        builder.Entity<BookingSlot>(e => { e.Property(x => x.StartUtc).HasConversion(UtcConverter); e.HasIndex(x => new { x.ResourceId, x.StartUtc }).IsUnique(); e.HasOne(x => x.Booking).WithMany(x => x.Slots).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade); e.HasOne<Resource>().WithMany().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict); });
    }

    private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
        value => value.ToUniversalTime(),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
