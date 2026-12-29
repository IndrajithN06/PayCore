namespace PayCore.Api.Dashboard;

public record DashboardSummary(
    IReadOnlyDictionary<string, int> CountsByStatus,
    int NeedingReconciliation,
    IReadOnlyList<CurrencyTotal> Totals);

/// <summary>
/// <see cref="GrossCaptured"/> is what was captured, before refunds or
/// reversals. It is not the money retained.
/// </summary>
public record CurrencyTotal(string Currency, long GrossCaptured);
