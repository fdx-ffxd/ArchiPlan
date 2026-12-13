using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class WorkCertificateCalculatorTests
{
    [Fact]
    public void ChainedCertificates_ShouldAccumulateQuantitiesBlockOver100PercentAndApplyRetentionAndIndexFactor()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;

        var version = BudgetVersion.Create(
            tenantId, projectId, 1, BudgetVersionType.Base, null, "ARS", "USD", nowUtc,
            null, 1000.000000m, new DateOnly(2026, 12, 1), "MEP", null);

        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Obra Gruesa", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R01", "R01.01", "Mampostería", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Muro 18", "m2", 100.0000m, "Desc", 1);
        var res = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Ladrillo", "u", "ARS", 10_000.0000m, 1m, 0m);

        AttachHierarchy(version, ch, sub, item, [res]);

        // Must reject Draft version
        var draftAct = () => WorkCertificateCalculator.BuildCertifiableItems(version, [], []);
        draftAct.Should().Throw<InvalidOperationException>();

        // Freeze base version (Total Direct = 1,000,000 ARS)
        version.Freeze("A".PadRight(64, 'A'), nowUtc);

        // CERT-001: 40 m2 (40%) with ICC factor 1.10, Retention 5%, Advance Deduction 10%
        var cert1 = WorkCertificate.Create(
            tenantId, projectId, version.Id, 1,
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 2),
            "ARS", "USD", 1000m, new DateOnly(2026, 12, 31), "MEP",
            "ICC", "2026-10", "2026-12", 1.100000m,
            retentionFundPercent: 5.0000m,
            advanceDeductionPercent: 10.0000m,
            applyProportionalIndirects: false,
            applyProportionalFees: false,
            notes: null,
            nowUtc);

        WorkCertificateCalculator.CalculateAndApply(cert1, version, [], [], [new(item.Id, 40m)]);

        // Direct = 400,000; * 1.10 = 440,000 Gross; Retention 5% = 22,000; Advance 10% = 44,000 -> Net = 374,000 ARS = 374 USD
        cert1.CertificateNumber.Should().Be("CERT-001");
        cert1.DirectCurrentPeriodAmount.Should().Be(400_000.0000m);
        cert1.IndexAdjustmentAmount.Should().Be(40_000.0000m);
        cert1.GrossCurrentPeriodAmount.Should().Be(440_000.0000m);
        cert1.RetentionFundAmount.Should().Be(22_000.0000m);
        cert1.AdvanceDeductionAmount.Should().Be(44_000.0000m);
        cert1.NetPayablePrimary.Should().Be(374_000.0000m);
        cert1.NetPayableSecondary.Should().Be(374.0000m);
        cert1.OverallAccumulatedPercent.Should().Be(40.0000m);

        cert1.Issue(WorkCertificateCalculator.ComputeSnapshotSha256(cert1), nowUtc);

        // CERT-002: 35 m2 (Previous = 40, Current = 35, Accumulated = 75%)
        var cert2 = WorkCertificate.Create(
            tenantId, projectId, version.Id, 2,
            new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 2),
            "ARS", "USD", 1000m, new DateOnly(2027, 1, 31), "MEP",
            null, null, null, 1.000000m, 0m, 0m, false, false, null, nowUtc);

        WorkCertificateCalculator.CalculateAndApply(cert2, version, [], [cert1], [new(item.Id, 35m)]);
        var line2 = cert2.Lines.Single();
        line2.PreviousCertifiedQuantity.Should().Be(40.0000m);
        line2.CurrentPeriodQuantity.Should().Be(35.0000m);
        line2.AccumulatedQuantity.Should().Be(75.0000m);
        line2.AccumulatedPercentage.Should().Be(75.0000m);
        cert2.Issue(WorkCertificateCalculator.ComputeSnapshotSha256(cert2), nowUtc);

        // CERT-003: Attempting 26 m2 (75 + 26 = 101 > 100) MUST THROW
        var cert3Over = WorkCertificate.Create(
            tenantId, projectId, version.Id, 3,
            new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 2),
            "ARS", "USD", 1000m, new DateOnly(2027, 2, 28), "MEP",
            null, null, null, 1.000000m, 0m, 0m, false, false, null, nowUtc);

        var exceedAct = () => WorkCertificateCalculator.CalculateAndApply(cert3Over, version, [], [cert1, cert2], [new(item.Id, 26m)]);
        exceedAct.Should().Throw<InvalidOperationException>().WithMessage("*100 %*");

        // CERT-003 with exact remaining 25 m2 reaches 100%
        WorkCertificateCalculator.CalculateAndApply(cert3Over, version, [], [cert1, cert2], [new(item.Id, 25m)]);
        cert3Over.Lines.Single().AccumulatedQuantity.Should().Be(100.0000m);
        cert3Over.OverallAccumulatedPercent.Should().Be(100.0000m);
    }

    [Fact]
    public void BuildCertifiableItems_AndCalculate_ShouldIncludeApprovedAdditionalVersionItems_AndExcludeDraftAdditionals()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;

        var baseVersion = BudgetVersion.Create(
            tenantId, projectId, 1, BudgetVersionType.Base, null, "ARS", "USD", nowUtc,
            null, 1000.000000m, new DateOnly(2026, 12, 1), "MEP", null);
        var baseCh = ProjectChapter.Create(tenantId, baseVersion.Id, null, "R01", "Obra Base", null, 1);
        var baseSub = ProjectSubChapter.Create(tenantId, baseCh.Id, null, "R01", "R01.01", "Base", null, 1);
        var baseItem = ProjectItem.Create(tenantId, baseSub.Id, null, "R01.01", "R01.01.001", "Muro Base", "m2", 100m, "Base", 1);
        var baseRes = ProjectItemResource.Create(tenantId, baseItem.Id, null, "MAT-0001", ResourceType.Material, "Ladrillo", "u", "ARS", 10_000m, 1m, 0m);
        AttachHierarchy(baseVersion, baseCh, baseSub, baseItem, [baseRes]);
        baseVersion.Freeze("B".PadRight(64, 'B'), nowUtc);

        // Approved (Frozen) ADICIONAL
        var approvedAdd = BudgetVersion.Create(
            tenantId, projectId, 2, BudgetVersionType.Additional, baseVersion.Id, "ARS", "USD", nowUtc,
            null, 1000.000000m, new DateOnly(2026, 12, 1), "MEP", null);
        var addCh = ProjectChapter.Create(tenantId, approvedAdd.Id, null, "R90", "Adicional Aprobado", null, 1);
        var addSub = ProjectSubChapter.Create(tenantId, addCh.Id, null, "R90", "R90.01", "Ampliación", null, 1);
        var addItem = ProjectItem.Create(tenantId, addSub.Id, null, "R90.01", "R90.01.001", "Pérgola Adicional", "m2", 20m, "Extra", 1);
        var addRes = ProjectItemResource.Create(tenantId, addItem.Id, null, "MAT-0090", ResourceType.Material, "Acero", "kg", "ARS", 25_000m, 1m, 0m);
        AttachHierarchy(approvedAdd, addCh, addSub, addItem, [addRes]);
        approvedAdd.Freeze("C".PadRight(64, 'C'), nowUtc);

        // Draft ADICIONAL (must NOT be certifiable)
        var draftAdd = BudgetVersion.Create(
            tenantId, projectId, 3, BudgetVersionType.Additional, baseVersion.Id, "ARS", "USD", nowUtc,
            null, 1000.000000m, new DateOnly(2026, 12, 1), "MEP", null);
        var draftCh = ProjectChapter.Create(tenantId, draftAdd.Id, null, "R91", "Adicional Borrador", null, 1);
        var draftSub = ProjectSubChapter.Create(tenantId, draftCh.Id, null, "R91", "R91.01", "Pendiente", null, 1);
        var draftItem = ProjectItem.Create(tenantId, draftSub.Id, null, "R91.01", "R91.01.001", "No Aprobado", "gl", 1m, "Borrador", 1);
        var draftRes = ProjectItemResource.Create(tenantId, draftItem.Id, null, "MAT-0091", ResourceType.Material, "Varios", "gl", "ARS", 10_000m, 1m, 0m);
        AttachHierarchy(draftAdd, draftCh, draftSub, draftItem, [draftRes]);

        var certifiable = WorkCertificateCalculator.BuildCertifiableItems(
            baseVersion,
            [approvedAdd, draftAdd],
            []);

        certifiable.Should().HaveCount(2);
        certifiable.Select(c => c.ProjectItemId).Should().Contain([baseItem.Id, addItem.Id]);
        certifiable.Select(c => c.ProjectItemId).Should().NotContain(draftItem.Id);

        var cert = WorkCertificate.Create(
            tenantId, projectId, baseVersion.Id, 1,
            new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 1),
            "ARS", "USD", 1000m, new DateOnly(2027, 1, 31), "MEP",
            null, null, null, 1.000000m, 0m, 0m, false, false, null, nowUtc);

        // Certify 50 m2 of base (500,000) + 10 m2 of approved additional (250,000) = 750,000 ARS
        WorkCertificateCalculator.CalculateAndApply(
            cert,
            baseVersion,
            [approvedAdd, draftAdd],
            [],
            [new(baseItem.Id, 50m), new(addItem.Id, 10m)]);

        cert.Lines.Should().HaveCount(2);
        cert.DirectCurrentPeriodAmount.Should().Be(750_000.0000m);
        cert.OverallAccumulatedPercent.Should().Be(50.0000m); // 750,000 / (1,000,000 + 500,000) = 50%
    }

    private static void AttachHierarchy(
        BudgetVersion version,
        ProjectChapter chapter,
        ProjectSubChapter sub,
        ProjectItem item,
        IEnumerable<ProjectItemResource> resources)
    {
        var chaptersField = typeof(BudgetVersion).GetField("_chapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectChapter>)chaptersField.GetValue(version)!).Add(chapter);

        var subsField = typeof(ProjectChapter).GetField("_subChapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectSubChapter>)subsField.GetValue(chapter)!).Add(sub);

        var itemsField = typeof(ProjectSubChapter).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItem>)itemsField.GetValue(sub)!).Add(item);

        var resField = typeof(ProjectItem).GetField("_resources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItemResource>)resField.GetValue(item)!).AddRange(resources);
    }
}
