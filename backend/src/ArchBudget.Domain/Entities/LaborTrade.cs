namespace ArchBudget.Domain.Entities;

public enum LaborTrade
{
    Albanileria = 1,
    HormigonArmado = 2,
    MovimientoSuelos = 3,
    SteelFraming = 4,
    EstructuraMetalica = 5,
    CarpinteriaMadera = 6,
    ObraSeca = 7,
    CubiertasZingueria = 8,
    RevoquesYeseria = 9,
    PisosRevestimientos = 10,
    CarpinteriaAberturas = 11,
    Vidrieria = 12,
    Pintura = 13,
    Electricidad = 14,
    Sanitaria = 15,
    GasMatriculado = 16,
    Climatizacion = 17,
    PaisajismoJardineria = 18,
    RiegoAutomatizado = 19,
    MobiliarioEquipamiento = 20,
    Marmoleria = 21,
    LimpiezaVarios = 22
}

public static class LaborTradeCatalog
{
    public const string DefaultCode = "ALBANILERIA";

    private static readonly (LaborTrade Trade, string Code)[] Entries =
    [
        (LaborTrade.Albanileria, "ALBANILERIA"),
        (LaborTrade.HormigonArmado, "HORMIGON_ARMADO"),
        (LaborTrade.MovimientoSuelos, "MOVIMIENTO_SUELOS"),
        (LaborTrade.SteelFraming, "STEEL_FRAMING"),
        (LaborTrade.EstructuraMetalica, "ESTRUCTURA_METALICA"),
        (LaborTrade.CarpinteriaMadera, "CARPINTERIA_MADERA"),
        (LaborTrade.ObraSeca, "OBRA_SECA"),
        (LaborTrade.CubiertasZingueria, "CUBIERTAS_ZINGUERIA"),
        (LaborTrade.RevoquesYeseria, "REVOQUES_YESERIA"),
        (LaborTrade.PisosRevestimientos, "PISOS_REVESTIMIENTOS"),
        (LaborTrade.CarpinteriaAberturas, "CARPINTERIA_ABERTURAS"),
        (LaborTrade.Vidrieria, "VIDRIERIA"),
        (LaborTrade.Pintura, "PINTURA"),
        (LaborTrade.Electricidad, "ELECTRICIDAD"),
        (LaborTrade.Sanitaria, "SANITARIA"),
        (LaborTrade.GasMatriculado, "GAS_MATRICULADO"),
        (LaborTrade.Climatizacion, "CLIMATIZACION"),
        (LaborTrade.PaisajismoJardineria, "PAISAJISMO_JARDINERIA"),
        (LaborTrade.RiegoAutomatizado, "RIEGO_AUTOMATIZADO"),
        (LaborTrade.MobiliarioEquipamiento, "MOBILIARIO_EQUIPAMIENTO"),
        (LaborTrade.Marmoleria, "MARMOLERIA"),
        (LaborTrade.LimpiezaVarios, "LIMPIEZA_VARIOS")
    ];

    private static readonly Dictionary<LaborTrade, string> TradeToCode =
        Entries.ToDictionary(e => e.Trade, e => e.Code);

    private static readonly Dictionary<string, LaborTrade> CodeToTrade =
        Entries.ToDictionary(e => e.Code, e => e.Trade, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> AllCodes { get; } =
        Entries.Select(e => e.Code).ToArray();

    public static string ToCode(LaborTrade trade) =>
        TradeToCode.TryGetValue(trade, out var code)
            ? code
            : throw new ArgumentOutOfRangeException(nameof(trade), trade, "Especialidad de mano de obra inválida.");

    public static bool IsValid(string? value) => TryParse(value, out _);

    public static bool TryParse(string? value, out LaborTrade trade)
    {
        trade = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (CodeToTrade.TryGetValue(trimmed, out trade))
        {
            return true;
        }

        if (Enum.TryParse<LaborTrade>(trimmed, ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
        {
            trade = parsed;
            return true;
        }

        return false;
    }

    public static LaborTrade Parse(string value, string paramName = "laborTrade")
    {
        if (!TryParse(value, out var trade))
        {
            throw new ArgumentException(
                $"Especialidad de mano de obra '{value}' inválida. Valores admitidos: {string.Join(", ", AllCodes)}.",
                paramName);
        }

        return trade;
    }

    public static string NormalizeRequired(string? value, string paramName = "laborTrade")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                $"La especialidad de mano de obra es obligatoria. Valores admitidos: {string.Join(", ", AllCodes)}.",
                paramName);
        }

        return ToCode(Parse(value, paramName));
    }
}
