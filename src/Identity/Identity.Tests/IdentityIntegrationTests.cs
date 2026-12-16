using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using SkillPath.Identity.Application;
using Xunit;

namespace SkillPath.Identity.Tests;

public sealed class IdentityIntegrationTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task RegisterLoginProfileAndAdminLifecycle()
    {
        var connection = Environment.GetEnvironmentVariable("IDENTITY_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connection),
            "Configura IDENTITY_TEST_CONNECTION apuntando a una base PostgreSQL de pruebas vacía.");
        var adminEmail = $"admin-{Guid.NewGuid():N}@example.invalid";
        var studentEmail = $"student-{Guid.NewGuid():N}@example.invalid";
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using var rsa = RSA.Create(2048);
        var variables = new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__Identity"] = connection,
            ["Jwt__PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem(),
            ["Database__ApplyMigrationsOnStartup"] = "true",
            ["BootstrapAdmin__Enabled"] = "true",
            ["BootstrapAdmin__Email"] = adminEmail,
            ["BootstrapAdmin__Password"] = password
        };
        var original = variables.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var (key, value) in variables) Environment.SetEnvironmentVariable(key, value);
            using var factory = new WebApplicationFactory<Program>();
            using var client = factory.CreateClient();

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            var registration = await client.PostAsJsonAsync("/api/auth/register",
                new { email = studentEmail, password, displayName = "Alumno demo", role = "Administrador" });
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            var registered = (await registration.Content.ReadFromJsonAsync<UserResponse>())!;
            Assert.Equal("Alumno", registered.Role);
            Assert.NotEqual(Guid.Empty, registered.UserId);

            var duplicate = await client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest(studentEmail.ToUpperInvariant(), password, "Duplicado"));
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest(studentEmail, "incorrect"))).StatusCode);

            var student = await Login(client, studentEmail, password);
            Authorize(client, student);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/users")).StatusCode);
            var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me");
            Assert.Equal(registered.UserId, me!.UserId);
            var renamed = await client.PatchAsJsonAsync("/api/auth/me", new UpdateProfileRequest("Nombre actualizado"));
            Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
            Assert.Equal("Nombre actualizado", (await renamed.Content.ReadFromJsonAsync<UserResponse>())!.DisplayName);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/users/{registered.UserId}/status")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/users/{Guid.NewGuid()}/status")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);

            client.DefaultRequestHeaders.Authorization = null;
            var admin = await Login(client, adminEmail, password);
            Assert.Equal("Administrador", admin.Role);
            Authorize(client, admin);
            var users = await client.GetFromJsonAsync<UserPage>("/api/users?role=Alumno&page=1&pageSize=20");
            Assert.Contains(users!.Items, u => u.UserId == registered.UserId);
            Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/users/{registered.UserId}/role",
                new ChangeRoleRequest("Profesor"))).StatusCode);

            Authorize(client, student); // El token anterior ya no representa el rol vigente.
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            client.DefaultRequestHeaders.Authorization = null;
            var professor = await Login(client, studentEmail, password);
            Assert.Equal("Profesor", professor.Role);

            Authorize(client, admin);
            Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/users/{registered.UserId}/status",
                new ChangeStatusRequest(false))).StatusCode);
            Authorize(client, professor);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            client.DefaultRequestHeaders.Authorization = null;
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest(studentEmail, password))).StatusCode);
        }
        finally
        {
            foreach (var (key, value) in original) Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static async Task<AccessTokenResponse> Login(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    private static void Authorize(HttpClient client, AccessTokenResponse token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
}
