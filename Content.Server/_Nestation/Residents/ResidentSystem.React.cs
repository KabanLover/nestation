// Nestation New City CC BY-NC 3.0
using Content.Shared.Humanoid;
using Content.Shared.Speech;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Nestation.Residents;

public sealed partial class ResidentSystem
{
    private enum Reaction : byte
    {
        None,
        Observe,
        Flee,
        Fight,
        Avoid,
    }

    private static readonly Dictionary<string, float> IntentDanger = new()
    {
        { "hear-threat", 0.3f },
        { "hear-warning", 0.5f },
        { "hear-fire", 0.45f },
        { "hear-help", 0.2f },
        { "hear-medic", 0.1f },
        { "hear-security", 0.2f },
        { "hear-order-stop", 0.1f },
    };

    public void Respond(EntityUid uid, ResidentComponent comp, string id, EntityUid? subject, float danger, Stimulus stim, string related = "")
    {
        if (!_mobState.IsAlive(uid))
            return;

        var now = _timing.CurTime;
        var subjectName = related != string.Empty
            ? related
            : subject is { } named && Exists(named) ? NameOf(named) : "незнакомец";

        UpdateRelations(comp, id, subject);

        if (ResidentCatalog.Memory.TryGetValue(id, out var memory))
        {
            var weight = stim == Stimulus.Attacked || stim == Stimulus.FriendKilled ? 3f : 1f + danger * 2f;
            Remember(comp, id, memory.Replace("{area}", comp.Area).Replace("{target}", subjectName), subject, weight);
        }

        if (danger > 0f)
        {
            comp.Fear = Math.Min(1f, comp.Fear + danger * (1.2f - comp.Courage) * 0.6f);
            if (danger >= 0.4f)
                comp.AvoidAreas[comp.Area] = now + TimeSpan.FromSeconds(150);
        }

        var decision = Decide(uid, comp, id, subject, danger, stim);
        var urgent = danger >= 0.4f
            || stim == Stimulus.Attacked
            || stim == Stimulus.FriendAttacked
            || stim == Stimulus.FriendKilled
            || stim == Stimulus.Fire;

        var chance = urgent ? 1f : stim == Stimulus.Noise ? 0.8f : stim == Stimulus.Alert ? 0.7f : 0.35f + comp.Sociability * 0.5f;
        if (!urgent && comp.Traits.HasFlag(ResidentTrait.Quiet))
            chance *= 0.6f;

        if (stim == Stimulus.Avoid && !OffCooldown(comp, subject ?? uid, "voice-" + id, 60f))
            chance = 0f;

        var spoke = false;
        if (_random.Prob(chance))
            spoke = Say(uid, comp, id, subjectName, force: urgent);

        if (!spoke && decision == Reaction.Flee && _random.Prob(0.5f))
            Say(uid, comp, "flee-start", force: true);

        Execute(uid, comp, decision, subject, now);
    }

