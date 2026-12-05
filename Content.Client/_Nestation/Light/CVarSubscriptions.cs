// Nestation New City CC BY-NC 3.0
// Based on Starlight (https://github.com/ss14Starlight/space-station-14), Modified MIT License
using Robust.Shared.Configuration;

namespace Content.Client._Nestation.Light;

public sealed class CVarSubscriptions(IConfigurationManager cfg) : IDisposable
{
    private readonly List<Action> _unsubscribe = [];

    public CVarSubscriptions Track<T>(CVarDef<T> cvar, Action<T> onChanged, bool invokeImmediately = true)
        where T : notnull
    {
        cfg.OnValueChanged(cvar, onChanged, invokeImmediately);
        _unsubscribe.Add(() => cfg.UnsubValueChanged(cvar, onChanged));
        return this;
    }

    public void Dispose()
    {
        foreach (var unsubscribe in _unsubscribe)
            unsubscribe();

        _unsubscribe.Clear();
    }
}
