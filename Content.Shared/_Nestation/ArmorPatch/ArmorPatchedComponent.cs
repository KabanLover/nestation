// Nestation New City CC BY-NC 3.0
using Robust.Shared.GameStates;

namespace Content.Shared._Nestation.ArmorPatch;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class ArmorPatchedComponent : Component
{
    public const string ContainerId = "nestation-armor-patch";

    [DataField, AutoNetworkedField]
    public string? Rsi;

    [DataField, AutoNetworkedField]
    public string State = "equipped-OUTERCLOTHING";
}
