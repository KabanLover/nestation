// Nestation New City CC BY-NC 3.0
using System.Linq;
using Content.Server.NPC.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Medical.Healing;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Smoking;
using Content.Shared.Storage.Components;
using Content.Shared.Storage;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Random;

namespace Content.Server._Nestation.Residents;

public sealed partial class ResidentSystem
{
    private static readonly HashSet<string> KeepInHand = new()
    {
        "food", "drink", "alcohol", "pill", "brutepack", "ointment", "gauze", "melee", "medkit", "cigarette",
    };

    private string ItemCategory(EntityUid item)
    {
        var proto = MetaData(item).EntityPrototype?.ID ?? string.Empty;

        if (TryComp<EdibleComponent>(item, out var edible))
        {
            var type = _ingestion.GetEdibleType(new Entity<EdibleComponent?>(item, edible));
            if (type is { } edibleType && edibleType == IngestionSystem.Drink)
                return ResidentCatalog.IsAlcohol(proto) ? "alcohol" : "drink";

            return ResidentCatalog.Classify(proto) == "pill" ? "pill" : "food";
        }

        if (HasComp<SmokableComponent>(item))
            return "cigarette";

        var category = ResidentCatalog.Classify(proto);

        if (HasComp<HealingComponent>(item))
            return ResidentCatalog.HealingCategories.Contains(category) ? category : "brutepack";

        if (category == string.Empty && HasComp<GunComponent>(item))
            return "gun";

        if (category == string.Empty && TryComp<MeleeWeaponComponent>(item, out var melee) && melee.Damage != null && melee.Damage.GetTotal().Float() >= 8f)
            return "melee";

        return category;
    }

    private string ItemName(EntityUid item)
    {
        return MetaData(item).EntityName;
    }

    private List<EntityUid> Carried(EntityUid uid)
    {
        var result = new List<EntityUid>();

        foreach (var item in _hands.EnumerateHeld(uid))
            result.Add(item);

        if (_inventory.TryGetContainerSlotEnumerator(uid, out var enumerator, SlotFlags.POCKET | SlotFlags.BELT))
        {
            while (enumerator.NextItem(out var item))
                result.Add(item);
        }

        return result;
    }

    private bool HasCarried(EntityUid uid, string category, out EntityUid found)
    {
        foreach (var item in Carried(uid))
        {
            if (ItemCategory(item) != category)
                continue;

            found = item;
            return true;
        }

        found = default;
        return false;
    }

    private bool IsHeld(EntityUid uid, EntityUid item)
    {
        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (held == item)
                return true;
        }

