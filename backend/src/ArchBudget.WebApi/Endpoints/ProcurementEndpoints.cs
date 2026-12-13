using ArchBudget.Application.Procurement;

namespace ArchBudget.WebApi.Endpoints;

internal static class ProcurementEndpoints
{
    public static void MapProcurementEndpoints(this IEndpointRouteBuilder routes)
    {
        var versionGroup = routes.MapGroup("/api/projects/{projectId:guid}/versions/{versionId:guid}")
            .RequireAuthorization();

        versionGroup.MapGet("/resource-explosion", async (
            Guid projectId,
            Guid versionId,
            string? resourceType,
            ResourceExplosionService explosionService,
            CancellationToken cancellationToken) =>
        {
            var result = await explosionService.GetResourceExplosionAsync(
                projectId,
                versionId,
                resourceType,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        versionGroup.MapPost("/apply-supplier-quote", async (
            Guid projectId,
            Guid versionId,
            ApplySupplierQuoteRequest request,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.ApplySupplierQuoteToVersionAsync(
                projectId,
                versionId,
                request,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        var suppliersGroup = routes.MapGroup("/api/suppliers").RequireAuthorization();

        suppliersGroup.MapGet("/", async (
            string? search,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.GetSuppliersAsync(search, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        suppliersGroup.MapPost("/", async (
            CreateSupplierRequest request,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.CreateSupplierAsync(request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, s => Results.Created($"/api/suppliers/{s.Id}", s));
        });

        suppliersGroup.MapPut("/{supplierId:guid}", async (
            Guid supplierId,
            UpdateSupplierRequest request,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.UpdateSupplierAsync(supplierId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        suppliersGroup.MapDelete("/{supplierId:guid}", async (
            Guid supplierId,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.DeleteSupplierAsync(supplierId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        suppliersGroup.MapGet("/comparisons", async (
            string? resourceCode,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.GetQuoteComparisonsAsync(resourceCode, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        suppliersGroup.MapPost("/{supplierId:guid}/quotes", async (
            Guid supplierId,
            CreateSupplierQuoteRequest request,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.CreateQuoteAsync(supplierId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, q => Results.Created($"/api/suppliers/{supplierId}/quotes/{q.Id}", q));
        });

        suppliersGroup.MapPut("/{supplierId:guid}/quotes/{quoteId:guid}", async (
            Guid supplierId,
            Guid quoteId,
            UpdateSupplierQuoteRequest request,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.UpdateQuoteAsync(supplierId, quoteId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        suppliersGroup.MapDelete("/{supplierId:guid}/quotes/{quoteId:guid}", async (
            Guid supplierId,
            Guid quoteId,
            SupplierService supplierService,
            CancellationToken cancellationToken) =>
        {
            var result = await supplierService.DeleteQuoteAsync(supplierId, quoteId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });
    }
}
