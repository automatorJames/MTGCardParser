namespace MTGEngine.Core;

/// <summary>
/// A replacement said after the step it's about, as a sentence of its own on the same line:
/// <list type="bullet">
/// <item>"Counter target spell unless its controller pays {x}. If that spell is countered this way, exile it instead of
/// putting it into its owner's graveyard." It replaces the countering's move to the graveyard (701.6a), so it has to be
/// in place when the spell is countered, not set up after: it becomes where the countering puts the spell, as "put it on
/// top of its owner's library instead" already is. Said of a mode, the fold also keeps the bullet one ability, so the
/// modes after it stay modes.</item>
/// <item>"{2}{b}{b}, {t}: Return target creature card from your graveyard to the battlefield. … If it would leave the
/// battlefield, exile it instead of putting it anywhere else." On a permanent the sentence had been a standing rule of
/// the permanent about no object; it's a step of the ability, setting the replacement up for what the ability returned
/// (or the target it names).</item>
/// </list>
/// </summary>
public static class ReplacementRiders
{
    public static LineRules Fold(LineRules line)
    {
        line = RiddenSteps(line);
        if (line.Abilities is not { Count: > 1 } abilities)
            return line;
        List<Ability> list = null;
        for (var i = 1; i < (list ?? abilities).Count; i++)
        {
            var current = list ?? abilities;
            // "Once during each of your turns, you may cast an instant or sorcery spell from your graveyard. If a spell cast this way
            // would be put into your graveyard, exile it instead" (Kess): the permanent's own permission keeps standing, and the
            // rider stands beside it for what it lets be cast (Permissions.HeldRider).
            if (current[i] is ReplacementAbility { Effect: Replacement standingSaid } && SpellRiderOf(standingSaid) is { } standingRider
                && current.Take(i).LastOrDefault(x => x is not ActivationLimits) is StaticAbility { Effect: MayPlayFrom { From.Zone: "Graveyard" or "Exile", Duration: null or DuringPhase, Plays: { Count: > 0 } standingPlays } } permits
                && standingPlays.All(p => p.What is ObjectSelector))
            {
                list ??= current.ToList();
                list[i] = new RiddenAbility(permits, standingRider);
                continue;
            }
            // "During your turn, you may cast an artifact spell from your graveyard. If you cast a spell this way, that artifact enters
            // tapped" (Edgar, Master Machinist), "you may cast this card from your graveyard. If you do, it enters with …" (Worldheart
            // Phoenix): held beside the standing permission likewise.
            if (EffectOf(current[i]) is { } onEntry && EntryRiderOf(onEntry) is { } entryRider
                && current.Take(i).LastOrDefault(x => x is not ActivationLimits) is { } allows
                // (Under a condition too: "you may cast this card from your graveyard if a non-zombie creature died this turn", Undead Sprinter.)
                && EffectOf(allows) is MayPlayFrom or Optional { Effect: MayPlayFrom } or Conditional { Then: Optional { Effect: MayPlayFrom }, Else: null })
            {
                list ??= current.ToList();
                list[i] = new RiddenAbility(allows, entryRider);
                continue;
            }
            // "Until end of turn, you may … cast spells from your graveyard. If a card would be put into your graveyard from anywhere this turn,
            // exile that card instead" (Magus of the Will): what the ability sets up for the turn, not a rule of the permanent (which is gone).
            if (current[i - 1] is ActivatedAbility setting && current[i] is ReplacementAbility { Effect: Replacement forTheTurn } && Game.ZoneReplacementOf(forTheTurn) is not null
                && line.Text?.Contains("from anywhere this turn", StringComparison.OrdinalIgnoreCase) == true)
            {
                list ??= current.ToList();
                list[i - 1] = setting with { Effect = new Sequence([.. setting.Effect is Sequence { Steps: var before } ? before : [setting.Effect], forTheTurn]) };
                list.RemoveAt(i);
                i--;
                continue;
            }
            var folded = Destination(current[i]) is { } instead ? Countering(current[i - 1], instead.Spell, instead.To)
                : Rider(current[i]) is { } rider ? WithRider(current[i - 1], rider)
                : current[i] is ReplacementAbility { Effect: Replacement said } && SpellRiderOf(said) is { } spellRider ? Riding(current[i - 1], spellRider)
                : null;
            if (folded is null)
                continue;
            list ??= current.ToList();
            list[i - 1] = folded;
            list.RemoveAt(i);
            i--;
        }
        return list is null ? line : line with { Abilities = list };
    }

