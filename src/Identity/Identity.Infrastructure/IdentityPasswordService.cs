using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SkillPath.Identity.Application;
using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Infrastructure;

public sealed class IdentityPasswordService : IPasswordService
{
    private readonly PasswordHasher<User> hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 210_000
    }));
    private readonly User dummyUser = User.Create("unused@example.invalid", "unused", DateTimeOffset.UtcNow);
    private readonly string dummyHash;

    public IdentityPasswordService()
    {
        dummyHash = hasher.HashPassword(dummyUser, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    }

    public string Hash(User user, string password) => hasher.HashPassword(user, password);

    public PasswordCheck Verify(User? user, string password)
    {
        var result = hasher.VerifyHashedPassword(user ?? dummyUser, user?.PasswordHash ?? dummyHash, password);
        if (user is null) return PasswordCheck.Failed;
        return result switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Valid,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.NeedsRehash,
            _ => PasswordCheck.Failed
        };
    }
}
