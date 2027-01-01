namespace MTGEngine.Core;

/// <summary>
/// An effect that gives <see cref="Player"/> control of a permanent: one-shot ("gain control of target creature"),
/// for a while ("until end of turn", "for as long as you control this creature"), or a static ability's ("you control
/// enchanted creature", <see cref="Static"/>), which lasts while the static covers the permanent. Effects apply in the
/// order they began, the latest winning; when none is left, the permanent goes back to <see cref="From"/> of the first.
/// </summary>
public sealed record ControlEffect(
    int Id,
    ObjectId Object,
    int ZoneChangeCount,
    PlayerId Player,
    PlayerId From,
    int? ExpiresAfterTurn = null,
    Condition While = null,
    ObjectId? Source = null,
    PlayerId? SourceController = null,
    bool Static = false,
    bool Expired = false,
    (ObjectId Aura, int ZoneChanges)? WhileAttachedBy = null);

public sealed partial class Game
{
    /// <summary>Gives <paramref name="player"/> control of <paramref name="objects"/> for <paramref name="duration"/>; false when the duration isn't one the engine keeps.</summary>
    public bool GainControl(IEnumerable<ObjectId> objects, PlayerId player, Duration duration, EffectContext ctx)
    {
        int? expires = null;
        Condition holds = null;
        (ObjectId, int)? attachedBy = null;
        switch (duration)
        {
            case null:
                break;
            // "Gain control of that permanent for as long as that aura is attached to it": that aura, as it is now.
            case While { Condition: Did { Effect: Remains { State: "Attached", Objects: var attachment } } }:
                if (Resolver.Objects(attachment, ctx).Select(State.Object).FirstOrDefault(x => x is not null) is not { } aura)
                    return false;
                attachedBy = (aura.Id, aura.ZoneChangeCount);
                break;
            // "Gain control of it until end of combat".
            case UntilPhase { Phase.Phase: "EndOfCombatStep" }:
                holds = new DuringCombat();
                break;
            case While { Condition: var condition }:
                holds = condition;
                break;
            default:
                if (Interpreter.UntilTurn(duration, State, ctx.Controller) is not { } until || until < 0)
                    return false;
                expires = until;
                break;
        }
        // "Gain control of target spell" (Aethersnatch, Commandeer): for good, as nothing takes a spell for a time.
        foreach (var id in objects.ToList())
            if (State.Stack.FirstOrDefault(x => x.Spell == id) is { } item && State.Object(id) is { Zone: Zone.Stack } && item.Controller != player)
                Emit(new SpellControlChanged(item.Id, player));
        foreach (var id in objects)
            if (State.Object(id) is { Zone: Zone.Battlefield } obj && !(player != obj.Controller && Characteristics.Of(State, obj).Cant("BeGainedControlOfByOpponents")))
                Emit(new ControlEffectCreated(new ControlEffect(NextControlId(), id, obj.ZoneChangeCount, player, HeldBefore(obj), expires, holds, ctx.Source, ctx.Controller, WhileAttachedBy: attachedBy)));
        UpdateControl();
        return true;
    }

    /// <summary>Who controls a permanent without any of the control effects on it: its controller, or who that was before the first of them still there
    /// (a creature taken for the turn and then enchanted with Control Magic goes back to its owner, not to who had taken it for the turn).</summary>
    PlayerId HeldBefore(GameObject obj) =>
        State.ControlEffectList.Where(x => x.Object == obj.Id && x.ZoneChangeCount == obj.ZoneChangeCount).MinBy(x => x.Id)?.From ?? obj.Controller;

    int NextControlId() => (State.ControlEffectList.Count == 0 ? 0 : State.ControlEffectList.Max(x => x.Id)) + 1;

    /// <summary>Whether the engine keeps a control change's duration: none, "until end of turn" and the like, or "for as long as …".</summary>
    public static bool ControlDurationKept(Duration duration) =>
        duration switch
        {
            null or While or ThisTurn => true,
            UntilPhase { Phase.Phase: "EndOfTurn" or "EndOfCombatStep" or "EndStep" or "Cleanup" or "End" or "Untap" or "Upkeep" or "YourNextTurn" } => true,
            UntilPhase { Phase.Phase: "Turn", Phase.Next: true } => true,
            _ => false,
        };