    /// <summary>"If that spell is countered this way, exile it [with three time counters on it] instead": where it goes, and the spell "it" names.</summary>
    static (ZoneRef To, string Spell)? Destination(Ability ability) =>
        ability is ReplacementAbility
        {
            Effect: Replacement
            {
                Would: ObjectEvent { Events: ["Countered"], Subject: Reference { Binding: null } },
                Instead: Exile { Objects: Reference { Binding: var spell }, Until: null, Manner: null } exile,
                Duration: null,
            },
        }
            ? (new ZoneRef(nameof(Zone.Exile), WithCounters: exile.WithCounters), spell)
            : null;

    /// <summary>The ability with its countering of <paramref name="spell"/> putting the spell <paramref name="to"/>; null when it counters nothing that way.</summary>
    static Ability Countering(Ability ability, string spell, ZoneRef to)
    {
        Effect Put(Effect effect) =>
            effect switch
            {
                CounterSpell { To: null, Objects: ObjectSelector { Binding: var bound } } counter when spell is null || bound == spell => counter with { To = to },
                // "Counter target spell unless its controller pays {x}."
                UnlessPaid { Effect: var countered } unless when Put(countered) is { } put => unless with { Effect = put },
                Sequence { Steps: [.., var last] } steps when Put(last) is { } put => new Sequence([.. steps.Steps.Take(steps.Steps.Count - 1), put]),
                _ => null,
            };
        return ability switch
        {
            SpellAbility own when Put(own.Effect) is { } put => own with { Effect = put },
            Mode mode when Put(mode.Effect) is { } put => mode with { Effect = put },
            TriggeredAbility triggered when Put(triggered.Effect) is { } put => triggered with { Effect = put },
            ActivatedAbility activated when Put(activated.Effect) is { } put => activated with { Effect = put },
            _ => null,
        };
    }

    /// <summary>
    /// "If that creature would die this turn, exile it instead", "if it would leave the battlefield, exile it instead": a
    /// replacement of a permanent leaving, about what the step before named. (Not "if that spell would be put into your
    /// graveyard": a spell cast later is another object than the card named now.)
    /// </summary>
    /// <remarks>"If a permanent dealt damage this way would die this turn, exile it instead" (Chandra, Awakened Inferno; The War Doctor) likewise.</remarks>
    static Replacement Rider(Ability ability) =>
        ability is ReplacementAbility { Effect: Replacement { Would: ObjectEvent { Subject: var subject, Events: [var leaves] } } replacement }
        && (subject is Reference || OfThoseDamaged(replacement))
        && leaves is "Die" or "Dies" or "LeaveTheBattlefield" or "LeavesTheBattlefield" && Game.ZoneReplacementOf(replacement) is not null
            ? replacement
            : null;

    static bool OfThoseDamaged(Replacement rider) =>
        rider.Would is ObjectEvent { Subject: ObjectSelector { Filter.Qualifiers: { } said } } && said.Any(x => x is { Quality: "DealtDamageThisWay", Negated: false });

