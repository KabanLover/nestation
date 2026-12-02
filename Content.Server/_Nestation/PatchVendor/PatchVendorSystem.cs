// Nestation New City CC BY-NC 3.0
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.VendingMachines;
using Content.Shared.VendingMachines.Components;

namespace Content.Server._Nestation.PatchVendor;

public sealed class PatchVendorSystem : EntitySystem
{
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PatchVendorComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);

        Subs.BuiEvents<PatchVendorComponent>(VendingMachineUiKey.Key, subs =>
        {
            subs.Event<VendingMachineEjectMessage>(OnEjectMessage);
        });
    }

    private void OnOpenAttempt(EntityUid uid, PatchVendorComponent component, ActivatableUIOpenAttemptEvent args)
    {
        if (!HasTaken(args.User))
            return;

        args.Cancel();

        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("nestation-patch-vendor-already-taken"), uid, args.User);
    }

    private void OnEjectMessage(Entity<PatchVendorComponent> ent, ref VendingMachineEjectMessage args)
    {
        if (args.Actor is not { Valid: true } actor)
            return;

        ent.Comp.PendingActor ??= actor;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PatchVendorComponent, VendingMachineEjectComponent>();
        while (query.MoveNext(out var uid, out var comp, out var eject))
        {
            if (comp.PendingActor is not { } actor)
                continue;

            comp.PendingActor = null;

            if (eject.EjectEnd is not { } end || end == comp.LastEjectEnd)
                continue;

            comp.LastEjectEnd = end;
            MarkTaken(actor);
            _ui.CloseUi(uid, VendingMachineUiKey.Key, actor);
        }
    }

    private bool HasTaken(EntityUid user)
    {
        if (HasComp<PatchVendorTakenComponent>(user))
            return true;

        return _mind.TryGetMind(user, out var mindId, out _) && HasComp<PatchVendorTakenComponent>(mindId);
    }

    private void MarkTaken(EntityUid user)
    {
        EnsureComp<PatchVendorTakenComponent>(user);

        if (_mind.TryGetMind(user, out var mindId, out _))
            EnsureComp<PatchVendorTakenComponent>(mindId);
    }
}
