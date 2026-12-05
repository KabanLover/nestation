// Nestation New City CC BY-NC 3.0
namespace Content.Server._Nestation.Residents;

[RegisterComponent]
public sealed partial class ResidentWaypointComponent : Component
{
    [DataField]
    public string Route = "hallway";

    [DataField]
    public int Order;

    [DataField]
    public string Area = "hallway";

    [DataField]
    public ResidentWaypointKind Kind = ResidentWaypointKind.Walk;

    [DataField]
    public float DwellMin = 15f;

    [DataField]
    public float DwellMax = 60f;
}
