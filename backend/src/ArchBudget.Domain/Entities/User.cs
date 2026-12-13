using System.Text.RegularExpressions;
using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed partial class User : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Tenant? Tenant { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private User()
    {
    }

    public static User Create(
        string email,
        string fullName,
        string passwordHash,
        UserRole role,
        Guid? tenantId,
        DateTimeOffset createdAtUtc)
    {
        var normalizedEmail = NormalizeEmail(email);
        var normalizedName = NormalizeFullName(fullName);
        ValidatePasswordHash(passwordHash);
        ValidateRoleTenantConstraint(role, tenantId);

        return new User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = normalizedEmail,
            FullName = normalizedName,
            PasswordHash = passwordHash,
            Role = role,
            IsActive = true,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateProfile(
        string fullName,
        UserRole role,
        Guid? tenantId,
        bool isActive,
        DateTimeOffset updatedAtUtc)
    {
        ValidateRoleTenantConstraint(role, tenantId);
        FullName = NormalizeFullName(fullName);
        Role = role;
        TenantId = tenantId;
        IsActive = isActive;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ChangePasswordHash(string newPasswordHash, DateTimeOffset updatedAtUtc)
    {
        ValidatePasswordHash(newPasswordHash);
        PasswordHash = newPasswordHash;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void SetActive(bool isActive, DateTimeOffset updatedAtUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = updatedAtUtc;
    }

    private static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("El correo electrónico es obligatorio.", nameof(email));
        }

        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > 256 || !EmailRegex().IsMatch(normalized))
        {
            throw new ArgumentException("El correo electrónico no tiene un formato válido.", nameof(email));
        }

        return normalized;
    }

    private static string NormalizeFullName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new ArgumentException("El nombre completo es obligatorio.", nameof(fullName));
        }

        var trimmed = fullName.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("El nombre completo no puede superar los 200 caracteres.", nameof(fullName));
        }

        return trimmed;
    }

    private static void ValidatePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ArgumentException("El hash de contraseña es obligatorio.", nameof(passwordHash));
        }
    }

    private static void ValidateRoleTenantConstraint(UserRole role, Guid? tenantId)
    {
        if (role == UserRole.Professional && !tenantId.HasValue)
        {
            throw new ArgumentException(
                "Un usuario profesional debe estar asociado a un estudio (Tenant).",
                nameof(tenantId));
        }
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();
}
