using ArchBudget.Application.Projects;

namespace ArchBudget.WebApi.Endpoints;

internal static class StudioEndpoints
{
    public static void MapStudioEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/studio").RequireAuthorization();

        group.MapGet("/profile", async (
            StudioProfileService studioService,
            CancellationToken cancellationToken) =>
        {
            var result = await studioService.GetProfileAsync(cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/profile", async (
            UpdateStudioProfileRequest request,
            StudioProfileService studioService,
            CancellationToken cancellationToken) =>
        {
            var result = await studioService.UpdateProfileAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/profile/logo", async (
            IFormFile file,
            StudioProfileService studioService,
            CancellationToken cancellationToken) =>
        {
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { error = "Debe adjuntar un archivo de logotipo." });
            }

            if (file.Length > Domain.Entities.StudioProfile.MaxLogoSizeBytes)
            {
                return Results.BadRequest(new { error = "El logotipo supera el tamaño máximo permitido de 2 MB." });
            }

            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);

            var result = await studioService.UploadLogoAsync(
                file.FileName,
                file.ContentType,
                stream.ToArray(),
                cancellationToken).ConfigureAwait(false);

            return ResultMapper.ToHttpResult(result);
        }).DisableAntiforgery();

        group.MapGet("/profile/logo", async (
            HttpContext httpContext,
            StudioProfileService studioService,
            CancellationToken cancellationToken) =>
        {
            var result = await studioService.GetLogoAsync(cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                return ResultMapper.ToHttpResult(result);
            }

            httpContext.Response.Headers["Content-Security-Policy"] =
                "default-src 'none'; style-src 'unsafe-inline'; sandbox";
            return Results.File(result.Value.Bytes, result.Value.ContentType, result.Value.FileName);
        });
    }
}
