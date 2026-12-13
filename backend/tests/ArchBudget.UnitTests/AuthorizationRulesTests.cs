using ArchBudget.Application.Admin;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Security;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class AuthorizationRulesTests
{
    private sealed class StubTenantContext(Guid? tenantId, Guid? userId, string? email, bool isAdmin) : ITenantContext
    {
        public Guid? TenantId => tenantId;
        public Guid? UserId => userId;
        public string? UserEmail => email;
        public bool IsPlatformAdmin => isAdmin;
    }

    private sealed class InMemoryAdminRepository(User? existingUser = null) : IAdminRepository
    {
        public Task<IReadOnlyList<Tenant>> GetTenantsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Tenant>>([]);
        public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<Tenant?>(null);
        public Task<bool> TenantCodeExistsAsync(string normalizedCode, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<User>>([]);
        public Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(existingUser?.Id == userId ? existingUser : null);
        public Task<bool> UserEmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task AddUserAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RevokeActiveRefreshTokensForUserAsync(Guid userId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public Task<IReadOnlyList<AuditLog>> GetAuditLogsAsync(AuditLogFilter filter, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AuditLog>>([]);
        public Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public void UserCreate_WhenProfessionalHasNoTenant_ThrowsArgumentException()
    {
        var act = () => User.Create(
            "prof@estudio.com",
            "Profesional Sin Estudio",
            "hash",
            UserRole.Professional,
            tenantId: null,
            DateTimeOffset.UtcNow);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Tenant*");
    }

    [Fact]
    public async Task AdminService_WhenCalledByProfessional_ReturnsForbidden()
    {
        var professionalContext = new StubTenantContext(
            tenantId: Guid.NewGuid(),
            userId: Guid.NewGuid(),
            email: "prof@estudio.com",
            isAdmin: false);
        var service = new AdminService(new InMemoryAdminRepository(), new Pbkdf2PasswordHasher(), professionalContext);

        var tenantsResult = await service.GetTenantsAsync(CancellationToken.None);
        var usersResult = await service.GetUsersAsync(CancellationToken.None);
        var auditResult = await service.GetAuditLogsAsync(new AuditLogFilter(null, null, null, null), CancellationToken.None);

        tenantsResult.IsSuccess.Should().BeFalse();
        tenantsResult.ErrorKind.Should().Be(OperationErrorKind.Forbidden);
        usersResult.ErrorKind.Should().Be(OperationErrorKind.Forbidden);
        auditResult.ErrorKind.Should().Be(OperationErrorKind.Forbidden);
    }

    [Fact]
    public async Task AdminService_WhenAdminTriesToSuspendSelf_ReturnsValidationFailure()
    {
        var adminUser = User.Create(
            "admin@archiplan.local",
            "Admin Principal",
            "hash",
            UserRole.Admin,
            tenantId: null,
            DateTimeOffset.UtcNow);
        var adminContext = new StubTenantContext(null, adminUser.Id, adminUser.Email, isAdmin: true);
        var service = new AdminService(new InMemoryAdminRepository(adminUser), new Pbkdf2PasswordHasher(), adminContext);

        var result = await service.SetUserStatusAsync(
            adminUser.Id,
            new SetActiveStatusRequest(false),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorKind.Should().Be(OperationErrorKind.Validation);
        result.ErrorMessage.Should().Contain("propia cuenta");
    }
}
