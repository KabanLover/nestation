// Nestation New City CC BY-NC 3.0
namespace Content.Shared._Nestation.ArmorPatch;

[RegisterComponent]
public sealed partial class ArmorPatchComponent : Component
{
    [DataField(required: true)]
    public string Rsi = string.Empty;

    [DataField]
    public string State = "equipped-OUTERCLOTHING";
}
