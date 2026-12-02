// Nestation New City CC BY-NC 3.0
using Content.Client.Clothing;
using Content.Shared._Nestation.ArmorPatch;
using Content.Shared.Clothing;
using Content.Shared.Item;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Client._Nestation.ArmorPatch;

public sealed class ArmorPatchVisualsSystem : EntitySystem
{
    private const string LayerKey = "nestation-armor-patch";

    [Dependency] private readonly SharedItemSystem _item = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ArmorPatchedComponent, GetEquipmentVisualsEvent>(OnGetVisuals,
            after: [typeof(ClientClothingSystem)]);
        SubscribeLocalEvent<ArmorPatchedComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnGetVisuals(EntityUid uid, ArmorPatchedComponent component, GetEquipmentVisualsEvent args)
    {
        if (component.Rsi == null || args.Slot != "outerClothing")
            return;

        var layer = new PrototypeLayerData
        {
            RsiPath = component.Rsi,
            State = component.State,
            MapKeys = new() { LayerKey }
        };

        args.Layers.Add((LayerKey, layer));
    }

    private void OnHandleState(Entity<ArmorPatchedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _item.VisualsChanged(ent);
    }
}
