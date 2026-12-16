using System.Security.Cryptography;
using ComplaintsAPI.Infrastructure.Complaints;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ComplaintsAPI.Infrastructure.LocalIdentity;

internal sealed class LocalAccounts(
    ComplaintsDbContext dbContext,
    IPasswordHasher<LocalAccount> passwordHasher)
{
    public const string EmailIndex = "ux_local_accounts_normalized_email";
    private static readonly LocalAccount MissingAccount = new(Guid.Empty, "", "", "");
    private static readonly string MissingPasswordHash = new PasswordHasher<LocalAccount>()
        .HashPassword(MissingAccount, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    public async Task<LocalAccount?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        var account = await FindByEmailAsync(email, cancellationToken);
        var checkedAccount = account ?? MissingAccount;
        var result = passwordHasher.VerifyHashedPassword(
            checkedAccount, account?.PasswordHash ?? MissingPasswordHash, password);

        if (account is null || result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.SetPasswordHash(passwordHasher.HashPassword(account, password));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return account;
    }

    public async Task<LocalAccount?> CreateAsync(
        string email, string password, string role, CancellationToken cancellationToken)
    {
        var account = new LocalAccount(Guid.NewGuid(), email.Trim(), NormalizeEmail(email), role);
        account.SetPasswordHash(passwordHasher.HashPassword(account, password));
        dbContext.LocalAccounts.Add(account);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return account;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: EmailIndex })
        {
            dbContext.Entry(account).State = EntityState.Detached;
            return null;
        }
    }

    public async Task ProvisionAdministratorAsync(string email, string password, CancellationToken cancellationToken)
    {
        var account = await CreateAsync(email, password, "Administrador", cancellationToken)
            ?? await FindByEmailAsync(email, cancellationToken);

        if (account?.Role != "Administrador")
        {
            throw new InvalidOperationException("El correo indicado ya está asignado a una cuenta sin ese rol.");
        }
    }

    private Task<LocalAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        return dbContext.LocalAccounts.SingleOrDefaultAsync(
            account => account.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}
