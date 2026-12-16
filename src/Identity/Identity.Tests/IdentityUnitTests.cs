using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using SkillPath.Identity.Api;
using SkillPath.Identity.Application;
using SkillPath.Identity.Domain;
using SkillPath.Identity.Infrastructure;
using Xunit;

namespace SkillPath.Identity.Tests;

public sealed class IdentityUnitTests
{
    [Fact]
    public void NewUserHasUuidAndStudentRole()
    {
        var user = User.Create(" Student@Example.com ", " Student ", DateTimeOffset.UtcNow);
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal(UserRole.Alumno, user.Role);
        Assert.True(user.IsActive);
        Assert.Equal("STUDENT@EXAMPLE.COM", user.NormalizedEmail);
        Assert.Equal("Student", user.DisplayName);
    }

    [Fact]
    public void PasswordIsHashedAndVerified()
    {
        var user = User.Create("student@example.com", "Student", DateTimeOffset.UtcNow);
        var hasher = new IdentityPasswordService();
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        user.SetPasswordHash(hasher.Hash(user, password));
        Assert.NotEqual(password, user.PasswordHash);
        Assert.Equal(PasswordCheck.Valid, hasher.Verify(user, password));
        Assert.Equal(PasswordCheck.Failed, hasher.Verify(user, "incorrect"));
        Assert.Equal(PasswordCheck.Failed, hasher.Verify(null, password));
    }

    [Fact]
    public void RoleAndStatusChangesInvalidateAccessVersion()
    {
        var user = User.Create("student@example.com", "Student", DateTimeOffset.UtcNow);
        var initial = user.AccessVersion;
        user.Rename("New name", DateTimeOffset.UtcNow);
        Assert.Equal(initial, user.AccessVersion);
        user.ChangeRole(UserRole.Profesor, DateTimeOffset.UtcNow);
        Assert.NotEqual(initial, user.AccessVersion);
        var promoted = user.AccessVersion;
        user.ChangeStatus(false, DateTimeOffset.UtcNow);
        Assert.NotEqual(promoted, user.AccessVersion);
        Assert.False(user.IsActive);
    }

    [Fact]
    public void JwtUsesAgreedIssuerAudienceRoleAndSignature()
    {
        using var rsa = RSA.Create(2048);
        using var keys = new JwtSigningMaterial(rsa.ExportPkcs8PrivateKeyPem());
        var user = User.Create("student@example.com", "Student", DateTimeOffset.UtcNow);
        var issued = new JwtTokenIssuer(keys, TimeProvider.System).Issue(user);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(issued.AccessToken, keys.ValidationParameters(), out var validated);
        var jwt = Assert.IsType<JwtSecurityToken>(validated);

        Assert.Equal("RS256", jwt.Header.Alg);
        Assert.Equal("skillpath-identity", jwt.Issuer);
        Assert.Contains("skillpath-api", jwt.Audiences);
        Assert.Equal(user.Id.ToString(), principal.FindFirst("sub")?.Value);
        Assert.Equal(user.AccessVersion.ToString(), principal.FindFirst("ver")?.Value);
        Assert.True(principal.IsInRole("Alumno"));
        Assert.Equal(900, issued.ExpiresIn);
        var wrongAudience = keys.ValidationParameters();
        wrongAudience.ValidAudience = "different-service";
        Assert.ThrowsAny<SecurityTokenException>(() => handler.ValidateToken(issued.AccessToken, wrongAudience, out _));
    }
}
