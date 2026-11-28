// Nestation new city CC BY-NC 3.0
using System.Numerics;
using Content.Shared._Nestation.XenoHive;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Nestation.XenoHive;

public sealed partial class XenoHiveSystem
{
    private void EnsureRooms(XenoMazePlan plan)
    {
        EnsureLabels(plan);
        var cache = plan.ClsCache;
        if (cache == null)
            return;

        var size = cache.GetLength(0);
        if (plan.Rooms != null && plan.RoomsVersion == plan.ClsVersion && plan.Rooms.GetLength(0) == size)
            return;

        var r = (size - 1) / 2;
        var rooms = new int[size, size];
        plan.RoomTiles.Clear();
        plan.RoomOuter.Clear();

        var stack = new Stack<(int X, int Y)>();
        var count = 0;

        for (var sx = 0; sx < size; sx++)
        {
            for (var sy = 0; sy < size; sy++)
            {
                if (cache[sx, sy] != (byte) TileClass.Clear || rooms[sx, sy] != 0)
                    continue;

                count++;
                var tiles = new List<Vector2i>();
                var outer = false;
                rooms[sx, sy] = count;
                stack.Push((sx, sy));

                while (stack.Count > 0)
                {
                    var (cx, cy) = stack.Pop();
                    tiles.Add(new Vector2i(cx - r, cy - r));

                    if (cx == 0 || cy == 0 || cx == size - 1 || cy == size - 1)
                        outer = true;

                    for (var i = 0; i < 4; i++)
                    {
                        var nx = cx + Dx[i];
                        var ny = cy + Dy[i];
                        if (nx < 0 || ny < 0 || nx >= size || ny >= size
                            || cache[nx, ny] != (byte) TileClass.Clear || rooms[nx, ny] != 0)
                        {
                            continue;
                        }

                        rooms[nx, ny] = count;
                        stack.Push((nx, ny));
                    }
                }

                plan.RoomTiles[count] = tiles;
                if (outer)
                    plan.RoomOuter.Add(count);
            }
        }

        plan.Rooms = rooms;
        plan.RoomsVersion = plan.ClsVersion;
    }

    private static int RoomAtOffset(XenoMazePlan plan, Vector2i offset)
    {
        if (plan.Rooms is not { } rooms)
            return 0;

        var size = rooms.GetLength(0);
        var r = (size - 1) / 2;
        var x = offset.X + r;
        var y = offset.Y + r;
        if (x < 0 || y < 0 || x >= size || y >= size)
            return 0;

        return rooms[x, y];
    }

    private static int TreeRoom(XenoMazePlan plan, Vector2i offset)
    {
        var own = RoomAtOffset(plan, offset);
        if (own > 0)
            return own;

        for (var i = 0; i < 4; i++)
        {
            var room = RoomAtOffset(plan, new Vector2i(offset.X + Dx[i], offset.Y + Dy[i]));
            if (room > 0)
                return room;
        }

        return 0;
    }

    public void GetAura(MapId map, Vector2 pos, out float speed, out float regen)
    {
        speed = 1f;
        regen = 0f;

        if (!TryGetHive(map, out var hive) || hive.Comp.Plan is not { } plan || plan.Trees.Count == 0 || plan.Rooms == null)
            return;

        if (!TryComp<MapGridComponent>(plan.Grid, out var gridComp))
            return;

        var tile = _maps.WorldToTile(plan.Grid, gridComp, pos);
        var room = RoomAtOffset(plan, new Vector2i(tile.X - plan.Origin.X, tile.Y - plan.Origin.Y));
        if (room <= 0)
            return;

        foreach (var site in plan.Trees)
        {
            if (site.State != XenoEntryState.Built
                || site.Spawned is not { } tree
                || TerminatingOrDeleted(tree)
                || !TryComp<XenoPheromoneComponent>(tree, out var pheromone)
                || TreeRoom(plan, site.Offset) != room)
            {
                continue;
            }

            if (pheromone.Kind == XenoPheromoneKind.Speed)
                speed = MathF.Max(speed, pheromone.Multiplier);
            else
                regen = MathF.Max(regen, pheromone.Multiplier - 1f);
        }
    }

    private void PlanTrees(XenoClutchComponent clutch)
    {
        if (!clutch.TreesEnabled || clutch.Plan is not { } plan || !TryComp<MapGridComponent>(plan.Grid, out var gridComp))
            return;

        EnsureRooms(plan);
        if (plan.Rooms is not { } rooms)
            return;

        foreach (var (label, tiles) in plan.RoomTiles)
        {
            if (plan.RoomOuter.Contains(label) || tiles.Count < clutch.TreeMinRoom || tiles.Count > clutch.TreeMaxRoom)
                continue;

            if (tiles.Exists(plan.TreeRolled.Contains))
                continue;

            foreach (var t in tiles)
            {
                plan.TreeRolled.Add(t);
            }

            if (RoomHasTree(plan, label) || !_random.Prob(clutch.TreeChance))
                continue;

            if (!TryPickTreeTile(plan, gridComp, rooms, label, tiles, out var tile))
                continue;

            var proto = _random.Prob(0.5f) ? clutch.TreeRegenProto : clutch.TreeSpeedProto;
            plan.Trees.Add(new XenoPlanEntry
            {
                Offset = tile,
                Kind = XenoPlanKind.Wall,
                State = XenoEntryState.Pending,
                Spawn = proto,
                Tie = _random.NextFloat(),
            });
        }
    }

