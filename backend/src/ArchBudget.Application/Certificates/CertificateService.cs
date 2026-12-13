using ArchBudget.Application.Common;
using ArchBudget.Application.Economics;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Certificates;

public sealed class CertificateService(
    ICertificateRepository certificateRepository,
    IProjectRepository projectRepository,
    IEconomicsRepository economicsRepository,
    IStudioProfileRepository studioProfileRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<WorkCertificateDto>>> GetCertificatesAsync(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var list = await certificateRepository.GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success<IReadOnlyList<WorkCertificateDto>>(
            list.Select(MapCertificate).ToList());
    }

    public async Task<OperationResult<IReadOnlyList<CertifiableItemAvailabilityDto>>> GetCertifiableItemsAsync(
        Guid projectId,
        Guid budgetVersionId,
        CancellationToken cancellationToken)
    {
        var context = await LoadCertificationContextAsync(projectId, budgetVersionId, excludeCertificateId: null, cancellationToken)
            .ConfigureAwait(false);
        if (!context.IsSuccess)
        {
            return OperationResult.Failure<IReadOnlyList<CertifiableItemAvailabilityDto>>(
                context.ErrorKind,
                context.ErrorMessage!);
        }

        var (baseVersion, approvedAdditionals, previousIssued) = context.Value;

        try
        {
            var items = WorkCertificateCalculator.BuildCertifiableItems(
                baseVersion,
                approvedAdditionals,
                previousIssued);

            return OperationResult.Success<IReadOnlyList<CertifiableItemAvailabilityDto>>(
                items.Select(i => new CertifiableItemAvailabilityDto(
                    i.ProjectItemId,
                    i.ItemCode,
                    i.ItemName,
                    i.Unit,
                    i.SourceVersionCode,
                    i.ContractQuantity,
                    i.UnitPriceSnapshot,
                    i.PreviousCertifiedQuantity,
                    i.RemainingQuantity)).ToList());
        }
        catch (InvalidOperationException ex)
        {
            return OperationResult.Failure<IReadOnlyList<CertifiableItemAvailabilityDto>>(
                OperationErrorKind.Validation,
                ex.Message);
        }
    }

    public async Task<OperationResult<WorkCertificateDto>> CreateCertificateAsync(
        Guid projectId,
        CreateCertificateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context = await LoadCertificationContextAsync(projectId, request.BudgetVersionId, excludeCertificateId: null, cancellationToken)
            .ConfigureAwait(false);
        if (!context.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(context.ErrorKind, context.ErrorMessage!);
        }

        var (baseVersion, approvedAdditionals, previousIssued) = context.Value;

        var rateResolution = await ResolveExchangeRateAsync(
            baseVersion,
            request.ExchangeRateId,
            request.AppliedExchangeRateValue,
            request.AppliedExchangeRateDate,
            request.AppliedExchangeRateType,
            cancellationToken).ConfigureAwait(false);
        if (!rateResolution.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(rateResolution.ErrorKind, rateResolution.ErrorMessage!);
        }

        var indexResolution = await ResolveIndexAdjustmentAsync(
            request.IndexType,
            request.BaseIndexPeriodId,
            request.CertIndexPeriodId,
            cancellationToken).ConfigureAwait(false);
        if (!indexResolution.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(indexResolution.ErrorKind, indexResolution.ErrorMessage!);
        }

        var sequence = await certificateRepository.GetNextSequenceNumberAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        var nowUtc = DateTimeOffset.UtcNow;

        WorkCertificate certificate;
        IReadOnlyList<WorkCertificateLine> builtLines;
        try
        {
            var (fxValue, fxDate, fxType) = rateResolution.Value;
            var (idxType, basePeriodCode, certPeriodCode, idxFactor) = indexResolution.Value;

            certificate = WorkCertificate.Create(
                baseVersion.TenantId!.Value,
                projectId,
                baseVersion.Id,
                sequence,
                request.PeriodStart,
                request.PeriodEnd,
                request.IssueDate,
                baseVersion.BaseCurrencyCode,
                baseVersion.SecondaryCurrencyCode,
                fxValue,
                fxDate,
                fxType,
                idxType,
                basePeriodCode,
                certPeriodCode,
                idxFactor,
                request.RetentionFundPercent,
                request.AdvanceDeductionPercent,
                request.ApplyProportionalIndirects,
                request.ApplyProportionalFees,
                request.Notes,
                nowUtc);

            var lineSpecs = (request.Lines ?? [])
                .Select(l => new CertificateLineRequestSpec(l.ProjectItemId, l.CurrentPeriodQuantity))
                .ToList();

            builtLines = WorkCertificateCalculator.CalculateAndApply(
                certificate,
                baseVersion,
                approvedAdditionals,
                previousIssued,
                lineSpecs);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.Validation, ex.Message);
        }

        await certificateRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                await certificateRepository.AddCertificateAsync(certificate, ct).ConfigureAwait(false);
                await certificateRepository.AddLinesAsync(builtLines, ct).ConfigureAwait(false);
                await certificateRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        certificate.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "WORK_CERTIFICATE_CREATED",
                        nameof(WorkCertificate),
                        certificate.Id.ToString(),
                        $"Borrador de certificado {certificate.CertificateNumber} creado (período {certificate.PeriodStart:yyyy-MM-dd} a {certificate.PeriodEnd:yyyy-MM-dd}, neto {certificate.NetPayablePrimary:F4}).",
                        nowUtc),
                    ct).ConfigureAwait(false);
                await certificateRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapCertificate(certificate));
    }

    public async Task<OperationResult<WorkCertificateDto>> UpdateCertificateAsync(
        Guid projectId,
        Guid certificateId,
        UpdateCertificateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var certificate = await certificateRepository.GetByIdWithLinesAsync(projectId, certificateId, cancellationToken)
            .ConfigureAwait(false);
        if (certificate is null)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.NotFound, "Certificado de obra no encontrado.");
        }

        if (!certificate.IsMutable)
        {
            return OperationResult.Failure<WorkCertificateDto>(
                OperationErrorKind.Conflict,
                $"El certificado {certificate.CertificateNumber} está en estado {MapStatus(certificate.Status)} y es inmutable.");
        }

        var context = await LoadCertificationContextAsync(projectId, certificate.BudgetVersionId, certificate.Id, cancellationToken)
            .ConfigureAwait(false);
        if (!context.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(context.ErrorKind, context.ErrorMessage!);
        }

        var (baseVersion, approvedAdditionals, previousIssued) = context.Value;

        var rateResolution = await ResolveExchangeRateAsync(
            baseVersion,
            request.ExchangeRateId,
            request.AppliedExchangeRateValue,
            request.AppliedExchangeRateDate,
            request.AppliedExchangeRateType,
            cancellationToken).ConfigureAwait(false);
        if (!rateResolution.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(rateResolution.ErrorKind, rateResolution.ErrorMessage!);
        }

        var indexResolution = await ResolveIndexAdjustmentAsync(
            request.IndexType,
            request.BaseIndexPeriodId,
            request.CertIndexPeriodId,
            cancellationToken).ConfigureAwait(false);
        if (!indexResolution.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(indexResolution.ErrorKind, indexResolution.ErrorMessage!);
        }

        var oldLines = certificate.Lines.ToList();
        var nowUtc = DateTimeOffset.UtcNow;
        IReadOnlyList<WorkCertificateLine> newLines;

        try
        {
            var (fxValue, fxDate, fxType) = rateResolution.Value;
            var (idxType, basePeriodCode, certPeriodCode, idxFactor) = indexResolution.Value;

            certificate.UpdateHeader(
                request.PeriodStart,
                request.PeriodEnd,
                request.IssueDate,
                fxValue,
                fxDate,
                fxType,
                idxType,
                basePeriodCode,
                certPeriodCode,
                idxFactor,
                request.RetentionFundPercent,
                request.AdvanceDeductionPercent,
                request.ApplyProportionalIndirects,
                request.ApplyProportionalFees,
                request.Notes,
                nowUtc);

            var lineSpecs = (request.Lines ?? [])
                .Select(l => new CertificateLineRequestSpec(l.ProjectItemId, l.CurrentPeriodQuantity))
                .ToList();

            newLines = WorkCertificateCalculator.CalculateAndApply(
                certificate,
                baseVersion,
                approvedAdditionals,
                previousIssued,
                lineSpecs);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.Validation, ex.Message);
        }

        await certificateRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                certificateRepository.RemoveLines(oldLines);
                await certificateRepository.AddLinesAsync(newLines, ct).ConfigureAwait(false);
                await certificateRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapCertificate(certificate));
    }

    public async Task<OperationResult<WorkCertificateDto>> IssueCertificateAsync(
        Guid projectId,
        Guid certificateId,
        CancellationToken cancellationToken)
    {
        var certificate = await certificateRepository.GetByIdWithLinesAsync(projectId, certificateId, cancellationToken)
            .ConfigureAwait(false);
        if (certificate is null)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.NotFound, "Certificado de obra no encontrado.");
        }

        if (!certificate.IsMutable)
        {
            return OperationResult.Failure<WorkCertificateDto>(
                OperationErrorKind.Conflict,
                $"El certificado {certificate.CertificateNumber} ya está en estado {MapStatus(certificate.Status)}.");
        }

        var context = await LoadCertificationContextAsync(projectId, certificate.BudgetVersionId, certificate.Id, cancellationToken)
            .ConfigureAwait(false);
        if (!context.IsSuccess)
        {
            return OperationResult.Failure<WorkCertificateDto>(context.ErrorKind, context.ErrorMessage!);
        }

        var (baseVersion, approvedAdditionals, previousIssued) = context.Value;
        var oldLines = certificate.Lines.ToList();
        var nowUtc = DateTimeOffset.UtcNow;

        IReadOnlyList<WorkCertificateLine> recomputedLines;
        string hash;
        try
        {
            var specs = oldLines
                .Select(l => new CertificateLineRequestSpec(l.ProjectItemId, l.CurrentPeriodQuantity))
                .ToList();

            recomputedLines = WorkCertificateCalculator.CalculateAndApply(
                certificate,
                baseVersion,
                approvedAdditionals,
                previousIssued,
                specs);

            hash = WorkCertificateCalculator.ComputeSnapshotSha256(certificate);
            certificate.Issue(hash, nowUtc);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.Validation, ex.Message);
        }

        await certificateRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                certificateRepository.RemoveLines(oldLines);
                await certificateRepository.AddLinesAsync(recomputedLines, ct).ConfigureAwait(false);
                await certificateRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        certificate.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "WORK_CERTIFICATE_ISSUED",
                        nameof(WorkCertificate),
                        certificate.Id.ToString(),
                        $"Certificado {certificate.CertificateNumber} EMITIDO con hash {hash[..16]}... Neto: {certificate.BaseCurrencyCode} {certificate.NetPayablePrimary:F4}.",
                        nowUtc),
                    ct).ConfigureAwait(false);
                await certificateRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapCertificate(certificate));
    }

    public async Task<OperationResult<WorkCertificateDto>> VoidCertificateAsync(
        Guid projectId,
        Guid certificateId,
        VoidCertificateRequest? request,
        CancellationToken cancellationToken)
    {
        var certificate = await certificateRepository.GetByIdWithLinesAsync(projectId, certificateId, cancellationToken)
            .ConfigureAwait(false);
        if (certificate is null)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.NotFound, "Certificado de obra no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            certificate.Void(request?.Reason, nowUtc);
        }
        catch (InvalidOperationException ex)
        {
            return OperationResult.Failure<WorkCertificateDto>(OperationErrorKind.Conflict, ex.Message);
        }

        await certificateRepository.AddAuditLogAsync(
            AuditLog.Create(
                certificate.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "WORK_CERTIFICATE_VOIDED",
                nameof(WorkCertificate),
                certificate.Id.ToString(),
                $"Certificado {certificate.CertificateNumber} ANULADO. Motivo: {certificate.VoidReason}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await certificateRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapCertificate(certificate));
    }

    public async Task<OperationResult<CertificateTriplicatePayloadDto>> GetTriplicatePayloadAsync(
        Guid projectId,
        Guid certificateId,
        CancellationToken cancellationToken)
    {
        var certificate = await certificateRepository.GetByIdWithLinesAsync(projectId, certificateId, cancellationToken)
            .ConfigureAwait(false);
        if (certificate is null)
        {
            return OperationResult.Failure<CertificateTriplicatePayloadDto>(
                OperationErrorKind.NotFound,
                "Certificado de obra no encontrado.");
        }

        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<CertificateTriplicatePayloadDto>(
                OperationErrorKind.NotFound,
                "Proyecto no encontrado.");
        }

        StudioProfile? studio = null;
        if (certificate.TenantId.HasValue)
        {
            studio = await studioProfileRepository.GetByTenantIdAsync(certificate.TenantId.Value, cancellationToken)
                .ConfigureAwait(false);
        }

        var studioName = studio?.StudioName ?? "Estudio de Arquitectura";
        var signatureBlocks = new List<SignatureBlockDto>
        {
            new("COMITENTE", project.ClientName, "Firma, Aclaración y DNI / CUIT"),
            new("DIRECCIÓN TÉCNICA / ARQUITECTO", studioName, studio?.ProfessionalLicense ?? "Firma, Sello y Matrícula Profesional"),
            new("CONTRATISTA / EJECUTOR", "Representante Técnico / Empresa Constructora", "Firma, Aclaración y Fecha de Conformidad")
        };

        var copies = new List<TriplicateCopyDto>
        {
            new(1, "ORIGINAL", "Ejemplar para Comitente / Propietario", signatureBlocks),
            new(2, "DUPLICADO", "Ejemplar para Dirección Técnica / Estudio de Arquitectura", signatureBlocks),
            new(3, "TRIPLICADO", "Ejemplar para Contratista / Archivo de Obra", signatureBlocks)
        };

        return OperationResult.Success(new CertificateTriplicatePayloadDto(
            studioName,
            studio?.ProfessionalLicense,
            studio?.Address,
            project.Code,
            project.Name,
            project.Location,
            project.ClientName,
            project.ClientTaxId,
            MapCertificate(certificate),
            copies));
    }

    private async Task<OperationResult<(BudgetVersion BaseVersion, IReadOnlyList<BudgetVersion> ApprovedAdditionals, IReadOnlyList<WorkCertificate> PreviousIssued)>> LoadCertificationContextAsync(
        Guid projectId,
        Guid budgetVersionId,
        Guid? excludeCertificateId,
        CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<(BudgetVersion, IReadOnlyList<BudgetVersion>, IReadOnlyList<WorkCertificate>)>(
                OperationErrorKind.NotFound,
                "Proyecto no encontrado.");
        }

        var baseVersion = await projectRepository.GetVersionWithTreeAsync(projectId, budgetVersionId, cancellationToken)
            .ConfigureAwait(false);
        if (baseVersion is null)
        {
            return OperationResult.Failure<(BudgetVersion, IReadOnlyList<BudgetVersion>, IReadOnlyList<WorkCertificate>)>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        var additionalIds = project.Versions
            .Where(v => v.Type == BudgetVersionType.Additional
                && v.BaseVersionId == baseVersion.Id
                && (v.Status == BudgetVersionStatus.Issued || v.Status == BudgetVersionStatus.Frozen))
            .Select(v => v.Id)
            .ToList();

        var approvedAdditionals = new List<BudgetVersion>();
        foreach (var addId in additionalIds)
        {
            var loaded = await projectRepository.GetVersionWithTreeAsync(projectId, addId, cancellationToken)
                .ConfigureAwait(false);
            if (loaded is not null)
            {
                approvedAdditionals.Add(loaded);
            }
        }

        var existingCerts = await certificateRepository.GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var previousIssued = existingCerts
            .Where(c => c.Status == WorkCertificateStatus.Issued
                && c.BudgetVersionId == baseVersion.Id
                && (!excludeCertificateId.HasValue || c.Id != excludeCertificateId.Value))
            .ToList();

        return OperationResult.Success<(BudgetVersion, IReadOnlyList<BudgetVersion>, IReadOnlyList<WorkCertificate>)>(
            (baseVersion, approvedAdditionals, previousIssued));
    }

    private async Task<OperationResult<(decimal Value, DateOnly Date, string Type)>> ResolveExchangeRateAsync(
        BudgetVersion baseVersion,
        Guid? exchangeRateId,
        decimal? manualValue,
        DateOnly? manualDate,
        string? manualType,
        CancellationToken cancellationToken)
    {
        if (exchangeRateId.HasValue)
        {
            var rate = await economicsRepository.GetExchangeRateByIdAsync(exchangeRateId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (rate is null)
            {
                return OperationResult.Failure<(decimal, DateOnly, string)>(
                    OperationErrorKind.NotFound,
                    "El tipo de cambio seleccionado no existe.");
            }

            return OperationResult.Success((rate.Rate, rate.EffectiveDate, rate.RateType));
        }

        var value = manualValue.HasValue && manualValue.Value > 0m
            ? manualValue.Value
            : baseVersion.AppliedExchangeRateValue;
        var date = manualDate.HasValue && manualDate.Value != default
            ? manualDate.Value
            : baseVersion.AppliedExchangeRateDate;
        var type = !string.IsNullOrWhiteSpace(manualType)
            ? manualType
            : baseVersion.AppliedExchangeRateType;

        return OperationResult.Success((value, date, type));
    }

    private async Task<OperationResult<(string? IndexType, string? BasePeriodCode, string? CertPeriodCode, decimal Factor)>> ResolveIndexAdjustmentAsync(
        string? indexTypeRaw,
        Guid? baseIndexPeriodId,
        Guid? certIndexPeriodId,
        CancellationToken cancellationToken)
    {
        if (!baseIndexPeriodId.HasValue && !certIndexPeriodId.HasValue)
        {
            return OperationResult.Success<(string?, string?, string?, decimal)>((null, null, null, 1.000000m));
        }

        if (!baseIndexPeriodId.HasValue || !certIndexPeriodId.HasValue)
        {
            return OperationResult.Failure<(string?, string?, string?, decimal)>(
                OperationErrorKind.Validation,
                "Para aplicar ajuste por IPC/ICC debe seleccionar tanto el período base como el período del certificado.");
        }

        var baseRec = await economicsRepository.GetPriceIndexByIdAsync(baseIndexPeriodId.Value, cancellationToken)
            .ConfigureAwait(false);
        var certRec = await economicsRepository.GetPriceIndexByIdAsync(certIndexPeriodId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (baseRec is null || certRec is null)
        {
            return OperationResult.Failure<(string?, string?, string?, decimal)>(
                OperationErrorKind.NotFound,
                "Período de índice IPC/ICC no encontrado.");
        }

        if (baseRec.IndexType != certRec.IndexType)
        {
            return OperationResult.Failure<(string?, string?, string?, decimal)>(
                OperationErrorKind.Validation,
                "El período base y el período del certificado deben pertenecer al mismo índice (IPC o ICC).");
        }

        if (!string.IsNullOrWhiteSpace(indexTypeRaw))
        {
            var expected = PriceIndexRecord.ParseIndexType(indexTypeRaw);
            if (baseRec.IndexType != expected)
            {
                return OperationResult.Failure<(string?, string?, string?, decimal)>(
                    OperationErrorKind.Validation,
                    $"Los períodos seleccionados no coinciden con el índice {expected}.");
            }
        }

        var factor = IndexationCalculator.CalculateFactor(baseRec.IndexValue, certRec.IndexValue);
        return OperationResult.Success<(string?, string?, string?, decimal)>(
            (baseRec.IndexType.ToString(), baseRec.PeriodCode, certRec.PeriodCode, factor));
    }

    private static string MapStatus(WorkCertificateStatus status) => status switch
    {
        WorkCertificateStatus.Draft => "BORRADOR",
        WorkCertificateStatus.Issued => "EMITIDO",
        WorkCertificateStatus.Voided => "ANULADO",
        _ => "BORRADOR"
    };

    private static WorkCertificateDto MapCertificate(WorkCertificate c) =>
        new(
            c.Id,
            c.ProjectId,
            c.BudgetVersionId,
            c.SequenceNumber,
            c.CertificateNumber,
            c.PeriodStart,
            c.PeriodEnd,
            c.IssueDate,
            MapStatus(c.Status),
            c.BaseCurrencyCode,
            c.SecondaryCurrencyCode,
            c.AppliedExchangeRateValue,
            c.AppliedExchangeRateDate,
            c.AppliedExchangeRateType,
            c.IndexType,
            c.BaseIndexPeriodCode,
            c.CertIndexPeriodCode,
            c.IndexAdjustmentFactor,
            c.RetentionFundPercent,
            c.AdvanceDeductionPercent,
            c.ApplyProportionalIndirects,
            c.ApplyProportionalFees,
            c.Notes,
            c.DirectCurrentPeriodAmount,
            c.DirectAccumulatedAmount,
            c.ProportionalIndirectsAmount,
            c.ProportionalFeesAmount,
            c.SubtotalBeforeAdjustment,
            c.IndexAdjustmentAmount,
            c.GrossCurrentPeriodAmount,
            c.RetentionFundAmount,
            c.AdvanceDeductionAmount,
            c.NetPayablePrimary,
            c.NetPayableSecondary,
            c.OverallPreviousPercent,
            c.OverallCurrentPercent,
            c.OverallAccumulatedPercent,
            c.FrozenHashSha256,
            c.IssuedAtUtc,
            c.VoidedAtUtc,
            c.VoidReason,
            c.CreatedAtUtc,
            c.Lines
                .OrderBy(l => l.SourceVersionCode, StringComparer.Ordinal)
                .ThenBy(l => l.ItemCode, StringComparer.Ordinal)
                .Select(l => new WorkCertificateLineDto(
                    l.Id,
                    l.ProjectItemId,
                    l.ItemCode,
                    l.ItemName,
                    l.Unit,
                    l.SourceVersionCode,
                    l.ContractQuantity,
                    l.UnitPriceSnapshot,
                    l.PreviousCertifiedQuantity,
                    l.CurrentPeriodQuantity,
                    l.AccumulatedQuantity,
                    l.PreviousPercentage,
                    l.CurrentPercentage,
                    l.AccumulatedPercentage,
                    l.CurrentPeriodAmount,
                    l.AccumulatedAmount)).ToList());
}
