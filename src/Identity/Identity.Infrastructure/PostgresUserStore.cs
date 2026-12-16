using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SkillPath.Identity.Application;
using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Infrastructure;

public sealed class PostgresUserStore(IdentityDbContext db) : IUserStore
{
    public Task<User?> FindByIdAsync(Guid id, CancellationToken ct)
        => db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken ct)
        => db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public async Task<(IReadOnlyList<User> Items, int Total)> ListAsync(UserFilter filter, CancellationToken ct)
    {
        IQueryable<User> query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.ToUpperInvariant();
            query = query.Where(u => u.NormalizedEmail.Contains(search) || u.DisplayName.ToUpper().Contains(search));
        }
        if (filter.Role is { } role) query = query.Where(u => u.Role == role);
        if (filter.IsActive is { } active) query = query.Where(u => u.IsActive == active);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<int> CountActiveAdminsAsync(CancellationToken ct)
        => db.Users.CountAsync(u => u.IsActive && u.Role == UserRole.Administrador, ct);

    public void Add(User user) => db.Users.Add(user);
    public void AddAudit(UserAudit audit) => db.UserAudits.Add(audit);

    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new IdentityException(409, "Los datos cambiaron. Vuelve a intentar."); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            pg.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new IdentityException(409, "El registro ya existe."); }
    }

    public async Task<T> RunSerializableAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        // El usuario autenticado puede haberse cargado antes de iniciar la transacción.
        // Recargarlo dentro de la transacción evita autorizar cambios con datos obsoletos.
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await action();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
        { throw new IdentityException(409, "Conflicto concurrente. Vuelve a intentar."); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            pg.SqlState == PostgresErrorCodes.SerializationFailure)
        { throw new IdentityException(409, "Conflicto concurrente. Vuelve a intentar."); }
    }
}
