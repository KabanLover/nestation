// Nestation New City CC BY-NC 3.0
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server._Nestation.Marines;
using Content.Server._Nestation.NorthKoreanGuard;
using Content.Server._Nestation.XenoHive;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.Atmos.Components;
using Content.Shared._Nestation.XenoHive;
using Content.Shared.Climbing.Components;
using Content.Shared.Destructible;
using Content.Shared.Doors.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Nestation.Acv30;

public sealed partial class Acv30System : EntitySystem
{
    private static readonly TimeSpan CrushSoundCooldown = TimeSpan.FromSeconds(0.35);
    private const int ShotMask = (int) CollisionGroup.BulletImpassable;

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDestructibleSystem _destructible = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MarineReactionSystem _reaction = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<TransformComponent>> _nearby = new();
    private readonly HashSet<Entity<FlammableComponent>> _burnable = new();
    private readonly List<(EntityUid Rocket, Vector2 Target, Vector2 Direction)> _rockets = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<Acv30ZoneComponent, MapInitEvent>(OnZoneMapInit);
        SubscribeLocalEvent<Acv30WreckComponent, ComponentShutdown>(OnWreckShutdown);
        SubscribeLocalEvent<Acv30VehicleComponent, ComponentShutdown>(OnVehicleShutdown);
    }

    private void OnVehicleShutdown(Entity<Acv30VehicleComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.TurretUid is { } turret && Exists(turret))
            QueueDel(turret);

        if (ent.Comp.GunnerUid is { } gunner && Exists(gunner))
            QueueDel(gunner);

        ent.Comp.TurretUid = null;
        ent.Comp.GunnerUid = null;
    }

    private void OnZoneMapInit(Entity<Acv30ZoneComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Kind != Acv30ZoneKind.Spawn || !ent.Comp.AutoSpawn)
            return;

        ent.Comp.NextSpawn = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.SpawnDelay);
    }

    private void OnWreckShutdown(Entity<Acv30WreckComponent> ent, ref ComponentShutdown args)
    {
        foreach (var spawned in ent.Comp.Spawned)
        {
            if (Exists(spawned))
                QueueDel(spawned);
        }

        ent.Comp.Spawned.Clear();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        UpdateSpawners(now);
        UpdateVehicles(frameTime, now);
        UpdateRockets();
        UpdateStrikes(now);
        UpdateWrecks(now);
    }

    private void UpdateSpawners(TimeSpan now)
    {
        var query = EntityQueryEnumerator<Acv30ZoneComponent>();
        while (query.MoveNext(out var uid, out var zone))
        {
            if (zone.Kind != Acv30ZoneKind.Spawn)
                continue;

            if (zone.MissionId != string.Empty && !zone.MissionTriggered && MissionStarted(zone.MissionId))
            {
                zone.MissionTriggered = true;
                zone.NextSpawn = now + TimeSpan.FromSeconds(zone.SpawnDelay);
            }

            if (zone.NextSpawn is not { } next || now < next)
                continue;

            zone.NextSpawn = null;
            SpawnVehicle(uid, zone);
        }
    }

    private bool MissionStarted(string missionId)
    {
        var consoles = EntityQueryEnumerator<MarineMissionConsoleComponent>();
        while (consoles.MoveNext(out _, out var console))
        {
            if (console.Started && console.MissionId == missionId)
                return true;
        }

        return false;
    }

    public int SpawnAll(string? group)
    {
        var count = 0;
        var query = EntityQueryEnumerator<Acv30ZoneComponent>();
        while (query.MoveNext(out var uid, out var zone))
        {
            if (zone.Kind != Acv30ZoneKind.Spawn || group != null && zone.Group != group)
                continue;

            zone.NextSpawn = null;
            zone.MissionTriggered = true;

            if (SpawnVehicle(uid, zone) != null)
                count++;
        }

        return count;
    }

    public int DetonateAll()
    {
        var count = 0;
        var query = EntityQueryEnumerator<Acv30VehicleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var vehicle, out var xform))
        {
            var (pos, rot) = _transform.GetWorldPositionRotation(xform);
            Detonate(uid, vehicle, xform, pos, rot);
            count++;
        }

        return count;
    }

    private EntityUid? SpawnVehicle(EntityUid zoneUid, Acv30ZoneComponent zone)
    {
        var coords = _transform.GetMapCoordinates(zoneUid);
        if (coords.MapId == MapId.Nullspace)
            return null;

        var route = BuildRoute(zone.Group, coords.MapId, coords.Position);
        var rotation = _transform.GetWorldRotation(zoneUid);

        if (route.Count > 0)
        {
            var direction = _transform.GetWorldPosition(route[0]) - coords.Position;
            if (direction.LengthSquared() > 0.01f)
                rotation = direction.ToWorldAngle();
        }

        var vehicle = Spawn(zone.Vehicle, coords, rotation: rotation);

        var comp = EnsureComp<Acv30VehicleComponent>(vehicle);
        comp.Group = zone.Group;
        comp.Route = route;
        comp.NextShot = _timing.CurTime;

        zone.Spawned = vehicle;
        return vehicle;
    }

    private List<EntityUid> BuildRoute(string group, MapId map, Vector2 start)
    {
        var points = new List<(int Index, EntityUid Uid, Vector2 Pos)>();
        var query = EntityQueryEnumerator<Acv30ZoneComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var zone, out var xform))
        {
            if (zone.Kind != Acv30ZoneKind.Route || zone.Group != group || xform.MapID != map)
                continue;

            points.Add((zone.Index, uid, _transform.GetWorldPosition(xform)));
        }

        points.Sort((a, b) => a.Index.CompareTo(b.Index));

        var route = new List<EntityUid>(points.Count);
        var current = start;
        var first = 0;

        while (first < points.Count)
        {
            var last = first;
            while (last < points.Count && points[last].Index == points[first].Index)
            {
                last++;
            }

            var bucket = points.GetRange(first, last - first);

            while (bucket.Count > 0)
            {
                var best = 0;
                var bestDistance = float.MaxValue;

                for (var k = 0; k < bucket.Count; k++)
                {
                    var distance = (bucket[k].Pos - current).LengthSquared();

                    if (distance >= bestDistance)
                        continue;

                    bestDistance = distance;
                    best = k;
                }

                route.Add(bucket[best].Uid);
                current = bucket[best].Pos;
                bucket.RemoveAt(best);
            }

            first = last;
        }

        return route;
    }

    private bool IsInside(string group, Acv30ZoneKind kind, MapId map, Vector2 pos)
    {
        var query = EntityQueryEnumerator<Acv30ZoneComponent, TransformComponent>();
        while (query.MoveNext(out _, out var zone, out var xform))
        {
            if (zone.Kind != kind || zone.Group != group || xform.MapID != map)
                continue;

            var (zonePos, zoneRot) = _transform.GetWorldPositionRotation(xform);
            var local = new Angle(-zoneRot.Theta).RotateVec(pos - zonePos);
            var half = zone.Size / 2f;

            if (MathF.Abs(local.X) <= half.X && MathF.Abs(local.Y) <= half.Y)
                return true;
        }

        return false;
    }

    private void UpdateVehicles(float frameTime, TimeSpan now)
    {
        var query = EntityQueryEnumerator<Acv30VehicleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var vehicle, out var xform))
        {
            if (xform.MapID == MapId.Nullspace)
                continue;

            vehicle.Route ??= BuildRoute(vehicle.Group, xform.MapID, _transform.GetWorldPosition(xform));

            if (vehicle.Route.Count == 0)
                continue;

            var map = xform.MapID;
            var (pos, rot) = _transform.GetWorldPositionRotation(xform);

            Vector2? target = null;
            while (vehicle.Waypoint < vehicle.Route.Count)
            {
                var waypoint = vehicle.Route[vehicle.Waypoint];

                if (!Exists(waypoint))
                {
                    vehicle.Waypoint++;
                    continue;
                }

                var waypointPos = _transform.GetWorldPosition(waypoint);
                if ((waypointPos - pos).Length() <= vehicle.ReachDistance)
                {
                    vehicle.Waypoint++;
                    continue;
                }

                target = waypointPos;
                break;
            }

            if (target is not { } destination)
            {
                Conclude(uid, vehicle, xform, pos, rot, now);
                continue;
            }

            Vector2? enemyPos = null;
            if (vehicle.Combat && !vehicle.Doomed)
                enemyPos = UpdateCombat(uid, vehicle, map, pos, now);

            var faceEnemy = enemyPos != null && vehicle.Gunner == null;
            var steer = faceEnemy ? enemyPos!.Value : destination;
            var desired = (steer - pos).ToWorldAngle();
            var diff = MathF.IEEERemainder((float) (desired.Theta - rot.Theta), MathF.Tau);
            var maxTurn = vehicle.TurnRate * frameTime;
            var turn = Math.Clamp(diff, -maxTurn, maxTurn);
            var remaining = MathF.Abs(diff) - MathF.Abs(turn);

            if (enemyPos != null && !faceEnemy)
                turn = 0f;

            rot = new Angle(rot.Theta + turn);

            var speed = enemyPos != null || remaining > vehicle.PivotAngle ? 0f : vehicle.Speed;

            pos += rot.ToWorldVec() * speed * frameTime;
            _transform.SetWorldPositionRotation(uid, pos, rot, xform);

            if (IsInside(vehicle.Group, Acv30ZoneKind.Detonation, map, pos))
            {
                if (vehicle.Strike == null)
                {
                    Detonate(uid, vehicle, xform, pos, rot);
                    continue;
                }

                Conclude(uid, vehicle, xform, pos, rot, now);
            }

            var firing = !vehicle.Combat && IsInside(vehicle.Group, Acv30ZoneKind.Fire, map, pos);

            if (firing && vehicle.TurretPhase == Acv30TurretPhase.Idle)
            {
                vehicle.TurretPhase = Acv30TurretPhase.Waiting;
                vehicle.TurretTimer = now + TimeSpan.FromSeconds(vehicle.TurretDelay);
            }

            if (vehicle.Combat && !vehicle.Doomed)
                StartCannon(vehicle, pos, now);

            UpdateTurret(uid, vehicle, map, pos, rot, now, frameTime, out var pivot, out var aim, out var turretPos);

            if (vehicle.Gunner != null)
            {
                UpdateGunner(uid, vehicle, map, turretPos, aim, enemyPos, now, frameTime);
            }
            else if (vehicle.Combat)
            {
                if (enemyPos != null && remaining <= vehicle.CombatAimTolerance)
                {
                    var forward = rot.ToWorldVec();
                    Shoot(uid, vehicle, map, pos + forward * vehicle.HullMgMuzzle, forward, now);
                }
                else
                {
                    vehicle.NextShot = now;
                }
            }
            else
            {
                var gunFree = vehicle.TurretPhase != Acv30TurretPhase.Aiming && MathF.Abs(vehicle.TurretLocal) < 0.1f;

                if (firing && gunFree)
                {
                    var forward = aim.ToWorldVec();
                    var right = new Vector2(forward.Y, -forward.X);
                    Shoot(uid, vehicle, map, pivot + forward * vehicle.MgMuzzle + right * vehicle.MgSide, forward, now);
                }
                else
                {
                    vehicle.NextShot = now;
                }
            }

            Crush(uid, vehicle, map, pos, rot, now);
        }
    }

    private Vector2? UpdateCombat(EntityUid uid, Acv30VehicleComponent vehicle, MapId map, Vector2 pos, TimeSpan now)
    {
        if (vehicle.CombatTarget is { } current && (!Exists(current) || !IsEnemy(vehicle.Team, current)))
        {
            vehicle.CombatTarget = null;
            vehicle.NextScan = TimeSpan.Zero;
        }

        if (now >= vehicle.NextScan)
        {
            vehicle.NextScan = now + TimeSpan.FromSeconds(vehicle.CombatScanInterval);
            ScanEnemies(uid, vehicle, map, pos);
        }

        if (vehicle.CombatTarget is not { } enemy)
        {
            vehicle.Engaged = false;
            return null;
        }

        if (!vehicle.Engaged)
        {
            vehicle.Engaged = true;

            if (vehicle.NextCannon <= now)
                vehicle.NextCannon = now + TimeSpan.FromSeconds(vehicle.CannonFirstDelay);
        }

        return _transform.GetWorldPosition(enemy);
    }

    private void ScanEnemies(EntityUid uid, Acv30VehicleComponent vehicle, MapId map, Vector2 pos)
    {
        vehicle.Visible.Clear();
        vehicle.CombatTarget = null;

        var candidates = new List<(float Distance, EntityUid Entity)>();
        foreach (var (ent, _) in _lookup.GetEntitiesInRange<MobStateComponent>(
                     new MapCoordinates(pos, map),
                     vehicle.CombatRange,
                     LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (ent == uid || !IsEnemy(vehicle.Team, ent))
                continue;

            candidates.Add(((_transform.GetWorldPosition(ent) - pos).Length(), ent));
        }

        candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        var tested = 0;
        foreach (var (_, ent) in candidates)
        {
            if (tested++ >= 16)
                break;

            if (!HasLineOfSight(uid, vehicle.Team, pos, ent, map))
                continue;

            vehicle.Visible.Add(ent);
            vehicle.CombatTarget ??= ent;
        }
    }

    private bool HasLineOfSight(EntityUid self, string team, Vector2 from, EntityUid target, MapId map)
    {
        var delta = _transform.GetWorldPosition(target) - from;
        var dist = delta.Length();

        if (dist < 0.5f)
            return true;

        var ray = new CollisionRay(from, delta / dist, ShotMask);

        foreach (var result in _physics.IntersectRay(map, ray, dist, self, false))
        {
            var hit = result.HitEntity;

            if (hit == target || hit == self || result.Distance > dist - 0.35f)
                continue;

            if (HasComp<ClimbableComponent>(hit))
                continue;

            if (TryComp<DoorComponent>(hit, out var door) && door.State == DoorState.Open)
                continue;

            if (HasComp<MobStateComponent>(hit))
            {
                if (!_mobState.IsAlive(hit) || IsEnemy(team, hit))
                    continue;

                return false;
            }

            return false;
        }

        return true;
    }

    private bool IsEnemy(string team, EntityUid other)
    {
        if (!HasComp<MobStateComponent>(other) || !_mobState.IsAlive(other))
            return false;

        if (team == "north" && HasComp<ActorComponent>(other))
            return _reaction.IsPlayerEnemy(other);

        if (team == "south" && HasComp<NorthKoreanGuardComponent>(other))
            return true;

        if (TryComp<MarineComponent>(other, out var marine))
            return !marine.Neutral && marine.Team != team;

        return HasComp<XenoCasteComponent>(other) || HasComp<XenoHiveMemberComponent>(other);
    }

    private void StartCannon(Acv30VehicleComponent vehicle, Vector2 pos, TimeSpan now)
    {
        if (vehicle.TurretPhase != Acv30TurretPhase.Idle
            || !vehicle.Engaged
            || now < vehicle.NextCannon
            || vehicle.Visible.Count == 0)
        {
            return;
        }

        var pick = vehicle.Visible[_random.Next(vehicle.Visible.Count)];
        if (!Exists(pick))
            return;

        vehicle.TurretTargetUid = pick;
        vehicle.TurretTarget = _transform.GetWorldPosition(pick);
        vehicle.TurretPhase = Acv30TurretPhase.Aiming;
    }

    private void Shoot(EntityUid uid, Acv30VehicleComponent vehicle, MapId map, Vector2 muzzle, Vector2 forward, TimeSpan now)
    {
        var interval = TimeSpan.FromSeconds(1f / vehicle.FireRate);
        var shots = 0;

        while (vehicle.NextShot <= now && shots < 3)
        {
            var direction = forward;

            if (vehicle.SpreadDegrees > 0f)
            {
                var spread = Angle.FromDegrees(_random.NextFloat(-vehicle.SpreadDegrees, vehicle.SpreadDegrees));
                direction = spread.RotateVec(forward);
            }

            var projectile = Spawn(vehicle.Projectile, new MapCoordinates(muzzle, map));

            _gun.ShootProjectile(projectile, direction, forward * vehicle.Speed, uid, uid, vehicle.ProjectileSpeed);
            _audio.PlayPvs(vehicle.ShootSound, uid);

            vehicle.NextShot += interval;
            shots++;
        }

        if (vehicle.NextShot < now)
            vehicle.NextShot = now;
    }

    private Vector2? FindTarget(string group, MapId map)
    {
        var query = EntityQueryEnumerator<Acv30ZoneComponent, TransformComponent>();
        while (query.MoveNext(out _, out var zone, out var xform))
        {
            if (zone.Kind != Acv30ZoneKind.TurretTarget || zone.Group != group || xform.MapID != map)
                continue;

            return _transform.GetWorldPosition(xform);
        }

        return null;
    }

    private void UpdateTurret(
        EntityUid uid,
        Acv30VehicleComponent vehicle,
        MapId map,
        Vector2 pos,
        Angle rot,
        TimeSpan now,
        float frameTime,
        out Vector2 pivot,
        out Angle aim,
        out Vector2 turretPos)
    {
        const float step45 = MathF.PI / 4f;
        var snapped = new Angle(MathF.Round((float) rot.Theta / step45) * step45);
        pivot = pos + snapped.ToWorldVec() * vehicle.TurretOffset;

        EntityUid turret;
        if (vehicle.TurretUid is { } existing && Exists(existing))
        {
            turret = existing;
        }
        else
        {
            turret = Spawn(vehicle.Turret, new MapCoordinates(pivot, map));
            vehicle.TurretUid = turret;
        }

        if (vehicle.TurretPhase == Acv30TurretPhase.Waiting && now >= vehicle.TurretTimer)
        {
            vehicle.TurretTarget = FindTarget(vehicle.Group, map);
            vehicle.TurretPhase = vehicle.TurretTarget == null ? Acv30TurretPhase.Done : Acv30TurretPhase.Aiming;
        }

        var desired = 0f;

        if (vehicle.Combat && vehicle.TurretPhase == Acv30TurretPhase.Aiming)
        {
            if (vehicle.TurretTargetUid is { } tracked && Exists(tracked) && IsEnemy(vehicle.Team, tracked))
            {
                vehicle.TurretTarget = _transform.GetWorldPosition(tracked);
            }
            else
            {
                vehicle.TurretPhase = Acv30TurretPhase.Returning;
                vehicle.TurretTimer = now;
            }
        }

        if (vehicle.TurretPhase == Acv30TurretPhase.Aiming && vehicle.TurretTarget is { } target)
        {
            var world = (target - pivot).ToWorldAngle();
            desired = MathF.IEEERemainder((float) (world.Theta - rot.Theta), MathF.Tau);
        }
        else if (vehicle.TurretPhase == Acv30TurretPhase.Returning && now < vehicle.TurretTimer)
        {
            desired = vehicle.TurretLocal;
        }

        var diff = MathF.IEEERemainder(desired - vehicle.TurretLocal, MathF.Tau);
        var maxStep = vehicle.TurretTurnRate * frameTime;
        var turn = Math.Clamp(diff, -maxStep, maxStep);
        vehicle.TurretLocal = MathF.IEEERemainder(vehicle.TurretLocal + turn, MathF.Tau);
        aim = new Angle(rot.Theta + vehicle.TurretLocal);

        if (vehicle.TurretPhase == Acv30TurretPhase.Aiming
            && vehicle.TurretTarget is { } aimTarget
            && MathF.Abs(diff - turn) <= vehicle.TurretTolerance)
        {
            FireTurret(uid, vehicle, map, pivot, aim, aimTarget, now);
            vehicle.TurretPhase = Acv30TurretPhase.Returning;
            vehicle.TurretTimer = now + TimeSpan.FromSeconds(vehicle.TurretReturnDelay);
            vehicle.RecoilStart = now;
            vehicle.NextCannon = now + TimeSpan.FromSeconds(vehicle.CannonInterval);
        }
        else if (vehicle.TurretPhase == Acv30TurretPhase.Returning
                 && now >= vehicle.TurretTimer
                 && MathF.Abs(vehicle.TurretLocal) <= 0.02f)
        {
            vehicle.TurretLocal = 0f;
            vehicle.TurretPhase = vehicle.Combat ? Acv30TurretPhase.Idle : Acv30TurretPhase.Done;
        }

        var recoil = 0f;
        if (vehicle.RecoilStart > TimeSpan.Zero)
        {
            var since = (float) (now - vehicle.RecoilStart).TotalSeconds;
            if (since < 0.4f)
                recoil = vehicle.RecoilDistance * (since < 0.05f ? since / 0.05f : 1f - (since - 0.05f) / 0.35f);
        }

        turretPos = pivot - aim.ToWorldVec() * recoil;
        _transform.SetWorldPositionRotation(turret, turretPos, aim);
    }

    private void UpdateGunner(
        EntityUid uid,
        Acv30VehicleComponent vehicle,
        MapId map,
        Vector2 turretPos,
        Angle turretAim,
        Vector2? enemyPos,
        TimeSpan now,
        float frameTime)
    {
        if (vehicle.Gunner is not { } gunnerProto)
            return;

        var forward = turretAim.ToWorldVec();
        var right = new Vector2(forward.Y, -forward.X);
        var pos = turretPos + right * vehicle.GunnerOffset.X + forward * vehicle.GunnerOffset.Y;

        EntityUid gunner;
        if (vehicle.GunnerUid is { } existing && Exists(existing))
        {
            gunner = existing;
        }
        else
        {
            gunner = Spawn(gunnerProto, new MapCoordinates(pos, map));
            vehicle.GunnerUid = gunner;
            vehicle.GunnerAim = (float) turretAim.Theta;
        }

        var desired = enemyPos != null
            ? (float) (enemyPos.Value - pos).ToWorldAngle().Theta
            : (float) turretAim.Theta;

        var diff = MathF.IEEERemainder(desired - vehicle.GunnerAim, MathF.Tau);
        var maxStep = vehicle.GunnerTurnRate * frameTime;
        var step = Math.Clamp(diff, -maxStep, maxStep);
        vehicle.GunnerAim = MathF.IEEERemainder(vehicle.GunnerAim + step, MathF.Tau);

        var aim = new Angle(vehicle.GunnerAim);
        _transform.SetWorldPositionRotation(gunner, pos, aim);

        if (enemyPos != null && MathF.Abs(diff - step) <= vehicle.GunnerAimTolerance)
        {
            var direction = aim.ToWorldVec();
            Shoot(uid, vehicle, map, pos + direction * vehicle.GunnerMuzzle, direction, now);
        }
        else
        {
            vehicle.NextShot = now;
        }
    }

    private void FireTurret(
        EntityUid uid,
        Acv30VehicleComponent vehicle,
        MapId map,
        Vector2 pivot,
        Angle aim,
        Vector2 target,
        TimeSpan now)
    {
        var forward = aim.ToWorldVec();
        var muzzle = pivot + forward * vehicle.TurretMuzzle;
        var toTarget = target - muzzle;
        var direction = toTarget.LengthSquared() > 0.01f ? Vector2.Normalize(toTarget) : forward;

        var rocket = Spawn(vehicle.TurretProjectile, new MapCoordinates(muzzle, map));
        _gun.ShootProjectile(rocket, direction, Vector2.Zero, uid, uid, vehicle.TurretProjectileSpeed);
        _rockets.Add((rocket, target, direction));

        Spawn(vehicle.TurretFlash, new MapCoordinates(muzzle, map), rotation: direction.ToWorldAngle());
        Spawn(vehicle.TurretSmoke, new MapCoordinates(muzzle + forward * 0.5f, map));
        _audio.PlayPvs(vehicle.TurretSound, uid);
    }

    private void UpdateRockets()
    {
        for (var i = _rockets.Count - 1; i >= 0; i--)
        {
            var (rocket, target, direction) = _rockets[i];

            if (!Exists(rocket))
            {
                _rockets.RemoveAt(i);
                continue;
            }

            var pos = _transform.GetWorldPosition(rocket);
            if (Vector2.Dot(target - pos, direction) > 0.5f)
                continue;

            _rockets.RemoveAt(i);
            _explosion.TriggerExplosive(rocket);
        }
    }

    private void Crush(EntityUid uid, Acv30VehicleComponent vehicle, MapId map, Vector2 pos, Angle rot, TimeSpan now)
    {
        var forward = rot.ToWorldVec();
        var right = new Vector2(forward.Y, -forward.X);
        var halfWidth = vehicle.Hull.X / 2f;
        var halfLength = vehicle.Hull.Y / 2f;
        var reach = MathF.Max(vehicle.FrontReach, vehicle.CrushMargin);
        var radius = MathF.Sqrt(halfWidth * halfWidth + halfLength * halfLength) + vehicle.FrontMargin + reach;

        _nearby.Clear();
        _lookup.GetEntitiesIntersecting(
            map,
            Box2.CenteredAround(pos, new Vector2(radius * 2f, radius * 2f)),
            _nearby,
            LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Sundries);

        var crushed = false;

        foreach (var (ent, entXform) in _nearby)
        {
            if (ent == uid
                || HasComp<MapGridComponent>(ent)
                || HasComp<MapComponent>(ent)
                || HasComp<Acv30VehicleComponent>(ent)
                || HasComp<Acv30WreckComponent>(ent)
                || HasComp<Acv30EffectComponent>(ent)
                || HasComp<ProjectileComponent>(ent)
                || HasComp<GhostComponent>(ent))
            {
                continue;
            }

            var offset = _transform.GetWorldPosition(entXform) - pos;
            var localX = Vector2.Dot(offset, right);
            var localY = Vector2.Dot(offset, forward);

            if (HasComp<MobStateComponent>(ent))
            {
                var inFront = localY > halfLength - vehicle.FrontDepth
                              && localY <= halfLength + vehicle.FrontReach
                              && MathF.Abs(localX) <= halfWidth + vehicle.FrontMargin;

                if (inFront)
                    PushAside(ent, localX, right, vehicle.FrontPushSpeed);
                else if (MathF.Abs(localX) <= halfWidth && MathF.Abs(localY) <= halfLength)
                    PushAside(ent, localX, right, vehicle.PushSpeed);

                continue;
            }

            if (HasComp<ActorComponent>(ent))
                continue;

            if (MathF.Abs(localX) > halfWidth + vehicle.CrushMargin || MathF.Abs(localY) > halfLength + vehicle.CrushMargin)
                continue;

            if (!vehicle.CrushStructures && entXform.Anchored)
                continue;

            if (_destructible.DestroyEntity(ent))
                crushed = true;
        }

        if (!crushed || now < vehicle.NextCrushSound)
            return;

        vehicle.NextCrushSound = now + CrushSoundCooldown;
        _audio.PlayPvs(vehicle.CrushSound, uid);
    }

    private void PushAside(EntityUid mob, float localX, Vector2 right, float pushSpeed)
    {
        if (!TryComp<PhysicsComponent>(mob, out var body) || body.BodyType == BodyType.Static)
            return;

        var side = MathF.Abs(localX) < 0.05f
            ? (mob.Id % 2 == 0 ? 1f : -1f)
            : MathF.Sign(localX);

        var direction = right * side;
        var current = Vector2.Dot(body.LinearVelocity, direction);

        if (current >= pushSpeed)
            return;

        _physics.ApplyLinearImpulse(mob, direction * (pushSpeed - current) * body.Mass, body: body);
    }

    private void Conclude(EntityUid uid, Acv30VehicleComponent vehicle, TransformComponent xform, Vector2 pos, Angle rot, TimeSpan now)
    {
        if (vehicle.Strike is not { } strike)
        {
            Detonate(uid, vehicle, xform, pos, rot);
            return;
        }

        if (vehicle.Doomed)
            return;

        vehicle.Doomed = true;

        var start = pos + new Vector2(0f, vehicle.StrikeHeight);
        var rocket = Spawn(strike, new MapCoordinates(start, xform.MapID));
        var rocketComp = EnsureComp<Acv30RocketComponent>(rocket);
        rocketComp.Vehicle = uid;
        rocketComp.StartPos = start;
        rocketComp.StartedAt = now;

        _transform.SetWorldRotation(rocket, Angle.Zero);
        _audio.PlayPvs(rocketComp.FlightSound, rocket);
    }

    private void UpdateStrikes(TimeSpan now)
    {
        var query = EntityQueryEnumerator<Acv30RocketComponent>();
        while (query.MoveNext(out var uid, out var rocket))
        {
            if (rocket.Impacted)
                continue;

            if (rocket.Vehicle is not { } vehicleUid
                || !Exists(vehicleUid)
                || !TryComp<Acv30VehicleComponent>(vehicleUid, out var vehicle)
                || !TryComp<TransformComponent>(vehicleUid, out var vehicleXform))
            {
                QueueDel(uid);
                continue;
            }

            var (target, rot) = _transform.GetWorldPositionRotation(vehicleXform);
            var t = Math.Clamp((float) (now - rocket.StartedAt).TotalSeconds / rocket.FlightTime, 0f, 1f);
            var eased = 0.5f * t + 0.5f * t * t;
            var position = Vector2.Lerp(rocket.StartPos, target, eased);

            _transform.SetWorldPosition(uid, position);

            var direction = target - position;
            if (direction.LengthSquared() > 0.01f)
                _transform.SetWorldRotation(uid, direction.ToWorldAngle());

            if (t < 1f)
                continue;

            rocket.Impacted = true;
            Detonate(vehicleUid, vehicle, vehicleXform, target, rot);
            QueueDel(uid);
        }
    }

    private void Detonate(EntityUid uid, Acv30VehicleComponent vehicle, TransformComponent xform, Vector2 pos, Angle rot)
    {
        var coords = new MapCoordinates(pos, xform.MapID);

        var projectiles = EntityQueryEnumerator<ProjectileComponent>();
        while (projectiles.MoveNext(out var projectileUid, out var projectile))
        {
            if (projectile.Shooter != uid && projectile.Weapon != uid)
                continue;

            projectile.Shooter = null;
            projectile.Weapon = null;
            Dirty(projectileUid, projectile);
        }

        var wreck = Spawn(vehicle.Wreck, coords, rotation: rot);

        _audio.PlayPvs(vehicle.DetonationSound, xform.Coordinates);
        _explosion.QueueExplosion(
            coords,
            vehicle.ExplosionType,
            vehicle.ExplosionIntensity,
            vehicle.ExplosionSlope,
            vehicle.ExplosionMaxTileIntensity,
            wreck);

        QueueDel(uid);
    }

    private void UpdateWrecks(TimeSpan now)
    {
        var query = EntityQueryEnumerator<Acv30WreckComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var wreck, out var xform))
        {
            if (!wreck.Started)
            {
                wreck.Started = true;
                StartWreck(uid, wreck, xform);
            }

            if (now >= wreck.NextFlicker)
            {
                wreck.NextFlicker = now + TimeSpan.FromSeconds(wreck.FlickerInterval);

                if (TryComp<PointLightComponent>(uid, out var light))
                    _light.SetEnergy(uid, _random.NextFloat(wreck.EnergyMin, wreck.EnergyMax), light);
            }

            if (now < wreck.NextIgnite)
                continue;

            wreck.NextIgnite = now + TimeSpan.FromSeconds(wreck.IgniteInterval);
            IgniteNearby(wreck, xform);
        }
    }

    private void StartWreck(EntityUid uid, Acv30WreckComponent wreck, TransformComponent xform)
    {
        var (pos, rot) = _transform.GetWorldPositionRotation(xform);
        var forward = rot.ToWorldVec();
        var right = new Vector2(forward.Y, -forward.X);
        var map = xform.MapID;

        foreach (var slot in wreck.Effects)
        {
            var at = pos + right * slot.Offset.X + forward * slot.Offset.Y;
            wreck.Spawned.Add(Spawn(slot.Proto, new MapCoordinates(at, map)));
        }

        if (wreck.ScreamSound == null)
            return;

        var param = AudioParams.Default
            .WithMaxDistance(wreck.ScreamRange)
            .WithRolloffFactor(wreck.ScreamRolloff)
            .WithVolume(wreck.ScreamVolume);

        _audio.PlayPvs(wreck.ScreamSound, uid, param);
    }

    private void IgniteNearby(Acv30WreckComponent wreck, TransformComponent xform)
    {
        var (pos, rot) = _transform.GetWorldPositionRotation(xform);
        var forward = rot.ToWorldVec();
        var right = new Vector2(forward.Y, -forward.X);
        var halfWidth = wreck.Hull.X / 2f + wreck.IgniteMargin;
        var halfLength = wreck.Hull.Y / 2f + wreck.IgniteMargin;
        var radius = MathF.Sqrt(halfWidth * halfWidth + halfLength * halfLength);

        _burnable.Clear();
        _lookup.GetEntitiesIntersecting(
            xform.MapID,
            Box2.CenteredAround(pos, new Vector2(radius * 2f, radius * 2f)),
            _burnable,
            LookupFlags.Dynamic);

        foreach (var (ent, flammable) in _burnable)
        {
            if (!HasComp<MobStateComponent>(ent))
                continue;

            var offset = _transform.GetWorldPosition(ent) - pos;
            if (MathF.Abs(Vector2.Dot(offset, right)) > halfWidth || MathF.Abs(Vector2.Dot(offset, forward)) > halfLength)
                continue;

            _flammable.SetFireStacks(ent, MathF.Max(flammable.FireStacks, wreck.IgniteStacks), flammable, true);
        }
    }
}
