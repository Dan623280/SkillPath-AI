using System.Net.Mail;
using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Application;

public sealed class IdentityService(IUserStore users, IPasswordService passwords,
    IAccessTokenIssuer tokens, TimeProvider clock)
{
    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = ValidateEmail(request.Email);
        var name = ValidateName(request.DisplayName);
        ValidateNewPassword(request.Password);
        var user = User.Create(email, name, clock.GetUtcNow());
        if (await users.FindByEmailAsync(user.NormalizedEmail, ct) is not null)
            throw new IdentityException(409, "No se puede registrar ese correo.");
        user.SetPasswordHash(passwords.Hash(user, request.Password!));
        users.Add(user);
        await users.SaveAsync(ct);
        return UserResponse.From(user);
    }

    public async Task<AccessTokenResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254 ||
            string.IsNullOrEmpty(request.Password) || request.Password.Length > 128)
            throw InvalidCredentials();
        var user = await users.FindByEmailAsync(User.NormalizeEmail(request.Email), ct);
        var check = passwords.Verify(user, request.Password);
        if (user is null || !user.IsActive || check == PasswordCheck.Failed)
            throw InvalidCredentials();
        if (check == PasswordCheck.NeedsRehash)
        {
            user.SetPasswordHash(passwords.Hash(user, request.Password));
            await users.SaveAsync(ct);
        }
        return tokens.Issue(user);
    }

    public async Task<UserResponse> GetAsync(Guid id, CancellationToken ct)
        => UserResponse.From(await FindAsync(id, ct));

    public async Task<StatusResponse> GetStatusAsync(Guid id, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        return new(user.Id, user.IsActive, user.Role.ToString());
    }

    public async Task<UserResponse> UpdateProfileAsync(Guid id, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        if (!user.IsActive) throw new IdentityException(401, "Cuenta no disponible.");
        user.Rename(ValidateName(request.DisplayName), clock.GetUtcNow());
        await users.SaveAsync(ct);
        return UserResponse.From(user);
    }

    public async Task<UserPage> ListAsync(string? search, string? role, bool? isActive,
        int page, int pageSize, CancellationToken ct)
    {
        if (page < 1 || page > 10000 || pageSize < 1 || pageSize > 100)
            throw new IdentityException(400, "Paginación inválida.");
        if (search?.Length > 254) throw new IdentityException(400, "Búsqueda demasiado extensa.");
        var filter = new UserFilter(search?.Trim(), role is null ? null : ParseRole(role), isActive, page, pageSize);
        var result = await users.ListAsync(filter, ct);
        return new(result.Items.Select(UserResponse.From).ToList(), page, pageSize, result.Total);
    }

    public Task<UserResponse> ChangeRoleAsync(Guid actorId, Guid targetId, ChangeRoleRequest request, CancellationToken ct)
        => ChangeAccessAsync(actorId, targetId, ParseRole(request.Role), null, ct);

    public Task<UserResponse> ChangeStatusAsync(Guid actorId, Guid targetId, ChangeStatusRequest request, CancellationToken ct)
        => ChangeAccessAsync(actorId, targetId, null,
            request.IsActive ?? throw new IdentityException(400, "isActive es obligatorio."), ct);

    private Task<UserResponse> ChangeAccessAsync(Guid actorId, Guid targetId, UserRole? newRole,
        bool? newStatus, CancellationToken ct)
        => users.RunSerializableAsync(async () =>
        {
            var actor = await FindAsync(actorId, ct);
            if (!actor.IsActive || actor.Role != UserRole.Administrador)
                throw new IdentityException(403, "Operación no autorizada.");
            if (actorId == targetId)
                throw new IdentityException(409, "No puedes cambiar tu propio rol o estado.");
            var target = await FindAsync(targetId, ct);
            if (target.IsActive && target.Role == UserRole.Administrador &&
                (newStatus == false || (newRole.HasValue && newRole != UserRole.Administrador)) &&
                await users.CountActiveAdminsAsync(ct) <= 1)
                throw new IdentityException(409, "Debe permanecer un administrador activo.");

            var now = clock.GetUtcNow();
            if (newRole is { } role && role != target.Role)
            {
                users.AddAudit(new(actorId, targetId, "role_changed", target.Role.ToString(), role.ToString(), now));
                target.ChangeRole(role, now);
            }
            if (newStatus is { } active && active != target.IsActive)
            {
                users.AddAudit(new(actorId, targetId, "status_changed", target.IsActive.ToString(), active.ToString(), now));
                target.ChangeStatus(active, now);
            }
            await users.SaveAsync(ct);
            return UserResponse.From(target);
        }, ct);

    public async Task<bool> ValidateSessionAsync(Guid id, string? role, Guid accessVersion, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id, ct);
        return user is not null && user.IsActive && user.Role.ToString() == role && user.AccessVersion == accessVersion;
    }

    // Solo llamado desde el arranque con configuración privada, nunca desde HTTP.
    public async Task BootstrapAdminAsync(string? email, string? password, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Configura el correo y la contraseña del administrador inicial.");
        var validatedEmail = ValidateEmail(email);
        ValidateNewPassword(password);
        await users.RunSerializableAsync(async () =>
        {
            if (await users.CountActiveAdminsAsync(ct) > 0) return false;
            var existing = await users.FindByEmailAsync(User.NormalizeEmail(validatedEmail), ct);
            if (existing is not null)
                throw new InvalidOperationException("El correo inicial ya existe; no se elevará su rol automáticamente.");
            var admin = User.Create(validatedEmail, "Administrador inicial", clock.GetUtcNow(), UserRole.Administrador);
            admin.SetPasswordHash(passwords.Hash(admin, password));
            users.Add(admin);
            await users.SaveAsync(ct);
            return true;
        }, ct);
    }

    private async Task<User> FindAsync(Guid id, CancellationToken ct)
        => await users.FindByIdAsync(id, ct) ?? throw new IdentityException(404, "Usuario no encontrado.");

    private static IdentityException InvalidCredentials() => new(401, "Credenciales inválidas.");

    private static string ValidateEmail(string? email)
    {
        var value = email?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 254 ||
            !MailAddress.TryCreate(value, out var parsed) || parsed.Address != value)
            throw new IdentityException(400, "Correo electrónico inválido.");
        return value;
    }

    private static string ValidateName(string? name)
    {
        var value = name?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 120)
            throw new IdentityException(400, "El nombre debe contener entre 1 y 120 caracteres.");
        return value;
    }

    private static void ValidateNewPassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
            throw new IdentityException(400, "La contraseña debe contener entre 12 y 128 caracteres.");
    }

    private static UserRole ParseRole(string? role)
    {
        if (role is null || !Enum.TryParse<UserRole>(role, ignoreCase: false, out var parsed) ||
            !Enum.IsDefined(parsed) || parsed.ToString() != role)
            throw new IdentityException(400, "Rol inválido. Usa Alumno, Profesor o Administrador.");
        return parsed;
    }
}
