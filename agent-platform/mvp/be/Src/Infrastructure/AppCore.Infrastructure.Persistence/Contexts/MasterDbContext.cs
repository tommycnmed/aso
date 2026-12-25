using AppCore.Application.Interfaces;
using AppCore.Domain.Common;
using AppCore.Domain.Entities.Masters;
using AppCore.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Contexts
{
    public class MasterDbContext : DbContext
    {
        private readonly IAuthenticatedUserService? authenticatedUser;

        public MasterDbContext(DbContextOptions<MasterDbContext> options)
            : base(options)
        {
        }

        public MasterDbContext(DbContextOptions<MasterDbContext> options, IAuthenticatedUserService authenticatedUser)
            : base(options)
        {
            this.authenticatedUser = authenticatedUser;
        }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<IntegrationSetting> IntegrationSettings => Set<IntegrationSetting>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Tenant>(e =>
            {
                e.ToTable("tenants");
                e.HasIndex(x => x.Code).IsUnique();
                e.HasIndex(x => x.Status);
                e.Property(x => x.FeatureFlags).HasColumnType("jsonb");
            });

            builder.Entity<Permission>(e =>
            {
                e.ToTable("permissions");
                e.HasIndex(x => new { x.Resource, x.Action }).IsUnique();
            });

            builder.Entity<IntegrationSetting>(e =>
            {
                e.ToTable("integration_settings");
                e.HasIndex(x => x.Key).IsUnique();
            });
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = new())
        {
            if (authenticatedUser != null)
            {
                ChangeTracker.ApplyAuditing(authenticatedUser);
            }
            return base.SaveChangesAsync(cancellationToken);
        }

        public override int SaveChanges()
        {
            if (authenticatedUser != null)
            {
                ChangeTracker.ApplyAuditing(authenticatedUser);
            }
            return base.SaveChanges();
        }
    }
}
