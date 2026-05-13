using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class MacroEndpoints
{
    internal static void MapMacroEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/macro");

        group.MapGet("/regime", GetRegimeAsync)
            .WithName("GetMacroRegime")
            .WithSummary("Returns the latest macro-regime snapshot (T10Y2Y, FEDFUNDS, VIXCLS) and a Green/Amber/Red market label.");
    }

    private static async Task<IResult> GetRegimeAsync(
        IMacroRegimeQueryService macroQueryService,
        CancellationToken cancellationToken)
    {
        var regime = await macroQueryService.GetRegimeAsync(cancellationToken);

        return regime is null
            ? Results.NoContent()
            : Results.Ok(regime);
    }
}
