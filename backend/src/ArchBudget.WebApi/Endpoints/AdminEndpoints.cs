using ArchBudget.Application.Admin;

namespace ArchBudget.WebApi.Endpoints;

internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/admin")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/tenants", async (
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.GetTenantsAsync(cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/tenants", async (
            CreateTenantRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.CreateTenantAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                tenant => Results.Created($"/api/admin/tenants/{tenant.Id}", tenant));
        });

        group.MapPut("/tenants/{id:guid}", async (
            Guid id,
            UpdateTenantRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.UpdateTenantAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPatch("/tenants/{id:guid}/status", async (
            Guid id,
            SetActiveStatusRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.SetTenantStatusAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/users", async (
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.GetUsersAsync(cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/users", async (
            CreateUserRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.CreateUserAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                user => Results.Created($"/api/admin/users/{user.Id}", user));
        });

        group.MapPut("/users/{id:guid}", async (
            Guid id,
            UpdateUserRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.UpdateUserAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPatch("/users/{id:guid}/status", async (
            Guid id,
            SetActiveStatusRequest request,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var result = await adminService.SetUserStatusAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/audit-logs", async (
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            Guid? userId,
            string? userEmail,
            int? limit,
            AdminService adminService,
            CancellationToken cancellationToken) =>
        {
            var filter = new AuditLogFilter(fromUtc, toUtc, userId, userEmail, limit ?? 100);
            var result = await adminService.GetAuditLogsAsync(filter, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}
