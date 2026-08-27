using E3A.Domain.Engineers;
using E3A.Domain.Identity;
using Core.Auditing.Entities;
using Core.EntityFrameworkCore.Context;
using Core.Notifications.Entities;
using Core.OTP.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace E3A.Infrastructure.Data.Context;

public class AppDbContext(DbContextOptions options, IMediator mediator) : CoreDbContext<User, Role, Guid>(options, mediator)
{
    public DbSet<Engineer> Engineers { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureEngineers(modelBuilder);

        ApplyGlobalFilterToIgnoreSoftDeletionInAllQueries(modelBuilder);
    }

    private static void ConfigureEngineers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Engineer>(builder =>
        {
            builder.Property(x => x.Slug).IsRequired().HasMaxLength(Engineer.SlugMaxLength);
            builder.HasIndex(x => x.Slug).IsUnique().HasFilter("[IsDeleted] = 0");
            builder.HasIndex(x => x.OwnerUserId);
            builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(Engineer.DisplayNameMaxLength);
            builder.Property(x => x.Description).HasMaxLength(Engineer.DescriptionMaxLength);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
            builder.Property(x => x.Tags)
                   .HasConversion(
                       v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                       v => JsonSerializer.Deserialize<List<string>>(v, JsonSerializerOptions.Default) ?? new List<string>())
                   .HasMaxLength(400);
        });
    }

    /// <summary>
    /// Every soft-deletable entity is registered here. Filtering deleted rows
    /// inside a query instead means this registration is missing — fix it here.
    /// </summary>
    private static void ApplyGlobalFilterToIgnoreSoftDeletionInAllQueries(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasQueryFilter(x => !x.IsDeleted);
        modelBuilder.Entity<Engineer>().HasQueryFilter(x => !x.IsDeleted);
    }
}
