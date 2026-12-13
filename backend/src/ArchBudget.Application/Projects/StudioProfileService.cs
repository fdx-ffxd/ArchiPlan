using System.Text;
using System.Text.RegularExpressions;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Projects;

public sealed class StudioProfileService(
    IStudioProfileRepository repository,
    IStudioLogoStorage logoStorage,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<StudioProfileDto>> GetProfileAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.TenantId.HasValue)
        {
            return OperationResult.Failure<StudioProfileDto>(
                OperationErrorKind.Forbidden,
                "La configuración del estudio requiere una sesión asociada a un estudio (Tenant).");
        }

        var tenantId = tenantContext.TenantId.Value;
        var profile = await repository.GetByTenantIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            var tenant = await repository.GetTenantByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
            profile = StudioProfile.Create(
                tenantId,
                tenant?.Name ?? "Estudio de Arquitectura",
                professionalLicense: null,
                address: null,
                phone: null,
                email: tenantContext.UserEmail,
                defaultPaymentTerms: "Anticipo 30%, saldo contra certificados mensuales de avance.",
                defaultExclusions: "No incluye derechos municipales, conexiones definitivas ni tareas no especificadas.",
                defaultFooterText: "Presupuesto técnico sujeto a condiciones comerciales y vigencia indicada.",
                DateTimeOffset.UtcNow);
            await repository.AddAsync(profile, cancellationToken).ConfigureAwait(false);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(Map(profile));
    }

    public async Task<OperationResult<StudioProfileDto>> UpdateProfileAsync(
        UpdateStudioProfileRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.TenantId.HasValue)
        {
            return OperationResult.Failure<StudioProfileDto>(
                OperationErrorKind.Forbidden,
                "La configuración del estudio requiere una sesión asociada a un estudio (Tenant).");
        }

        var tenantId = tenantContext.TenantId.Value;
        var nowUtc = DateTimeOffset.UtcNow;
        var profile = await repository.GetByTenantIdAsync(tenantId, cancellationToken).ConfigureAwait(false);

        try
        {
            if (profile is null)
            {
                profile = StudioProfile.Create(
                    tenantId,
                    request.StudioName,
                    request.ProfessionalLicense,
                    request.Address,
                    request.Phone,
                    request.Email,
                    request.DefaultPaymentTerms,
                    request.DefaultExclusions,
                    request.DefaultFooterText,
                    nowUtc);
                await repository.AddAsync(profile, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                profile.Update(
                    request.StudioName,
                    request.ProfessionalLicense,
                    request.Address,
                    request.Phone,
                    request.Email,
                    request.DefaultPaymentTerms,
                    request.DefaultExclusions,
                    request.DefaultFooterText,
                    nowUtc);
            }
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<StudioProfileDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                tenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "STUDIO_PROFILE_UPDATED",
                nameof(StudioProfile),
                profile.Id.ToString(),
                $"Actualización de membrete del estudio '{profile.StudioName}'.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(Map(profile));
    }

    public async Task<OperationResult<StudioProfileDto>> UploadLogoAsync(
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!tenantContext.TenantId.HasValue)
        {
            return OperationResult.Failure<StudioProfileDto>(
                OperationErrorKind.Forbidden,
                "La carga de logotipo requiere una sesión asociada a un estudio (Tenant).");
        }

        try
        {
            StudioProfile.ValidateLogo(contentType, content.Length);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<StudioProfileDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (!HasValidLogoSignature(contentType, content))
        {
            return OperationResult.Failure<StudioProfileDto>(
                OperationErrorKind.Validation,
                "El contenido binario del archivo no coincide con un PNG, JPG o SVG válido.");
        }

        var profileResult = await GetProfileAsync(cancellationToken).ConfigureAwait(false);
        if (!profileResult.IsSuccess)
        {
            return profileResult;
        }

        var tenantId = tenantContext.TenantId.Value;
        var profile = (await repository.GetByTenantIdAsync(tenantId, cancellationToken).ConfigureAwait(false))!;
        var previousPath = profile.LogoStoragePath;

        var safeFileName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "logo" : fileName);
        var storagePath = await logoStorage.SaveLogoAsync(
            tenantId,
            safeFileName,
            contentType,
            content,
            cancellationToken).ConfigureAwait(false);

        var nowUtc = DateTimeOffset.UtcNow;
        profile.SetLogo(safeFileName, contentType, storagePath, nowUtc);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                tenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "STUDIO_LOGO_UPDATED",
                nameof(StudioProfile),
                profile.Id.ToString(),
                $"Logotipo actualizado ({safeFileName}, {contentType}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(previousPath) && !string.Equals(previousPath, storagePath, StringComparison.Ordinal))
        {
            await logoStorage.DeleteLogoAsync(previousPath, cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(Map(profile));
    }

    public async Task<(StudioProfileDto? Studio, StoredLogoContent? Logo)> GetProfileAndLogoForTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformAdmin && tenantContext.TenantId != tenantId)
        {
            return (null, null);
        }

        var profile = await repository.GetByTenantIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            var tenant = await repository.GetTenantByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
            if (tenant is null)
            {
                return (null, null);
            }

            var fallback = StudioProfile.Create(
                tenantId,
                tenant.Name,
                professionalLicense: null,
                address: null,
                phone: null,
                email: null,
                defaultPaymentTerms: "Anticipo 30%, saldo contra certificados mensuales de avance.",
                defaultExclusions: "No incluye derechos municipales, conexiones definitivas ni tareas no especificadas.",
                defaultFooterText: "Presupuesto técnico sujeto a condiciones comerciales y vigencia indicada.",
                DateTimeOffset.UtcNow);
            return (Map(fallback), null);
        }

        StoredLogoContent? logo = null;
        if (!string.IsNullOrWhiteSpace(profile.LogoStoragePath) && !string.IsNullOrWhiteSpace(profile.LogoContentType))
        {
            var bytes = await logoStorage.ReadLogoAsync(profile.LogoStoragePath, cancellationToken).ConfigureAwait(false);
            if (bytes is not null)
            {
                logo = new StoredLogoContent(bytes, profile.LogoContentType, profile.LogoFileName ?? "logo");
            }
        }

        return (Map(profile), logo);
    }

    public async Task<OperationResult<StoredLogoContent>> GetLogoAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.TenantId.HasValue)
        {
            return OperationResult.Failure<StoredLogoContent>(
                OperationErrorKind.Forbidden,
                "Se requiere una sesión asociada a un estudio (Tenant).");
        }

        var profile = await repository.GetByTenantIdAsync(tenantContext.TenantId.Value, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null || string.IsNullOrWhiteSpace(profile.LogoStoragePath) || string.IsNullOrWhiteSpace(profile.LogoContentType))
        {
            return OperationResult.Failure<StoredLogoContent>(
                OperationErrorKind.NotFound,
                "El estudio aún no posee logotipo cargado.");
        }

        var bytes = await logoStorage.ReadLogoAsync(profile.LogoStoragePath, cancellationToken).ConfigureAwait(false);
        if (bytes is null)
        {
            return OperationResult.Failure<StoredLogoContent>(
                OperationErrorKind.NotFound,
                "Archivo de logotipo no encontrado en almacenamiento.");
        }

        return OperationResult.Success(new StoredLogoContent(
            bytes,
            profile.LogoContentType,
            profile.LogoFileName ?? "logo"));
    }

    private static bool HasValidLogoSignature(string contentType, byte[] bytes)
    {
        var normalized = contentType.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "image/png", StringComparison.Ordinal))
        {
            return bytes.Length >= 8
                && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
        }

        if (string.Equals(normalized, "image/jpeg", StringComparison.Ordinal))
        {
            return bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        }

        if (string.Equals(normalized, "image/svg+xml", StringComparison.Ordinal))
        {
            var text = Encoding.UTF8.GetString(bytes);
            if (!text.Contains("<svg", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (text.Contains("<script", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<!ENTITY", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<foreignObject", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<iframe", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<object", StringComparison.OrdinalIgnoreCase)
                || text.Contains("<embed", StringComparison.OrdinalIgnoreCase)
                || text.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
                || text.Contains("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Reject any inline DOM event handler attributes (e.g. onload=, onerror=, onclick=)
            if (Regex.IsMatch(text, @"\bon[a-z]+\s*=", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200)))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private static StudioProfileDto Map(StudioProfile p) =>
        new(
            p.Id,
            p.TenantId!.Value,
            p.StudioName,
            p.ProfessionalLicense,
            p.Address,
            p.Phone,
            p.Email,
            HasLogo: !string.IsNullOrWhiteSpace(p.LogoStoragePath),
            p.LogoFileName,
            p.LogoContentType,
            p.DefaultPaymentTerms,
            p.DefaultExclusions,
            p.DefaultFooterText,
            p.UpdatedAtUtc);
}
