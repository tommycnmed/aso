using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Contexts
{
    public class ApplicationUnitOfWork(ApplicationDbContext dbContext, ITenantContext tenantContext) : IApplicationUnitOfWork
    {
        private readonly Dictionary<Type, object> _repositories = new();

        public ApplicationDbContext Context => dbContext;

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (_repositories.ContainsKey(typeof(T)))
            {
                return (IGenericRepository<T>)_repositories[typeof(T)];
            }

            var repository = new GenericRepository<T>(dbContext, tenantContext);
            _repositories.Add(typeof(T), repository);
            return repository;
        }

        public int ExecuteSqlCommand(string sql, params object[] parameters) => dbContext.Database.ExecuteSqlRaw(sql, parameters);

        public async Task<int> ExecuteSqlCommandAsync(string sql, params object[] parameters) => await dbContext.Database.ExecuteSqlRawAsync(sql, parameters);

        public IQueryable<T> SqlQueryRaw<T>(string sql, params object[] parameters) where T : class => dbContext.Database.SqlQueryRaw<T>(sql, parameters).AsQueryable();

        public async Task<bool> SaveChangesAsync()
        {
            return await dbContext.SaveChangesAsync() > 0;
        }

        public bool SaveChanges()
        {
            return dbContext.SaveChanges() > 0;
        }

        public async Task<IDbContextTransaction> BeginTransactionAsync()
        {
            return await dbContext.Database.BeginTransactionAsync();
        }

        public void Dispose()
        {
            dbContext.Dispose();
        }
    }
}