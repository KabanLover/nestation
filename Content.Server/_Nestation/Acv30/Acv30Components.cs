// Nestation New City CC BY-NC 3.0
using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Nestation.Acv30;

public enum Acv30ZoneKind : byte
{
    Spawn,
    Route,
    Fire,
    Detonation,
    TurretTarget,
}

public enum Acv30TurretPhase : byte
{
    Idle,
    Waiting,
    Aiming,
    Returning,
    Done,
}

[RegisterComponent]
public sealed partial class Acv30ZoneComponent : Component
{
    [DataField(required: true)]
    public Acv30ZoneKind Kind;

    [DataField]
    public string Group = "default";

    [DataField]
    public int Index;

    [DataField]
    public Vector2 Size = new(20f, 20f);

    [DataField]
    public bool AutoSpawn = true;

    [DataField]
    public string MissionId = string.Empty;

    [DataField]
    public float SpawnDelay;

    [DataField]
    public EntProtoId Vehicle = "Acv30Vehicle";

    [ViewVariables]
    public bool MissionTriggered;

    [ViewVariables]
    public TimeSpan? NextSpawn;

    [ViewVariables]
    public EntityUid? Spawned;
}

[RegisterComponent]
public sealed partial class Acv30VehicleComponent : Component
{
    [DataField]
    public string Group = "default";

    [DataField]
    public float Speed = 1f;

    [DataField]
    public float TurnRate = 1.4f;

    [DataField]
    public float PivotAngle = 0.7f;

    [DataField]
    public float ReachDistance = 1.5f;

    [DataField]
    public Vector2 Hull = new(3f, 4f);

    [DataField]
    public float PushSpeed = 6f;

    [DataField]
    public float FrontPushSpeed = 7f;

    [DataField]
    public float FrontReach = 1.2f;

    [DataField]
    public float FrontDepth = 0.8f;

    [DataField]
    public float FrontMargin = 0.8f;

    [DataField]
    public float CrushMargin = 0.3f;

    [DataField]
    public bool CrushStructures = true;

    [DataField]
    public float FireRate = 8f;

    [DataField]
    public EntProtoId Projectile = "BulletLightRifle";

    [DataField]
    public float ProjectileSpeed = 25f;

    [DataField]
    public EntProtoId Turret = "Acv30Turret";

    [DataField]
    public float TurretOffset = 0.35f;

    [DataField]
    public float TurretTurnRate = 0.9f;

    [DataField]
    public float TurretDelay = 3f;

    [DataField]
    public float TurretTolerance = 0.03f;

    [DataField]
    public float TurretReturnDelay = 1.5f;

    [DataField]
    public EntProtoId TurretProjectile = "BulletRocket";

    [DataField]
    public float TurretProjectileSpeed = 25f;

    [DataField]
    public float TurretMuzzle = 1.85f;

    [DataField]
    public float MgMuzzle = 1.5f;

    [DataField]
    public float MgSide = 0.25f;

    [DataField]
    public float RecoilDistance = 0.14f;

    [DataField]
    public EntProtoId TurretFlash = "Acv30MuzzleFlash";

    [DataField]
    public EntProtoId TurretSmoke = "Acv30MuzzleSmoke";

    [DataField]
    public SoundSpecifier? TurretSound;

    [DataField]
    public bool Combat;

    [DataField]
    public string Team = "south";

    [DataField]
    public float CombatRange = 20f;

    [DataField]
    public float CombatScanInterval = 0.4f;

    [DataField]
    public float CannonInterval = 10f;

    [DataField]
    public float CannonFirstDelay = 3f;

    [DataField]
    public float CombatAimTolerance = 0.12f;

    [DataField]
    public float HullMgMuzzle = 1.6f;

    [DataField]
    public EntProtoId? Gunner;

    [DataField]
    public Vector2 GunnerOffset = new(0.34f, -0.09f);

    [DataField]
    public float GunnerTurnRate = 2.4f;

    [DataField]
    public float GunnerMuzzle = 1.75f;

    [DataField]
    public float GunnerAimTolerance = 0.08f;

    [DataField]
    public float SpreadDegrees = 1.5f;

    [DataField]
    public SoundSpecifier? ShootSound;

    [DataField]
    public SoundSpecifier? CrushSound;

    [DataField]
    public SoundSpecifier? DetonationSound;

    [DataField]
    public EntProtoId Wreck = "Acv30Wreck";

    [DataField]
    public EntProtoId? Strike;

    [DataField]
    public float StrikeHeight = 20f;

    [DataField]
    public string ExplosionType = "Default";

    [DataField]
    public float ExplosionIntensity = 40f;

    [DataField]
    public float ExplosionSlope = 6f;

    [DataField]
    public float ExplosionMaxTileIntensity = 8f;

    [ViewVariables]
    public List<EntityUid>? Route;

    [ViewVariables]
    public int Waypoint;

    [ViewVariables]
    public Acv30TurretPhase TurretPhase;

    [ViewVariables]
    public EntityUid? TurretUid;

    [ViewVariables]
    public float TurretLocal;

    [ViewVariables]
    public Vector2? TurretTarget;

    [ViewVariables]
    public TimeSpan TurretTimer;

    [ViewVariables]
    public TimeSpan RecoilStart;

    [ViewVariables]
    public TimeSpan NextScan;

    [ViewVariables]
    public TimeSpan NextCannon;

    [ViewVariables]
    public bool Engaged;

    [ViewVariables]
    public EntityUid? CombatTarget;

    [ViewVariables]
    public EntityUid? TurretTargetUid;

    [ViewVariables]
    public List<EntityUid> Visible = new();

    [ViewVariables]
    public bool Doomed;

    [ViewVariables]
    public EntityUid? GunnerUid;

    [ViewVariables]
    public float GunnerAim;

    [ViewVariables]
    public TimeSpan NextShot;

    [ViewVariables]
    public TimeSpan NextCrushSound;
}

[DataDefinition]
public sealed partial class Acv30EffectSlot
{
    [DataField(required: true)]
    public EntProtoId Proto;

    [DataField]
    public Vector2 Offset;
}

[RegisterComponent]
public sealed partial class Acv30EffectComponent : Component;

[RegisterComponent]
public sealed partial class Acv30WreckComponent : Component
{
    [DataField]
    public float FlickerInterval = 0.09f;

    [DataField]
    public float EnergyMin = 2.2f;

    [DataField]
    public float EnergyMax = 4.8f;

    [DataField]
    public Vector2 Hull = new(3f, 4f);

    [DataField]
    public float IgniteMargin = 0.6f;

    [DataField]
    public float IgniteInterval = 1f;

    [DataField]
    public float IgniteStacks = 0.6f;

    [DataField]
    public List<Acv30EffectSlot> Effects = new();

    [DataField]
    public SoundSpecifier? ScreamSound;

    [DataField]
    public float ScreamRange = 5.5f;

    [DataField]
    public float ScreamRolloff = 2f;

    [DataField]
    public float ScreamVolume;

    [ViewVariables]
    public bool Started;

    [ViewVariables]
    public List<EntityUid> Spawned = new();

    [ViewVariables]
    public TimeSpan NextFlicker;

    [ViewVariables]
    public TimeSpan NextIgnite;
}

[RegisterComponent]
public sealed partial class Acv30RocketComponent : Component
{
    [DataField]
    public float FlightTime = 1f;

    [DataField]
    public SoundSpecifier? FlightSound;

    [ViewVariables]
    public EntityUid? Vehicle;

    [ViewVariables]
    public Vector2 StartPos;

    [ViewVariables]
    public TimeSpan StartedAt;

    [ViewVariables]
    public bool Impacted;
}