    /// <summary>
    /// Brings every permanent's controller in line with the control effects: starts the statics' that newly cover a
    /// permanent, ends those that lapsed (expired, condition false, static gone, permanent left), and sets each
    /// permanent's controller to the latest remaining effect's player, or back to where it began.
    /// </summary>
    void UpdateControl()
    {
        // Statics that cover a permanent now, by (source, permanent), with the player they give it to.
        var covering = new Dictionary<(ObjectId Source, ObjectId Object), PlayerId>();
        foreach (var (effect, objects, source) in Characteristics.StaticEffects(State))
            if (effect is GainControl { Duration: null } gain)
            {
                var players = Resolver.Players(State, gain.Player ?? new PlayerSelector(PlayerKind.You), source.Controller, source.Id);
                // "The monarch controls enchanted creature": no one, while there is no monarch.
                if (players.Count == 0 && gain.Player is PlayerSelector { Kind: PlayerKind.Monarch })
                    continue;
                var to = players.FirstOrDefault(source.Controller);
                foreach (var obj in State.Battlefield.Where(x => Characteristics.Covers(State, objects, source, x)))
                    covering[(source.Id, obj.Id)] = to;
            }
        foreach (var ((source, id), to) in covering)
            if (!State.ControlEffectList.Any(x => x.Static && x.Source == source && x.Object == id && x.ZoneChangeCount == State.Object(id).ZoneChangeCount && x.Player == to)
                // "Other players can't gain control of them" (Guardian Beast).
                && !(to != State.Object(id).Controller && Characteristics.Of(State, State.Object(id)).Cant("BeGainedControlOfByOpponents")))
            {
                var made = new ControlEffect(NextControlId(), id, State.Object(id).ZoneChangeCount, to, HeldBefore(State.Object(id)), Source: source, Static: true);
                // Another monarch: the same effect, as old as the Aura, for another player (Fealty to the Realm).
                if (State.ControlEffectList.FirstOrDefault(x => x.Static && x.Source == source && x.Object == id && x.ZoneChangeCount == made.ZoneChangeCount) is { } before)
                {
                    Emit(new ControlEffectEnded(before.Id));
                    made = made with { Id = before.Id };
                }
                Emit(new ControlEffectCreated(made));
            }

        foreach (var group in State.ControlEffectList.GroupBy(x => x.Object).ToList())
        {
            var obj = State.Object(group.Key);
            var effects = group.OrderBy(x => x.Id).ToList();
            if (obj is not { Zone: Zone.Battlefield })
            {
                foreach (var gone in effects)
                    Emit(new ControlEffectEnded(gone.Id));
                continue;
            }
            var stale = effects.Where(x => x.ZoneChangeCount != obj.ZoneChangeCount).ToList();
            var current = effects.Except(stale).ToList();
            var ending = current.Where(x => !Lasts(x, covering)).ToList();
            var remaining = current.Except(ending).ToList();
            foreach (var ended in stale.Concat(ending))
                Emit(new ControlEffectEnded(ended.Id));
            PlayerId? desired = remaining.Count > 0 ? remaining[^1].Player : ending.Count > 0 ? current[0].From : null;
            if (desired is { } controller && controller != obj.Controller)
            {
                Emit(new ControlChanged(obj.Id, controller));
                if (obj.Attacking || obj.Blocking is not null)
                    Emit(new RemovedFromCombat(obj.Id));
            }
        }
    }

    bool Lasts(ControlEffect effect, Dictionary<(ObjectId Source, ObjectId Object), PlayerId> covering)
    {
        if (effect.Expired)
            return false;
        if (effect.Static)
            // (For the player it gives it to now: another monarch, another effect.)
            return effect.Source is { } source && covering.TryGetValue((source, effect.Object), out var given) && given == effect.Player;
        if (effect.WhileAttachedBy is var (aura, auraChanges))
            return State.Object(aura) is { Zone: Zone.Battlefield } attached && attached.ZoneChangeCount == auraChanges && attached.AttachedTo == effect.Object;
        if (effect.While is { } condition)
        {
            // "For as long as that creature is enchanted", "for as long as it has a shield counter on it": the one taken, whatever name the
            // effect gave it (Rootwater Matriarch and Shield Broker let go of theirs at once).
            ImmutableList<TargetRef> taken = [TargetRef.Of(effect.Object)];
            var names = MTGRulesIR.Lowering.NodeWalker.Nodes(condition).OfType<Reference>().Select(x => x.Binding).Where(x => x is not null).Distinct().ToDictionary(x => x, _ => taken);
            var ctx = new EffectContext(this, effect.SourceController ?? effect.Player, effect.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Bindings: names)
                with { Subject = taken[0], Last = taken, Affected = taken };
            return Conditions.Evaluate(condition, ctx) == true;
        }
        return true;
    }
}
