// Nestation New City CC BY-NC 3.0
using System.Numerics;
using Robust.Shared.Map;

namespace Content.Server._Nestation.Residents;

[RegisterComponent]
public sealed partial class ResidentComponent : Component
{
    public ResidentBio Bio = new();
    public ResidentTrait Traits;
    public float Courage = 0.5f;
    public float Aggression = 0.3f;
    public float Sociability = 0.5f;
    public float Curiosity = 0.4f;
    public float Diligence = 0.5f;
    public float Fear;

    public ResidentState State = ResidentState.Idle;
    public bool Walking = true;

    public string Route = string.Empty;
    public bool Shuffle;
    public int RouteOrder = int.MinValue;
    public EntityUid? Waypoint;
    public string Area = "hallway";
    public EntityUid? Spawner;

    public TimeSpan NextThink;
    public TimeSpan NextPerceive;
    public TimeSpan NextNeeds;
    public TimeSpan NextPlan;
    public TimeSpan NextSpeech;
    public TimeSpan NextWander;
    public TimeSpan NextFleeRepath;
    public TimeSpan NextSmallTalk;
    public TimeSpan NextCraving;
    public TimeSpan NextUse;
    public TimeSpan NextLean;
    public TimeSpan DwellUntil;
    public TimeSpan PauseUntil;
    public TimeSpan FleeUntil;
    public TimeSpan FightUntil;
    public TimeSpan EatUntil;
    public TimeSpan TravelDeadline;
    public TimeSpan LastDamaged;
    public TimeSpan LastMoved;
    public TimeSpan TaskDeadline;
    public TimeSpan CloseLockerAt;
    public TimeSpan NextDrink;
    public TimeSpan NextCuriosity;
    public TimeSpan SmokingUntil;

    public EntityCoordinates? Goal;
    public EntityUid? Target;
    public EntityUid? OpenedLocker;
    public Vector2? LastPos;
    public Vector2? LeanFace;
    public bool Healing;
    public bool Feeding;

    public ResidentTaskKind TaskKind;
    public EntityUid? TaskTarget;
    public string TaskReason = string.Empty;
    public bool SeekingDrink;
    public bool Seated;
    public bool Leaning;

    public float HungerRatio = 1f;
    public float ThirstRatio = 1f;
    public int HungerStage;
    public int ThirstStage;
    public int Allies;
    public string LastSaid = string.Empty;

    public EntityUid? PulledBy;
    public TimeSpan IgnoreLossUntil;
    public HashSet<EntityUid> Belongings = new();

    public List<ResidentMemory> Memories = new();
    public Dictionary<EntityUid, ResidentRelation> Relations = new();
    public Dictionary<(EntityUid, string), TimeSpan> Cooldowns = new();
    public Dictionary<string, TimeSpan> AvoidAreas = new();
    public Dictionary<EntityUid, TimeSpan> BadEntities = new();
    public List<ResidentPendingLine> Pending = new();
}