    private bool RoomHasTree(XenoMazePlan plan, int label)
    {
        foreach (var site in plan.Trees)
        {
            if (TreeRoom(plan, site.Offset) == label)
                return true;
        }

        return false;
    }

    private bool TryPickTreeTile(XenoMazePlan plan, MapGridComponent gridComp, int[,] rooms, int label,
        List<Vector2i> tiles, out Vector2i result)
    {
        result = default;
        var size = rooms.GetLength(0);
        var r = (size - 1) / 2;

        for (var attempt = 0; attempt < 40; attempt++)
        {
            var tile = tiles[_random.Next(tiles.Count)];
            if (!plan.Open.Contains(tile))
                continue;

            var interior = true;
            for (var i = 0; i < 4 && interior; i++)
            {
                var nx = tile.X + Dx[i] + r;
                var ny = tile.Y + Dy[i] + r;
                if (nx < 0 || ny < 0 || nx >= size || ny >= size || rooms[nx, ny] != label)
                    interior = false;
            }

            if (!interior)
                continue;

            if (!_maps.TryGetTileRef(plan.Grid, gridComp, Abs(plan, tile), out var tileRef)
                || tileRef.Tile.IsEmpty
                || _turf.IsTileBlocked(tileRef, StructureMask))
            {
                continue;
            }

            result = tile;
            return true;
        }

        return false;
    }

    private void TickTrees(XenoClutchComponent clutch, TimeSpan now)
    {
        if (clutch.Plan is not { } plan)
            return;

        if (plan.Trees.Count > 0)
            EnsureRooms(plan);

        foreach (var site in plan.Trees)
        {
            if (site.State != XenoEntryState.Built)
                continue;

            if (site.Spawned is { } tree && !TerminatingOrDeleted(tree))
                continue;

            site.Spawned = null;
            site.State = XenoEntryState.Skipped;
            site.Fails = 0;
            site.RetryAt = now + clutch.TreeRegrow;
            plan.Claims.Remove(site.Offset);
        }
    }

    private XenoPlanEntry? PickTree(XenoMazePlan plan, XenoClutchComponent clutch, int[,] field, EntityUid builder,
        TimeSpan now)
    {
        XenoPlanEntry? best = null;
        var bestCost = int.MaxValue;

        foreach (var site in plan.Trees)
        {
            if (site.State is XenoEntryState.Built or XenoEntryState.Removed)
                continue;

            if (site.State == XenoEntryState.Skipped)
            {
                if (now < site.RetryAt)
                    continue;

                site.State = XenoEntryState.Pending;
            }

            if (plan.Claims.TryGetValue(site.Offset, out var claim) && claim.Builder != builder && now < claim.Expire)
                continue;

            switch (Inspect(plan, clutch, site))
            {
                case XenoTileState.Invalid:
                case XenoTileState.Blocked:
                    Skip(plan, site, now, 120f);
                    continue;
                case XenoTileState.Busy:
                case XenoTileState.Built:
                    continue;
            }

            if (!BestStand(plan, field, site, out _, out var cost) || cost >= bestCost)
                continue;

            bestCost = cost;
            best = site;
        }

        return best;
    }

    private XenoPlaceResult PlaceTree(XenoMazePlan plan, XenoClutchComponent clutch, XenoPlanEntry entry,
        EntProtoId proto, TimeSpan now)
    {
        switch (Inspect(plan, clutch, entry))
        {
            case XenoTileState.Busy:
                return XenoPlaceResult.Busy;
            case XenoTileState.Free:
                break;
            default:
                Skip(plan, entry, now, 120f);
                return XenoPlaceResult.Skip;
        }

        entry.Spawned = Spawn(proto, EntryCoords(plan, entry.Offset));
        entry.State = XenoEntryState.Built;
        entry.Fails = 0;
        plan.Claims.Remove(entry.Offset);
        return XenoPlaceResult.Placed;
    }

    public void Creep(Entity<XenoClutchComponent> hive, XenoMazePlan plan, Vector2 pos)
    {
        var clutch = hive.Comp;
        if (!clutch.CreepEnabled
            || string.IsNullOrEmpty(clutch.FloorTile)
            || !TryComp<MapGridComponent>(plan.Grid, out var gridComp)
            || !_tileDefs.TryGetDefinition(clutch.FloorTile, out var floor))
        {
            return;
        }

        var tile = _maps.WorldToTile(plan.Grid, gridComp, pos);
        if (!_maps.TryGetTileRef(plan.Grid, gridComp, tile, out var tileRef)
            || tileRef.Tile.IsEmpty
            || tileRef.Tile.TypeId == floor.TileId)
        {
            return;
        }

        var current = _tileDefs[tileRef.Tile.TypeId];
        if (current is not ContentTileDefinition { IsSubFloor: false } || clutch.NoBuildTiles.Contains(current.ID))
            return;

        byte variant = 0;
        if (floor is ContentTileDefinition { PlacementVariants.Length: > 0 } floorDef)
        {
            var weights = floorDef.PlacementVariants;
            var total = 0f;
            foreach (var weight in weights)
            {
                total += weight;
            }

            var roll = _random.NextFloat() * total;
            for (var i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll > 0f && i < weights.Length - 1)
                    continue;

                variant = (byte) i;
                break;
            }
        }

        _maps.SetTile(plan.Grid, gridComp, tile, new Tile(floor.TileId, variant: variant));
    }
}
