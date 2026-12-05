// Nestation New City CC BY-NC 3.0
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Movement.Pulling.Components;
using Robust.Shared.Random;

namespace Content.Server._Nestation.Residents;

public sealed partial class ResidentSystem
{
    private void CheckHandling(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        CheckPulled(uid, comp);
        CheckTheft(uid, comp, now);
    }

    private void CheckPulled(EntityUid uid, ResidentComponent comp)
    {
        if (!TryComp<PullableComponent>(uid, out var pullable) || pullable.Puller is not { } puller || !Exists(puller))
        {
            comp.PulledBy = null;
            return;
        }

        comp.PulledBy = puller;

        if (!OffCooldown(comp, puller, "pulled", 10f))
            return;

        Respond(uid, comp, "pulled", puller, 0.3f, Stimulus.Attacked);
    }

    private void CheckTheft(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var current = new HashSet<EntityUid>();

        foreach (var held in _hands.EnumerateHeld(uid))
            current.Add(held);

        if (_inventory.TryGetContainerSlotEnumerator(uid, out var enumerator, SlotFlags.All))
        {
            while (enumerator.NextItem(out var item))
                current.Add(item);
        }

        EntityUid? thief = null;

        if (now >= comp.IgnoreLossUntil)
        {
            foreach (var old in comp.Belongings)
            {
                if (current.Contains(old) || !Exists(old))
                    continue;

                var holder = HolderOf(old);
                if (holder is not { } other || other == uid)
                    continue;

                thief = other;
                break;
            }
        }

        comp.Belongings = current;

        if (thief is not { } robber || !OffCooldown(comp, robber, "robbed", 6f))
            return;

        Respond(uid, comp, "robbed", robber, 0.35f, Stimulus.Attacked);
    }

    private EntityUid? HolderOf(EntityUid item)
    {
        var current = item;

        for (var i = 0; i < 6 && _container.IsEntityInContainer(current); i++)
        {
            var parent = Transform(current).ParentUid;
            if (HasComp<HumanoidProfileComponent>(parent))
                return parent;

            current = parent;
        }

        return null;
    }
}
