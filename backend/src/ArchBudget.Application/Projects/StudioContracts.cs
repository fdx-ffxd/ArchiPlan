namespace ArchBudget.Application.Projects;

public sealed record StudioProfileDto(
    Guid Id,
    Guid TenantId,
    string StudioName,
    string? ProfessionalLicense,
    string? Address,
    string? Phone,
    string? Email,
    bool HasLogo,
    string? LogoFileName,
    string? LogoContentType,
    string? DefaultPaymentTerms,
    string? DefaultExclusions,
    string? DefaultFooterText,
    DateTimeOffset UpdatedAtUtc);

public sealed record UpdateStudioProfileRequest(
    string StudioName,
    string? ProfessionalLicense,
    string? Address,
    string? Phone,
    string? Email,
    string? DefaultPaymentTerms,
    string? DefaultExclusions,
    string? DefaultFooterText);

public sealed record StoredLogoContent(
    byte[] Bytes,
    string ContentType,
    string FileName);