        return false;
    }

    private bool EnsureFreeHand(EntityUid uid)
    {
        if (_hands.TryGetEmptyHand(uid, out _))
            return true;

        foreach (var held in _hands.EnumerateHeld(uid))
        {
            var category = ItemCategory(held);
            if (KeepInHand.Contains(category))
                continue;

            if (_inventory.TryEquip(uid, uid, held, "pocket1", true) || _inventory.TryEquip(uid, uid, held, "pocket2", true))
                return true;
        }

        return false;
    }

    private bool TakeToHand(EntityUid uid, EntityUid item)
    {
        if (IsHeld(uid, item))
            return true;

        if (!EnsureFreeHand(uid))
            return false;

        if (_container.IsEntityInContainer(item))
            _container.TryRemoveFromContainer(item);

        return _hands.TryPickupAnyHand(uid, item, checkActionBlocker: false);
    }

    private bool TakeFromStorageItem(EntityUid uid, EntityUid storageItem, Func<EntityUid, bool> accept)
    {
        if (!TryComp<StorageComponent>(storageItem, out var storage))
            return false;

        foreach (var contained in storage.Container.ContainedEntities.ToArray())
        {
            if (!accept(contained))
                continue;

            if (!EnsureFreeHand(uid) || !_container.TryRemoveFromContainer(contained))
                return false;

            return _hands.TryPickupAnyHand(uid, contained, checkActionBlocker: false);
        }

        return false;
    }

    private bool StorageHas(EntityUid storageItem, Func<EntityUid, bool> accept)
    {
        if (!TryComp<StorageComponent>(storageItem, out var storage))
            return false;

        foreach (var contained in storage.Container.ContainedEntities)
        {
            if (accept(contained))
                return true;
        }

        return false;
    }

    private bool IsHealing(EntityUid item)
    {
        var category = ItemCategory(item);
        return ResidentCatalog.HealingCategories.Contains(category);
    }

    private bool IsCigarette(EntityUid item)
    {
        return HasComp<SmokableComponent>(item);
    }

    private float Interest(ResidentComponent comp, string category, bool hurt)
    {
        var smoker = comp.Traits.HasFlag(ResidentTrait.Smoker);
        var drinker = comp.Traits.HasFlag(ResidentTrait.Drinker);
        var greedy = comp.Traits.HasFlag(ResidentTrait.Greedy);

        switch (category)
        {
            case "pill":
            case "brutepack":
            case "ointment":
            case "gauze":
            case "medkit":
                return hurt ? 10f : 0.4f + comp.Curiosity * 0.5f;
            case "cigarette":
            case "cigpack":
                return smoker ? 5f : 0.2f;
            case "lighter":
                return smoker ? 5f : 0.4f;
            case "alcohol":
                return drinker ? 5f : 0.3f;
            case "food":
                return WantsFood(comp) ? 8f : 0.4f;
            case "drink":
                return WantsFood(comp) ? 8f : 0.3f;
            case "melee":
                return comp.Courage < 0.5f || comp.Traits.HasFlag(ResidentTrait.Paranoid) ? 3f : 0.4f;
            case "cash":
                return greedy ? 4f : 1.5f;
            case "hat":
            case "gloves":
                return 1f + comp.Curiosity;
            default:
                return ResidentCatalog.CuriousTakeables.Contains(category) ? 0.5f + comp.Curiosity + (greedy ? 0.5f : 0f) : 0f;
        }
    }

    private (EntityUid Item, string Category)? FindLoose(EntityUid uid, ResidentComponent comp, float range, Func<string, EntityUid, bool> accept)
    {
        var coords = _transform.GetMapCoordinates(uid);
        EntityUid? best = null;
        var bestCategory = string.Empty;
        var bestDist = float.MaxValue;

        foreach (var (item, _) in _lookup.GetEntitiesInRange<ItemComponent>(coords, range, LookupFlags.Dynamic | LookupFlags.Sundries | LookupFlags.Uncontained))
        {
            if (IsBad(comp, item) || _container.IsEntityInContainer(item))
                continue;

            var category = ItemCategory(item);
            if (category == string.Empty || !accept(category, item))
                continue;

            var dist = (_transform.GetWorldPosition(item) - coords.Position).Length();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = item;
            bestCategory = category;
        }

        if (best is not { } found || !_examine.InRangeUnOccluded(uid, found, range))
            return null;

        return (found, bestCategory);
    }

    private EntityUid? FindLocker(EntityUid uid, ResidentComponent comp, float range, Func<EntityUid, bool>? contents)
    {
        var coords = _transform.GetMapCoordinates(uid);
        EntityUid? best = null;
        var bestDist = float.MaxValue;

        foreach (var (locker, storage) in _lookup.GetEntitiesInRange<EntityStorageComponent>(coords, range, LookupFlags.Static | LookupFlags.Dynamic))
        {
            if (storage.Open || IsBad(comp, locker) || _lock.IsLocked(locker))
                continue;

            if (contents != null)
            {
                var match = false;
                foreach (var contained in storage.Contents.ContainedEntities)
                {
                    if (contents(contained) || StorageHas(contained, contents))
                    {
                        match = true;
                        break;
                    }
                }

                if (!match)
                    continue;
            }

            var dist = (_transform.GetWorldPosition(locker) - coords.Position).Length();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = locker;
        }

        return best;
    }

    private void StartTask(EntityUid uid, ResidentComponent comp, ResidentTaskKind kind, EntityUid target, string reason, float seconds, TimeSpan now)
    {
        ReleasePose(uid, comp);
        StopMoving(uid);

        comp.State = ResidentState.Task;
        comp.TaskKind = kind;
        comp.TaskTarget = target;
        comp.TaskReason = reason;
        comp.TaskDeadline = now + TimeSpan.FromSeconds(seconds);
        comp.LastPos = null;
        comp.Goal = null;
    }

    private void EndTask(EntityUid uid, ResidentComponent comp, bool next)
    {
        StopMoving(uid);
        comp.State = ResidentState.Idle;
        comp.TaskKind = ResidentTaskKind.None;
        comp.TaskTarget = null;
        comp.LastPos = null;
        if (next)
            comp.NextPlan = _timing.CurTime;
    }

    private void ThinkTask(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        if (comp.TaskTarget is not { } target || !Exists(target) || comp.TaskKind == ResidentTaskKind.None)
        {
            EndTask(uid, comp, false);
            return;
        }

        if (now >= comp.TaskDeadline || CheckStuck(comp, xform, now))
        {
            MarkBad(comp, target, 120f);
            EndTask(uid, comp, false);
            return;
        }

        if (comp.TaskKind == ResidentTaskKind.Pickup && _container.IsEntityInContainer(target) && !IsHeld(uid, target))
        {
            EndTask(uid, comp, false);
            return;
        }

        var coords = Transform(target).Coordinates;
        if (!xform.Coordinates.TryDistance(EntityManager, coords, out var distance))
        {
            EndTask(uid, comp, false);
            return;
        }

        var reach = comp.TaskKind == ResidentTaskKind.Locker ? 1.6f : 1.4f;
        var urgent = comp.HungerRatio < 0.25f || comp.ThirstRatio < 0.25f || HealthFraction(uid) < 0.4f;

        if (distance > reach)
        {
            if (TryComp<NPCSteeringComponent>(uid, out var steering))
            {
                if (steering.Status == SteeringStatus.NoPath)
                {
                    MarkBad(comp, target, 120f);
                    EndTask(uid, comp, false);
                }
            }
            else
            {
                GoTo(uid, comp, coords, reach - 0.5f, !urgent);
            }

            return;
        }

        StopMoving(uid);

        if (comp.TaskKind == ResidentTaskKind.Pickup)
            PerformPickup(uid, comp, target, now);
        else
            PerformLocker(uid, comp, target, now);
    }

    private void PerformPickup(EntityUid uid, ResidentComponent comp, EntityUid item, TimeSpan now)
    {
        var category = ItemCategory(item);
        var name = ItemName(item);

        if (category == "hat" && _inventory.TryEquip(uid, uid, item, "head", true))
        {
            Say(uid, comp, "item-hat-take", item: name, force: true);
            EndTask(uid, comp, true);
            return;
        }

        if (category == "gloves" && _inventory.TryEquip(uid, uid, item, "gloves", true))
        {
            Say(uid, comp, "item-gloves-take", item: name, force: true);
            EndTask(uid, comp, true);
            return;
        }

        if (!TakeToHand(uid, item))
        {
            MarkBad(comp, item, 120f);
            EndTask(uid, comp, false);
            return;
        }

        if (category != string.Empty)
            Say(uid, comp, $"item-{category}-take", item: name, force: true);

        if (!KeepInHand.Contains(category))
        {
            if (!_inventory.TryEquip(uid, uid, item, "pocket1", true))
                _inventory.TryEquip(uid, uid, item, "pocket2", true);

            if (_random.Prob(0.4f))
                Say(uid, comp, "pocketed-item", item: name);
        }

        comp.NextUse = now;
        EndTask(uid, comp, true);
    }

    private void PerformLocker(EntityUid uid, ResidentComponent comp, EntityUid locker, TimeSpan now)
    {
        MarkBad(comp, locker, 300f);

        if (_lock.IsLocked(locker))
        {
            Say(uid, comp, "locker-locked", force: true);
            EndTask(uid, comp, false);
            return;
        }

        if (!_storage.TryOpenStorage(uid, locker))
        {
            EndTask(uid, comp, false);
            return;
        }

        comp.OpenedLocker = locker;
        comp.CloseLockerAt = now + TimeSpan.FromSeconds(_random.NextFloat(5f, 9f));
        Say(uid, comp, comp.TaskReason == "medicine" ? "medicine-search" : "locker-open", force: true);

        var reason = comp.TaskReason;
        var hurt = HealthFraction(uid) < 0.8f;

        var found = FindLoose(uid, comp, 3f, (category, item) =>
        {
            if (reason == "medicine")
                return IsHealing(item) || category == "medkit";

            if (reason == "food")
                return category == "food" || category == "drink";

            var score = Interest(comp, category, hurt);
            return score >= 3f || _random.Prob(score * 0.12f);
        });

        if (found is not { } pick)
        {
            Say(uid, comp, reason == "medicine" ? "medicine-none" : "locker-empty");
            EndTask(uid, comp, false);
            return;
        }

        Say(uid, comp, "locker-found");
        Remember(comp, "locker-found", ResidentCatalog.Memory["locker-found"].Replace("{area}", comp.Area), null, 1f);
        StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, reason, 25f, now);
    }

    private void HandleLockerClose(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        if (comp.OpenedLocker is not { } locker)
            return;

        if (now < comp.CloseLockerAt || comp.State == ResidentState.Task)
            return;

        comp.OpenedLocker = null;

        if (!Exists(locker) || !_random.Prob(0.7f))
            return;

        var coords = _transform.GetMapCoordinates(uid);
        var lockerPos = _transform.GetWorldPosition(locker);
        if ((lockerPos - coords.Position).Length() > 3f)
            return;

        if (_storage.TryCloseStorage(locker, uid) && _random.Prob(0.4f))
            Say(uid, comp, "locker-close");
    }

    private bool Plan(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        HandleLockerClose(uid, comp, now);

        if (now < comp.EatUntil)
            return true;

        var hp = HealthFraction(uid);
        var hurt = hp < 0.8f || (hp < 0.95f && IsBleeding(uid));

        if (WantsFood(comp))
        {
            if (TryEatCarried(uid, comp, now))
                return true;

            if (StartFoodSearch(uid, comp, now))
                return true;
        }

        if (hurt)
        {
            if (TryHealCarried(uid, comp, now))
                return true;

            if (StartMedicineSearch(uid, comp, now))
                return true;
        }

        if (comp.Traits.HasFlag(ResidentTrait.Smoker) && now >= comp.NextCraving && TrySmoke(uid, comp, now))
            return true;

        if (comp.Traits.HasFlag(ResidentTrait.Drinker) && now >= comp.NextDrink && TryDrinkAlcohol(uid, comp, now))
            return true;

        if (now >= comp.NextCuriosity)
        {
            comp.NextCuriosity = now + TimeSpan.FromSeconds(_random.NextFloat(8f, 25f) / (0.5f + comp.Curiosity));
            return Curiosity(uid, comp, hurt, now);
        }

        return false;
    }

    private EntityUid? FindHeldEdible(EntityUid uid, bool drink)
    {
        foreach (var item in _hands.EnumerateHeld(uid))
        {
            var category = ItemCategory(item);
            if (drink ? category != "drink" : category != "food" && category != "pill")
                continue;

            return item;
        }

        return null;
    }

    private bool TryEat(EntityUid uid, ResidentComponent comp, EntityUid item, TimeSpan now)
    {
        if (TryComp<OpenableComponent>(item, out var openable) && !openable.Opened)
            _openable.TryOpen(item, openable, uid);

        if (!_ingestion.TryIngest(uid, item))
            return false;

        comp.EatUntil = now + TimeSpan.FromSeconds(5);
        return true;
    }

    private bool TryEatCarried(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var drink = comp.ThirstRatio < comp.HungerRatio;
        var item = FindHeldEdible(uid, drink) ?? FindHeldEdible(uid, !drink);
        if (item is not { } edible)
            return false;

        StopMoving(uid);
        var category = ItemCategory(edible);
        if (!TryEat(uid, comp, edible, now))
        {
            MarkBad(comp, edible, 300f);
            _hands.TryDrop(uid, edible, checkActionBlocker: false);
            return false;
        }

        Say(uid, comp, $"item-{category}-use", item: ItemName(edible), force: true);
        return true;
    }

    private bool StartFoodSearch(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var drink = comp.ThirstRatio < comp.HungerRatio;

        var found = FindLoose(uid, comp, 25f, (category, _) => drink ? category == "drink" : category == "food");
        if (found is { } pick)
        {
            Say(uid, comp, drink ? "drink-found" : "food-found");
            StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, drink ? "drink" : "food", 60f, now);
            return true;
        }

        var locker = FindLocker(uid, comp, 25f, item =>
        {
            var category = ItemCategory(item);
            return drink ? category == "drink" : category == "food";
        });

        if (locker is { } storage)
        {
            StartTask(uid, comp, ResidentTaskKind.Locker, storage, "food", 60f, now);
            return true;
        }

        comp.NextPlan = now + TimeSpan.FromSeconds(15);
        if (OffCooldown(comp, uid, "no-food", 60f))
            Respond(uid, comp, "no-food", null, 0f, Stimulus.Noise);

        return false;
    }

    private bool TryHealCarried(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        if (now < comp.NextUse)
            return false;

        foreach (var item in Carried(uid))
        {
            var category = ItemCategory(item);

            if (category == "medkit")
            {
                if (TakeFromStorageItem(uid, item, IsHealing))
                {
                    comp.NextUse = now + TimeSpan.FromSeconds(1);
                    Say(uid, comp, "item-medkit-use", item: ItemName(item), force: true);
                    return true;
                }

                continue;
            }

            if (!ResidentCatalog.HealingCategories.Contains(category))
                continue;

            if (!TakeToHand(uid, item))
                continue;

            StopMoving(uid);
            comp.NextUse = now + TimeSpan.FromSeconds(4);

            var used = category == "pill"
                ? TryEat(uid, comp, item, now)
                : _interaction.UseInHandInteraction(uid, item, checkUseDelay: false);

            if (!used)
            {
                MarkBad(comp, item, 120f);
                continue;
            }

            comp.Healing = true;
            Say(uid, comp, $"item-{category}-use", item: ItemName(item), force: true);
            return true;
        }

        return false;
    }

    private bool StartMedicineSearch(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var found = FindLoose(uid, comp, 25f, (category, item) => IsHealing(item) || category == "medkit");
        if (found is { } pick)
        {
            Say(uid, comp, "medicine-found");
            StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, "medicine", 60f, now);
            return true;
        }

        var locker = FindLocker(uid, comp, 25f, item => IsHealing(item) || ItemCategory(item) == "medkit");
        if (locker is { } storage)
        {
            StartTask(uid, comp, ResidentTaskKind.Locker, storage, "medicine", 60f, now);
            return true;
        }

        comp.NextPlan = now + TimeSpan.FromSeconds(20);
        if (OffCooldown(comp, uid, "medicine-none", 60f))
            Say(uid, comp, "medicine-none");

        return false;
    }

    private bool TrySmoke(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        if (comp.Seated && comp.Area != "bar")
        {
            comp.NextCraving = now + TimeSpan.FromSeconds(30);
            return false;
        }

        var hasLighter = HasCarried(uid, "lighter", out _);

        if (!HasCarried(uid, "cigarette", out var cigarette))
        {
            if (HasCarried(uid, "cigpack", out var pack) && TakeFromStorageItem(uid, pack, IsCigarette))
            {
                comp.NextCraving = now;
                return true;
            }

            var found = FindLoose(uid, comp, 14f, (category, _) => category == "cigarette" || category == "cigpack" || (!hasLighter && category == "lighter"));
            if (found is { } pick)
            {
                StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, "cigarette", 40f, now);
                return true;
            }

            if (OffCooldown(comp, uid, "smoke-no-cigs", 120f))
                Say(uid, comp, "smoke-no-cigs");

            comp.NextCraving = now + TimeSpan.FromSeconds(_random.NextFloat(60f, 150f));
            return false;
        }

        if (!hasLighter)
        {
            var found = FindLoose(uid, comp, 14f, (category, _) => category == "lighter");
            if (found is { } pick)
            {
                StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, "lighter", 40f, now);
                return true;
            }

            if (OffCooldown(comp, uid, "smoke-no-lighter", 120f))
                Say(uid, comp, "smoke-no-lighter");

            comp.NextCraving = now + TimeSpan.FromSeconds(_random.NextFloat(60f, 150f));
            return false;
        }

        if (!TakeToHand(uid, cigarette))
        {
            comp.NextCraving = now + TimeSpan.FromSeconds(30);
            return false;
        }

        if (!_inventory.TryEquip(uid, uid, cigarette, "mask", true))
        {
            MarkBad(comp, cigarette, 200f);
            comp.NextCraving = now + TimeSpan.FromSeconds(60);
            return false;
        }

        _smoking.SetSmokableState(cigarette, SmokableState.Lit);
        comp.NextCraving = now + TimeSpan.FromSeconds(_random.NextFloat(90f, 240f));
        Say(uid, comp, "smoke-light", force: true);
        return true;
    }

    private bool TryDrinkAlcohol(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var atBar = comp.Area == "bar";
        if (comp.Seated && !atBar)
        {
            comp.NextDrink = now + TimeSpan.FromSeconds(30);
            return false;
        }

        foreach (var item in _hands.EnumerateHeld(uid))
        {
            if (ItemCategory(item) != "alcohol")
                continue;

            StopMoving(uid);
            if (!TryEat(uid, comp, item, now))
            {
                MarkBad(comp, item, 300f);
                break;
            }

            comp.NextDrink = now + TimeSpan.FromSeconds(atBar ? _random.NextFloat(25f, 70f) : _random.NextFloat(80f, 200f));
            Say(uid, comp, _random.Prob(0.5f) ? "item-alcohol-use" : "drink-sip", item: ItemName(item), force: true);
            return true;
        }

        var found = FindLoose(uid, comp, atBar ? 12f : 8f, (category, _) => category == "alcohol");
        if (found is { } pick)
        {
            StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, "alcohol", 40f, now);
            return true;
        }

        if (OffCooldown(comp, uid, "drink-no-booze", 150f))
            Say(uid, comp, "drink-no-booze");

        comp.NextDrink = now + TimeSpan.FromSeconds(_random.NextFloat(80f, 180f));
        return false;
    }

    private bool Curiosity(EntityUid uid, ResidentComponent comp, bool hurt, TimeSpan now)
    {
        if (comp.Seated || comp.Leaning)
            return false;

        var found = FindLoose(uid, comp, 7f, (_, _) => true);
        if (found is { } pick)
        {
            var category = pick.Category;
            if (OffCooldown(comp, uid, $"see-{category}", 90f) && _random.Prob(0.6f))
                Say(uid, comp, $"item-{category}-see", item: ItemName(pick.Item));

            var score = Interest(comp, category, hurt);
            if (score >= 3f || _random.Prob(score * 0.1f))
            {
                StartTask(uid, comp, ResidentTaskKind.Pickup, pick.Item, "curious", 40f, now);
                return true;
            }
        }

        if (_random.Prob(0.12f + comp.Curiosity * 0.25f))
        {
            var locker = FindLocker(uid, comp, 8f, null);
            if (locker is { } storage)
            {
                StartTask(uid, comp, ResidentTaskKind.Locker, storage, "curious", 40f, now);
                return true;
            }
        }

        return false;
    }
}
