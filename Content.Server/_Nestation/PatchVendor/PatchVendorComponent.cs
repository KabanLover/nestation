// Nestation New City CC BY-NC 3.0
namespace Content.Server._Nestation.PatchVendor;

[RegisterComponent]
public sealed partial class PatchVendorComponent : Component
{
    public EntityUid? PendingActor;

    public TimeSpan? LastEjectEnd;
}
