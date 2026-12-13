import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { expect, test, type Locator, type Page } from '@playwright/test';

const REPO_ROOT = path.resolve(process.cwd(), '..');
const ARTIFACTS_DIR = path.resolve(process.cwd(), 'qa-browser-artifacts');
const SCREENSHOTS_DIR = path.join(ARTIFACTS_DIR, 'screenshots');
const DOWNLOADS_DIR = path.join(ARTIFACTS_DIR, 'downloads');

const LOGIN_EMAIL = process.env.ARCHIPLAN_QA_EMAIL ?? 'arquitecto@archiplan.local';
const LOGIN_PASSWORD = process.env.ARCHIPLAN_QA_PASSWORD ?? 'Arqui1234!';

interface HttpFailureRecord {
  method: string;
  url: string;
  status: number;
}

interface AestheticsAuditResult {
  contextName: string;
  borderRadiusViolations: string[];
  svgRoundViolations: string[];
  colorViolations: string[];
  horizontalOverflow: { scrollWidth: number; innerWidth: number } | null;
  unstylizedNativeControls: string[];
  zeroGapActionGroups: string[];
}

interface VerificationSummary {
  pdfClient: {
    pages: number;
    hasGlobalIndirects: boolean;
    hasClientFooter: boolean;
    leakedForbiddenTerms: string[];
  };
  pdfProfessional: {
    pages: number;
    hasApu: boolean;
    hasIndirects: boolean;
    hasAnx05: boolean;
    hasProfFooter: boolean;
    hasArPercent100: boolean;
    hasUsdInAnx03: boolean;
  };
  pdfTriplicate: {
    pages: number;
    hasOriginal: boolean;
    hasDuplicado: boolean;
    hasTriplicado: boolean;
    hasTriFooter: boolean;
    hasFactorAr: boolean;
  };
  excel: {
    sheetNames: string[];
    formulaCounts: Record<string, number>;
    formulaErrors: string[];
    rawEnumLeaks: string[];
    hasLiveControlLink: boolean;
    allLandscapeFitToWidth: boolean;
    directTotalArs: string;
    grandTotalArs: string;
    grandTotalUsd: string;
    clientPdfMatchesArsAndUsd: boolean;
    profPdfMatchesArsAndUsd: boolean;
  };
}

function resolveDotnetExecutable(): string {
  const userProfile = process.env.USERPROFILE ?? '';
  const candidate = path.join(userProfile, '.dotnet', 'dotnet.exe');
  if (userProfile && fs.existsSync(candidate)) {
    return candidate;
  }
  return 'dotnet';
}

function cleanDirectoryFiles(dirPath: string): void {
  if (!fs.existsSync(dirPath)) {
    fs.mkdirSync(dirPath, { recursive: true });
    return;
  }
  for (const entry of fs.readdirSync(dirPath)) {
    const fullPath = path.join(dirPath, entry);
    try {
      fs.rmSync(fullPath, { recursive: true, force: true });
    } catch {
      // Ignore locked handle if viewer keeps an old file open; new captures overwrite by filename
    }
  }
}

function resetArtifactsDir(): void {
  fs.mkdirSync(ARTIFACTS_DIR, { recursive: true });
  cleanDirectoryFiles(SCREENSHOTS_DIR);
  cleanDirectoryFiles(DOWNLOADS_DIR);
}

async function saveScenarioScreenshot(page: Page, fileName: string): Promise<string> {
  const target = path.join(SCREENSHOTS_DIR, fileName);
  await page.screenshot({ path: target, fullPage: true });
  return target;
}

async function auditComputedAesthetics(
  page: Page,
  contextName: string,
): Promise<AestheticsAuditResult> {
  return page.evaluate((ctxName) => {
    const borderRadiusViolations: string[] = [];
    const svgRoundViolations: string[] = [];
    const colorViolations: string[] = [];
    const unstylizedNativeControls: string[] = [];
    const zeroGapActionGroups: string[] = [];

    const describeEl = (el: Element): string => {
      const tag = el.tagName.toLowerCase();
      const id = el.id ? `#${el.id}` : '';
      const cls =
        typeof el.className === 'string' && el.className.trim()
          ? `.${el.className.trim().split(/\s+/).slice(0, 2).join('.')}`
          : '';
      return `${tag}${id}${cls}`;
    };

    const isGrayscaleColor = (raw: string): boolean => {
      if (!raw || raw === 'transparent' || raw === 'none') {
        return true;
      }
      const match = raw.match(/rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)(?:\s*,\s*([\d.]+))?\s*\)/i);
      if (!match) {
        return true;
      }
      const r = Number(match[1]);
      const g = Number(match[2]);
      const b = Number(match[3]);
      const a = match[4] !== undefined ? Number(match[4]) : 1;
      if (a === 0) {
        return true;
      }
      return r === g && g === b;
    };

    const isVisible = (el: Element): boolean => {
      const style = window.getComputedStyle(el);
      if (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0') {
        return false;
      }
      const rect = el.getBoundingClientRect();
      return rect.width > 0 && rect.height > 0;
    };

    const allElements = Array.from(document.querySelectorAll('*'));
    for (const el of allElements) {
      if (!isVisible(el)) {
        continue;
      }

      const style = window.getComputedStyle(el);
      if (
        style.borderTopLeftRadius !== '0px' ||
        style.borderTopRightRadius !== '0px' ||
        style.borderBottomRightRadius !== '0px' ||
        style.borderBottomLeftRadius !== '0px'
      ) {
        if (borderRadiusViolations.length < 15) {
          borderRadiusViolations.push(
            `${describeEl(el)} => ${style.borderTopLeftRadius} ${style.borderTopRightRadius}`,
          );
        }
      }

      if (el instanceof SVGElement) {
        const rx = el.getAttribute('rx');
        const ry = el.getAttribute('ry');
        if ((rx && Number(rx) !== 0) || (ry && Number(ry) !== 0)) {
          if (svgRoundViolations.length < 15) {
            svgRoundViolations.push(`${describeEl(el)} rx=${rx ?? 'none'} ry=${ry ?? 'none'}`);
          }
        }
      }

      for (const [prop, val] of [
        ['color', style.color],
        ['backgroundColor', style.backgroundColor],
        ['borderTopColor', style.borderTopColor],
        ['borderRightColor', style.borderRightColor],
        ['borderBottomColor', style.borderBottomColor],
        ['borderLeftColor', style.borderLeftColor],
      ] as const) {
        if (!isGrayscaleColor(val) && colorViolations.length < 15) {
          colorViolations.push(`${describeEl(el)} ${prop}=${val}`);
        }
      }

      const tag = el.tagName.toUpperCase();
      if (tag === 'BUTTON' || tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA') {
        const typeAttr = el.getAttribute('type')?.toLowerCase();
        if (tag === 'INPUT' && typeAttr === 'checkbox') {
          continue;
        }
        const appearance = style.appearance;
        const hasClass = typeof el.className === 'string' && el.className.trim().length > 0;
        const hasBorder =
          parseFloat(style.borderTopWidth) > 0 ||
          parseFloat(style.borderBottomWidth) > 0 ||
          style.backgroundColor !== 'rgba(0, 0, 0, 0)';
        if (!hasClass && !hasBorder && appearance === 'auto' && unstylizedNativeControls.length < 10) {
          unstylizedNativeControls.push(describeEl(el));
        }
      }

      const buttons = Array.from(el.children).filter(
        (child) =>
          child.tagName === 'BUTTON' &&
          isVisible(child) &&
          !child.hasAttribute('aria-pressed') &&
          child.getAttribute('role') !== 'tab',
      );
      if (buttons.length >= 2 && (style.display === 'flex' || style.display === 'inline-flex')) {
        const isRow = style.flexDirection === 'row' || style.flexDirection === 'row-reverse';
        if (isRow) {
          const gapPx = parseFloat(style.columnGap || style.gap || '0') || 0;
          if (gapPx <= 0) {
            const firstRect = buttons[0].getBoundingClientRect();
            const secondRect = buttons[1].getBoundingClientRect();
            const sameLine = Math.abs(firstRect.top - secondRect.top) < firstRect.height;
            const actualSpacing = Math.max(0, secondRect.left - firstRect.right);
            const marginSpacing = parseFloat(window.getComputedStyle(buttons[1]).marginLeft || '0') || 0;
            if (sameLine && actualSpacing <= 0 && marginSpacing <= 0 && zeroGapActionGroups.length < 10) {
              zeroGapActionGroups.push(describeEl(el));
            }
          }
        }
      }
    }

    const scrollWidth = document.documentElement.scrollWidth;
    const innerWidth = window.innerWidth;
    const horizontalOverflow =
      scrollWidth > innerWidth + 1 ? { scrollWidth, innerWidth } : null;

    return {
      contextName: ctxName,
      borderRadiusViolations,
      svgRoundViolations,
      colorViolations,
      horizontalOverflow,
      unstylizedNativeControls,
      zeroGapActionGroups,
    };
  }, contextName);
}

