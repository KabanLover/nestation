// Nestation New City CC BY-NC 3.0
using Content.Server.GameTicking;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server.Nestation;

public sealed partial class MapShuttleSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    private static readonly HashSet<string> WithoutShuttle = new()
    {
        "AnarheyCity",
        "AnarheyCityEasy",
        "Hajin",
    };

    private static readonly HashSet<string> WithShuttle = new()
    {
        "Box",
        "Bagel",
        "Saltern",
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LoadingMapsEvent>(OnLoadingMaps);
    }

    private void OnLoadingMaps(LoadingMapsEvent ev)
    {
        if (ev.Maps.Count == 0)
            return;

        var id = ev.Maps[0].ID;

        if (WithoutShuttle.Contains(id))
            _cfg.SetCVar(CCVars.EmergencyShuttleEnabled, false);
        else if (WithShuttle.Contains(id))
            _cfg.SetCVar(CCVars.EmergencyShuttleEnabled, true);
    }
}
