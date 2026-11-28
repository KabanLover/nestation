// Nestation new city CC BY-NC 3.0
namespace Content.Shared._Nestation.XenoHive;

public enum XenoPheromoneKind : byte
{
    Regen,
    Speed,
}

[RegisterComponent]
public sealed partial class XenoPheromoneComponent : Component
{
    [DataField]
    public XenoPheromoneKind Kind = XenoPheromoneKind.Regen;

    [DataField]
    public float Multiplier = 1.35f;
}