function assertAestheticsClean(audit: AestheticsAuditResult): void {
  expect(
    audit.borderRadiusViolations,
    `[${audit.contextName}] border-radius != 0px`,
  ).toEqual([]);
  expect(
    audit.svgRoundViolations,
    `[${audit.contextName}] SVG rx/ry != 0`,
  ).toEqual([]);
  expect(
    audit.colorViolations,
    `[${audit.contextName}] non-grayscale colors`,
  ).toEqual([]);
  expect(
    audit.horizontalOverflow,
    `[${audit.contextName}] horizontal overflow`,
  ).toBeNull();
  expect(
    audit.unstylizedNativeControls,
    `[${audit.contextName}] unstylized native HTML controls`,
  ).toEqual([]);
  expect(
    audit.zeroGapActionGroups,
    `[${audit.contextName}] action buttons with 0 spacing`,
  ).toEqual([]);
}

function resolveBackendBinDir(projectRelPath: string, markerDll: string): string {
  for (const cfg of ['Debug', 'Release']) {
    const candidate = path.join(REPO_ROOT, projectRelPath, 'bin', cfg, 'net8.0');
    if (fs.existsSync(path.join(candidate, markerDll))) {
      return candidate;
    }
  }
  return path.join(REPO_ROOT, projectRelPath, 'bin', 'Debug', 'net8.0');
}

