// Nestation New City CC BY-NC 3.0
using Content.Shared._Nestation.ArmorPatch;
using Content.Shared.Armor;
using Content.Shared.Clothing.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server._Nestation.ArmorPatch;

public sealed class ArmorPatchSystem : EntitySystem
{
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ArmorComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ArmorPatchedComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
    }

    private void OnInteractUsing(EntityUid uid, ArmorComponent armor, InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<ArmorPatchComponent>(args.Used, out var patch))
            return;

        if (!TryComp<ClothingComponent>(uid, out var clothing) || !clothing.Slots.HasFlag(SlotFlags.OUTERCLOTHING))
            return;

        args.Handled = true;

        var patched = EnsureComp<ArmorPatchedComponent>(uid);
        if (patched.Rsi != null)
        {
            _popup.PopupEntity(Loc.GetString("nestation-armor-patch-exists"), uid, args.User);
            return;
        }

        var container = _container.EnsureContainer<ContainerSlot>(uid, ArmorPatchedComponent.ContainerId);
        if (!_hands.TryDropIntoContainer(args.User, args.Used, container))
            return;

        patched.Rsi = patch.Rsi;
        patched.State = patch.State;
        Dirty(uid, patched);

        _popup.PopupEntity(Loc.GetString("nestation-armor-patch-attached"), uid, args.User);
    }

    private void OnGetVerbs(EntityUid uid, ArmorPatchedComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (component.Rsi == null || !args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("nestation-armor-patch-remove"),
            Priority = 1,
            Act = () => RemovePatch(uid, component, user)
        });
    }

    private void RemovePatch(EntityUid uid, ArmorPatchedComponent component, EntityUid user)
    {
        if (component.Rsi == null)
            return;

        if (!_container.TryGetContainer(uid, ArmorPatchedComponent.ContainerId, out var container) ||
            container.ContainedEntities.Count == 0)
        {
            component.Rsi = null;
            Dirty(uid, component);
            return;
        }

        var patch = container.ContainedEntities[0];
        if (!_container.Remove(patch, container))
            return;

        component.Rsi = null;
        Dirty(uid, component);

        _hands.PickupOrDrop(user, patch);
    }
}