    /// <summary>The effect with the rider right after its last step that deals damage; null when none does.</summary>
    static Effect AfterDamage(Effect effect, Replacement rider)
    {
        IReadOnlyList<Effect> steps = effect is Sequence { Steps: { } several } ? several : [effect];
        var at = steps.ToList().FindLastIndex(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is DealDamage));
        return at < 0 ? null : new Sequence([.. steps.Take(at + 1), rider, .. steps.Skip(at + 1)]);
    }

    static readonly ObjectSelector _thoseMoved = new(Quantifier.Those, new ObjectFilter());

    /// <summary>
    /// An activated, triggered or loyalty ability with the replacement set up as it names the object: after its last step
    /// where "that creature" is its target, else right after the step that returns the creature to the battlefield ("return
    /// target creature card … to the battlefield. … if it would leave the battlefield"), for what that step moved. Null
    /// when it names no such object, and the sentence stays as it was.
    /// </summary>
    static Ability WithRider(Ability ability, Replacement rider)
    {
        var bound = ((ObjectEvent)rider.Would).Subject is Reference { Binding: { } binding } && MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<ObjectSelector>().Any(x => x.Binding == binding);
        var forMoved = rider with { Would = ((ObjectEvent)rider.Would) with { Subject = _thoseMoved } };
        Effect Then(Effect effect) =>
            OfThoseDamaged(rider) ? AfterDamage(effect, rider)
                : bound ? effect is Sequence { Steps: var steps } ? new Sequence([.. steps, rider]) : new Sequence([effect, rider])
                : AfterReturn(effect, forMoved);
        return ability switch
        {
            ActivatedAbility activated when Then(activated.Effect) is { } effect => activated with { Effect = effect },
            TriggeredAbility triggered when Then(triggered.Effect) is { } effect => triggered with { Effect = effect },
            LoyaltyAbility loyalty when Then(loyalty.Effect) is { } effect => loyalty with { Effect = effect },
            // "• {this} deals 4 damage to target creature. If that creature would die this turn, exile it instead.": part of the
            // mode — as an ability of its own it ended the modes, and the ones after were lost.
            Mode mode when (bound || OfThoseDamaged(rider)) && Then(mode.Effect) is { } effect => mode with { Effect = effect },
            LabeledAbility labeled when WithRider(labeled.Ability, rider) is { } inner => labeled with { Ability = inner },
            FlavorAbility flavor when WithRider(flavor.Ability, rider) is { } inner => flavor with { Ability = inner },
            _ => null,
        };
    }

    /// <summary><paramref name="effect"/> with <paramref name="step"/> right after its first move onto the battlefield; null when it has none.</summary>
    static Effect AfterReturn(Effect effect, Effect step)
    {
        switch (effect)
        {
            case ChangeZone { To.Zone: nameof(Zone.Battlefield) } returned:
                return new Sequence([returned, step]);
            case Sequence { Steps: var steps }:
                for (var i = 0; i < steps.Count; i++)
                    if (steps[i] is ChangeZone { To.Zone: nameof(Zone.Battlefield) })
                        return new Sequence([.. steps.Take(i + 1), step, .. steps.Skip(i + 1)]);
                    else if (AfterReturn(steps[i], step) is { } inner)
                        return new Sequence([.. steps.Take(i), inner, .. steps.Skip(i + 1)]);
                return null;
            case Conditional { Then: { } then } conditional when AfterReturn(then, step) is { } inner:
                return conditional with { Then = inner };
            case WhenDone done when AfterReturn(done.Effect, step) is { } inner:
                return done with { Effect = inner };
            case Optional optional when AfterReturn(optional.Effect, step) is { } inner:
                return optional with { Effect = inner };
            default:
                return null;
        }
    }

    /// <summary>
    /// "If that spell would be put into your graveyard, exile it instead", "if a spell cast this way would be put into a
    /// graveyard, …", "if an instant or sorcery spell cast this way …", "… put it on the bottom of its owner's library
    /// instead": where the spell cast under the play before it goes rather than a graveyard. Null for any other replacement.
    /// </summary>
    public static SpellRider SpellRiderOf(Replacement replacement)
    {
        if (replacement is not { Would: ObjectEvent { Events: ["IsPutIntoAGraveyard"], Subject: var subject }, Duration: null, NextTime: false } || !NamesTheSpellCast(subject))
            return null;
        if (Game.ZoneReplacementOf(replacement) is not { Then: null, Optional: false, Shuffle: false } found || found.To == Zone.Graveyard)
            return null;
        // "If an instant or sorcery spell cast this way …": only the spells it names.
        var spells = subject is ObjectSelector { Filter: { } filter }
            && (filter.Qualifiers ?? []).Where(x => !CastThisWay(x)).ToList() is var rest
            && (rest.Count > 0 || filter.With is { Count: > 0 })
                ? filter with { Qualifiers = rest.Count == 0 ? null : rest }
                : null;
        return new SpellRider(found.To, found.Position, spells);
    }

    static Effect EffectOf(Ability ability) =>
        ability switch { EffectLine line => line.Effect, StaticAbility { While: null } always => always.Effect, _ => null };

    /// <summary>
    /// "If you do, it enters tapped", "if you cast a creature spell this way, that creature enters with an additional +1/+1 counter on
    /// it", said after a permission to cast: what the permanent cast under it does as it enters. Settled as the permission was given, it
    /// asked whether something had been cast before anything could be. Null for anything else.
    /// </summary>
    static SpellRider EntryRiderOf(Effect effect)
    {
        if (effect is not Conditional { If: var asked, Then: var then, Else: null })
            return null;
        ObjectFilter spells = null;
        switch (asked)
        {
            case OutcomeCondition { Result: "Did", Player: null or PlayerSelector { Kind: PlayerKind.You } }:
                break;
            case Happened { Span: "ThisWay", Event: PlayerAction { Action: "Cast", Player: PlayerSelector { Kind: PlayerKind.You }, What: ObjectSelector { Filter: { } cast } } }:
                spells = cast is { Qualifiers: null or { Count: 0 }, With: null or { Count: 0 } } ? null : cast;
                break;
            default:
                return null;
        }
        var steps = then is Sequence { Steps: var said } ? said : [then];
        if (steps[0] is not EntersBattlefield { Objects: Self or Reference, If: null, Duration: null, NextTime: false, States: null or { Count: 0 } or ["Tapped"] } enters
            || !steps.Skip(1).All(x => x is BecomesAspect { Objects: Reference { Text: "it" } }))
            return null;
        List<Effect> entering = [.. enters.With ?? [], .. steps.Skip(1).Select(x => ((BecomesAspect)x) with { Objects = new Self() })];
        return new SpellRider(Zone.Battlefield, Spells: spells, Entering: entering, Tapped: enters.States is ["Tapped"]);
    }

    /// <summary>Whether a line keeps a "that spell would be put into your graveyard" replacement no play carries once folded: one about no object.</summary>
    public static bool SpellRiderUnheld(LineRules line) =>
        Fold(line).Abilities is { } abilities && abilities.Any(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(x => x is Replacement said && SpellRiderOf(said) is not null))
        // "You may cast this card from your graveyard … if you cast this card this way …, exile it instead": the card's own
        // permission carries it (Game.StaticPermitted).
        && !abilities.Any(a => a is StaticAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(x => x is MayPlayFrom { Plays: { Count: > 0 } plays } && plays.All(p => p.What is Self)));

    static bool CastThisWay(Qualifier qualifier) => qualifier is { Quality: "CastThisWay", Negated: false };

    /// <summary>"That spell", "a spell cast this way", "an instant or sorcery spell cast this way": the spell the play before it lets be cast.</summary>
    static bool NamesTheSpellCast(Selector subject) =>
        subject switch
        {
            Reference { Text: "ThatSpell" or "SpellCastThisWay" or "that spell" } => true,
            ObjectSelector { Quantifier: Quantifier.Any, Filter: { Kinds: [{ Value: nameof(ObjectKind.Spell) }], Qualifiers: { } qualities } } => qualities.Any(CastThisWay),
            _ => false,
        };

    /// <summary>
    /// <paramref name="ability"/> with each play in it carrying <paramref name="rider"/>; null when it has no play to carry
    /// it. An emblem's play is the emblem's own: "you get an emblem with 'you may cast instant and sorcery spells from your
    /// graveyard. If a spell cast this way …'" gives the emblem its permission with the rider (RiddenAbility).
    /// </summary>
    static Ability Riding(Ability ability, SpellRider rider)
    {
        if (ability is not (SpellAbility or TriggeredAbility or ActivatedAbility or LoyaltyAbility or LabeledAbility or FlavorAbility or Mode or ChapterAbility))
            return null;
        var ridden = MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(x => x is CreateEmblem)
            ? MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, x => x is CreateEmblem emblem && CardDefinition.Unwrap(emblem.Ability) is StaticAbility { Effect: MayPlayFrom }
                ? emblem with { Ability = new RiddenAbility(emblem.Ability, rider) }
                : x)
            : Ridden(ability, rider);
        return !ReferenceEquals(ridden, ability) ? (Ability)ridden : null;
    }

    static IrNode Ridden(IrNode node, SpellRider rider) =>
        MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(node, x => x is PlayCard play ? new RiddenPlay(rider.Tapped ? play with { LandsEnterTapped = true } : play, rider)
            // (A permission from a zone that the interpreter grants as plays: the same, for the plays it grants.)
            : x is MayPlayFrom { Duration: null } from && from.From is { Zone: "Graveyard" or "Exile" } ? new RiddenPlayFrom(from, rider) : x);

    /// <summary>
    /// "Choose target card exiled with this creature. You may cast that card this turn without paying its mana cost. If that
    /// spell would be put into a graveyard, put it on the bottom of its owner's library instead": the replacement said as a
    /// step after the play, folded into it alike.
    /// </summary>
    static LineRules RiddenSteps(LineRules line)
    {
        if (line.Abilities is not { Count: > 0 } abilities || !abilities.Any(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(x => x is Sequence { Steps: { Count: > 1 } steps } && steps.Skip(1).Any(s => EntryRiderOf(s) is not null || s is Replacement r && SpellRiderOf(r) is not null))))
            return line;
        var list = abilities.Select(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(x => x is CreateEmblem) ? a : (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(a, x =>
        {
            if (x is not Sequence { Steps: var steps })
                return x;
            for (var i = 1; i < steps.Count; i++)
                // (Only on a permission that lasts: what is cast at once, "if you do" can ask about.)
                if (EntryRiderOf(steps[i]) is { } entry && steps[i - 1] is Optional { Effect: PlayCard { Duration: not null } or MayPlayFrom { From.Zone: nameof(Zone.Graveyard) } })
                    return new Sequence([.. steps.Take(i - 1), (Effect)Ridden(steps[i - 1], entry), .. steps.Skip(i + 1)]);
                else if (steps[i] is Replacement said && SpellRiderOf(said) is { } rider && steps.Take(i).Select(s => (Effect)Ridden(s, rider)).ToList() is var before
                    && before.Zip(steps).Any(p => !ReferenceEquals(p.First, p.Second)))
                    return new Sequence([.. before, .. steps.Skip(i + 1)]);
            return x;
        })).ToList();
        return line with { Abilities = list };
    }
}

