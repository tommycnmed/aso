using AppCore.Application.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces
{
    public interface IApplicationUnitOfWork : IDisposable
    {
        IGenericRepository<T> Repository<T>() where T : class;

        Task<bool> SaveChangesAsync();

        bool SaveChanges();

        int ExecuteSqlCommand(string sql, params object[] parameters);

        Task<int> ExecuteSqlCommandAsync(string sql, params object[] parameters);

        IQueryable<T> SqlQueryRaw<T>(string sql, params object[] parameters) where T : class;

        Task<IDbContextTransaction> BeginTransactionAsync();
    }
}