function verifyDeliverablesWithDotnetFsi(params: {
  pdfClientPath: string;
  pdfProfessionalPath: string;
  pdfTriplicatePath: string;
  excelPath: string;
}): VerificationSummary {
  const webApiBin = resolveBackendBinDir(path.join('backend', 'src', 'ArchBudget.WebApi'), 'ArchBudget.WebApi.dll');
  const integrationBin = resolveBackendBinDir(
    path.join('backend', 'tests', 'ArchBudget.IntegrationTests'),
    'UglyToad.PdfPig.dll',
  );

  const escapeFsi = (value: string) => value.replace(/\\/g, '\\\\').replace(/"/g, '\\"');

  const fsharpScript = `
#I "${escapeFsi(webApiBin)}"
#I "${escapeFsi(integrationBin)}"
#r "UglyToad.PdfPig.dll"
#r "UglyToad.PdfPig.Core.dll"
#r "UglyToad.PdfPig.Tokens.dll"
#r "ClosedXML.dll"
#r "DocumentFormat.OpenXml.dll"
open System
open System.Text
open System.Text.Json
open UglyToad.PdfPig
open ClosedXML.Excel

let readPdfText (filePath: string) =
    use doc = PdfDocument.Open(filePath)
    let sb = StringBuilder()
    for page in doc.GetPages() do
        sb.AppendLine(page.Text) |> ignore
    doc.NumberOfPages, sb.ToString()

let (cliPages, cliText) = readPdfText "${escapeFsi(params.pdfClientPath)}"
let cliLower = cliText.ToLowerInvariant()
let forbiddenClientTerms = [ "beneficio empresario"; "gastos generales internos"; "mat-90"; "cuadrilla:"; "hs/u" ]
let leaked =
    forbiddenClientTerms
    |> List.filter (fun term -> cliLower.Contains(term))

let (proPages, proText) = readPdfText "${escapeFsi(params.pdfProfessionalPath)}"
let proLower = proText.ToLowerInvariant()

let (triPages, triText) = readPdfText "${escapeFsi(params.pdfTriplicatePath)}"
let triUpper = triText.ToUpperInvariant()

let disposeWorkbook (wb: XLWorkbook) = (wb :> IDisposable).Dispose()
let wb = new XLWorkbook("${escapeFsi(params.excelPath)}")
let rawEnumTokens = [| "PERCENTAGE_OF_DIRECT"; "PERCENTAGE_OF_SUBTOTAL"; "PERCENTAGE_OF_FEES"; "GASTOS_GENERALES"; "SIN_EJECUCION" |]
let sheetNames, formulaCounts, formulaErrors, rawEnumLeaks, hasLiveControlLink, allLandscapeFitToWidth, directTotalArs, grandTotalArs, grandTotalUsd, clientPdfMatchesArsAndUsd, profPdfMatchesArsAndUsd =
    try
        let names = wb.Worksheets |> Seq.map (fun ws -> ws.Name) |> Seq.toArray
        let fCounts = System.Collections.Generic.Dictionary<string, int>()
        let fErrors = System.Collections.Generic.List<string>()
        let enumLeaks = System.Collections.Generic.List<string>()
        let errorTokens = [| "#REF!"; "#DIV/0!"; "#VALUE!"; "#NAME?"; "#N/A"; "#NUM!"; "#NULL!" |]
        let mutable controlLinkOk = false
        let mutable landscapeOk = true
        let arCulture = System.Globalization.CultureInfo.GetCultureInfo("es-AR")
        let mutable dirArsStr = ""
        let mutable grandArsStr = ""
        let mutable grandUsdStr = ""

        for pdfLabel, pdfText in [| ("PDF_Cliente", cliText); ("PDF_Prof", proText); ("PDF_Tri", triText) |] do
            for tok in rawEnumTokens do
                if pdfText.Contains(tok, StringComparison.Ordinal) then
                    enumLeaks.Add(sprintf "%s:%s" pdfLabel tok)

        for ws in wb.Worksheets do
            if ws.PageSetup.PageOrientation <> XLPageOrientation.Landscape || ws.PageSetup.PagesWide <> 1 then
                landscapeOk <- false
            let mutable fCount = 0
            for cell in ws.CellsUsed() do
                if cell.HasFormula then
                    fCount <- fCount + 1
                    if ws.Name = "06_Control_y_Curva" && cell.FormulaA1.Contains("'02_Presupuesto'!G", StringComparison.Ordinal) then
                        controlLinkOk <- true
                else
                    let rawVal = cell.GetString()
                    if rawVal = "Labor" then
                        enumLeaks.Add(sprintf "%s!%s=Labor" ws.Name (cell.Address.ToString()))
                    for tok in rawEnumTokens do
                        if rawVal.Contains(tok, StringComparison.Ordinal) then
                            enumLeaks.Add(sprintf "%s!%s=%s" ws.Name (cell.Address.ToString()) tok)
                let textVal = cell.GetFormattedString()
                for errTok in errorTokens do
                    if textVal.Contains(errTok, StringComparison.OrdinalIgnoreCase) then
                        fErrors.Add(sprintf "%s!%s=%s" ws.Name (cell.Address.ToString()) textVal)
            fCounts[ws.Name] <- fCount

        let wsRes = wb.Worksheet("01_Resumen")
        for r in 8 .. wsRes.LastRowUsed().RowNumber() do
            let code = wsRes.Cell(r, 1).GetString().Trim()
            if code = "SUB-DIR" then
                let v = Convert.ToDecimal(wsRes.Cell(r, 3).Value.GetNumber(), System.Globalization.CultureInfo.InvariantCulture)
                dirArsStr <- sprintf "ARS %s" (v.ToString("N2", arCulture))
            elif code = "TOTAL" then
                let vArs = Convert.ToDecimal(wsRes.Cell(r, 3).Value.GetNumber(), System.Globalization.CultureInfo.InvariantCulture)
                let vUsd = Convert.ToDecimal(wsRes.Cell(r, 4).Value.GetNumber(), System.Globalization.CultureInfo.InvariantCulture)
                grandArsStr <- sprintf "ARS %s" (vArs.ToString("N2", arCulture))
                grandUsdStr <- sprintf "USD %s" (vUsd.ToString("N2", arCulture))

        let cliMatch = not (String.IsNullOrEmpty(grandArsStr)) && cliText.Contains(dirArsStr) && cliText.Contains(grandArsStr) && cliText.Contains(grandUsdStr)
        let proMatch = not (String.IsNullOrEmpty(grandArsStr)) && proText.Contains(dirArsStr) && proText.Contains(grandArsStr) && proText.Contains(grandUsdStr)

        names, fCounts, fErrors.ToArray(), enumLeaks.ToArray(), controlLinkOk, landscapeOk, dirArsStr, grandArsStr, grandUsdStr, cliMatch, proMatch
    finally
        disposeWorkbook wb

let payload =
    {|
        pdfClient = {|
            pages = cliPages
            hasGlobalIndirects = cliLower.Contains("costos indirectos") || cliLower.Contains("gestión de obra") || cliLower.Contains("gestion de obra")
            hasClientFooter = cliLower.Contains("sujeto a condiciones comerciales") || cliLower.Contains("presupuesto técnico")
            leakedForbiddenTerms = leaked |> List.toArray
        |}
        pdfProfessional = {|
            pages = proPages
            hasApu = proLower.Contains("análisis de precios") || proLower.Contains("analisis de precios") || proLower.Contains("apu")
            hasIndirects = proLower.Contains("costos indirectos")
            hasAnx05 = proLower.Contains("anx-05") || proLower.Contains("cronograma")
            hasProfFooter = proLower.Contains("legajo técnico interno")
            hasArPercent100 = proText.Contains("100,00 %")
            hasUsdInAnx03 = proText.Contains("USD")
        |}
        pdfTriplicate = {|
            pages = triPages
            hasOriginal = triUpper.Contains("ORIGINAL")
            hasDuplicado = triUpper.Contains("DUPLICADO")
            hasTriplicado = triUpper.Contains("TRIPLICADO")
            hasTriFooter = triText.ToLowerInvariant().Contains("medición verificada")
            hasFactorAr = triText.Contains("Factor 1,000000")
        |}
        excel = {|
            sheetNames = sheetNames
            formulaCounts = formulaCounts
            formulaErrors = formulaErrors
            rawEnumLeaks = rawEnumLeaks
            hasLiveControlLink = hasLiveControlLink
            allLandscapeFitToWidth = allLandscapeFitToWidth
            directTotalArs = directTotalArs
            grandTotalArs = grandTotalArs
            grandTotalUsd = grandTotalUsd
            clientPdfMatchesArsAndUsd = clientPdfMatchesArsAndUsd
            profPdfMatchesArsAndUsd = profPdfMatchesArsAndUsd
        |}
    |}

printfn "VERIFY_JSON:%s" (JsonSerializer.Serialize(payload))
#quit;;
`;

  const dotnetExe = resolveDotnetExecutable();
  const stdout = execFileSync(dotnetExe, ['fsi', '--nologo', '--quiet'], {
    input: fsharpScript,
    encoding: 'utf8',
    maxBuffer: 10 * 1024 * 1024,
  });

  const line = stdout
    .split(/\r?\n/)
    .find((candidate) => candidate.startsWith('VERIFY_JSON:'));
  if (!line) {
    throw new Error(`No se pudo parsear salida de verificación PDF/Excel:\n${stdout}`);
  }

  return JSON.parse(line.slice('VERIFY_JSON:'.length)) as VerificationSummary;
}

async function fillControlledNumeric(input: Locator, value: string): Promise<void> {
  await input.click();
  await input.fill(value);
}

test('Flujo integral en navegador real (Chromium 1440x900) — Escenarios 1 a 8', async ({
  page,
}) => {
  resetArtifactsDir();

  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const unexpectedHttpErrors: HttpFailureRecord[] = [];
  let allowNextExpected400 = false;
  let capturedClientViewPayload: unknown = null;

  page.on('console', (msg) => {
    if (msg.type() === 'error') {
      const text = msg.text();
      if (allowNextExpected400 && text.includes('400')) {
        return;
      }
      consoleErrors.push(text);
    }
  });

  page.on('pageerror', (err) => {
    pageErrors.push(err.message);
  });

  page.on('response', async (response) => {
    const url = response.url();
    const status = response.status();

    if (url.includes('/client-view') && status === 200) {
      try {
        capturedClientViewPayload = await response.json();
      } catch {
        // Ignore non-JSON bodies
      }
    }

    if (status >= 500) {
      unexpectedHttpErrors.push({ method: response.request().method(), url, status });
      return;
    }

    if (status >= 400) {
      if (status === 400 && allowNextExpected400 && url.includes('/dependencies')) {
        return;
      }
      unexpectedHttpErrors.push({ method: response.request().method(), url, status });
    }
  });

  const aestheticAudits: AestheticsAuditResult[] = [];
  const auditAndAssert = async (name: string) => {
    const result = await auditComputedAesthetics(page, name);
    assertAestheticsClean(result);
    aestheticAudits.push(result);
  };

  // =========================================================================
  // ESCENARIO 1: Landing, Rebranding y Login Real
  // =========================================================================
  await page.goto('/');
  await expect(page).toHaveTitle(/ArchiPlan/i);
  const landingText = await page.locator('body').innerText();
  expect(landingText).not.toMatch(/archbudget/i);

  await page.getByRole('link', { name: /Iniciar sesión/i }).first().click();
  await expect(page).toHaveURL(/\/login$/);

  await page.locator('#login-email').fill(LOGIN_EMAIL);
  await page.locator('#login-password').fill(LOGIN_PASSWORD);
  await page.locator('button[type="submit"]').click();

  await expect(page).toHaveURL(/\/app$/);
  const ribbonTabs = page.getByRole('tab');
  await expect(ribbonTabs).toHaveCount(7);
  const workspaceText = await page.locator('body').innerText();
  expect(workspaceText).not.toMatch(/FASE\s*\d+/i);
  await auditAndAssert('Projects (Landing -> Workspace)');
  await saveScenarioScreenshot(page, '01-landing-login-workspace.png');

  // =========================================================================
  // ESCENARIO 2: Proyecto Nuevo (Estructura Vacía) + Selector Rápido de Catálogo
  // =========================================================================
  const uniqueSuffix = Date.now().toString().slice(-6);
  const projectName = `PRY-QA-BROWSER Obra Live ${uniqueSuffix}`;

  await page.getByRole('button', { name: 'Nuevo proyecto', exact: true }).click();
  const newProjectDialog = page.getByRole('dialog');
  await expect(newProjectDialog).toBeVisible();

  await page.locator('#prj-name').fill(projectName);
  await page.locator('#prj-location').fill('Rosario, Santa Fe');
  await fillControlledNumeric(page.locator('#prj-covered'), '140');
  await fillControlledNumeric(page.locator('#prj-semicovered'), '25');
  await newProjectDialog.getByRole('button', { name: 'Siguiente' }).click();

  await newProjectDialog.getByRole('button', { name: 'Estructura vacía (recomendado)' }).click();
  await newProjectDialog.getByRole('button', { name: 'Siguiente' }).click();

  await page.locator('#prj-client').fill('Comitente QA Browser S.A.');
  await page.locator('#prj-client-tax').fill('30-71234567-9');
  await newProjectDialog.getByRole('button', { name: 'Crear proyecto (v1)' }).click();
  await expect(newProjectDialog).toBeHidden();

  // Al crear un proyecto en Estructura vacía, abre automáticamente PRESUPUESTO Y APU
  await expect(page.getByRole('tab', { name: 'PRESUPUESTO Y APU' })).toHaveAttribute(
    'aria-selected',
    'true',
  );

  // Abrir Selector Rápido desde Catálogo
  await page.getByRole('button', { name: 'Agregar desde catálogo' }).first().click();
  const pickerDialog = page.getByRole('dialog');
  await expect(pickerDialog).toBeVisible();

  const typologySelect = page.locator('#picker-typology');
  await expect(typologySelect.locator('option')).toHaveCount(5);
  const humedaOption = await typologySelect
    .locator('option', { hasText: /Húmeda|HUMEDA/i })
    .first()
    .getAttribute('value');
  expect(humedaOption).toBeTruthy();
  await typologySelect.selectOption(humedaOption!);

  const pickItemBySearch = async (searchTerm: string, qty: string): Promise<string> => {
    const searchInput = page.locator('#picker-search');
    await searchInput.fill(searchTerm);

    const firstRow = pickerDialog.locator('input[type="checkbox"][aria-label^="Seleccionar ítem "]').first();
    await expect(firstRow).toBeVisible();
    const aria = (await firstRow.getAttribute('aria-label')) ?? '';
    const match = aria.match(/^Seleccionar ítem\s+(\S+)\s+/);
    expect(match).toBeTruthy();
    const itemCode = match![1];

    await firstRow.check();
    const qtyInput = pickerDialog.locator(`input[aria-label="Cantidad inicial ${itemCode}"]`);
    await fillControlledNumeric(qtyInput, qty);
    return itemCode;
  };

  // Seleccionar 5 ítems encadenados de Obra Húmeda (Excavación, Columna, Losa, Mampostería, Revoque)
  const pickedCodes: string[] = [];
  pickedCodes.push(await pickItemBySearch('R02.01.003', '15'));
  pickedCodes.push(await pickItemBySearch('R03.02.001', '6'));
  pickedCodes.push(await pickItemBySearch('R03.02.005', '45'));
  pickedCodes.push(await pickItemBySearch('R05.01.002', '60'));
  pickedCodes.push(await pickItemBySearch('R06.01.002', '80'));

  // Cambiar a INTERIORISMO sin perder la selección previa y sumar 1 ítem de equipamiento
  await page.locator('#picker-search').fill('');
  const interiorismoOption = await typologySelect
    .locator('option', { hasText: /Interiorismo/i })
    .first()
    .getAttribute('value');
  expect(interiorismoOption).toBeTruthy();
  await typologySelect.selectOption(interiorismoOption!);
  pickedCodes.push(await pickItemBySearch('R09.01.001', '2'));

  await expect(pickerDialog).toContainText('6 ítems seleccionados');
  await auditAndAssert('Modal: CatalogQuickPickerModal');

  await pickerDialog.getByRole('button', { name: 'Agregar al presupuesto' }).click();
  await expect(pickerDialog).toBeHidden();

  // Verificar badges SIN PRECIO y datos estructurales en Presupuesto
  await expect(page.getByText('SIN PRECIO').first()).toBeVisible();
  const budgetSnapshot = await page.locator('body').innerText();
  expect(budgetSnapshot).toMatch(/hs\//);
  await auditAndAssert('Budget (con ítems sin precio)');
  await saveScenarioScreenshot(page, '02-catalog-picker-and-empty-prices.png');

  // =========================================================================
  // ESCENARIO 3: Carga de APUs (MAT + MO + Aplicar rendimiento) y Bimonetario
  // =========================================================================
  const totalItemsImported = pickedCodes.length;
  for (let idx = 0; idx < totalItemsImported; idx += 1) {
    // Expandir cualquier capítulo colapsado por si acaso
    const collapsedChapters = page.locator('button[aria-expanded="false"]');
    const collapsedCount = await collapsedChapters.count();
    for (let c = 0; c < collapsedCount; c += 1) {
      await collapsedChapters.nth(0).click();
    }

    const apuButton = page.getByRole('button', { name: 'APU (0)' }).first();
    await expect(apuButton).toBeVisible();
    await apuButton.click();

    const apuDialog = page.getByRole('dialog');
    await expect(apuDialog).toBeVisible();

    await apuDialog.getByRole('button', { name: 'Carga manual puntual' }).click();

    // 1. Línea Material (MAT)
    await apuDialog.locator('#apu-man-type').selectOption('Material');
    await apuDialog.locator('#apu-man-code').fill(`MAT-900${idx + 1}`);
    await apuDialog.locator('#apu-res-name').fill(`Material Técnico QA ${idx + 1}`);
    await apuDialog.locator('#apu-res-unit').fill('u');
    await fillControlledNumeric(apuDialog.locator('#apu-cons'), '1.5000');
    await fillControlledNumeric(apuDialog.locator('#apu-waste'), '5.00');
    await fillControlledNumeric(apuDialog.locator('#apu-price'), '18500.00');
    await apuDialog.getByRole('button', { name: 'Agregar al APU' }).click();
    await expect(apuDialog.getByText(`MAT-900${idx + 1}`).first()).toBeVisible();

    // 2. Línea Mano de Obra (MO)
    await apuDialog.locator('#apu-man-type').selectOption('Labor');
    await apuDialog.locator('#apu-man-code').fill(`MO-900${idx + 1}`);
    await apuDialog.locator('#apu-res-name').fill(`Cuadrilla Obra QA ${idx + 1}`);
    await apuDialog.locator('#apu-res-unit').fill('hs');
    await fillControlledNumeric(apuDialog.locator('#apu-cons'), '1.0000');
    await fillControlledNumeric(apuDialog.locator('#apu-waste'), '0.00');
    await fillControlledNumeric(apuDialog.locator('#apu-price'), '7200.00');
    await apuDialog.getByRole('button', { name: 'Agregar al APU' }).click();
    await expect(apuDialog.getByText(`MO-900${idx + 1}`).first()).toBeVisible();

    // 3. Aplicar rendimiento estándar x factor a línea MO
    const applyMoBtn = apuDialog.getByRole('button', { name: 'Aplicar rendimiento a MO' });
    await expect(applyMoBtn).toBeEnabled();
    await applyMoBtn.click();
    await expect(page.getByText(/Rendimiento efectivo/i).first()).toBeVisible();

    await apuDialog.getByRole('button', { name: 'Cerrar APU' }).click();
    await expect(apuDialog).toBeHidden();
  }

  // Verificar desaparición total de SIN PRECIO y recálculo en USD/Dual
  await expect(page.getByText('SIN PRECIO')).toHaveCount(0);

  // Ir a COSTOS E ÍNDICES para registrar/aplicar Tipo de Cambio fechado + verificar ICC
  await page.getByRole('tab', { name: 'COSTOS E ÍNDICES' }).click();
  await page.getByRole('button', { name: 'Tipo de cambio' }).click();
  const fxDialog = page.getByRole('dialog');
  await expect(fxDialog).toBeVisible();

  const targetFxDate = '2026-10-15';
  const existingApplyBtn = fxDialog.locator('button', { hasText: /Aplicar a v1/i }).first();
  await existingApplyBtn
    .or(fxDialog.getByText('APLICADO', { exact: true }).first())
    .waitFor({ state: 'visible', timeout: 3000 })
    .catch(() => undefined);

  if ((await existingApplyBtn.count()) > 0) {
    await existingApplyBtn.click();
  } else if ((await fxDialog.getByText('APLICADO', { exact: true }).count()) === 0) {
    await fxDialog.locator('#fx-base').fill('ARS');
    await fxDialog.locator('#fx-quote').fill('USD');
    await fxDialog.locator('#fx-date').fill(targetFxDate);
    await fillControlledNumeric(fxDialog.locator('#fx-rate'), '1185.5000');
    await fxDialog.locator('#fx-type').selectOption('MEP');
    await fxDialog.getByRole('button', { name: 'Guardar tipo de cambio' }).click();
    await expect(fxDialog.getByRole('button', { name: /Aplicar a v1/i }).first()).toBeVisible();
    await fxDialog.getByRole('button', { name: /Aplicar a v1/i }).first().click();
  }
  await fxDialog.getByRole('button', { name: 'Cerrar' }).first().click();
  await expect(fxDialog).toBeHidden();

  // Asegurar 2 períodos ICC para la prueba de Curva S en Escenario 5
  await page.getByRole('button', { name: 'Índices IPC/ICC' }).click();
  const idxDialog = page.getByRole('dialog');
  await expect(idxDialog).toBeVisible();
  const iccRowsText = await idxDialog.innerText();
  if (!iccRowsText.includes('2027-01') || !iccRowsText.includes('2027-02')) {
    const ensureIccPeriod = async (year: string, month: string, val: string) => {
      if (iccRowsText.includes(`${year}-${month.padStart(2, '0')}`)) return;
      await idxDialog.locator('#idx-type').selectOption('ICC');
      await idxDialog.locator('#idx-year').fill(year);
      await idxDialog.locator('#idx-month').fill(month);
      await fillControlledNumeric(idxDialog.locator('#idx-val'), val);
      await idxDialog.getByRole('button', { name: 'Guardar período' }).click();
      await expect(idxDialog.getByText(`${year}-${month.padStart(2, '0')}`).first()).toBeVisible();
    };
    await ensureIccPeriod('2027', '1', '120.500000');
    await ensureIccPeriod('2027', '2', '126.525000');
  }
  await idxDialog.getByRole('button', { name: 'Cerrar' }).first().click();

  // Volver a PRESUPUESTO Y APU y probar bimonetario ARS | USD | Vista Dual
  await page.getByRole('tab', { name: 'PRESUPUESTO Y APU' }).click();
  await page.getByRole('button', { name: /Moneda Extranjera \(USD\)/i }).click();
  await expect(page.getByText(/USD\s+[\d.,]+/).first()).toBeVisible();
  await page.getByRole('button', { name: 'Vista Dual' }).click();
  await expect(page.getByText(/ARS\s+[\d.,]+.*USD\s+[\d.,]+/).first()).toBeVisible();
  await page.getByRole('button', { name: /Moneda Local \(ARS\)/i }).click();
  await expect(page.getByText(/ARS\s+\d{1,3}(?:\.\d{3})*,\d{2}/).first()).toBeVisible();
  await expect(page.locator('body')).not.toContainText(/FASE\s*\d+/i);
  await auditAndAssert('CostsIndices + Budget Dual Currency');
  await saveScenarioScreenshot(page, '03-apus-loaded-and-dual-currency.png');

  // =========================================================================
  // ESCENARIO 4: Costos Indirectos, Honorarios y Blindaje Real Vista Cliente
  // =========================================================================
  await page.getByRole('button', { name: 'Indirectos y Honorarios' }).first().click();
  const indDialog = page.getByRole('dialog');
  await expect(indDialog).toBeVisible();

  await indDialog.locator('#ind-category').selectOption('GASTOS_GENERALES');
  await indDialog.locator('#ind-mode').selectOption('PERCENTAGE_OF_DIRECT');
  await fillControlledNumeric(indDialog.locator('#ind-value'), '12');
  await indDialog.locator('#ind-desc').fill('Gastos Generales Internos Obra QA');
  await indDialog.locator('#ind-order').fill('1');
  await indDialog.getByRole('button', { name: '+ Agregar línea indirecta' }).click();
  await expect(indDialog.getByText('Gastos Generales Internos Obra QA')).toBeVisible();

  await indDialog.locator('#ind-category').selectOption('BENEFICIO');
  await indDialog.locator('#ind-mode').selectOption('PERCENTAGE_OF_SUBTOTAL');
  await fillControlledNumeric(indDialog.locator('#ind-value'), '15');
  await indDialog.locator('#ind-desc').fill('Beneficio Empresario Reservado');
  await indDialog.locator('#ind-order').fill('2');
  await indDialog.getByRole('button', { name: '+ Agregar línea indirecta' }).click();
  await expect(indDialog.getByText('Beneficio Empresario Reservado')).toBeVisible();

  // Guardar Honorarios + Aportes
  await fillControlledNumeric(indDialog.locator('#fee-val'), '8');
  await fillControlledNumeric(indDialog.locator('#pen-val'), '10');
  await fillControlledNumeric(indDialog.locator('#col-val'), '2');
  await indDialog.getByRole('button', { name: 'Guardar Honorarios y Aportes' }).click();
  await expect(
    page.getByText(/Honorarios, aportes y blindaje cliente actualizados/i).first(),
  ).toBeVisible();

  await indDialog.getByRole('button', { name: 'Cerrar' }).first().click();
  await expect(indDialog).toBeHidden();

  // Cambiar a Vista Cliente y auditar DOM + Payload de Red Real
  capturedClientViewPayload = null;
  await page.getByRole('button', { name: 'Vista Cliente' }).first().click();
  await expect(page.getByText('VISTA CLIENTE · PRESENTACIÓN COMERCIAL BLINDADA')).toBeVisible();

  const clientDomText = await page.getByLabel('Vista Cliente blindada').innerText();
  expect(clientDomText).not.toContain('Beneficio Empresario Reservado');
  expect(clientDomText).not.toContain('Gastos Generales Internos Obra QA');
  expect(clientDomText).not.toContain('MAT-90');
  expect(clientDomText).toMatch(/Costos Indirectos/i);

  expect(capturedClientViewPayload).not.toBeNull();
  const serializedClientPayload = JSON.stringify(capturedClientViewPayload);
  expect(serializedClientPayload).not.toContain('Beneficio Empresario Reservado');
  expect(serializedClientPayload).not.toContain('Gastos Generales Internos Obra QA');
  expect(serializedClientPayload.toLowerCase()).not.toContain('indirectcostitems');
  expect(serializedClientPayload.toLowerCase()).not.toContain('apulines');
  expect(serializedClientPayload).not.toContain('MAT-90');

  await saveScenarioScreenshot(page, '04-client-view-shielded.png');

  // Volver a Vista Profesional antes de pasar a Planificación
  await page.getByRole('button', { name: 'Vista Profesional' }).first().click();

  // =========================================================================
  // ESCENARIO 5: Planificación Constructiva (Gantt CPM, Cuadrillas, APU, Hist., Curva S)
  // =========================================================================
  await page.getByRole('tab', { name: 'PLANIFICACIÓN Y CURVAS' }).click();
  await page.getByRole('button', { name: 'Autogenerar Gantt' }).first().click();

  const autoDialog = page.getByRole('dialog');
  await expect(autoDialog).toBeVisible();
  await autoDialog.locator('#auto-start-input').fill('2027-01-04');
  await autoDialog.locator('#auto-level-select').selectOption('CHAPTER_WITH_ITEMS');
  const syncCheckbox = autoDialog.locator('#auto-sync-labor-apu');
  if (!(await syncCheckbox.isChecked())) {
    await syncCheckbox.check();
  }
  await autoDialog.getByRole('button', { name: 'Generar cronograma' }).click();
  await expect(autoDialog).toBeHidden();

  // Verificar 4 KPIs de Planificación
  await expect(page.getByText('Plazo Total Obra', { exact: true })).toBeVisible();
  await expect(page.getByText('Holgura por Redondeo', { exact: true })).toBeVisible();
  await expect(page.getByText('Ruta Crítica', { exact: true })).toBeVisible();
  await expect(page.getByText('Pico de Personal', { exact: true })).toBeVisible();

  // Alternar Vista por Rubros <-> Desglose por Ítems + expandir/colapsar rubro
  await page.getByRole('button', { name: 'Vista por Rubros' }).click();
  const expandSummaryBtn = page.locator('button[aria-label^="Expandir "]').first();
  if ((await expandSummaryBtn.count()) > 0) {
    await expandSummaryBtn.click();
    await expect(page.locator('button[aria-label^="Colapsar "]').first()).toBeVisible();
  }
  await page.getByRole('button', { name: 'Desglose por Ítems' }).click();

  // Capturar fecha fin inicial Lun-Vie para comparar luego con Lun-Sáb
  const kpiWrapTextMonFri = await page.getByText(/Fin estimado:/).first().innerText();

  // Abrir modal de tarea crítica de tipo ÍTEM (fila que tenga CRÍTICA y Cuadrilla / Editar)
  const itemTaskRow = page
    .locator('tbody tr')
    .filter({ has: page.getByText('CRÍTICA') })
    .filter({ hasNot: page.getByText(/ÍTEMS/) })
    .first();
  await expect(itemTaskRow).toBeVisible();
  const targetTaskCode = (await itemTaskRow.locator('td').first().innerText()).trim();
  await itemTaskRow.getByRole('button', { name: 'Cuadrilla / Editar' }).click();

  const taskDialog = page.getByRole('dialog');
  await expect(taskDialog).toBeVisible();
  await auditAndAssert('Modal: TaskCrewAndDependenciesModal');

  // Cambiar a cuadrilla desbalanceada (1 Oficial + 5 Ayudantes) -> alerta DESBALANCE CUADRILLA + delta positivo MO
  await fillControlledNumeric(taskDialog.locator('#crew-officials-input'), '1');
  await fillControlledNumeric(taskDialog.locator('#crew-helpers-input'), '5');
  await expect(taskDialog.getByText('DESBALANCE CUADRILLA')).toBeVisible();

  await taskDialog.getByRole('button', { name: 'Aplicar cuadrilla y recalcular' }).click();
  const deltaText = await taskDialog.getByTestId('crew-apu-delta').innerText();
  expect(deltaText).toMatch(/\+ARS\s+[\d.,]+/);

  // Probar creación deliberada de ciclo en Precedencias Constructivas -> HTTP 400 visible
  await taskDialog.getByRole('tab', { name: 'Precedencias Constructivas' }).click();
  const predOptions = taskDialog.locator('#dep-predecessor-select option');
  const predCount = await predOptions.count();
  let cycleSucceeded = false;

  // Buscar cualquier tarea candidata que genere un ciclo (tareas dependientes posteriores)
  for (let i = predCount - 1; i >= 1; i -= 1) {
    const val = await predOptions.nth(i).getAttribute('value');
    if (!val) continue;
    await taskDialog.locator('#dep-predecessor-select').selectOption(val);
    await taskDialog.getByRole('button', { name: 'Agregar' }).click();

    allowNextExpected400 = true;
    await taskDialog.getByRole('button', { name: 'Guardar precedencias' }).click();
    const alertBox = taskDialog.getByRole('alert');
    try {
      await alertBox.waitFor({ state: 'visible', timeout: 2500 });
      const errText = await alertBox.innerText();
      if (/ciclo|circular|predecesor|dependencia/i.test(errText)) {
        cycleSucceeded = true;
        // Quitar la fila inválida agregada
        const quitarBtn = taskDialog.getByRole('button', { name: 'Quitar' }).last();
        if ((await quitarBtn.count()) > 0) {
          await quitarBtn.click();
        }
        break;
      }
    } catch {
      // No hubo ciclo con esta candidata; quitar y probar otra si quedan
      const quitarBtn = taskDialog.getByRole('button', { name: 'Quitar' }).last();
      if ((await quitarBtn.count()) > 0) {
        await quitarBtn.click();
        await taskDialog.getByRole('button', { name: 'Guardar precedencias' }).click();
      }
    } finally {
      allowNextExpected400 = false;
    }
  }
  expect(cycleSucceeded, `No se logró provocar un ciclo esperado en ${targetTaskCode}`).toBe(true);

  await taskDialog.getByRole('button', { name: 'Cerrar' }).first().click();
  await expect(taskDialog).toBeHidden();

  // Alternar Lun–Vie (8h) -> Lun–Sáb (8h) y verificar cambio de fecha fin y franjas no laborables SVG
  const ganttSvg = page.getByTestId('gantt-svg');
  const weekendRectsBefore = await ganttSvg.locator('rect[fill="#F4F4F4"]').count();
  await page.getByRole('button', { name: 'Lun–Sáb (8h)' }).click();
  await page.waitForTimeout(400);
  const weekendRectsAfter = await ganttSvg.locator('rect[fill="#F4F4F4"]').count();
  const kpiWrapTextMonSat = await page.getByText(/Fin estimado:/).first().innerText();
  expect(weekendRectsAfter).toBeLessThanOrEqual(weekendRectsBefore);
  expect(kpiWrapTextMonSat).not.toEqual(kpiWrapTextMonFri);
  await auditAndAssert('Planning Gantt');

  // Histograma MO
  await page.getByRole('button', { name: 'Histograma MO' }).first().click();
  await expect(page.getByTestId('workforce-histogram-svg')).toBeVisible();
  await auditAndAssert('Planning Histograma MO');

  // Curva de Inversión (S) con ICC
  await page.getByRole('tab', { name: 'Curva de Inversión (S)' }).click();
  await expect(page.getByTestId('investment-curve-svg')).toBeVisible();
  const idxSelect = page.getByLabel('Índice de reexpresión');
  await idxSelect.selectOption('ICC');
  await expect(page.getByTestId('investment-curve-svg')).toBeVisible();
  await auditAndAssert('Planning Curva S (ICC)');
  await saveScenarioScreenshot(page, '05-planning-gantt-cpm-histogram-curve.png');

  // =========================================================================
  // ESCENARIO 6: Congelamiento v1, Control Real y Certificado por Triplicado
  // =========================================================================
  await page.getByRole('tab', { name: 'INICIO / PROYECTOS' }).click();
  await page
    .locator('article')
    .filter({ hasText: projectName })
    .getByRole('button', { name: 'Abrir proyecto' })
    .click();
  await page.getByRole('button', { name: 'Emitir / Congelar' }).click();
  const freezeDialog = page.getByRole('dialog');
  await expect(freezeDialog).toBeVisible();
  await freezeDialog.getByRole('button', { name: 'Congelar definitivamente' }).click();
  await expect(freezeDialog).toBeHidden();
  await expect(page.getByText('CONGELADO', { exact: true }).first()).toBeVisible();
  await expect(page.getByText(/SHA-256:/).first()).toBeVisible();

  // Verificar bloqueo de edición en PRESUPUESTO Y APU (botón Agregar desde catálogo / Nuevo rubro deshabilitados)
  await page.getByRole('tab', { name: 'PRESUPUESTO Y APU' }).click();
  await expect(page.getByRole('button', { name: 'Nuevo rubro' }).first()).toBeDisabled();

  // Registrar Pago / Real sobre el primer ítem con sobrecosto y mayor cantidad real que teórica
  await page.getByRole('button', { name: 'Pago / Real' }).first().click();
  const expenseDialog = page.getByRole('dialog');
  await expect(expenseDialog).toBeVisible();
  await expenseDialog.locator('#exp-cat').selectOption('MATERIAL');
  await expenseDialog.locator('#exp-sup').fill('Corralón QA S.R.L.');
  await expenseDialog.locator('#exp-inv').fill('FA-0001-00009911');
  await fillControlledNumeric(expenseDialog.locator('#exp-qty'), '999');
  await fillControlledNumeric(expenseDialog.locator('#exp-paid'), '50000000');
  await expenseDialog.getByRole('button', { name: '+ Registrar Pago / Consumo Real' }).click();
  await expect(expenseDialog.getByText('FA-0001-00009911')).toBeVisible();
  await expenseDialog.getByRole('button', { name: 'Cerrar' }).first().click();

  // Abrir Control Real y Desviaciones
  await page.getByRole('button', { name: 'Control Real y Desviaciones' }).first().click();
  await expect(page.getByText('[SOBRECOSTO]').first()).toBeVisible();
  await auditAndAssert('Budget Control Real y Desviaciones');

  // Ir a CERTIFICADOS y emitir CERT-001 (Asistente de 3 pasos)
  await page.getByRole('tab', { name: 'CERTIFICADOS' }).click();
  const certProjectOpt = await page
    .locator('#certs-project option', { hasText: projectName })
    .first()
    .getAttribute('value');
  expect(certProjectOpt).toBeTruthy();
  await page.locator('#certs-project').selectOption(certProjectOpt!);
  await page.getByRole('button', { name: '+ Nuevo Certificado de Obra' }).first().click();

  const certWizard = page.getByRole('dialog');
  await expect(certWizard).toBeVisible();
  await certWizard.locator('#cert-start').fill('2027-01-01');
  await certWizard.locator('#cert-end').fill('2027-01-31');
  await certWizard.locator('#cert-issue').fill('2027-02-01');
  await certWizard.getByRole('button', { name: /Paso 2: Seleccionar ítems/i }).click();

  const certItemCheckbox = certWizard
    .locator('input[type="checkbox"][aria-label^="Certificar "]')
    .first();
  await expect(certItemCheckbox).toBeVisible();
  await certItemCheckbox.check();
  const qtyField = certWizard.locator('input[id^="qty-"]').first();
  await fillControlledNumeric(qtyField, '5');

  await certWizard.getByRole('button', { name: /Paso 3: Calcular y Revisar/i }).click();
  await certWizard.getByRole('button', { name: 'Emitir Certificado' }).click();
  await expect(certWizard).toBeHidden();

  await expect(page.getByText('CERT-001').first()).toBeVisible();
  await page.getByRole('button', { name: 'Vista Previa Triplicado' }).first().click();
  const triPreviewDialog = page.getByRole('dialog');
  await expect(triPreviewDialog).toBeVisible();
  await expect(triPreviewDialog.getByText('Generando los 3 ejemplares oficiales...')).toBeHidden();
  await expect(triPreviewDialog.getByText(/Firma/i).first()).toBeVisible();
  const previewText = await triPreviewDialog.innerText();
  expect(previewText.toUpperCase()).toContain('ORIGINAL');
  expect(previewText.toUpperCase()).toContain('DUPLICADO');
  expect(previewText.toUpperCase()).toContain('TRIPLICADO');
  expect(previewText).toMatch(/\d+,\d{2}\/\d+,\d{2}/);
  expect(previewText).toMatch(/\(\d+,\d{2}%\)/);

  await saveScenarioScreenshot(page, '06-frozen-variance-cert-triplicate.png');
  await triPreviewDialog.getByRole('button', { name: 'Cerrar' }).first().click();
  await auditAndAssert('Certificates');

  // =========================================================================
  // ESCENARIO 7: Descarga y Verificación Real de los 4 Entregables (EXPORTACIÓN)
  // =========================================================================
  await page.getByRole('tab', { name: 'EXPORTACIÓN' }).click();
  await auditAndAssert('Export');

  const downloadFile = async (buttonName: string): Promise<string> => {
    const downloadPromise = page.waitForEvent('download');
    await page.getByRole('button', { name: buttonName }).click();
    const download = await downloadPromise;
    const suggested = download.suggestedFilename();
    expect(suggested).toMatch(/^ArchiPlan_/);
    let outPath = path.join(DOWNLOADS_DIR, suggested);
    try {
      await download.saveAs(outPath);
    } catch {
      const parsed = path.parse(suggested);
      outPath = path.join(DOWNLOADS_DIR, `${parsed.name}_${uniqueSuffix}${parsed.ext}`);
      await download.saveAs(outPath);
    }
    const stat = fs.statSync(outPath);
    expect(stat.size).toBeGreaterThan(500);
    return outPath;
  };

  const pdfClientPath = await downloadFile('Descargar PDF Cliente');
  const pdfProfessionalPath = await downloadFile('Descargar PDF Profesional');
  const pdfTriplicatePath = await downloadFile('Descargar Certificado Triplicado');
  const excelPath = await downloadFile('Descargar Excel (.xlsx)');

  const verifySummary = verifyDeliverablesWithDotnetFsi({
    pdfClientPath,
    pdfProfessionalPath,
    pdfTriplicatePath,
    excelPath,
  });

  expect(verifySummary.pdfClient.pages).toBeGreaterThan(0);
  expect(verifySummary.pdfClient.hasGlobalIndirects).toBe(true);
  expect(verifySummary.pdfClient.hasClientFooter).toBe(true);
  expect(verifySummary.pdfClient.leakedForbiddenTerms).toEqual([]);

  expect(verifySummary.pdfProfessional.pages).toBeGreaterThan(0);
  expect(verifySummary.pdfProfessional.hasApu).toBe(true);
  expect(verifySummary.pdfProfessional.hasIndirects).toBe(true);
  expect(verifySummary.pdfProfessional.hasAnx05).toBe(true);
  expect(verifySummary.pdfProfessional.hasProfFooter).toBe(true);
  expect(verifySummary.pdfProfessional.hasArPercent100).toBe(true);
  expect(verifySummary.pdfProfessional.hasUsdInAnx03).toBe(true);

  expect(verifySummary.pdfTriplicate.pages).toBeGreaterThanOrEqual(3);
  expect(verifySummary.pdfTriplicate.hasOriginal).toBe(true);
  expect(verifySummary.pdfTriplicate.hasDuplicado).toBe(true);
  expect(verifySummary.pdfTriplicate.hasTriplicado).toBe(true);
  expect(verifySummary.pdfTriplicate.hasTriFooter).toBe(true);
  expect(verifySummary.pdfTriplicate.hasFactorAr).toBe(true);

  expect(verifySummary.excel.sheetNames.length).toBe(6);
  for (const sheet of verifySummary.excel.sheetNames) {
    expect(verifySummary.excel.formulaCounts[sheet], `Hoja ${sheet} sin fórmulas vivas`).toBeGreaterThan(0);
  }
  expect(verifySummary.excel.formulaErrors).toEqual([]);
  expect(verifySummary.excel.rawEnumLeaks).toEqual([]);
  expect(verifySummary.excel.hasLiveControlLink).toBe(true);
  expect(verifySummary.excel.allLandscapeFitToWidth).toBe(true);
  expect(verifySummary.excel.grandTotalArs).toMatch(/^ARS /);
  expect(verifySummary.excel.grandTotalUsd).toMatch(/^USD /);
  expect(verifySummary.excel.clientPdfMatchesArsAndUsd).toBe(true);
  expect(verifySummary.excel.profPdfMatchesArsAndUsd).toBe(true);

  await saveScenarioScreenshot(page, '07-export-deliverables-verified.png');

  // =========================================================================
  // ESCENARIO 8: Auditoría Final de Estética + Captura Final
  // =========================================================================
  await auditAndAssert('Export Final Viewport');
  await saveScenarioScreenshot(page, '08-final-aesthetics-audit.png');

  expect(consoleErrors, 'console.error events').toEqual([]);
  expect(pageErrors, 'uncaught pageerror events').toEqual([]);
  expect(unexpectedHttpErrors, 'unexpected HTTP 4xx/5xx responses').toEqual([]);

  // Guardar reporte estructurado local en artifacts (para trazabilidad exacta en informe final)
  fs.writeFileSync(
    path.join(ARTIFACTS_DIR, 'qa-summary.json'),
    JSON.stringify(
      {
        projectName,
        targetTaskCode,
        downloads: {
          pdfClientPath,
          pdfProfessionalPath,
          pdfTriplicatePath,
          excelPath,
        },
        verifySummary,
        aestheticAudits: aestheticAudits.map((a) => ({
          contextName: a.contextName,
          clean: true,
        })),
      },
      null,
      2,
    ),
    'utf8',
  );
});