/// <summary>
/// Where a spell cast under a play goes rather than a graveyard: "if that spell would be put into your graveyard, exile it
/// instead". The spell is a new object once cast (rule 400.7), so the play carries this to it: a permission holds it and
/// sets it up on the spell cast under it, and a cast made right away sets it up on the spell (Game.GrantPlay).
/// </summary>
/// <param name="Position">Where in a library: "on the bottom of its owner's library"; -1 for anywhere else.</param>
/// <param name="Spells">"If an instant or sorcery spell cast this way …": the spells it's for; null for any.</param>
/// <param name="Entering">"If you do, it enters with a finality counter on it and is a Vampire in addition to its other types": what the permanent
/// the spell becomes does as it enters, in place of where the spell goes; null for a rider about where it goes.</param>
/// <param name="Tapped">"If you do, it enters tapped."</param>
public sealed record SpellRider(Zone To, int Position = -1, ObjectFilter Spells = null, IReadOnlyList<Effect> Entering = null, bool Tapped = false);

/// <summary>A play ("you may cast target instant card from your graveyard") with what becomes of the spell cast under it.</summary>
public sealed record RiddenPlay(PlayCard Play, SpellRider Rider) : Effect;

/// <summary>A permission from a zone ("until end of turn, you may cast instant and sorcery spells from any graveyard") with what becomes of the spells cast under it.</summary>
public sealed record RiddenPlayFrom(MayPlayFrom Play, SpellRider Rider) : Effect;

/// <summary>
/// An emblem's standing permission ("you may cast instant and sorcery spells from your graveyard") with what becomes of a
/// spell cast under it. The emblem holds it beside the permission, and the permissions it gives carry the rider (Game.StaticPermitted).
/// </summary>
public sealed record RiddenAbility(Ability Ability, SpellRider Rider) : Ability;