    private void UpdateRelations(ResidentComponent comp, string id, EntityUid? subject)
    {
        if (subject is not { } who || !Exists(who) || !HasComp<HumanoidProfileComponent>(who))
            return;

        switch (id)
        {
            case "attacked-person":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 40f);
                relation.Fear = Math.Min(1f, relation.Fear + 0.4f);
                break;
            }
            case "pulled":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 10f);
                relation.Fear = Math.Min(1f, relation.Fear + 0.15f);
                break;
            }
            case "robbed":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 35f);
                relation.Fear = Math.Min(1f, relation.Fear + 0.2f);
                break;
            }
            case "friend-attacked":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 15f);
                break;
            }
            case "friend-killed":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 50f);
                break;
            }
            case "saw-kill":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Max(-100f, relation.Affinity - 25f);
                relation.Fear = Math.Min(1f, relation.Fear + 0.3f);
                break;
            }
            case "saw-stranger":
            case "saw-resident":
            case "saw-friend":
            {
                var relation = Relate(comp, who);
                relation.Affinity = Math.Min(25f, relation.Affinity + 0.5f);
                break;
            }
        }
    }

    private Reaction Decide(EntityUid uid, ResidentComponent comp, string id, EntityUid? subject, float danger, Stimulus stim)
    {
        var hp = HealthFraction(uid);
        var bravery = comp.Courage * 0.6f
            + hp * 0.25f
            + Math.Min(comp.Allies, 4) * 0.06f
            + (HasMeleeWeapon(uid) ? 0.1f : 0f)
            - comp.Fear * 0.25f;
        var noise = _random.NextFloat(-0.1f, 0.15f);
        var hasSubject = subject is { } s && Exists(s) && _mobState.IsAlive(s);

        switch (stim)
        {
            case Stimulus.Attacked:
            {
                if (!hasSubject || hp < 0.35f)
                    return Reaction.Flee;

                if (id == "attacked-person" || id == "pulled" || id == "robbed")
                {
                    var chance = comp.Aggression * 0.55f + comp.Courage * 0.45f;
                    return _random.Prob(chance) ? Reaction.Fight : Reaction.Flee;
                }

                if (danger > bravery + noise)
                    return Reaction.Flee;

                return comp.Traits.HasFlag(ResidentTrait.Aggressive) || comp.Courage > 0.65f ? Reaction.Fight : Reaction.Flee;
            }
            case Stimulus.FriendAttacked:
            {
                if (hasSubject && hp > 0.5f && _random.Prob(comp.Courage * 0.7f + comp.Aggression * 0.3f))
                    return Reaction.Fight;

                return comp.Courage < 0.4f ? Reaction.Flee : Reaction.Observe;
            }
            case Stimulus.FriendKilled:
                return hasSubject && hp > 0.5f && comp.Courage > 0.55f ? Reaction.Fight : Reaction.Flee;
            case Stimulus.Fire:
                return Reaction.Flee;
            case Stimulus.Noise:
                if (id == "panic")
                    return Reaction.Flee;

                if (danger < 0.35f)
                    return Reaction.None;

                return danger > bravery * 0.8f + noise ? Reaction.Flee : Reaction.Observe;
            case Stimulus.Avoid:
                return Reaction.Avoid;
            case Stimulus.Seen:
                if (id == "saw-armed-threat")
                    return Reaction.Flee;

                if (danger >= 0.35f)
                {
                    if (danger > bravery + noise)
                        return Reaction.Flee;

                    if (hasSubject && danger < 0.8f && hp > 0.6f && (comp.Traits.HasFlag(ResidentTrait.Aggressive) || comp.Courage > 0.75f))
                        return Reaction.Fight;

                    return Reaction.Observe;
                }

                if (id == "saw-kill")
                    return comp.Courage < 0.55f ? Reaction.Flee : Reaction.Observe;

                return danger > 0f ? Reaction.Observe : Reaction.None;
            case Stimulus.Speech:
                if (id == "hear-threat")
                    return comp.Courage < 0.45f ? Reaction.Flee : Reaction.Observe;

                if (id == "hear-warning" || id == "hear-fire")
                    return danger > bravery * 0.8f + noise ? Reaction.Flee : Reaction.Observe;

                if (id == "hear-order-stop" && comp.Courage < 0.6f)
                    return Reaction.Observe;

                return Reaction.None;
            default:
                return Reaction.None;
        }
    }

    private void Execute(EntityUid uid, ResidentComponent comp, Reaction decision, EntityUid? subject, TimeSpan now)
    {
        switch (decision)
        {
            case Reaction.Flee:
                StartFlee(uid, comp, subject, now);
                break;
            case Reaction.Avoid:
                if (comp.State == ResidentState.Fight || (comp.State == ResidentState.Flee && !comp.Walking))
                    break;

                StartFlee(uid, comp, subject, now, false);
                break;
            case Reaction.Fight:
                if (subject is { } target)
                    StartFight(uid, comp, target, now);
                else
                    StartFlee(uid, comp, null, now);

                break;
            case Reaction.Observe:
                if (comp.State == ResidentState.Flee || comp.State == ResidentState.Fight)
                    break;

                StopMoving(uid);
                ReleasePose(uid, comp);
                comp.State = ResidentState.Observe;
                comp.PauseUntil = now + TimeSpan.FromSeconds(_random.NextFloat(2f, 5f));
                if (subject is { } look && Exists(look))
                    FaceToward(uid, look);

                break;
        }
    }

    private bool HasMeleeWeapon(EntityUid uid)
    {
        return _melee.TryGetWeapon(uid, out var weapon, out _) && weapon != uid;
    }

    private void OnListen(EntityUid uid, ResidentComponent comp, ListenEvent args)
    {
        var source = args.Source;
        if (source == uid || !HasComp<ActorComponent>(source) || HasComp<ActorComponent>(uid) || !_mobState.IsAlive(uid))
            return;

        var now = _timing.CurTime;
        var message = args.Message.ToLowerInvariant().Replace('ё', 'е');
        var id = "hear-other";
        foreach (var (words, intent) in ResidentCatalog.Intents)
        {
            var matched = false;
            foreach (var word in words)
            {
                if (!message.Contains(word))
                    continue;

                matched = true;
                break;
            }

            if (!matched)
                continue;

            id = intent;
            break;
        }

        if (id == "hear-other" && message.Contains('?'))
            id = "hear-question";

        var sourceName = NameOf(source);
        var distance = (_transform.GetWorldPosition(source) - _transform.GetWorldPosition(uid)).Length();

        var mention = message.Contains(comp.Bio.FirstName.ToLowerInvariant().Replace('ё', 'е'));
        var alarming = id == "hear-help" || id == "hear-warning" || id == "hear-fire" || id == "hear-medic" || id == "hear-security";
        var addressed = mention || distance <= 3.5f || (distance <= 10f && alarming);
        if (!addressed)
            return;

        var relation = Relate(comp, source);
        relation.LastSeen = now;
        relation.Meetings++;

        switch (id)
        {
            case "hear-greet":
                relation.Affinity = Math.Min(100f, relation.Affinity + 3f);
                break;
            case "hear-compliment":
            case "hear-thanks":
                relation.Affinity = Math.Min(100f, relation.Affinity + 6f);
                break;
            case "hear-insult":
                relation.Affinity = Math.Max(-100f, relation.Affinity - 8f);
                break;
            case "hear-threat":
                relation.Affinity = Math.Max(-100f, relation.Affinity - 15f);
                relation.Fear = Math.Min(1f, relation.Fear + 0.3f);
                break;
        }

        if (ResidentCatalog.Memory.TryGetValue(id, out var memory))
            Remember(comp, id, memory.Replace("{area}", comp.Area).Replace("{target}", sourceName), source, 1f);

        if (IntentDanger.TryGetValue(id, out var danger))
        {
            Respond(uid, comp, id, source, danger, Stimulus.Speech);
            return;
        }

        if (comp.State != ResidentState.Flee && comp.State != ResidentState.Fight)
        {
            StopMoving(uid);
            FaceToward(uid, source);
            ReleasePose(uid, comp);
            comp.State = ResidentState.Observe;
            comp.PauseUntil = now + TimeSpan.FromSeconds(_random.NextFloat(4f, 7f));
        }

        if (id == "hear-other" && !mention && distance > 2f && !_random.Prob(0.5f))
            return;

        Schedule(comp, id, sourceName, string.Empty, _random.NextFloat(0.8f, 1.8f));
    }
}
