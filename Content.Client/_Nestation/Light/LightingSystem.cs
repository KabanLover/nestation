// Nestation New City CC BY-NC 3.0
// Based on Starlight (https://github.com/ss14Starlight/space-station-14), Modified MIT License
using Content.Shared._Nestation.CCVars;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._Nestation.Light;

public sealed partial class LightingSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        Log.Info($"Nestation lighting started: gi={_cfg.GetCVar(NestationLightCVars.GlobalIllumination)}, miami={_cfg.GetCVar(NestationLightCVars.Miami)}, tonemap={_cfg.GetCVar(NestationLightCVars.LightTonemap)}");
        Subs.CVar(_cfg, NestationLightCVars.LightTonemap, _ => UpdateTonemapOverlay());
        Subs.CVar(_cfg, NestationLightCVars.LightBoost, _ => UpdateTonemapOverlay());
        Subs.CVar(_cfg, NestationLightCVars.GlobalIllumination, OnGlobalIlluminationChanged, true);
        Subs.CVar(_cfg, NestationLightCVars.Miami, OnMiamiChanged, true);
        UpdateTonemapOverlay();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<LightTonemapOverlay>();
        _overlay.RemoveOverlay<GlobalIlluminationOverlay>();
        _overlay.RemoveOverlay<LightEmissionOverlay>();
        _overlay.RemoveOverlay<MiamiGradeOverlay>();
    }

    private void OnMiamiChanged(bool enabled)
    {
        if (!enabled)
        {
            _overlay.RemoveOverlay<MiamiGradeOverlay>();
            Log.Info("Nestation lighting: miami overlay removed");
            return;
        }

        if (_overlay.HasOverlay<MiamiGradeOverlay>())
            return;

        try
        {
            _overlay.AddOverlay(new MiamiGradeOverlay());
            Log.Info("Nestation lighting: miami overlay added");
        }
        catch (Exception e)
        {
            Log.Error($"Nestation lighting: miami overlay failed to start: {e}");
        }
    }

    private void OnGlobalIlluminationChanged(bool enabled)
    {
        if (!enabled)
        {
            _overlay.RemoveOverlay<GlobalIlluminationOverlay>();
            _overlay.RemoveOverlay<LightEmissionOverlay>();
            return;
        }

        if (!_overlay.HasOverlay<GlobalIlluminationOverlay>())
            _overlay.AddOverlay(new GlobalIlluminationOverlay());

        if (!_overlay.HasOverlay<LightEmissionOverlay>())
            _overlay.AddOverlay(new LightEmissionOverlay());
    }

    private void UpdateTonemapOverlay()
    {
        var enabled = _cfg.GetCVar(NestationLightCVars.LightTonemap)
            || _cfg.GetCVar(NestationLightCVars.LightBoost) > LightTonemapOverlay.MinLightBoost;
        if (!enabled)
            _overlay.RemoveOverlay<LightTonemapOverlay>();
        else if (!_overlay.HasOverlay<LightTonemapOverlay>())
            _overlay.AddOverlay(new LightTonemapOverlay());
    }
}
