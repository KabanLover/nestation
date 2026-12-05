// Nestation New City CC BY-NC 3.0
using System.Numerics;
using Content.Server.NPC.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Random;

namespace Content.Server._Nestation.Residents;

public sealed partial class ResidentSystem
{
    private sealed class WaypointInfo
    {
        public EntityUid Uid;
        public ResidentWaypointComponent Comp = default!;
        public Vector2 Pos;
        public MapId Map;
    }

    private readonly List<WaypointInfo> _waypoints = new();
    private TimeSpan _nextWaypointRefresh;

    private static readonly Vector2[] CardinalDirs =
    {
        new(1f, 0f),
        new(-1f, 0f),
        new(0f, 1f),
        new(0f, -1f),
    };

    private void RefreshWaypoints(TimeSpan now)
    {
        if (now < _nextWaypointRefresh)
            return;

        _nextWaypointRefresh = now + TimeSpan.FromSeconds(5);
        _waypoints.Clear();

        var query = EntityQueryEnumerator<ResidentWaypointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var waypoint, out var xform))
        {
            _waypoints.Add(new WaypointInfo
            {
                Uid = uid,
                Comp = waypoint,
                Pos = _transform.GetWorldPosition(xform),
                Map = xform.MapID,
            });
        }
    }

    private bool TryResolveFloor(MapId map, Vector2 pos, out EntityCoordinates coords)
    {
        coords = default;

        if (!_maps.TryFindGridAt(map, pos, out var gridUid, out var grid))
            return false;

        var candidate = new EntityCoordinates(gridUid, _maps.WorldToLocal(gridUid, grid, pos));
        if (!_turf.TryGetTileRef(candidate, out var tile) || tile.Value.Tile.IsEmpty)
            return false;

        if (_turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
            return false;

        coords = candidate;
        return true;
    }

    private bool TryResolveNear(MapId map, Vector2 pos, out EntityCoordinates coords)
    {
        if (TryResolveFloor(map, pos, out coords))
            return true;

        foreach (var dir in CardinalDirs)
        {
            if (TryResolveFloor(map, pos + dir, out coords))
                return true;
        }

        coords = default;
        return false;
    }

    private bool TryPickNearbyPoint(EntityUid uid, float radius, out EntityCoordinates coords)
    {
        var map = _transform.GetMapCoordinates(uid);
        for (var i = 0; i < 12; i++)
        {
            var offset = _random.NextVector2(radius);
            if (offset.Length() < 2f)
                continue;

            if (TryResolveFloor(map.MapId, map.Position + offset, out coords))
                return true;
        }

        coords = default;
        return false;
    }

    private bool TryFindWallSpot(EntityUid uid, float radius, out EntityCoordinates coords, out Vector2 face)
    {
        var map = _transform.GetMapCoordinates(uid);
        for (var i = 0; i < 16; i++)
        {
            var pos = map.Position + _random.NextVector2(radius);
            if (!TryResolveFloor(map.MapId, pos, out coords) || !_turf.TryGetTileRef(coords, out var tile))
                continue;

            foreach (var dir in CardinalDirs)
            {
                var neighbor = tile.Value.GridIndices + new Vector2i((int) dir.X, (int) dir.Y);
                if (!_turf.IsTileBlocked(tile.Value.GridUid, neighbor, CollisionGroup.Impassable))
                    continue;

                face = dir;
                return true;
            }
        }

        coords = default;
        face = default;
        return false;
    }

    private bool CheckStuck(ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        var pos = _transform.GetWorldPosition(xform);
        if (comp.LastPos is not { } last || (pos - last).LengthSquared() > 0.12f)
        {
            comp.LastPos = pos;
            comp.LastMoved = now;
            return false;
        }

        return now - comp.LastMoved > TimeSpan.FromSeconds(3.5);
    }

    private void MarkBad(ResidentComponent comp, EntityUid entity, float seconds)
    {
        comp.BadEntities[entity] = _timing.CurTime + TimeSpan.FromSeconds(seconds);
    }

    private bool IsBad(ResidentComponent comp, EntityUid entity)
    {
        return comp.BadEntities.TryGetValue(entity, out var until) && until > _timing.CurTime;
    }

    private void ThinkRoutine(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        switch (comp.State)
        {
            case ResidentState.Travel:
                ThinkTravel(uid, comp, xform, now);
                break;
            case ResidentState.Dwell:
                ThinkDwell(uid, comp, xform, now);
                break;
            default:
                ChooseNext(uid, comp, xform, now);
                break;
        }
    }

    private WaypointInfo? PickWaypoint(ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        var all = new List<WaypointInfo>();
        var allowed = new List<WaypointInfo>();

        foreach (var info in _waypoints)
        {
            if (info.Map != xform.MapID || info.Comp.Route != comp.Route || IsBad(comp, info.Uid))
                continue;

            all.Add(info);
            if (!comp.AvoidAreas.TryGetValue(info.Comp.Area, out var until) || until < now)
                allowed.Add(info);
        }

        var pool = allowed.Count > 0 ? allowed : all;
        if (pool.Count == 0)
            return null;

        if (comp.Shuffle)
        {
            var pick = _random.Pick(pool);
            if (pool.Count > 1 && pick.Uid == comp.Waypoint)
                pick = _random.Pick(pool);

            return pick;
        }

        var next = int.MaxValue;
        var first = int.MaxValue;
        foreach (var info in pool)
        {
            first = Math.Min(first, info.Comp.Order);
            if (info.Comp.Order > comp.RouteOrder)
                next = Math.Min(next, info.Comp.Order);
        }

        var order = next == int.MaxValue ? first : next;
        var sameOrder = pool.FindAll(info => info.Comp.Order == order);
        return _random.Pick(sameOrder);
    }

    private void ChooseNext(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        ReleasePose(uid, comp);

        var waypoint = PickWaypoint(comp, xform, now);
        if (waypoint != null && TryResolveNear(waypoint.Map, waypoint.Pos, out var coords))
        {
            comp.Waypoint = waypoint.Uid;
            comp.Goal = coords;
            comp.State = ResidentState.Travel;
            comp.TravelDeadline = now + TimeSpan.FromSeconds(120);
            comp.LastPos = null;
            GoTo(uid, comp, coords, 0.8f, true);
            return;
        }

        if (waypoint != null)
            MarkBad(comp, waypoint.Uid, 120f);

        if (TryPickNearbyPoint(uid, 10f, out var near))
        {
            comp.Waypoint = null;
            comp.Goal = near;
            comp.State = ResidentState.Travel;
            comp.TravelDeadline = now + TimeSpan.FromSeconds(40);
            comp.LastPos = null;
            GoTo(uid, comp, near, 0.8f, true);
            return;
        }

        comp.State = ResidentState.Dwell;
        comp.DwellUntil = now + TimeSpan.FromSeconds(8);
        comp.NextWander = now + TimeSpan.FromSeconds(4);
    }

    private void ThinkTravel(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        if (comp.Goal is not { } goal)
        {
            comp.State = ResidentState.Idle;
            return;
        }

        var arrived = xform.Coordinates.TryDistance(EntityManager, goal, out var distance) && distance <= 1.4f;

        if (!arrived && TryComp<NPCSteeringComponent>(uid, out var steering))
        {
            if (steering.Status == SteeringStatus.InRange)
            {
                arrived = true;
            }
            else if (steering.Status == SteeringStatus.NoPath)
            {
                GiveUpTravel(uid, comp, _random.Prob(0.4f) ? "door-locked" : "no-path");
                return;
            }
        }
        else if (!arrived)
        {
            GoTo(uid, comp, goal, 0.8f, true);
        }

        if (!arrived)
        {
            if (CheckStuck(comp, xform, now))
                GiveUpTravel(uid, comp, "stuck");
            else if (now >= comp.TravelDeadline)
                GiveUpTravel(uid, comp, null);

            return;
        }

        StopMoving(uid);
        comp.Goal = null;
        Arrive(uid, comp, xform, now);
    }

    private void GiveUpTravel(EntityUid uid, ResidentComponent comp, string? reason)
    {
        StopMoving(uid);
        comp.State = ResidentState.Idle;
        comp.Goal = null;
        comp.LastPos = null;
        comp.PauseUntil = _timing.CurTime + TimeSpan.FromSeconds(1);

        if (comp.Waypoint is { } waypoint)
            MarkBad(comp, waypoint, 90f);

        if (reason != null && OffCooldown(comp, EntityUid.Invalid, reason, 25f))
            Say(uid, comp, reason);
    }

    private void Arrive(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        comp.State = ResidentState.Dwell;
        comp.LastPos = null;

        var dwellMin = 15f;
        var dwellMax = 60f;
        var kind = ResidentWaypointKind.Walk;
        var area = comp.Area;

        if (comp.Waypoint is { } waypointUid && TryComp<ResidentWaypointComponent>(waypointUid, out var waypoint))
        {
            dwellMin = waypoint.DwellMin;
            dwellMax = waypoint.DwellMax;
            kind = waypoint.Kind;
            area = waypoint.Area;
            comp.RouteOrder = waypoint.Order;
        }

        var changed = area != comp.Area;
        comp.Area = area;
        comp.DwellUntil = now + TimeSpan.FromSeconds(_random.NextFloat(dwellMin, Math.Max(dwellMin, dwellMax)) * (1.3f - comp.Diligence * 0.5f));
        comp.NextWander = now + TimeSpan.FromSeconds(_random.NextFloat(3f, 8f));

        if (changed && _random.Prob(0.4f))
            Say(uid, comp, $"area-{area}-arrive");

        if (kind == ResidentWaypointKind.Seat)
        {
            TrySit(uid, comp, xform);
        }
        else if (kind == ResidentWaypointKind.Wall && comp.Waypoint is { } wall)
        {
            _transform.SetWorldRotation(uid, _transform.GetWorldRotation(wall));
            comp.Leaning = true;
            Say(uid, comp, "wall-lean");
        }
    }

    private void TrySit(EntityUid uid, ResidentComponent comp, TransformComponent xform)
    {
        var coords = _transform.GetMapCoordinates(uid);
        EntityUid? best = null;
        var bestDist = 1.8f;

        foreach (var (strap, strapComp) in _lookup.GetEntitiesInRange<StrapComponent>(coords, 1.8f, LookupFlags.Dynamic | LookupFlags.Static))
        {
            if (strapComp.BuckledEntities.Count > 0)
                continue;

            var dist = (_transform.GetWorldPosition(strap) - coords.Position).Length();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = strap;
        }

        if (best is not { } chair)
            return;

        StopMoving(uid);
        if (!_buckle.TryBuckle(uid, uid, chair, null, false))
            return;

        comp.Seated = true;
        Say(uid, comp, comp.Area == "bar" ? "sit-bar" : "sit-down");
    }

    private void ReleasePose(EntityUid uid, ResidentComponent comp)
    {
        if (comp.Seated)
        {
            comp.Seated = false;
            if (TryComp<BuckleComponent>(uid, out var buckle))
                _buckle.TryUnbuckle(new Entity<BuckleComponent?>(uid, buckle), uid, false);

            Say(uid, comp, "stand-up");
        }

        if (comp.Leaning)
        {
            comp.Leaning = false;
            if (_random.Prob(0.4f))
                Say(uid, comp, "wall-leave");
        }
    }

    private void ThinkDwell(EntityUid uid, ResidentComponent comp, TransformComponent xform, TimeSpan now)
    {
        if (TryComp<NPCSteeringComponent>(uid, out var steering) && steering.Status == SteeringStatus.InRange)
            StopMoving(uid);

        if (comp.LeanFace is { } face && !HasComp<NPCSteeringComponent>(uid))
        {
            comp.LeanFace = null;
            _transform.SetWorldRotation(uid, face.ToWorldAngle());
            comp.Leaning = true;
            var leanUntil = now + TimeSpan.FromSeconds(_random.NextFloat(10f, 35f));
            if (leanUntil > comp.DwellUntil)
                comp.DwellUntil = leanUntil;

            Say(uid, comp, "wall-lean");
        }

        if (now >= comp.DwellUntil)
        {
            comp.State = ResidentState.Idle;
            return;
        }

        if (now >= comp.NextSmallTalk && comp.Sociability > 0.3f && _random.Prob(0.15f * comp.Sociability))
        {
            comp.NextSmallTalk = now + TimeSpan.FromSeconds(_random.NextFloat(40f, 90f));
            if (TrySmallTalk(uid, comp, now))
                return;
        }

        if (now >= comp.NextSpeech && _random.Prob(0.006f * (0.5f + comp.Sociability)))
        {
            var id = _random.Prob(0.5f) ? $"area-{comp.Area}-idle" : _random.Pick(IdleIds);
            Say(uid, comp, id);
        }

        if (comp.Seated || comp.Leaning || now < comp.NextWander)
            return;

        comp.NextWander = now + TimeSpan.FromSeconds(_random.NextFloat(8f, 18f));

        if (now >= comp.NextLean && _random.Prob(0.12f) && TryFindWallSpot(uid, 6f, out var wallSpot, out var wallFace))
        {
            comp.NextLean = now + TimeSpan.FromSeconds(_random.NextFloat(90f, 240f));
            comp.LeanFace = wallFace;
            GoTo(uid, comp, wallSpot, 0.3f, true);
            return;
        }

        if (TryPickNearbyPoint(uid, 4f, out var coords))
            GoTo(uid, comp, coords, 0.8f, true);
    }

    private static readonly string[] IdleIds =
    {
        "idle-generic", "idle-bored", "idle-hum", "yawn", "look-around", "check-pocket", "nothing-to-do",
    };

    private bool TrySmallTalk(EntityUid uid, ResidentComponent comp, TimeSpan now)
    {
        var coords = _transform.GetMapCoordinates(uid);
        EntityUid? best = null;
        var bestDist = 4f;

        foreach (var other in _lookup.GetEntitiesInRange<ResidentComponent>(coords, 4f, LookupFlags.Dynamic | LookupFlags.Uncontained))
        {
            if (other.Owner == uid || !_mobState.IsAlive(other.Owner) || other.Comp.State != ResidentState.Dwell)
                continue;

            var dist = (_transform.GetWorldPosition(other.Owner) - coords.Position).Length();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = other.Owner;
        }

        if (best is not { } partner || !TryComp<ResidentComponent>(partner, out var partnerComp))
            return false;

        StopMoving(uid);
        StopMoving(partner);
        FaceToward(uid, partner);
        FaceToward(partner, uid);

        Say(uid, comp, "chat-start", NameOf(partner), force: true);
        Schedule(partnerComp, "chat-reply", NameOf(uid), string.Empty, _random.NextFloat(2f, 3.5f));

        comp.PauseUntil = now + TimeSpan.FromSeconds(6);
        partnerComp.PauseUntil = now + TimeSpan.FromSeconds(7);
        partnerComp.NextSmallTalk = now + TimeSpan.FromSeconds(60);

        var relation = Relate(comp, partner);
        relation.Affinity = Math.Min(100f, relation.Affinity + 2f);
        relation.Meetings++;
        var partnerRelation = Relate(partnerComp, uid);
        partnerRelation.Affinity = Math.Min(100f, partnerRelation.Affinity + 2f);
        partnerRelation.Meetings++;

        return true;
    }
}
