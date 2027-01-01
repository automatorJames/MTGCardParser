namespace MTGEngine.Core;

/// <summary>
/// What one effect's execution knows: the game, who controls the effect and what it's on, the targets chosen for
/// each target selector, X, what references point at, and what the previous step affected.
/// </summary>
public sealed record EffectContext(
    Game Game,
    PlayerId Controller,
    ObjectId? Source,
    Dictionary<IrNode, ImmutableList<TargetRef>> TargetsBySelector,
    int X = 0,
    Dictionary<string, ImmutableList<TargetRef>> Bindings = null,
    ImmutableList<TargetRef> Last = null,
    TargetRef? Subject = null,
    TargetRef? TriggerSubject = null,
    int LastAmount = 0,
    ImmutableList<TargetRef> Affected = null,
    GameState Frozen = null,
    ImmutableList<TargetRef> Rest = null,
    int Excess = 0)
{
    /// <summary>
    /// After "put one of them into your hand", what's left of "them" for the next "one of them" in the same chain ("put one of
    /// them on the bottom of your library, and exile one of them", Expressive Iteration). Null outside such a chain.
    /// </summary>
    public ImmutableList<TargetRef> AmongLeft { get; init; }

    /// <summary>What "other" is other than, where that isn't the source: the creature that "gets +1/+1 for each other creature you control" (<see cref="Quantities.OtherThan"/>).</summary>
    public ObjectId? OtherThan { get; init; }

    /// <summary>What a spell costs is being counted: <see cref="TriggerSubject"/> is that spell, though its card isn't on the stack yet.</summary>
    public bool Pricing { get; init; }

    /// <summary>
    /// "Whenever equipped creature deals combat damage to a player, draw a card, then you may cast a spell … with mana value less than or
    /// equal to that damage" (Buster Sword): the damage that set the ability off, where the ability itself deals none that could be meant.
    /// What the steps in between came to (the one card drawn) isn't it.
    /// </summary>
    public int? DamageOfTrigger { get; init; }

    static int? DamageSaid(StackItem item)
    {
        if (item.Amount is not { } amount)
            return null;
        var said = item.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).ToList();
        return said.Any(x => x is AmountThisWay { Kind: "DamageDealt" }) && !said.Any(x => x is DealDamage or Fight) ? amount : null;
    }

    public GameState State => Frozen ?? Game.State;

    /// <summary>
    /// "Each opponent and each creature they control": "they" in a later part of the union is the players an earlier part names.
    /// A trigger about something of yours found them as the other player already; a spell has no such subject, and found no one.
    /// </summary>
    internal static Union TheyNamed(Union union)
    {
        if (union.Members.FirstOrDefault(x => x is PlayerSelector) is not PlayerSelector named)
            return union;
        var members = union.Members.Select(member => member is PlayerSelector ? member
            : (Selector)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(member, x => x is Reference { Text: "they" or "their" or "them", Binding: null } ? named : x)).ToList();
        return members.Zip(union.Members).Any(p => !ReferenceEquals(p.First, p.Second)) ? union with { Members = members } : union;
    }

    /// <summary>The player doing the effect where the text names one for an effect with no place for it ("target opponent puts a card from their hand …"): "they" and "their" in it are that player.</summary>
    public PlayerId? Acting { get; init; }

    /// <summary>Of an activated ability resolving, the colors of the mana spent on its cost.</summary>
    public ImmutableHashSet<Color> SpentColors { get; init; }

    /// <summary>What a "choose …" earlier in the effect picked ("choose two target creature cards … return the chosen cards"), whatever was acted on since.</summary>
    public ImmutableList<TargetRef> Chosen { get; init; }

    /// <summary>Per-object counts from a distribution step ("distribute three +1/+1 counters … for each +1/+1 counter you put on a creature this way").</summary>
    public IReadOnlyDictionary<ObjectId, int> DistributedCounts { get; init; }

    /// <summary>
    /// In a trigger about an object, the one other player its effect names ("defending player", "target player", "each
    /// opponent"): whom "they" and "that player" mean there, rather than the controller of what the trigger is about.
    /// </summary>
    public PlayerSelector NamedPlayer { get; init; }

    /// <summary>The players an effect may name for "they" in a trigger about an object.</summary>
    static readonly HashSet<PlayerKind> Nameable = [PlayerKind.DefendingPlayer, PlayerKind.TargetPlayer, PlayerKind.TargetOpponent, PlayerKind.EachOpponent, PlayerKind.EachPlayer];

    /// <summary>
    /// The one nameable player selector among the effects (its abilities aside), or null where there are none or several.
    /// A zone's owner doesn't count: "the number of cards in all graveyards" names no player.
    /// </summary>
    static PlayerSelector NamedPlayerOf(IEnumerable<Effect> effects)
    {
        var nodes = effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e, x => x is not Ability)).ToList();
        var owners = nodes.OfType<ZoneRef>().Select(x => x.Owner).Where(x => x is not null).ToHashSet(ReferenceEqualityComparer.Instance);
        var named = nodes.OfType<PlayerSelector>().Where(x => Nameable.Contains(x.Kind) && !owners.Contains(x)).ToList();
        return named.Select(x => (x.Kind, x.Binding)).Distinct().Count() == 1 ? named[0] : null;
    }

    /// <summary>What the trigger is about and its zone-change count as it triggered (null where unknown); see <see cref="AsItWas"/>.</summary>
    public (ObjectId Object, int ZoneChanges)? SubjectAsTriggered { get; init; }

    /// <summary>True when <see cref="Source"/> already changed zones before this ability began resolving (rule 400.7: a pre-blink trigger must not affect the new object).</summary>
    public bool SourceLeftBeforeResolution { get; init; }

    /// <summary>
    /// The source when it left the battlefield and came back before the ability began resolving (blinked): a new object the
    /// ability's "this" doesn't name (rule 400.7), so no counters, untapping or granting reach it. Kept by id, so a context
    /// whose source is changed to another object (a token's own effects) isn't affected.
    /// </summary>
    public ObjectId? BlinkedSource { get; init; }

    /// <summary>Whether <see cref="Source"/> is still the same object it was when the resolving ability went on the stack.</summary>
    public bool SelfStillPresent => !SourceLeftBeforeResolution;

    /// <summary>
    /// "That spell's mana value", "with lesser mana value" about the spell a trigger is about: the object as it is, while it's
    /// still where it was as it triggered; once it has moved on (a spell resolved into a permanent or was countered), as it
    /// last was there, x included (rule 608.2h).
    /// </summary>
    public GameObject AsItWas(ObjectId id)
    {
        var now = State.Object(id);
        if (SubjectAsTriggered is not ({ } about, var then) || about != id || now is null || now.ZoneChangeCount == then)
            return now ?? State.LastKnownOf(id);
        if (State.LastOnStackOf(id) is { } spell && spell.ZoneChangeCount == then)
            return spell;
        return State.LastKnownOf(id) is { } permanent && permanent.ZoneChangeCount == then ? permanent : now;
    }

    /// <summary>A context over a state alone, for evaluating static conditions and filters where no effect is running.</summary>
    public static EffectContext Snapshot(GameState state, PlayerId controller, ObjectId? source) =>
        new(null, controller, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Frozen: state);

    public Dictionary<string, ImmutableList<TargetRef>> Binds => Bindings ?? new();

    /// <summary>The binding a delayed trigger set up for several objects carries them under (see <see cref="DelayedTrigger.Subjects"/>).</summary>
    public const string DelayedSubjects = "#delayed-subjects";

    /// <summary>
    /// The object a player's event was about, where the trigger's subject is the player ("whenever you discard a card, exile that
    /// card"): what "that card" names first.
    /// </summary>
    public const string EventObjects = "#event-objects";

    /// <summary>The spell a trigger is about, once for each time it was kicked.</summary>
    public const string Kicks = "#kicks";

    /// <summary>
    /// Who controlled what a trigger is about as it left the battlefield, where the trigger names that player: "whenever a creature an opponent
    /// controls dies, that player loses 2 life" (Massacre Wurm) isn't about the owner of the card in the graveyard.
    /// </summary>
    public const string SubjectController = "#subject-controller";

    public static EffectContext For(Game game, StackItem item, TargetRef? triggerSubject = null)
    {
        var slots = TargetSlots.Of(item.Effects).ToList();
        var bySelector = TargetSlots.BySlot(slots, item.Targets, item.TargetCounts);

        var bindings = new Dictionary<string, ImmutableList<TargetRef>>();
        foreach (var (key, value) in item.Bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty)
            bindings[key] = value;
        foreach (var slot in slots)
            if (slot.Binding is { } binding && bySelector.TryGetValue(slot.Selector, out var chosen))
                bindings[binding] = chosen;
            // "Goad up to one target creature … equal to that creature's power" with none chosen: no creature, not what the trigger is about.
            else if (slot is { UpTo: true, Binding: { } none } && item.TargetCounts?.Count == slots.Count)
                bindings.TryAdd(none, []);

        // A trigger's "that much" / "that many": the amount of the event that set it off.
        var delayedSubjects = bindings.TryGetValue(DelayedSubjects, out var several) ? several : null;
        var eventObjects = bindings.TryGetValue(EventObjects, out var eventAbout) ? eventAbout : null;
        var since = item.SourceZoneChanges >= 0 ? item.SourceZoneChanges : item.SourceOncePaid;
        var sourceLeft = item.Source is { } srcId && since >= 0 && game.State.Object(srcId)?.ZoneChangeCount != since;
        var ctx = new EffectContext(game, item.Controller, item.Source, bySelector, item.X, bindings, TriggerSubject: triggerSubject,
            Last: delayedSubjects is { Count: > 0 } ? delayedSubjects : eventObjects is { Count: > 0 } ? eventObjects : triggerSubject is { } subject ? [subject] : null, LastAmount: item.Amount ?? 0, Excess: item.Amount ?? 0) { DamageOfTrigger = DamageSaid(item), Chosen = delayedSubjects, SubjectAsTriggered = triggerSubject is { IsObject: true } about && item.SubjectZoneChanges >= 0 ? (about.Object.Value, item.SubjectZoneChanges) : null, NamedPlayer = triggerSubject is { IsPlayer: false } ? NamedPlayerOf(item.Effects) : null, SourceLeftBeforeResolution = sourceLeft, BlinkedSource = sourceLeft && game.State.Object(item.Source.Value) is { Zone: Zone.Battlefield } ? item.Source : null } with { SpentColors = item.SpentColors };
        // "When you do, …": what the ability that set it off knew, with the trigger's own targets besides.
        if (item.Done is { } done)
        {
            var known = done.In(game);
            foreach (var (node, chosen) in bySelector)
                known.TargetsBySelector[node] = chosen;
            return known with { Controller = item.Controller, X = item.X, Bindings = bindings, SourceLeftBeforeResolution = ctx.SourceLeftBeforeResolution, BlinkedSource = ctx.BlinkedSource };
        }
        return ctx;
    }
}

/// <summary>Selectors as objects and players in the game now.</summary>
public static partial class Resolver
{
    /// <summary>The binding of the creature an exploit trigger saw sacrificed ("the exploited creature").</summary>
    public const string Exploited = "#exploited";

    /// <summary>Whether the source of the activated ability resolving has changed zones since its costs were paid, other than by what is resolving.</summary>
    static bool SourceMovedSinceActivated(EffectContext ctx) =>
        ctx is { Source: { } source, Game: { } game } && Interpreter.SourceIsAnother(game, ctx.State, source)
        && ctx.State.Stack.First(x => x.Id == game.ResolvingItem).Kind == StackKind.Activated;

    /// <summary>What was chosen for a target selector: its own slot's choice, or the choice for the slot bound to the same name (the same target named again).</summary>
    public static ImmutableList<TargetRef> Chosen(IrNode selector, string binding, EffectContext ctx) =>
        ctx.TargetsBySelector.TryGetValue(selector, out var chosen) ? chosen
        : binding is not null && ctx.Bindings?.TryGetValue(binding, out var named) == true ? named
        : [];

    static bool IsPlayerTerm(Term term) => term.Value == nameof(ObjectKind.Player) || term.Vocabulary == "PlayerIdentity";

    public static ImmutableList<TargetRef> Targets(Selector selector, EffectContext ctx)
    {
        switch (selector)
        {
            case null:
                return [];
            case PlayerSelector:
                return Players(selector, ctx).Select(TargetRef.Of).ToImmutableList();
            // A union chosen as one target ("target activated ability, triggered ability, or noncreature spell"): what was chosen for it.
            case Union union when ctx.TargetsBySelector.TryGetValue(union, out var pickedForUnion):
                return pickedForUnion;
            case Union union:
                return EffectContext.TheyNamed(union).Members.SelectMany(x => Targets(x, ctx)).Distinct().ToImmutableList();
            case Reference { Text: "each opponent and planeswalker it has dealt damage to this game" }:
                return ctx.Source is { } fallenId && ctx.State.Object(fallenId)?.DealtDamageTo is { Count: > 0 } dealtTo
                    ? dealtTo.Where(t => t.IsPlayer ? ctx.State.OpponentsOf(ctx.Controller).Contains(t.Player.Value)
                        : t.IsObject && ctx.State.Object(t.Object.Value) is { Zone: Zone.Battlefield } pw && Characteristics.Of(ctx.State, pw).Types.Contains("Planeswalker")).ToImmutableList()
                    : [];
            case Reference reference:
                return Referenced(reference, ctx);
            case PinnedTargets pinned:
                return pinned.Refs.Where(x => !x.IsObject || ctx.State.Object(x.Object.Value) is not null).ToImmutableList();
            // "The player or planeswalker it's attacking": what each attacker named attacks, as it last attacked where it has
            // since left combat or the battlefield; nothing where that planeswalker or battle was removed from combat.
            case AttackedBy attacked:
                return Targets(attacked.Attacker, ctx).Where(x => x.IsObject)
                    .Select(x => ctx.State.Object(x.Object.Value) is { Zone: Zone.Battlefield } live ? live : ctx.State.LastKnownOf(x.Object.Value))
                    .Where(x => x is not null && (x.Attacking || x.AttackTarget is not null))
                    .Select(x => Game.AttackTargetOf(ctx.State, x with { Attacking = true })).Where(x => x is not null).Select(x => x.Value).Distinct().ToImmutableList();
            case ObjectSelector { Quantifier: Quantifier.Target } targeted:
                return Chosen(targeted, targeted.Binding, ctx);
            case ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } players:
                return ctx.State.PlayersInGame.Where(p => PlayerFilterMatches(players.Filter, p, ctx)).Select(TargetRef.Of).ToImmutableList();
            // "This aura deals 1 damage to that player or a planeswalker that player controls" (Curse of the Pierced Heart):
            // one of the player and the permanents, not targeted; "that player controls" names the player for the player part.
            case ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any, Filter: { Kinds: { Count: > 1 } kinds } mixed } either
                when kinds.Any(IsPlayerTerm) && kinds.Any(k => !IsPlayerTerm(k)):
            {
                var who = mixed.Controller is { Player: { } named, Negated: false } ? Players(named, ctx).ToList() : ctx.State.PlayersInGame.ToList();
                List<TargetRef> pool = [.. who.Select(TargetRef.Of)];
                pool.AddRange(Objects(either with { Quantifier = Quantifier.All, Count = null, Binding = null, Filter = mixed with { Kinds = kinds.Where(k => !IsPlayerTerm(k)).ToList() } }, ctx).Select(TargetRef.Of));
                var wanted = either.Quantifier == Quantifier.Any ? 1 : Quantities.Evaluate(either.Count, ctx) ?? 1;
                var options = pool.ToImmutableList();
                var taken = options.Count <= wanted || ctx.Game is null ? options
                    : ctx.Game.Decide(new ChooseTargets(ctx.Controller, "Choose", options, either.UpTo ? 0 : wanted, wanted)).Targets?.Where(options.Contains).Distinct().Take(wanted).ToImmutableList() is { Count: > 0 } picked ? picked
                    : options.Take(wanted).ToImmutableList();
                if (either.Binding is { } bound)
                    ctx.Binds[bound] = taken;
                return taken;
            }
            // "Any target chosen at random", "a creature an opponent controls chosen at random": one of what could
            // have been chosen, no one choosing (so nothing is targeted).
            case ObjectSelector { Quantifier: Quantifier.Any, Filter: { } manner } random when ctx.Game is not null && manner.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true:
            {
                var anything = manner.Kinds?.Any(x => x.Value == nameof(ObjectKind.Any)) == true;
                List<TargetRef> candidates = anything ? [.. ctx.State.PlayersInGame.Select(TargetRef.Of)] : [];
                candidates.AddRange(Objects(anything ? random with { Filter = manner with { Kinds = [new Term("Creature", "CardType"), new Term("Planeswalker", "CardType"), new Term("Battle", "CardType")] } } : random, ctx).Select(TargetRef.Of));
                ImmutableList<TargetRef> one = candidates.Count == 0 ? [] : [candidates.OrderBy(_ => ctx.Game.Rng.Next()).First()];
                if (random.Binding is { } named)
                    ctx.Binds[named] = one;
                return one;
            }
            default:
                return Objects(selector, ctx).Select(TargetRef.Of).ToImmutableList();
        }
    }

    /// <summary>"Equipped creature or a creature you control named …": what this is attached to, or one other of a kind.</summary>
    internal static bool IsHostOrAnother(Union either) =>
        either is { Conjunction: Connective.Or, Members: [ObjectSelector { Quantifier: Quantifier.Attached }, ObjectSelector { Quantifier: Quantifier.Any, Count: null or Fixed { Value: 1 } }] };

    /// <summary>
    /// The objects an effect acts on: as <see cref="Objects"/>, except that "a" or "an" in an effect ("return another
    /// creature you control to its owner's hand", "exile a card at random from your graveyard") is one of them, chosen
    /// by the effect's controller or at random. In a condition "a creature" means any, so this is for effects only.
    /// </summary>
    public static ImmutableList<ObjectId> ForEffect(Selector selector, EffectContext ctx)
    {
        // "Shuffle this artifact and your graveyard into their owner's library" (Elixir of Immortality), "return this creature to its owner's
        // hand": where the source has moved since the ability was activated, that is another object (400.7), left where it is.
        if (selector is Self or Union && SourceMovedSinceActivated(ctx))
            selector = selector is Union { Members: var parts } whole ? whole with { Members = [.. parts.Where(x => x is not Self)] } : null;
        // "Up to x land cards from your hand and/or graveyard" (Worldsoul's Rage): one number for the zones together, where the parts
        // differ in the zone only.
        if (selector is Union { Conjunction: Connective.AndOr, Members: [ObjectSelector { Quantifier: Quantifier.Count, Filter: { Zone: not null } } firstZone, ..] } zones && ctx.Game is not null
            && zones.Members.All(x => x is ObjectSelector { Filter.Zone: not null } part && MTGRulesIR.Model.IrJson.Serialize(part with { Binding = null, Filter = part.Filter with { Zone = null } })
                == MTGRulesIR.Model.IrJson.Serialize(firstZone with { Binding = null, Filter = firstZone.Filter with { Zone = null } })))
        {
            var pool = zones.Members.Cast<ObjectSelector>().SelectMany(x => Objects(x with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null }, ctx)).Distinct().ToImmutableList();
            return Choose(pool, Math.Min(pool.Count, Quantities.Evaluate(firstZone.Count, ctx) ?? 1), firstZone.UpTo, ctx);
        }
        // "A creature card and/or a land card from among them", "a creature card and a land card from your graveyard"
        // (Sudden Reclamation): each part chosen as it would be alone.
        if (selector is Union each && (each.Conjunction == Connective.AndOr
            // "Exile two cards from your graveyard and this creature" (Zombie Assassin): the two chosen, and itself.
            // "Choose a land of each basic land type, then destroy those lands" (Sundering Titan, which destroyed every land
            // of each type): one of each.
            // "Exiles a creature they control and their graveyard" (Strategic Betrayal): the one chosen, and all of the other.
            || each.Conjunction == Connective.And && each.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any or Quantifier.All } or Self) && each.Members.Any(x => x is ObjectSelector { Quantifier: not Quantifier.All })))
        {
            var taken = each.Members.SelectMany(x => ForEffect(x, ctx)).Distinct().ToImmutableList();
            // "The rest" is what none of the parts took, where each part left it as what it alone didn't take.
            if (ctx.Binds.TryGetValue("#rest", out var rest))
                ctx.Binds["#rest"] = rest.Where(x => !x.IsObject || !taken.Contains(x.Object.Value)).ToImmutableList();
            return taken;
        }
        // "A mount creature card or a plains card from among them": one card, picked among those of either kind.
        if (selector is Union { Conjunction: Connective.Or } either && either.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Count, UpTo: true }))
        {
            var ofEither = either.Members.Cast<ObjectSelector>().SelectMany(x => Objects(x with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null }, ctx)).Distinct().ToImmutableList();
            var one = ofEither.Count == 0 || ctx.Game is null ? [.. ofEither.Take(1)] : Choose(ofEither, 1, true, ctx);
            if (PoolOf((ObjectSelector)either.Members[0], ctx) is { } pool)
                ctx.Binds["#rest"] = pool.Except(one).Select(TargetRef.Of).ToImmutableList();
            return one;
        }
        // "Each opponent exiles a card from their hand or a permanent they control" (Nicol Bolas, Dragon-God): one of either,
        // each opponent picking from their own.
        if (selector is Union { Conjunction: Connective.Or } oneOf && ctx.Game is not null
            && oneOf.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 }, UpTo: false } or ObjectSelector { Quantifier: Quantifier.Any, Count: null or Fixed { Value: 1 }, UpTo: false }))
        {
            var pool = oneOf.Members.Cast<ObjectSelector>().SelectMany(x => Objects(x with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx)).Distinct().ToImmutableList();
            return pool.GroupBy(id => ctx.State.Object(id)?.Controller ?? ctx.Controller)
                .SelectMany(g => g.Count() <= 1 ? g.ToImmutableList() : Choose(g.ToImmutableList(), 1, false, ctx with { Controller = g.Key }))
                .ToImmutableList();
        }
        // "Equipped creature or a creature you control named vecna gets +x/+x" (Hand of Vecna): one of them, as the effect's controller
        // chooses, whoever controls the equipped one.
        if (selector is Union { Conjunction: Connective.Or } hostOr && IsHostOrAnother(hostOr) && ctx.Game is not null)
        {
            var pool = hostOr.Members.SelectMany(x => Objects(x is ObjectSelector another ? another with { Binding = null } : x, ctx)).Distinct().ToImmutableList();
            return pool.Count <= 1 ? pool : Choose(pool, 1, false, ctx);
        }
        // "Put two cards from a single graveyard on the bottom of their owner's library": all from one player's, whose is
        // the controller's choice among those with enough, and which ones too.
        if (selector is ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any, Filter.With: { } shared } single && shared.Any(x => x is ShareAspect { Aspect: "Owner" }) && ctx.Game is not null)
        {
            var enough = single.Quantifier == Quantifier.Any ? 1 : Quantities.Evaluate(single.Count, ctx) ?? 1;
            var owners = Objects(single with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null }, ctx)
                .GroupBy(id => ctx.State.Object(id)?.Owner).Where(x => x.Key is not null && (single.UpTo || x.Count() >= enough)).ToList();
            if (owners.Count == 0)
                return [];
            var whose = owners.Count == 1 ? 0 : ctx.Game.Decide(new ChooseOne(ctx.Controller, "Choose whose cards", owners.Select(x => ctx.State.Player(x.Key.Value).Name).ToImmutableList())).Index;
            var cards = owners[Math.Clamp(whose, 0, owners.Count - 1)].ToImmutableList();
            var some = cards.Count <= enough && !single.UpTo ? cards : Choose(cards, enough, single.UpTo, ctx);
            if (single.Binding is { } named)
                ctx.Binds[named] = some.Select(TargetRef.Of).ToImmutableList();
            return some;
        }
        // "Exile the two that share a card type": the first among those with another to go with it, the rest each sharing it with those before.
        if (selector is ObjectSelector { Quantifier: Quantifier.Count, UpTo: false, Count: Fixed { Value: > 1 and var wantedAlike }, Filter.With: { } sharedBy } alikeOnes
            && sharedBy.OfType<ShareAspect>().FirstOrDefault(x => x.Aspect is "CardType") is { Aspect: var aspect } && ctx.Game is { } picker)
        {
            var left = Objects(alikeOnes with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx).Where(x => ctx.State.Object(x) is not null).ToList();
            bool Alike(ObjectId a, ObjectId b) => Filters.SharesAspect(ctx.State, ctx.State.Object(a), ctx.State.Object(b), aspect);
            left = left.Where(x => left.Count(y => y != x && Alike(x, y)) >= wantedAlike - 1).ToList();
            List<ObjectId> alike = [];
            while (alike.Count < wantedAlike && left.Count > 0)
            {
                var options = left.Select(TargetRef.Of).ToImmutableList();
                alike.Add((picker.Decide(new ChooseTargets(ctx.Controller, "Choose", options, 1, 1)).Targets?.FirstOrDefault(options.Contains) is { Object: { } one } ? one : left[0]));
                left = left.Where(x => !alike.Contains(x) && alike.All(y => Alike(x, y))).ToList();
            }
            if (alikeOnes.Binding is { } named)
                ctx.Binds[named] = alike.Select(TargetRef.Of).ToImmutableList();
            return alike.ToImmutableList();
        }
        // "Exile four or more nonlands with activated abilities", "craft with one or more creatures": at least that many, the rest the
        // player's choice.
        if (selector is ObjectSelector { Quantifier: Quantifier.Count, Count: Special { Kind: var orMore } } atLeast && (orMore == "OneOrMore" ? 1 : Quantities.AtLeast(orMore)) is { } least && ctx.Game is not null)
        {
            var every = Objects(atLeast with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null }, ctx);
            var options = every.Select(TargetRef.Of).ToImmutableList();
            var leastPicked = every.Count <= least ? every.ToList()
                : ctx.Game.Decide(new ChooseTargets(ctx.Controller, "Choose", options, least, every.Count)).Targets?.Where(options.Contains).Distinct().Select(x => x.Object.Value).ToList() ?? [];
            if (leastPicked.Count < least)
                leastPicked.AddRange(every.Except(leastPicked).Take(least - leastPicked.Count));
            if (atLeast.Binding is { } named)
                ctx.Binds[named] = leastPicked.Select(TargetRef.Of).ToImmutableList();
            return leastPicked.ToImmutableList();
        }
        // "Return any number of mountains you control to their owner's hand", "exile any number of them and put the rest
        // back": which ones, from none to all, is the player's choice.
        if (selector is ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any, Count: Special { Kind: "AnyNumber" } } anyNumber && ctx.Game is not null
            && anyNumber.Filter?.Kinds is not [{ Value: nameof(ObjectKind.Pile) }])
        {
            var every = Objects(anyNumber with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null, Filter = Filters.AlikeToo(anyNumber.Filter) }, ctx);
            var some = Choose(every, every.Count, true, ctx, anyNumber.Filter);
            if (PoolOf(anyNumber, ctx) is { } pool)
                ctx.Binds["#rest"] = pool.Except(some).Select(TargetRef.Of).ToImmutableList();
            if (anyNumber.Binding is { } named)
                ctx.Binds[named] = some.Select(TargetRef.Of).ToImmutableList();
            return some;
        }
        // "Return up to two lands you control to their owner's hand", "exiles two permanents they control": which ones
        // is the player's choice, where there are more than are wanted or fewer may be taken.
        if (selector is ObjectSelector { Quantifier: Quantifier.Count } counted && ctx.Game is not null
            // ("Return that many creature cards from your graveyard to the battlefield" (Lich-Knights' Conquest), "exile that many cards from your
            // graveyard instead" (Nefarious Lich): the first ones were taken, and nobody asked.)
            && (counted.Count is not (null or Special or Bound) || counted is { Count: Special { Kind: "ThatMany" }, Filter.Zone.Zone: nameof(Zone.Graveyard) })
            && (counted.Filter is null or { Zone: null } || counted.Filter.Zone.Zone?.Contains('/') == true
                // "Exile two cards from your graveyard" (Psychatog): which two is the player's, unless it's "the top two".
                || counted.Filter.Zone.Zone == nameof(Zone.Graveyard) && counted.Filter.Qualifiers?.Any(q => q.Vocabulary == "Position") != true
                // "Reveal an instant card you own from outside the game" (Cunning Wish): which one is the player's.
                || counted.Filter.Zone.Zone == "OutsideTheGame"
                // "Put two cards exiled with this artifact into their owner's graveyard", "return a card you own in exile to your
                // hand": which ones is the player's too, as from a graveyard.
                || counted.Filter.Zone.Zone == nameof(Zone.Exile) && counted.Filter.Qualifiers?.Any(q => q.Vocabulary == "Position") != true
                // "Put two cards from your hand on top" (Brainstorm), "target player reveals three cards from their hand"
                // (Blackmail), "each player exiles two cards from their hand" (Mind Swords): the hand's owner picks.
                || counted.Filter.Zone.Zone == nameof(Zone.Hand) && counted.Filter.Qualifiers?.Any(q => q.Vocabulary == "Position") != true)
            && counted.Filter?.Kinds is not [{ Value: nameof(ObjectKind.Pile) }] && PoolOf(counted, ctx) is null && Quantities.Evaluate(counted.Count, ctx) is { } wanted)
        {
            var all = Objects(counted with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null, Filter = Filters.AlikeToo(counted.Filter) }, ctx);
            if (all.Count > wanted || counted.UpTo && all.Count > 0)
            {
                // "Choose a card at random exiled with this enchantment": no one chooses.
                var some = counted.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true
                    ? all.OrderBy(_ => ctx.Game.Rng.Next()).Take(wanted).ToImmutableList()
                    : Choose(all, wanted, counted.UpTo, counted.Filter?.Zone?.Zone == nameof(Zone.Hand) && all.Select(x => ctx.State.Object(x)?.Owner).Distinct().ToList() is [{ } owner] ? ctx with { Controller = owner } : ctx, counted.Filter);
                if (counted.Binding is { } named)
                    ctx.Binds[named] = some.Select(TargetRef.Of).ToImmutableList();
                return some;
            }
        }
        var objects = Objects(selector, ctx);
        if (selector is not ObjectSelector { Quantifier: Quantifier.Any } any || objects.Count <= 1 || any.Filter?.Kinds is [{ Value: nameof(ObjectKind.Pile) }])
            return objects;
        var atRandom = any.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true;
        // "Return a nonland card of an opponent's choice from your graveyard": that player picks.
        var chooser = any.Filter?.With?.OfType<ChosenBy>().FirstOrDefault() is { } by ? Players(by.Player, ctx).FirstOrDefault(ctx.Controller) : ctx.Controller;
        var picked = atRandom && ctx.Game is not null ? objects.OrderBy(_ => ctx.Game.Rng.Next()).Take(1).ToImmutableList() : Choose(objects, 1, any.UpTo, ctx with { Controller = chooser });
        if (any.Binding is { } binding)
            ctx.Binds[binding] = picked.Select(TargetRef.Of).ToImmutableList();
        return picked;
    }

    /// <summary>
    /// The activated or triggered abilities on the stack a selector names, by stack item id: the targets chosen for it, what a
    /// reference or "the copy" points at, or every ability its filter matches ("counter all abilities").
    /// </summary>
    public static ImmutableList<int> Abilities(Selector selector, EffectContext ctx)
    {
        switch (selector)
        {
            case Reference reference:
                return Referenced(reference, ctx).Where(x => x.IsAbility).Select(x => x.Ability.Value).ToImmutableList();
            // "Counter target activated ability, triggered ability, or noncreature spell": the one target the alternatives share.
            case Union union:
                return (ctx.TargetsBySelector.TryGetValue(union, out var pickedAbilities) ? pickedAbilities.Where(x => x.IsAbility).Select(x => x.Ability.Value) : union.Members.SelectMany(x => Abilities(x, ctx)).Distinct()).ToImmutableList();
            case ObjectSelector { Quantifier: Quantifier.Target } targeted:
                return Chosen(targeted, targeted.Binding, ctx).Where(x => x.IsAbility).Select(x => x.Ability.Value).ToImmutableList();
            case ObjectSelector { Filter: { } filter } when filter.Kinds?.Any(k => k.Vocabulary is "RetargetedObject" or "CopiedSpell") == true:
                return (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsAbility).Select(x => x.Ability.Value).ToImmutableList();
            case ObjectSelector { Filter: { } filter } when filter.Kinds?.Any(Game.IsStackAbility) == true:
                // "Copy all other activated and triggered abilities you control": not the one resolving (Ulalek copied itself).
                return ctx.Game.StackAbilities(filter, ctx).Where(x => !((ObjectSelector)selector).Other || x.Id != ctx.Game.ResolvingItem).Select(x => x.Id).ToImmutableList();
            // "Counter that spell or ability": the ability that set the trigger off.
            case ObjectSelector { Quantifier: Quantifier.Those }:
                return (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsAbility).Select(x => x.Ability.Value).ToImmutableList();
            default:
                return [];
        }
    }

    public static ImmutableList<ObjectId> Objects(Selector selector, EffectContext ctx)
    {
        var state = ctx.State;
        switch (selector)
        {
            case null:
                return [];
            case Self:
                return ctx.Source is { } self && state.Object(self) is not null && self != ctx.BlinkedSource ? [self] : [];
            // "Each permanent with the most votes or tied for most votes".
            case MostVoted voted:
            {
                var tally = (state.Votes ?? []).Where(x => x.Object is not null).GroupBy(x => x.Object.Value).Select(x => (Id: x.Key, Votes: x.Count())).ToList();
                // "Each creature with one or more votes".
                if (voted.AnyVotes)
                    return tally.Select(x => x.Id).ToImmutableList();
                var most = tally.Select(x => x.Votes).DefaultIfEmpty(0).Max();
                return most == 0 ? [] : tally.Where(x => x.Votes == most).Select(x => x.Id).ToImmutableList();
            }
            // The card's name in an ability a token was created with: what made the token (noted on it as it was created).
            case Creator:
                return ctx.Source is { } made && state.Object(made)?.Chosen("CreatedWith") is { } madeBy && int.TryParse(madeBy.Split('@')[0], out var maker) && state.Object(new ObjectId(maker)) is not null ? [new ObjectId(maker)] : [];
            // "At the beginning of your end step, exile up to one target artifact … and up to one target creature …. Then return them" (Don &
            // Leo): objects are asked for, so the ones just acted on, not the player the trigger is about.
            case Reference { Binding: null, Text: "them" } when ctx.Acting is null && ctx.TriggerSubject is { IsPlayer: true } && ctx.Last?.Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } those:
                return those.Select(x => x.Object.Value).ToImmutableList();
            case Reference reference:
                return Referenced(reference, ctx).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            // Fixed as the effect that set it up resolved (Interpreter.Pinned).
            case PinnedObjects pinned:
                return pinned.Ids.Where((id, i) => state.Object(id) is { } still && (pinned.ZoneChanges is null || still.ZoneChangeCount == pinned.ZoneChanges[i])).ToImmutableList();
            case PinnedTargets pinnedTargets:
                return pinnedTargets.Refs.Where(x => x.IsObject && state.Object(x.Object.Value) is not null).Select(x => x.Object.Value).ToImmutableList();
            case Union union when ctx.TargetsBySelector.TryGetValue(union, out var pickedObjects):
                return pickedObjects.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            case Union union:
                return EffectContext.TheyNamed(union).Members.SelectMany(x => Objects(x, ctx)).Distinct().ToImmutableList();
            case ObjectSelector { Quantifier: Quantifier.Target } targeted:
                return Chosen(targeted, targeted.Binding, ctx).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            // "Sacrifice this aura: regenerate enchanted creature": once it has left, what it was last attached to.
            case ObjectSelector { Quantifier: Quantifier.Attached } attached:
            {
                ImmutableList<ObjectId> host = ctx.Source is { } attachment && (state.Object(attachment) is { Zone: Zone.Battlefield } worn ? worn.AttachedTo : state.LastKnownOf(attachment)?.AttachedTo ?? state.Object(attachment)?.AttachedTo) is { } on ? [on] : [];
                // "Put a +1/+1 counter on enchanted creature if it attacked …", "if enchanted creature is red, tap it": named
                // where a condition reads it, so what the branch names as "it" is this one (as any other selector binds).
                if (attached.Binding is { } binding)
                    ctx.Binds[binding] = host.Select(TargetRef.Of).ToImmutableList();
                return host;
            }
            // "One pile": the controller chooses between the piles separated before; "the other" is then the rest.
            case ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Pile) }] } pile:
                // "Only creatures in the pile of their choice can attack this turn" (Fight or Flight): they choose the one, and it is of the rest.
                if (pile.Quantifier == Quantifier.Rest && pile.Filter.With?.OfType<ChosenBy>().FirstOrDefault() is { } chosenBy && ctx.Game is not null)
                {
                    ctx.Game.ChoosePile(ctx, Players(chosenBy.Player, ctx).FirstOrDefault(ctx.Controller));
                    return ctx.Binds.GetValueOrDefault("#rest")?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() ?? [];
                }
                // "Put one onto the battlefield tapped and the other into your hand": with no piles made, one of the cards
                // the step before found, and the others are the rest.
                if (pile.Count is not null && ctx.Game is not null && ctx.Bindings?.ContainsKey("#pile1") != true && (ctx.Affected ?? ctx.Last) is { Count: > 0 } found)
                {
                    var cards = found.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
                    var one = Choose(cards, Quantities.Evaluate(pile.Count, ctx) ?? 1, false, ctx);
                    ctx.Binds["#rest"] = cards.Except(one).Select(TargetRef.Of).ToImmutableList();
                    return one;
                }
                return ctx.Game.ChoosePile(ctx, pile.Filter.With?.OfType<ChosenBy>().FirstOrDefault() is { } by ? Players(by.Player, ctx).FirstOrDefault(ctx.Controller) : ctx.Controller);
            case ObjectSelector pooled when PoolOf(pooled, ctx) is { } pool:
            {
                // A sacrificed token is gone; it's judged as it last was.
                // "The number of artifacts they controlled that were put into a graveyard this way": whose each was as it left, though it is in its owner's
                // graveyard now (Builder's Bane at a stolen one).
                var asItLeft = pooled.Filter.Controller is not null
                    && pooled.Filter.Qualifiers?.Any(q => q is { Vocabulary: "AffectedThisWay", Quality: "DestroyedThisWay" or "PutIntoAGraveyardThisWay" or "SacrificedThisWay" or "ReturnedThisWay", Negated: false }) == true;
                GameObject Known(ObjectId id) => asItLeft && state.Object(id) is not { Zone: Zone.Battlefield } && state.LastKnownOf(id) is { } left ? left : state.Object(id) ?? state.LastKnownOf(id);
                // (A counted pick of them is offered those alike too; Choose keeps them apart.)
                var matching = Filters.DistinctBy(pool.Where(id => Known(id) is { } obj && PoolMatches(pooled.Filter, obj, ctx)),
                    pooled.Quantifier is Quantifier.Count or Quantifier.Any && ctx.Game is not null ? Filters.AlikeToo(pooled.Filter) : pooled.Filter, state, Known).ToImmutableList();
                var wanted = pooled.Quantifier switch
                {
                    Quantifier.Count => Quantities.Evaluate(pooled.Count, ctx),
                    Quantifier.Any => 1,
                    _ => null,
                };
                if (wanted is { } count && (count < matching.Count || pooled.UpTo))
                {
                    var atRandom = pooled.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true;
                    var picked = atRandom ? matching.OrderBy(_ => ctx.Game.Rng.Next()).Take(count).ToImmutableList() : Choose(matching, count, pooled.UpTo, ctx, pooled.Filter);
                    matching = picked;
                }
                // "Put any number of nonland permanent cards with total mana value 4 or less from among them onto the battlefield" (Ao, the Dawn Sky).
                matching = Filters.WithinTotal(state, pooled.Filter, matching.Select(TargetRef.Of), q => Quantities.Evaluate(q, ctx)).Select(x => x.Object.Value).ToImmutableList();
                // "Put all creature cards revealed this way into your hand and the rest into your graveyard": what wasn't taken from the pool.
                ctx.Binds["#rest"] = pool.Except(matching).Select(TargetRef.Of).ToImmutableList();
                if (pooled.Binding is { } poolBinding)
                    ctx.Binds[poolBinding] = matching.Select(TargetRef.Of).ToImmutableList();
                return matching;
            }
            case ObjectSelector { Quantifier: Quantifier.Those } those:
            {
                // "Where x is the power of the card you exiled" (Flesh // Blood), read as "any" of those: whatever it is and wherever it has gone.
                if (those.Filter is { Kinds: [{ Value: nameof(ObjectKind.Any) }], Qualifiers: null, With: null, Zone: null, Controller: null })
                    those = those with { Filter = null };
                // "Return the chosen cards": what a "choose …" picked, whatever was acted on since (even none).
                var theChosen = those.Filter?.Qualifiers?.Any(x => x is { Quality: "Chosen", Vocabulary: "Provenance" }) == true && ctx.Chosen is not null ? ctx.Chosen : null;
                // "Exile a face-down permanent you control face up: you may play that card this turn" (Primordial Mist): nothing done yet, what the cost took.
                var ofCost = those.Filter is null or { Kinds: null, Qualifiers: null, With: null, Zone: null } && ctx.TriggerSubject is null ? ctx.Bindings?.GetValueOrDefault("#cost")?.Where(x => x.Object != ctx.Source) : null;
                var pool = (theChosen ?? ctx.Affected ?? ctx.Last ?? ofCost ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
                // "Counter that spell or ability": where a spell set the trigger off, that spell (an ability is found by Abilities).
                var spellOrAbility = those.Filter?.Kinds?.Any(k => k.Value == "SpellOrAbility") == true;
                // "Put it onto the battlefield, then shuffle. It gains haste" (Nahiri, the Harbinger): the card acted on is still
                // "it" once it's a permanent, so "card" doesn't rule it out (it gave Emrakul no haste and never returned it).
                var thoseFilter = those.Filter is { Kinds: { Count: > 0 } kinds } && kinds.Any(k => k is { Vocabulary: nameof(ObjectKind), Value: nameof(ObjectKind.Card) })
                    ? those.Filter with { Kinds = kinds.Where(k => k is not { Vocabulary: nameof(ObjectKind), Value: nameof(ObjectKind.Card) }).ToList() is { Count: > 0 } left ? left : null }
                    : those.Filter;
                var matched = pool.Where(id => state.Object(id) is { } obj && (spellOrAbility ? obj.Zone == Zone.Stack : Filters.Matches(state, ((obj.Zone == Zone.Battlefield ? thoseFilter : those.Filter) ?? new ObjectFilter()) with { Zone = null }, obj, ctx.Controller, ctx.Source, ctx: ctx)) || those.Filter?.Kinds is null).ToImmutableList();
                // "Whenever a creature an opponent controls dies, they may pay 3 life. If they don't, return that card" (Meathook Massacre II):
                // all that was acted on is the player who declined, so "that card" is what set the trigger off.
                if (pool.Count == 0 && theChosen is null && ctx.Affected is null && ctx.Last is { Count: > 0 } declined && declined.All(x => x.IsPlayer)
                    && those.Filter is null or { Kinds: null, Qualifiers: null, With: null, Zone: null } && ctx.TriggerSubject is { IsObject: true } setOff && state.Object(setOff.Object.Value) is not null)
                    return [setOff.Object.Value];
                // "You may reveal the top card of your library. If you do, counter that spell if …": with something else acted on since, the spell that set the trigger off.
                if (matched.Count == 0 && those.Filter?.Kinds?.Any(k => k.Value == nameof(ObjectKind.Spell)) == true && ctx.TriggerSubject is { IsObject: true } cast && (ctx.Pricing || state.Object(cast.Object.Value) is { Zone: Zone.Stack }))
                    matched = [cast.Object.Value];
                // "Counter target spell unless its controller pays {1}. If you control a creature with flying, counter that spell
                // unless its controller pays {4} instead" (Lofty Denial): the first sentence replaced, nothing was acted on, so
                // "that spell" is the spell it targeted (it resolved, uncountered, after "didn't pay {4}").
                if (matched.Count == 0 && those.Filter?.Kinds?.Any(k => k.Value == nameof(ObjectKind.Spell)) == true)
                    matched = ctx.Binds.Values.SelectMany(x => x).Where(x => x.IsObject).Select(x => x.Object.Value).Distinct()
                        .Where(id => state.Object(id) is { Zone: Zone.Stack } obj && Filters.Matches(state, those.Filter with { Zone = null }, obj, ctx.Controller, ctx.Source, ctx: ctx)).ToImmutableList();
                // "When this leaves the battlefield, return the exiled card": nothing earlier in the ability was exiled, so it's what this exiled before.
                if (matched.Count == 0 && those.Filter?.With?.Any(x => x is Related { Relation: Relation.ExiledWith }) == true)
                    matched = state.All.Where(obj => Filters.Matches(state, those.Filter with { Zone = null }, obj, ctx.Controller, ctx.Source, ctx: ctx)).Select(x => x.Id).ToImmutableList();
                return matched;
            }
            // "Then put all cards revealed this way that weren't put onto the battlefield on the bottom of your library", "then
            // that player puts the exiled cards that weren't cast this way on the bottom …" after revealing or exiling until a
            // card: every card turned up that's still where that left it, the card it stopped at too when it wasn't taken.
            case ObjectSelector { Quantifier: Quantifier.Rest, Filter: { } notTakenFilter } when NotTaken(notTakenFilter, ctx) is { } notTaken:
                return notTaken;
            // "An opponent chooses one of the exiled cards. You … return the other" (Coin of Fate): of what the cost took, only the
            // cards it exiled, not the artifact it sacrificed.
            case ObjectSelector { Quantifier: Quantifier.Rest, Filter.Zone.Zone: nameof(Zone.Exile) }:
                return Leftovers(ctx).Where(id => state.Object(id) is { Zone: Zone.Exile }).ToImmutableList();
            case ObjectSelector { Quantifier: Quantifier.Rest }:
                return Leftovers(ctx);
            // "Attach an equipment that was attached to {this} to that creature" once this was sacrificed, "all equipment that
            // were attached to it" once it died: what was attached to it as it left the battlefield (GameState.AttachedAsItLeft),
            // those still on the battlefield, as they are now.
            case ObjectSelector { Filter: { With: { } attachedWith } wasOn } wasAttached
                when attachedWith.OfType<Related>().FirstOrDefault(r => r is { Relation: Relation.AttachedTo, To: Self or Reference or ObjectSelector }) is { } onIt
                    && Objects(onIt.To, ctx) is { Count: > 0 } hosts && hosts.All(id => state.Object(id) is not { Zone: Zone.Battlefield } && state.LastKnownOf(id) is not null):
            {
                // "Aura cards that were attached to it from your graveyard": those there by now.
                var lying = wasOn.Zone is { Zone: "Graveyard" };
                var rest = wasOn with { With = attachedWith.Where(x => !ReferenceEquals(x, onIt)).ToList(), Zone = lying ? wasOn.Zone : null };
                var worn = hosts.SelectMany(state.AttachedAsItLeft).Select(x => state.Object(x.Id)).Where(x => x is not null && x.Zone == (lying ? Zone.Graveyard : Zone.Battlefield)
                    && Filters.Matches(state, rest, x, ctx.Controller, ctx.Source, wasAttached.Other ? ctx.Source : null, ctx: ctx)).Select(x => x.Id).Distinct().ToImmutableList();
                if (wasAttached.Binding is { } wornBinding)
                    ctx.Binds[wornBinding] = worn.Select(TargetRef.Of).ToImmutableList();
                return worn;
            }
            case ObjectSelector selector2:
            {
                var positioned = selector2.Filter?.Qualifiers?.FirstOrDefault(q => q.Vocabulary == "Position");
                var position = positioned?.Quality;
                var matches = Filters.DistinctBy(Candidates(selector2.Filter, ctx).Where(obj => Filters.Matches(state, selector2.Filter, obj, ctx.Controller, ctx.Source, selector2.Other ? ctx.Source : null, ctx: ctx)), selector2.Filter, state, x => x).Select(x => x.Id).ToImmutableList();
                if (position is "Top" or "Bottom" && selector2.Filter?.Zone?.Zone is nameof(Zone.Library) or nameof(Zone.Graveyard))
                {
                    var owners = selector2.Filter.Zone.Owner is null ? [ctx.Controller] : Players(selector2.Filter.Zone.Owner, ctx);
                    var isGraveyard = selector2.Filter.Zone.Zone == nameof(Zone.Graveyard);
                    var wanted = selector2.Quantifier == Quantifier.Count ? Quantities.Evaluate(selector2.Count, ctx) ?? 1 : 1;
                    // "If the card a player revealed has the name they chose" (Conundrum Sphinx): the top card itself, if it has, and not the first
                    // one further down that does.
                    var itself = selector2.Filter.With?.Any(x => x is OfChosen) == true;
                    // "The top card of each player's library": each owner's own.
                    var ordered = owners.SelectMany(p =>
                    {
                        var lying = isGraveyard
                            ? (position == "Top" ? state.Player(p).Graveyard.Reverse() : state.Player(p).Graveyard)
                            : (position == "Top" ? state.Player(p).Library : state.Player(p).Library.Reverse());
                        return itself ? lying.Take(wanted).Where(matches.Contains) : lying.Where(matches.Contains).Take(wanted);
                    }).ToImmutableList();
                    // "Exile all but the bottom card of target player's library": every card but that one, each owner's own.
                    var top = positioned.Negated
                        ? owners.SelectMany(p => (isGraveyard ? (position == "Top" ? state.Player(p).Graveyard.Reverse() : state.Player(p).Graveyard)
                            : (position == "Top" ? state.Player(p).Library : state.Player(p).Library.Reverse())).Where(matches.Contains).Skip(wanted)).ToImmutableList()
                        : ordered;
                    // "Reveal the top card of your library. Put that card into your hand": the card is what a later step names.
                    if (selector2.Binding is { } topBinding)
                        ctx.Binds[topBinding] = top.Select(TargetRef.Of).ToImmutableList();
                    return top;
                }
                // "Put a +1/+1 counter on target creature you control. … also put a +1/+1 counter on each other creature you
                // control", "create a 2/2 token, then put a counter on each other wizard you control": a spell isn't
                // among the permanents it names, so the others are other than what it targeted or last acted on.
                if (selector2 is { Other: true, Quantifier: Quantifier.All or Quantifier.Each } && ctx.Source is { } speaking && state.Object(speaking) is { Zone: Zone.Stack } && matches.Count > 0)
                {
                    // (Not than themselves, where they have been asked for before: "other creatures they control can't block this turn", Eunuchs' Intrigues.)
                    var spoken = (ctx.Bindings?.Where(x => x.Key != selector2.Binding).SelectMany(x => x.Value) ?? []).Concat(ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToHashSet();
                    if (spoken.Count > 0)
                        matches = matches.Where(x => !spoken.Contains(x)).ToImmutableList();
                }
                // "Create a token that's a copy of it …. Then exile all other Nightmare tokens you control" (Abyssal Harvester): other than
                // the tokens just made, not than the permanent whose ability it is (which, a Nightmare token itself, is one of the others).
                else if (selector2 is { Other: true, Quantifier: Quantifier.All or Quantifier.Each } && selector2.Filter?.Kinds?.Any(k => k.Vocabulary == "TokenWord") == true
                    && ctx.Last is { Count: > 0 } justMade && justMade.All(x => x.IsObject && x.Object != ctx.Source && state.Object(x.Object.Value) is { IsToken: true, Zone: Zone.Battlefield }))
                    matches = Candidates(selector2.Filter, ctx).Where(obj => !justMade.Contains(TargetRef.Of(obj.Id)) && Filters.Matches(state, selector2.Filter, obj, ctx.Controller, ctx.Source, ctx: ctx)).Select(x => x.Id).ToImmutableList();
                // "Choose up to three Doctors. You may exile all other creatures" (The Day of the Doctor), said by a permanent that is none of
                // those itself: other than the chosen ones.
                else if (selector2 is { Other: true, Quantifier: Quantifier.All or Quantifier.Each } && ctx.Chosen is { Count: > 0 } chosenOnes && ctx.Source is { } telling
                    && state.Object(telling) is { Zone: Zone.Battlefield } teller && !Filters.Matches(state, selector2.Filter, teller, ctx.Controller, telling, null, ctx: ctx))
                    matches = matches.Where(x => !chosenOnes.Contains(TargetRef.Of(x))).ToImmutableList();
                // "Exile up to one other target creature until this vehicle leaves the battlefield. If a creature is put into exile this
                // way, return each other card exiled with this vehicle" (Mysterious Limousine): other than those just exiled.
                else if (selector2 is { Other: true, Quantifier: Quantifier.All or Quantifier.Each } && selector2.Filter?.With?.Any(x => x is Related { Relation: Relation.ExiledWith, To: Self }) == true
                    && ctx.Binds.TryGetValue(Interpreter.ThisWayKey("ExiledThisWay"), out var justExiled))
                    matches = matches.Where(x => !justExiled.Contains(TargetRef.Of(x))).ToImmutableList();
                // "1 damage to each other creature with the same controller" (Fear, Fire, Foes!): as the target's. (Of targets it's judged as they're chosen.)
                if (selector2.Quantifier is Quantifier.All or Quantifier.Each && selector2.Filter?.With?.OfType<SharedController>().Any(x => x.Which == "WithEarlier") == true
                    && ctx.TargetsBySelector?.Values.SelectMany(x => x).Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)?.Controller).ToHashSet() is { Count: > 0 } theirs)
                    matches = matches.Where(x => theirs.Contains(state.Object(x).Controller)).ToImmutableList();
                // "Target player reveals a card at random from their hand", "reveals two cards at random": that many of them,
                // taken at random rather than the first ones.
                if (selector2.Quantifier == Quantifier.Count && ctx.Game is not null && selector2.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true)
                    matches = matches.OrderBy(_ => ctx.Game.Rng.Next()).ToImmutableList();
                var result = selector2.Quantifier == Quantifier.Count && Quantities.Evaluate(selector2.Count, ctx) is { } count && selector2.Count is not Bound ? matches.Take(count).ToImmutableList() : matches;
                // More found than taken, and not at random: the first ones were taken without the player choosing (the choice audit counts these).
                if (SilentPick is { } note && result.Count < matches.Count && selector2.Quantifier == Quantifier.Count && selector2.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) != true)
                    note(selector2, matches.Count, result.Count);
                if (selector2.Binding is { } binding)
                    ctx.Binds[binding] = result.Select(TargetRef.Of).ToImmutableList();
                return result;
            }
            default:
                return [];
        }
    }

    /// <summary>What "the rest" means: what the last choice left, from the context or from a choice the resolver made.</summary>
    /// <summary>The prompt for choosing what a cost takes (a creature returned, a card exiled) as it's paid.</summary>
    public const string CostPrompt = "Choose to pay the cost";

    static ImmutableList<ObjectId> Leftovers(EffectContext ctx) =>
        (ctx.Rest ?? (ctx.Bindings?.TryGetValue("#rest", out var rest) == true ? rest : null)
            // "You may reveal … from among them …. Put the rest on the bottom" with the reveal declined: the cards looked at, still in the library.
            ?? (ctx.Bindings?.TryGetValue("#looked", out var looked) == true ? looked.Where(x => x.IsObject && ctx.State.Object(x.Object.Value)?.Zone == Zone.Library).ToImmutableList() : null)
            ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).Where(id => !TakenBefore(id, ctx)).ToImmutableList();

    /// <summary>
    /// Whether a card looked at or revealed from a library has left it since: "you may put one of them into your hand. Then put any number
    /// of land cards from among them onto the battlefield and the rest into your graveyard" (Choco) takes twice, and what the last choice
    /// left can still hold the card the first one took. (Cards exiled from among them can be what "the other" is said of, Dubious Challenge.)
    /// </summary>
    static bool TakenBefore(ObjectId id, EffectContext ctx) =>
        ctx.Bindings?.TryGetValue("#looked", out var looked) == true && looked.Contains(TargetRef.Of(id)) && ctx.State.Object(id) is { Zone: Zone.Hand or Zone.Battlefield };

    /// <summary>
    /// "Then put all cards revealed this way that weren't put onto the battlefield on the bottom of your library", "then that
    /// player puts the exiled cards that weren't cast this way on the bottom …" after revealing or exiling until a card: every
    /// card turned up that's still where that left it, the card it stopped at too when it wasn't taken. Null when no reveal
    /// until a card came before (then it's the rest as any other step left it).
    /// </summary>
    static ImmutableList<ObjectId> NotTaken(ObjectFilter filter, EffectContext ctx) =>
        filter.Qualifiers?.Any(q => q is { Vocabulary: "LeftoverCards", Quality: "NotTaken" }) == true
            && ctx.Bindings?.GetValueOrDefault(Interpreter.RevealedThisWay) is { Count: > 0 } turnedUp
            ? turnedUp.Where(x => x.IsObject).Select(x => x.Object.Value).Distinct()
                .Where(id => ctx.State.Object(id) is { Zone: Zone.Library or Zone.Exile }).ToImmutableList()
            : null;

    /// <summary>
    /// "The discarded card" where another step came between, or it was discarded as part of what was paid ("you may pay {1}{r} and
    /// discard a card. If you do, …", Wolf of Devil's Breach): what the last step of that verb took. Where nothing in the ability
    /// discards, the card its trigger is about ("whenever you discard a card, you may sacrifice this creature. If you do, return the
    /// discarded card …", Pitchstone Wall). Null when neither says.
    /// </summary>
    static ImmutableList<TargetRef> DoneBefore(ObjectFilter filter, EffectContext ctx) =>
        filter.Qualifiers.Where(q => q is { Vocabulary: "ThisWayAction", Negated: false }).Select(q => q.Quality).ToList() is not [var verb] ? null
        : ctx.Bindings?.GetValueOrDefault(Interpreter.ThisWayKey(verb + "ThisWay")) is { } done ? done
        : verb == "Discarded" && ctx.Bindings?.GetValueOrDefault(EffectContext.EventObjects) is { Count: > 0 } about ? about
        : null;

    /// <summary>
    /// The objects a selector chooses among, when it names a pool rather than the game: "one of them" (among what a
    /// reference means), "the rest", "cards revealed this way" (what the last step affected). Null for none of those.
    /// </summary>
    static ImmutableList<ObjectId> PoolOf(ObjectSelector selector, EffectContext ctx)
    {
        var filter = selector.Filter;
        if (filter is null)
            return null;
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "LeftoverCards" && q.Quality == "AllRevealed") == true
            && ctx.Bindings?.TryGetValue("#revealed", out var revealed) == true && revealed.Count > 0)
            return revealed.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "LeftoverCards") == true)
            return NotTaken(filter, ctx) ?? Leftovers(ctx);
        // "The sacrificed creature", "the discarded card": what the costs took, else what the step before affected.
        // ("The revealed cards" are never what a spell took as its cost where the spell reveals some itself: Thunderous Debut, bargained.)
        if (filter.Qualifiers?.Any(q => q is { Vocabulary: "ThisWayAction", Quality: "Revealed", Negated: false }) == true && ctx.Bindings?.GetValueOrDefault("#revealed") is { } revealedNow)
            return revealedNow.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "ThisWayAction") == true)
            return ((ctx.Bindings?.TryGetValue("#cost", out var paid) == true && paid.Count > 0 ? paid : null) ?? DoneBefore(filter, ctx) ?? ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        // "Copy target spell, then return it to its owner's hand. You may choose new targets for the copy" (Narset's Reversal): the copies
        // the last copying made, whatever was done since.
        if (filter.Kinds?.Any(k => k.Vocabulary == "RetargetedObject") == true && ctx.Bindings?.GetValueOrDefault(Interpreter.CopiesMade) is { } copiesMade)
            return copiesMade.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        // "You may choose new targets for target instant or sorcery spell. Then copy that spell" (Wild Ricochet): the one targeted, its targets changed or not.
        if (filter.Kinds is [{ Vocabulary: "CopiedSpell", Value: "ThatSpell" }] && ctx.Last is not { Count: > 0 } && ctx.Affected is not { Count: > 0 } && ctx.TriggerSubject is null)
            return ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Select(x => x.Object.Value).Distinct().Where(id => ctx.State.Object(id) is { Zone: Zone.Stack }).ToImmutableList();
        // "Whenever a player casts a spell that targets Speedball, he gets +2/+2 until end of turn. You may choose new targets for that spell":
        // the spell that set the trigger off, and not what was done something to since.
        if (filter.Kinds is [{ Value: "ThatSpell" }] && ctx.TriggerSubject is { IsObject: true } thatSpell && ctx.State.Object(thatSpell.Object.Value) is { Zone: Zone.Stack }
            && ctx.Last?.Any(x => x.IsObject && ctx.State.Object(x.Object.Value) is { Zone: Zone.Stack }) != true)
            return [thatSpell.Object.Value];
        // "The copy", "the copies": what the step before made.
        if (filter.Kinds?.Any(k => k.Vocabulary is "RetargetedObject" or "CopiedSpell") == true)
            return (ctx.Last ?? ctx.Affected ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        // "Each creature dealt damage this way": what the damage step before hit.
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "DamageHistory" && q.Quality == "DealtDamageThisWay") == true)
            // (Dealt it: not where all of it was prevented, or X was 0.)
            return (ctx.Last ?? []).Where(x => x.IsObject && ctx.Game?.DamagedWhileResolving(x) != false).Select(x => x.Object.Value).ToImmutableList();
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "AffectedThisWay" && !q.Negated) == true)
        {
            // "Sacrifice this artifact and any number of creatures: … the total power of the creatures sacrificed this way":
            // what the ability's cost sacrificed, where it did (as "the sacrificed creature" reads it).
            // "Exile one or more other artifacts you control with total mana value x: …": what the cost exiled, before the effect has done anything.
            // "As an additional cost to cast this spell, tap any number of untapped creatures you control. … equal to three times the
            // number of creatures tapped this way": likewise any other verb the cost did, before the effect has done anything.
            var paid = (filter.Qualifiers.Any(q => q.Quality == "SacrificedThisWay") || ctx.Affected is null && ctx.Last is null && !filter.Qualifiers.Any(q => q.Quality == "ShuffledIntoLibraryThisWay"))
                && ctx.Bindings?.TryGetValue("#cost", out var cost) == true && cost.Count > 0 ? cost : null;
            // What the last step of the verb did, where a step of another verb came between ("exiles …, then sacrifices …, then
            // puts all cards they exiled this way onto the battlefield").
            var named = paid is null && filter.Qualifiers.Where(q => q is { Vocabulary: "AffectedThisWay", Negated: false }).Select(q => q.Quality).ToList() is [var only]
                && ctx.Binds.TryGetValue(Interpreter.ThisWayKey(only), out var kept) ? kept : null;
            var affected = (paid ?? named ?? ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value);
            // "Each player exiles all creature cards from their graveyard, then sacrifices all creatures they control, then puts
            // all cards they exiled this way onto the battlefield": the exiling wasn't the step just before. When nothing the step
            // before affected is in exile, what this resolution exiled.
            if (paid is null && filter.Qualifiers.Any(q => q.Quality == "ExiledThisWay") && !affected.Any(id => ctx.State.Object(id)?.Zone == Zone.Exile)
                && ctx.Game?.ExiledWhileResolving() is { Count: > 0 } exiledEarlier)
                affected = exiledEarlier.Where(id => ctx.State.Object(id)?.Zone == Zone.Exile);
            // "For each spell countered this way" (Swift Silence): not one that can't be countered, and so is still there.
            if (filter.Qualifiers.Any(q => q.Quality == "CounteredThisWay"))
                affected = affected.Where(id => ctx.State.Object(id)?.Zone != Zone.Stack);
            // "For each creature dealt damage this way" (Shellshock): not where X was 0, or all of it was prevented.
            if (filter.Qualifiers.Any(q => q.Quality == "DealtDamageThisWay"))
                affected = affected.Where(id => ctx.Game?.DamagedWhileResolving(TargetRef.Of(id)) != false);
            // "Put one of them into your hand. You gain life equal to that card's mana value. Put all other cards revealed this way into your
            // graveyard" (Reviving Vapors): none that has been put somewhere since, whatever step came between.
            if (named is not null && filter.Qualifiers.Any(q => q is { Vocabulary: "Distinction", Quality: nameof(Distinction.Other) }) && filter.Qualifiers.Any(q => q is { Quality: "RevealedThisWay", Negated: false }))
                affected = affected.Where(id => ctx.Game?.MovedWhileResolving(id) != true).ToList();
            // "All other cards revealed this way": the revealed cards except what the step before took from among them.
            if (filter.Qualifiers.Any(q => q is { Vocabulary: "Distinction", Quality: nameof(Distinction.Other) }) && ctx.Affected is not null && ctx.Last is not null && !ReferenceEquals(ctx.Affected, ctx.Last))
                affected = affected.Except(ctx.Last.Where(x => x.IsObject).Select(x => x.Object.Value));
            // "Return that card to the battlefield. If you do, return the other cards exiled this way": the ones still in exile.
            else if (named is not null && filter.Qualifiers.Any(q => q is { Vocabulary: "Distinction", Quality: nameof(Distinction.Other) }) && filter.Qualifiers.Any(q => q.Quality == "ExiledThisWay"))
                affected = affected.Where(id => ctx.State.Object(id)?.Zone == Zone.Exile).ToList();
            // "For each card exiled from their hand this way" (Unmoored Ego, Lost Legacy): of those affected, the ones that came
            // from the zone named, where they've since left it.
            if (filter.Zone is { Zone: { } fromName } && Enum.TryParse<Zone>(fromName, out var fromZone))
            {
                var moves = ctx.State.ThisTurnEventList.OfType<ZoneMoved>().ToList();
                affected = affected.Where(id => ctx.State.Object(id) is not { } now || now.Zone == fromZone
                    || moves.LastOrDefault(m => m.Object == id && m.To == now.Zone) is not { } moved || moved.From == fromZone).ToList();
            }
            return affected.ToImmutableList();
        }
        // "Return all nonland permanents not chosen this way": all objects in zone except those in ctx.Affected/Last. ("All creature cards
        // from their graveyard that weren't put there this way": the zone the selector names, the battlefield where it names none.)
        if (filter.Qualifiers?.Any(q => q.Vocabulary == "AffectedThisWay" && q.Negated) == true)
        {
            var excluded = (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToHashSet();
            var notThisWay = filter.Zone is { Zone: { } named } && Enum.TryParse<Zone>(named, out var zoned) && zoned != Zone.Battlefield
                ? ctx.State.All.Where(o => o.Zone == zoned)
                : ctx.State.Battlefield;
            return notThisWay.Where(o => !excluded.Contains(o.Id)).Select(o => o.Id).ToImmutableList();
        }
        // "Creatures that died this way", "forests put onto the battlefield this way": among what the step before affected.
        // ("Died": one that was exiled instead (Rest in Peace), or that regenerated, didn't.)
        if (filter.With?.OfType<Satisfying>().Select(p => p.Condition).OfType<Happened>().FirstOrDefault(x => x is { Span: "ThisWay", Event: ObjectEvent { Subject: null } } && History.Supported(x)) is { Event: ObjectEvent { Events: var events } })
            return (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value)
                .Where(id => events is not ["Died"] || ctx.State.ThisTurnEventList.OfType<ZoneMoved>().LastOrDefault(x => x.Object == id && x.From == Zone.Battlefield) is { To: Zone.Graveyard }).ToImmutableList();
        if (filter.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among) is { } among)
        {
            // "Put one of them into your hand, put one of them on the bottom of your library, and exile one of them"
            // (Expressive Iteration): after the first, "them" is what's left of them, not the one just taken.
            // (With two cards in the library there's none for the third: Moment of Truth.)
            if (among.To is Reference { Text: "them" or "those cards" } && ctx.AmongLeft is { } left)
                return left.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            var named = Objects(among.To, ctx);
            // "Whenever Six attacks, mill three cards. You may put a land card from among them into your hand": what the step before acted on,
            // be it none (Sinuous Benthisaur without a Cave), and never the one creature the trigger is about.
            if (among.To is Reference { Binding: null } && ctx.TriggerSubject is { IsObject: true } about && named is [var itself] && itself == about.Object && ctx.Affected is { } actedOn && !actedOn.Contains(about))
                return actedOn.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            // "The creatures in their chosen pile", an empty one: none, not everything that was separated.
            if (among.To is ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Pile) }] })
                return named;
            if (LookedAtBefore(among.To, named, ctx) is { } looked)
                return looked.Select(x => x.Object.Value).ToImmutableList();
            // "Each of those cards that are still exiled": among them, only those still where the filter says.
            if (named.Count > 0 && filter.Zone is { Zone: { } where } && Enum.TryParse<Zone>(where, out var zone))
                return named.Where(id => ctx.State.Object(id)?.Zone == zone).ToImmutableList();
            return named.Count > 0 ? named : (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        }
        // "You may cast a spell from among them": what the step before looked at, revealed or exiled; "from among cards exiled with this".
        // (Not among them, "creatures you control" other than those just taken, is a filter on the usual objects.)
        if (filter.Qualifiers?.FirstOrDefault(q => q.Vocabulary == "FromAmongCards") is { Negated: false } fromAmong)
        {
            var state = ctx.State;
            return fromAmong.Quality is "AmongExiledWithThis" or "AmongOtherExiledWithThis" or "AmongExiledWithThisByThem"
                ? ExileLinks.Of(state, ctx.Source, ctx).Where(x => state.Object(x.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == x.CardZoneChanges
                    && (fromAmong.Quality != "AmongExiledWithThisByThem" || x.By == ctx.Acting)
                    && (fromAmong.Quality != "AmongOtherExiledWithThis" || ctx.TriggerSubject?.Object != x.Card)).Select(x => x.Card).ToImmutableList()
                : (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        }
        return null;
    }

    /// <summary>
    /// "Look at the top seven cards of your library. Then you may sacrifice a creature. If you do, you may put a creature card … from among
    /// those cards onto the battlefield" (Birthing Ritual): those looked at, not the creature that has gone since; null where it is no such case.
    /// </summary>
    internal static ImmutableList<TargetRef> LookedAtBefore(Selector amongWhat, ImmutableList<ObjectId> named, EffectContext ctx) =>
        amongWhat is ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null, Qualifiers: null, With: null } } && ctx.Bindings?.GetValueOrDefault("#looked") is { Count: > 0 } looked
            && named.Count > 0 && named.All(id => !looked.Contains(TargetRef.Of(id)) && ctx.State.LastKnownOf(id) is not null && ctx.Game?.MovedWhileResolving(id) == true)
            ? looked.Where(x => x.IsObject).ToImmutableList() : null;

    /// <summary>Whether a pooled object fits the rest of its selector's filter, wherever it is (a card looked at in the library is still "a creature card").</summary>
    public static bool PoolMatches(ObjectFilter filter, GameObject obj, EffectContext ctx)
    {
        // "Cards who discarded this way" ("for each opponent who didn't discard two nonland cards this way"): the pool is
        // where they went, but whose they are still counts.
        if (filter.Zone?.Owner is { } owner && !Players(owner, ctx).Contains(obj.Owner))
            return false;
        // "Return that card to the battlefield. If you do, return the other cards exiled this way" (Flickerform, exiled with it):
        // other than the card just named (which PoolOf leaves out), and not other than the source.
        var otherThanNamed = filter.Kinds?.Any(k => k.Value == nameof(ObjectKind.Card)) == true
            && filter.Qualifiers?.Any(q => q is { Vocabulary: "AffectedThisWay", Quality: "ExiledThisWay" or "RevealedThisWay", Negated: false }) == true;
        var rest = filter with
        {
            Zone = null,
            Kinds = filter.Kinds?.Any(k => k.Vocabulary is "RetargetedObject" or "CopiedSpell") == true ? null : filter.Kinds,
            Qualifiers = filter.Qualifiers?.Where(q => q.Vocabulary is not ("LeftoverCards" or "AffectedThisWay" or "DamageHistory" or "ThisWayAction" or "Position" or "FromAmongCards")
                && !(otherThanNamed && q is { Vocabulary: "Distinction", Quality: nameof(Distinction.Other) })).ToList(),
            // "Cards discarded this way": the pool is what that step affected, so the "this way" predicate is already met.
            With = filter.With?.Where(p => p is not (Related { Relation: Relation.Among } or Satisfying { Condition: Happened { Span: "ThisWay", Event: ObjectEvent { Subject: null } } })).ToList(),
        };
        // "Cast a spell from among them": a card in the pool that isn't on the stack yet is "a spell" when it could be cast, so not a land.
        if (obj.Zone != Zone.Stack && rest.Kinds?.Any(x => x.Value == nameof(ObjectKind.Spell)) == true)
        {
            if (obj.Card.IsLand)
                return false;
            rest = rest with { Kinds = rest.Kinds.Select(x => x.Value == nameof(ObjectKind.Spell) ? x with { Value = nameof(ObjectKind.Card) } : x).ToList() };
        }
        var namesCards = rest.Kinds?.Any(x => x.Value is nameof(ObjectKind.Card) or nameof(ObjectKind.Spell)) == true;
        // (Judged as the card is where it is: the battlefield's statics don't reach it.)
        return Characteristics.AsWhereItIs(() => Filters.Matches(ctx.State, rest, namesCards || obj.Zone == Zone.Battlefield ? obj : obj with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
    }

    /// <summary>
    /// <paramref name="count"/> of <paramref name="candidates"/>, chosen by the effect's controller (the first ones when there's no game to ask),
    /// kept to what <paramref name="among"/> says of them together: different names, "with total mana value 4 or less" (Lively Dirge).
    /// </summary>
    internal static ImmutableList<ObjectId> Choose(ImmutableList<ObjectId> candidates, int count, bool upTo, EffectContext ctx, ObjectFilter among = null)
    {
        var unlike = among?.With?.Any(x => x is Distinct) == true ? among : null;
        ImmutableList<ObjectId> Apart(IEnumerable<ObjectId> some) => unlike is null ? some.ToImmutableList() : Filters.DistinctBy(some, unlike, ctx.State, id => ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)).ToImmutableList();
        count = Math.Min(count, Apart(candidates).Count);
        if (ctx.Game is null || count == 0)
            return Apart(candidates).Take(count).ToImmutableList();
        var options = candidates.Select(TargetRef.Of).ToImmutableList();
        // (As a cost, "return an elf you control to its owner's hand" (Wirewood Symbiote): said so, a loss to whoever pays.)
        var picked = ctx.Game.Decide(new ChooseTargets(ctx.Controller, ctx.Game.PayingCosts ? CostPrompt : ctx.Game.ChoosingFor is { } purpose ? (upTo ? $"Choose up to {count} {purpose}" : $"Choose {count} {purpose}") : "Choose", options, upTo ? 0 : count, count) { Unlike = unlike }).Targets?.Where(options.Contains).Distinct().Take(count).Select(x => x.Object.Value).ToList() ?? [];
        if (!upTo && picked.Count < count)
            picked = Apart(picked.Concat(candidates.Except(picked))).Take(count).ToList();
        return Filters.WithinTotal(ctx.State, among, picked.Select(TargetRef.Of), q => Quantities.Evaluate(q, ctx)).Select(x => x.Object.Value).ToImmutableList();
    }

    /// <summary>
    /// A diagnostic (the choice audit): called when a counted selection took the first of more objects than it wanted
    /// without anyone choosing, with how many matched and how many were taken. Null in play.
    /// </summary>
    [ThreadStatic]
    public static Action<ObjectSelector, int, int> SilentPick;

    /// <summary>The objects a filter could mean: those in its zone, or on the battlefield when it names none, or cards and spells where it names those.</summary>
    public static IEnumerable<GameObject> Candidates(ObjectFilter filter, EffectContext ctx)
    {
        var state = ctx.State;
        // "A card you own from outside the game": the sideboard, where the game has one (none in a simulated game).
        if (filter?.Zone is { Zone: "OutsideTheGame" })
            return state.Outside?.Values.OrderBy(x => x.Id.Value) ?? Enumerable.Empty<GameObject>();
        if (filter?.Zone is { } zone && Filters.ZonesOf(zone) is { Count: > 0 } wanted)
            return wanted.SelectMany(state.InZone);
        // "Target spell or permanent", "target spell or creature": the stack and the battlefield both, when the kinds name something besides spells.
        if (filter?.Kinds?.Any(x => x.Value == nameof(ObjectKind.Spell)) == true)
            return filter.Kinds.Any(x => x.Value == nameof(ObjectKind.Permanent) || x is { Vocabulary: "CardType", Value: "Artifact" or "Creature" or "Enchantment" or "Land" or "Planeswalker" }) ? state.InZone(Zone.Stack).Concat(state.Battlefield) : state.InZone(Zone.Stack);
        // "Any number of other spells and/or abilities": the spells among them (the abilities are Resolver.Abilities).
        // "Choose a source you control" (Desperate Gambit): a permanent or a spell (609.7a).
        if (filter?.Kinds is { Count: > 0 } sources && sources.All(x => x is { Value: "Source", Vocabulary: "SourceNoun" }))
            return state.Battlefield.Concat(state.InZone(Zone.Stack));
        if (filter?.Kinds is { Count: > 0 } onStack && onStack.All(x => x.Vocabulary == "StackAbilityKind"))
            return state.InZone(Zone.Stack);
        if (filter?.Kinds?.Any(x => x.Value == nameof(ObjectKind.Card)) == true)
            return state.All.Where(x => x.Zone != Zone.Battlefield && x.Zone != Zone.Stack);
        return state.Battlefield;
    }

    public static ImmutableList<PlayerId> Players(Selector selector, EffectContext ctx)
    {
        var state = ctx.State;
        switch (selector)
        {
            case null:
                return [];
            case PinnedTargets pinned:
                return pinned.Refs.Where(x => !x.IsObject).Select(x => x.Player.Value).ToImmutableList();
            case PlayerSelector player:
            {
                var result = PlayersOf(state, player, ctx.Controller, ctx.Source, ctx);
                // "Each opponent who doesn't control an Elf": each is judged in turn, as "who".
                if (player.Where is { } where)
                    result = result.Where(p => Conditions.Evaluate(where, ctx with { Subject = TargetRef.Of(p), Last = [TargetRef.Of(p)] }) == true).ToImmutableList();
                if (player.Binding is { } binding)
                    ctx.Binds[binding] = result.Select(TargetRef.Of).ToImmutableList();
                return result;
            }
            case Reference reference:
            {
                var named = Referenced(reference, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList();
                // "You choose a nonland card from it. They discard that card" (Stinging Vitriol), "if that player does, they lose 2 life"
                // (Self-Inflicted Wound): a card or creature was acted on since, and "they" is still the player targeted.
                if (named.Count == 0 && reference is { Binding: null, Text: "they" or "them" } && ctx.Last is { Count: > 0 }
                    && ctx.TargetsBySelector.Values.SelectMany(x => x).Distinct().ToList() is [{ IsPlayer: true } targetedPlayer])
                    return [targetedPlayer.Player.Value];
                // (A linked "that player" with nothing noted names no one.)
                if (named.Count > 0 || reference.Text is not ("that player" or "the player" or "that opponent") || reference.Binding is not null && !ctx.Binds.ContainsKey(reference.Binding) && Game.Linked(reference, ctx) is not null)
                    return named;
                if (named.Count == 0 && reference.Binding is null && ctx.Binds.GetValueOrDefault(ChosenPlayer) is [{ IsPlayer: true } chosenBefore])
                    return [chosenBefore.Player.Value];
                // "Choose two target creatures controlled by the same opponent. That player chooses and sacrifices one of
                // those creatures": no player was named, so it is the one who controls what was.
                // (Boseiju, Who Endures: and is that player though what was to be destroyed is indestructible.)
                var controllers = (ctx.Affected is { Count: > 0 } affected ? affected : ctx.Last ?? []).Where(x => x.IsObject).Select(x => ControllerThen(x.Object.Value, ctx)).Where(x => x is not null).Select(x => x.Value).Distinct().ToImmutableList();
                return controllers.Count == 1 ? controllers : [];
            }
            case Union union when ctx.TargetsBySelector.TryGetValue(union, out var pickedPlayers):
                return pickedPlayers.Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList();
            case Union union:
                return union.Members.SelectMany(x => Players(x, ctx)).Distinct().ToImmutableList();
            // (Not "any number of target players": the ones targeted, Tinybones Joins Up's controller discarded beside the
            // opponent they targeted.)
            case ObjectSelector { Quantifier: not Quantifier.Target, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } players:
                return state.PlayersInGame.Where(p => PlayerFilterMatches(players.Filter, p, ctx)).ToImmutableList();
            case ObjectSelector { Quantifier: Quantifier.Target } targeted:
                return Chosen(targeted, targeted.Binding, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList();
            // "Whenever this creature deals combat damage to a player, they lose half their life": a "they" lowered as the
            // clause's own subject is the player just named, the player the ability is about, or the one player targeted.
            case Self:
            {
                if (ctx.Last?.Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList() is { Count: > 0 } last)
                    return last;
                if (ctx.TriggerSubject is { IsPlayer: true } about)
                    return [about.Player.Value];
                var targeted = ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsPlayer).Select(x => x.Player.Value).Distinct().ToImmutableList();
                return targeted.Count == 1 ? targeted : [];
            }
            default:
                return [];
        }
    }

    /// <summary>Players of a selector outside an effect: for static filters ("creatures you control").</summary>
    public static ImmutableList<PlayerId> Players(GameState state, Selector selector, PlayerId you, ObjectId? source) =>
        selector switch
        {
            PlayerSelector player => PlayersOf(state, player, you, source, null),
            PinnedTargets pinned => pinned.Refs.Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList(),
            // "Each opponent who cast a spell this turn", in a standing rule: the players the state's history picks out.
            ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } => Players(selector, EffectContext.Snapshot(state, you, source)),
            _ => [],
        };

    /// <summary>A qualifier on a ControllerOf's object: "the last … that dealt damage to you this turn".</summary>
    public const string LastToDamageYou = "LastToDamageYou";

    static ImmutableList<PlayerId> PlayersOf(GameState state, PlayerSelector player, PlayerId you, ObjectId? source, EffectContext ctx)
    {
        switch (player.Kind)
        {
            case PlayerKind.You:
                return [you];
            // "Each of that player's opponents": the opponents of the player named, not of the source's controller.
            case PlayerKind.EachOpponent when player.Of is PlayerSelector of:
                return PlayersOf(state, of, you, source, ctx).SelectMany(state.OpponentsOf).Distinct().ToImmutableList();
            // "Target player …. Another target player …": whoever the first is not.
            case PlayerKind.EachOpponent when player.Of is Reference named && ctx is not null:
                return Players(named, ctx).SelectMany(state.OpponentsOf).Distinct().ToImmutableList();
            case PlayerKind.EachOpponent or PlayerKind.YourOpponents or PlayerKind.AnyOpponent:
                return state.OpponentsOf(you).ToImmutableList();
            case PlayerKind.EachPlayer or PlayerKind.Players or PlayerKind.AnyPlayer:
                return state.PlayersInGame.ToImmutableList();
            case PlayerKind.EachOtherPlayer:
                return state.OpponentsOf(you).ToImmutableList();
            case PlayerKind.TargetPlayer or PlayerKind.TargetOpponent:
                return ctx is null ? [] : Chosen(player, player.Binding, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList();
            case PlayerKind.ControllerOf or PlayerKind.OwnerOf:
            {
                // "Creatures enchanted creature's controller doesn't control", in a standing rule of the Aura's.
                if (ctx is null)
                    return player.Of is ObjectSelector { Quantifier: Quantifier.Attached } && source is { } worn && state.Object(worn)?.AttachedTo is { } host && state.Object(host) is { } hosting
                        ? [player.Kind == PlayerKind.OwnerOf ? hosting.Owner : hosting.Controller] : [];
                // "The controller of the last red instant or sorcery spell that dealt damage to you this turn": the turn's damage to
                // you, latest first, by a source that was such a spell as it last was on the stack.
                if (player.Of is ObjectSelector { Filter: { Qualifiers: { } marks } lastFilter } && marks.Any(x => x.Quality == LastToDamageYou))
                {
                    var rest = lastFilter with { Qualifiers = marks.Where(x => x.Quality != LastToDamageYou).ToList() };
                    foreach (var hit in state.ThisTurnEventList.OfType<DamageDealt>().Reverse())
                        if (hit.Target.IsPlayer && hit.Target.Player == you && hit.Source is { } dealer
                            && (state.LastOnStackOf(dealer) ?? state.LastKnownOf(dealer) ?? state.Object(dealer)) is { } was
                            && Filters.Matches(state, rest, was with { Zone = Zone.Stack }, you, source, ctx: ctx))
                            return [was.Controller];
                    return [];
                }
                var objects = Objects(player.Of, ctx);
                // "Its controller" of an ability on the stack is the ability's controller.
                // (Countered just before, it has left the stack: Deny the Witch.)
                var ofAbilities = Abilities(player.Of, ctx).Select(id => Conditions.AbilityItem(ctx, id)).Where(x => x is not null).Select(x => x.Controller);
                // "Destroy target permanent. Its controller creates …": who controlled it as it last was on the battlefield (a token is gone by then).
                // "That player or that planeswalker's controller": a player it names is the player.
                var ofPlayers = player.Of is Reference { Binding: { } named } && ctx.Binds.TryGetValue(named, out var bound) ? bound.Where(x => x.IsPlayer).Select(x => x.Player.Value) : [];
                return objects.Select(id => state.Object(id) is { Zone: Zone.Battlefield or Zone.Stack } live ? live : state.LastKnownOf(id) ?? state.Object(id)).Where(x => x is not null)
                    .Select(x => player.Kind == PlayerKind.OwnerOf ? x.Owner : x.Controller).Concat(ofAbilities).Concat(ofPlayers).Distinct().ToImmutableList();
            }
            case PlayerKind.DefendingPlayer:
                return state.PlayersInGame.Where(p => p != state.ActivePlayer).Take(1).ToImmutableList();
            case PlayerKind.AttackingPlayer or PlayerKind.ActivePlayer:
                return [state.ActivePlayer];
            case PlayerKind.ThatPlayer:
                return ThatPlayer(ctx);
            // "Enchanted player": whom the curse is attached to.
            case PlayerKind.EnchantedPlayer:
                return source is { } curse && state.Object(curse)?.AttachedToPlayer is { } enchanted ? [enchanted] : [];
            // "The chosen player": whom the source's "as this enters, choose an opponent" picked.
            case PlayerKind.Monarch:
                return state.Monarch is { } monarch ? [monarch] : [];
            case PlayerKind.Chosen:
                return source is { } chooser && state.Object(chooser)?.Chosen("Player") is { } picked && int.TryParse(picked, out var number) ? [new PlayerId(number)]
                    // "Choose target opponent. …. Then the chosen player loses x life" (Haunt the Network): chosen as the spell resolves.
                    : ctx?.Bindings?.GetValueOrDefault(ChosenPlayer)?.Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList() ?? [];
            case PlayerKind.NoPlayer:
                return [];
            default:
                return [];
        }
    }

    /// <summary>The name "choose target opponent" keeps that player under, for "the chosen player" after it.</summary>
    internal const string ChosenPlayer = "ChosenPlayer";

    internal static bool PlayerFilterMatches(ObjectFilter filter, PlayerId player, EffectContext ctx)
    {
        foreach (var qualifier in filter.Qualifiers ?? [])
            if (qualifier.Quality == "Opponent" && (player == ctx.Controller) != qualifier.Negated)
                return false;
        foreach (var predicate in filter.With ?? [])
            if (predicate is Satisfying satisfying)
            {
                if (Conditions.Evaluate(satisfying.Condition, ctx with { Subject = TargetRef.Of(player), Last = [TargetRef.Of(player)] }) != true)
                    return false;
            }
            // "A player has more life than each other player", "controls more wizards than each other player".
            else if (predicate is Compared compared)
            {
                var state = ctx.State;
                // ("Who has more cards in hand than they do": the hand, where the measure names it.)
                int Measure(PlayerId p) => compared.Measure is ObjectSelector { Filter.Zone.Zone: nameof(Zone.Hand) } ? state.Player(p).Hand.Count
                    : compared.Measure is ObjectSelector counted
                    ? state.Battlefield.Count(x => x.Controller == p && Filters.Matches(state, counted.Filter, x, p, ctx.Source, ctx: ctx))
                    : state.Player(p).Life;
                // "Than each other player" is read from the player measured; "than you do" from the one who says it, and "than they do" from the player the ability is about.
                var others = (compared.Than is PlayerSelector { Kind: PlayerKind.You } or Reference ? Players(compared.Than, ctx) : Players(compared.Than, ctx with { Controller = player })).Where(o => o != player).ToList();
                var mine = Measure(player);
                var holds = others.Count > 0 && others.All(o => compared.Comparison is "More" or "Greater" ? mine > Measure(o) : compared.Comparison is "Fewer" or "Less" ? mine < Measure(o) : mine == Measure(o));
                if (!holds)
                    return false;
            }
            // "Target players other than that player": not the player that names.
            else if (predicate is Related { Relation: Relation.OtherThan, To: PlayerSelector excluded })
            {
                if (Players(excluded, ctx).Contains(player))
                    return false;
            }
            // "The player with the lowest life total": each player whose life is the least (or greatest), ties included.
            else if (predicate is HasExtreme { Characteristic: "Life", Among: null } extreme)
            {
                var lives = ctx.State.PlayersInGame.Select(p => ctx.State.Player(p).Life).ToList();
                var life = ctx.State.Player(player).Life;
                if (extreme.Which is "Least" or "Lowest" ? life > lives.Min() : life < lives.Max())
                    return false;
            }
            else
                return false;
        return true;
    }

    /// <summary>
    /// "That player", "their": the players the step before acted on; else the one player the
    /// effect targets ("target opponent loses half their life"), or the player the trigger is about.
    /// </summary>

    static ImmutableList<PlayerId> ThatPlayer(EffectContext ctx)
    {
        if (ctx is null)
            return [];
        // "Target opponent puts a card from their hand on top of their library": in what a player does, that player.
        if (ctx.Acting is { } acting)
            return [acting];
        if (ctx.Last?.Where(x => x.IsPlayer).Select(x => x.Player.Value).ToImmutableList() is { Count: > 0 } last)
            return last;
        var targeted = ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsPlayer).Select(x => x.Player.Value).Distinct().ToImmutableList();
        if (targeted.Count == 1)
            return targeted;
        // "Target creature an opponent controls deals damage to each other creature that player controls": its controller.
        var controllers = ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Select(x => ControllerThen(x.Object.Value, ctx)).Where(x => x is not null).Select(x => x.Value).Distinct().ToImmutableList();
        if (targeted.Count == 0 && controllers.Count == 1)
            return controllers;
        return ctx.TriggerSubject is { } subject && ControllerOf(subject, ctx) is { } who ? [who] : [];
    }

    /// <summary>
    /// Who controls an object, or did as it last was where this very effect has moved it: "exile target creature an opponent controls. That
    /// player reveals cards …" (Blessed Reincarnation) is about its controller, not the owner whose card it is now (608.2h).
    /// </summary>
    static PlayerId? ControllerThen(ObjectId id, EffectContext ctx) =>
        (ctx.State.Object(id) is { Zone: not (Zone.Battlefield or Zone.Stack) } && ctx.Game?.MovedWhileResolving(id) == true && ctx.State.LastKnownOf(id) is { } was ? was : ctx.State.Object(id))?.Controller;

    /// <summary>The player controlling what a reference points at: a permanent or card (its controller), or a spell or ability on the stack.</summary>
    static PlayerId? ControllerOf(TargetRef what, EffectContext ctx) =>
        what == ctx.TriggerSubject && ctx.Binds.TryGetValue(EffectContext.SubjectController, out var then) ? then[0].Player
        : what.IsObject ? (ctx.State.Object(what.Object.Value) ?? ctx.State.LastKnownOf(what.Object.Value))?.Controller
        : what.IsAbility ? ctx.State.Stack.FirstOrDefault(x => x.Id == what.Ability.Value)?.Controller
        : what.IsPlayer ? what.Player : null;

    /// <summary>
    /// In a trigger about the very permanent whose ability it is, "that creature" is another that the steps before chose or did something to:
    /// "when this creature enters, choose target creature an opponent controls, then roll a d20 … tap that creature" (Scion of Stygia). None of
    /// them where "up to one target noncreature artifact" was none and "that artifact becomes …" (Kenku Artificer); null where nothing was named.
    /// </summary>
    static ImmutableList<TargetRef> OtherThanItself(string text, ObjectId self, EffectContext ctx)
    {
        var noun = text.EndsWith("'s", StringComparison.Ordinal) ? text[..^2] : text;
        if (noun is not ("that creature" or "that artifact" or "that enchantment" or "that land" or "that permanent"))
            return null;
        var kind = noun is "that permanent" ? null : char.ToUpperInvariant(noun[5]) + noun[6..];
        bool Fits(TargetRef x) => x.IsObject && x.Object != self && ctx.State.Object(x.Object.Value) is { } what
            && (kind is null || (what.Zone == Zone.Battlefield ? Characteristics.Of(ctx.State, what).Types : what.Card.Types).Contains(kind));
        foreach (var named in new[] { ctx.Last, ctx.Chosen })
            if (named?.Where(Fits).ToImmutableList() is { Count: > 0 } others)
                return others;
        // "You may exchange control of target creature you control and target creature with power less than or equal to that creature's power"
        // (Spawnbroker), "return target creature to its owner's hand if that creature's power is …" (Nimbus Champion): the first one targeted.
        // ("That creature become a copy of another target creature" isn't about the target.)
        foreach (var slot in ctx.TargetsBySelector.Where(x => !TargetSlots.SaysOther(x.Key)))
            if (slot.Value.Where(Fits).ToImmutableList() is { Count: > 0 } targeted)
                return targeted;
        return ctx.Last is { Count: 0 } || ctx.Chosen is { Count: 0 } ? [] : null;
    }

    static ImmutableList<TargetRef> Referenced(Reference reference, EffectContext ctx)
    {
        // A granted ability's "{this}" for what grants it (CardDefinition.FromGranter): that object.
        if (reference.Binding is { } byId && byId.StartsWith(CardDefinition.ObjectBindingPrefix, StringComparison.Ordinal)
            && int.TryParse(byId.AsSpan(CardDefinition.ObjectBindingPrefix.Length), out var objectId))
            return ctx.State.Object(new ObjectId(objectId)) is { } namedObject ? [TargetRef.Of(namedObject.Id)] : [];
        if (reference.Binding is { } binding && ctx.Binds.TryGetValue(binding, out var bound))
            return bound;
        // "When this creature enters, target player loses 6 life. When this creature leaves the battlefield, that player
        // gains 6 life": what the linked ability chose (Game.Linked).
        if (Game.Linked(reference, ctx) is { } linked)
            return linked;
        // "This creature has all activated abilities of the chosen permanent": in a static of what chose it as it entered ("as this
        // creature enters, you may choose a nonland permanent"), the permanent it noted, while it's on the battlefield. "Koh has all
        // activated and triggered abilities of the last chosen card": the card it noted last ("pay 1 life: choose a creature card exiled
        // with Koh"), wherever it is.
        if (reference.Text is "the chosen permanent" or "the chosen creature" or "the last chosen card" && ctx.Chosen is null && ctx.Source is { } chooser
            // ("When this creature leaves the battlefield, sacrifice the chosen creature", Tyrannical Pitlord: what it had chosen as it left.)
            && (ctx.State.Object(chooser) is { Zone: not Zone.Battlefield } ? ctx.State.LastKnownOf(chooser) ?? ctx.State.Object(chooser) : ctx.State.Object(chooser)) is { } whoChose
            && whoChose.Chosen("ChosenObject") is { Length: > 0 } noted)
            return noted.Split(',').Select(x => int.TryParse(x, out var raw) ? ctx.State.Object(new ObjectId(raw)) : null)
                .Where(x => x is not null && (reference.Text == "the last chosen card" || x.Zone == Zone.Battlefield && Characteristics.IsTheChosen(whoChose, x))).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        // "Return up to one other target creature you control to its owner's hand. If it was a soldier, …" (Zephyr Sentinel), "exile target card
        // from a graveyard. If it was a land card, …" (Klothys, God of Destiny): what the step before did something to, not what the trigger is about.
        if (reference is { Binding: null, Text: "it was" })
        {
            if (ctx.Last is [{ IsObject: true } done])
                return [done];
            reference = reference with { Text = "it" };
        }
        if (SpellTargetNamed(reference, ctx) is { } targetedByIt)
            return targetedByIt;
        // "Whenever you cast your first spell each turn, choose an opponent at random. … to that player" (Vial Smasher), "at the beginning of
        // your upkeep, choose a player at random. That player exiles …" (Wildfire Devils): the one chosen, not whom the trigger is about.
        if (ctx.Acting is null && reference is { Binding: null, Text: "that player" or "that player's" or "that opponent" } && ctx.Binds.TryGetValue(ChosenPlayer, out var drawnOrPicked))
            return drawnOrPicked;
        // "Defending player exiles two permanents they control": in what a player does, that player.
        // ("Target player chooses three cards from their hand and puts them on top of their library": "them" after a choice of
        // cards is those cards.)
        if (ctx.Acting is { } acting && reference.Text is "they" or "their" or "them" or "that player" or "that player's" or "that opponent"
            && !(reference.Text is "them" && ctx.Chosen is { Count: > 0 } && ctx.Last?.Where(x => x.IsObject).Any() == true))
            return [TargetRef.Of(acting)];
        // "2 damage to target opponent or planeswalker and 2 damage to up to one target creature that player or that planeswalker's controller controls"
        // (Ravager of the Fells): the planeswalker targeted, if one was, and not the creature the trigger is about.
        if (reference is { Binding: null, Text: "that planeswalker" } && ctx.TriggerSubject is { IsObject: true } turned && turned.Object == ctx.Source && ctx.TargetsBySelector.Count > 0
            && ctx.State.Object(ctx.Source.Value) is { } itsSource && !itsSource.Card.Types.Contains("Planeswalker"))
            return ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject && (ctx.State.Object(x.Object.Value) ?? ctx.State.LastKnownOf(x.Object.Value))?.Card.Types.Contains("Planeswalker") == true).Distinct().ToImmutableList();
        // "When this creature enters, counter target spell. Put x +1/+1 counters on this creature, where x is that spell's mana value"
        // (Draining Whelk): the spell acted on or targeted, not the permanent the trigger is about.
        if (reference is { Binding: null, Text: "ThatSpell" or "that spell" } && ctx.TriggerSubject is { IsObject: true } entered && entered.Object == ctx.Source
            && ((ctx.Last ?? []).Where(x => x.IsObject && !x.Equals(entered)).ToImmutableList() is { Count: > 0 } itself ? itself
                : ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Distinct().ToImmutableList()) is { Count: > 0 } spells)
            return spells;
        // "The exploited creature's toughness": what the trigger saw sacrificed.
        if (reference.Text is "the exploited creature" && ctx.Binds.TryGetValue(Exploited, out var exploited))
            return exploited;
        if (reference.Text is "who")
            return ctx.Subject is { } who ? [who] : [];
        // "Create a 0/0 Fractal creature token, then put this creature's counters on that token": the tokens just made, not
        // what a trigger is about.
        if (reference.Text is "that token" or "that token's" or "those tokens" or "the token" or "the tokens"
            && ctx.Last?.Where(x => x.IsObject && ctx.State.Object(x.Object.Value) is { IsToken: true }).ToImmutableList() is { Count: > 0 } made)
            return made;
        if (PutOntoTheBattlefieldBefore(reference, ctx) is { Count: > 0 } put)
            return put;
        // "If this spell's additional cost was paid": the spell itself.
        if (reference.Text is "ThisSpell")
            return ctx.Source is { } thisSpell ? [TargetRef.Of(thisSpell)] : [];
        // "At the beginning of the upkeep of enchanted creature's controller, put a -0/-1 counter on that creature": in an
        // attached permanent's ability about a player, with nothing acted on yet, "that creature" is what it's attached to.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference.Text is { } phrase
            && (phrase.StartsWith("that ", StringComparison.Ordinal) && phrase is not ("that player" or "that opponent" or "that player's" or "that much" or "that many")
                // "If equipped creature didn't deal combat damage to a creature this turn, sacrifice it."
                || phrase is "it" or "its" or "it's" && reference.Antecedent is "creature" or "permanent" or "land" or "artifact")
            && !(ctx.Last?.Any(x => x.IsObject) ?? false) && ctx.Source is { } attachment && ctx.State.Object(attachment) is { Zone: Zone.Battlefield, AttachedTo: { } worn })
            return [TargetRef.Of(worn)];
        // "At the beginning of your upkeep, reveal the top card … its mana value": an object word means the objects just acted on, not the player the trigger is about.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference.Text is "it" or "its" or "it's" && ctx.Last?.Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } acted)
            return acted;
        // "That player may choose any number of tapped blue creatures … untap those creatures": likewise the objects chosen or acted on.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference.Text is { } plural && plural.StartsWith("those ", StringComparison.Ordinal) && plural is not ("those players" or "those opponents")
            && (ctx.Last?.Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } those ? those : ctx.Chosen?.Where(x => x.IsObject).ToImmutableList()) is { Count: > 0 } named)
            return named;
        // "At the beginning of your end step, remove a time counter from it": with nothing acted on, the permanent whose ability this is.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference.Text is "it" or "its" or "it's" && reference.Antecedent is null && ctx.Source is { } holder && ctx.State.Object(holder) is { Zone: Zone.Battlefield })
            return [TargetRef.Of(holder)];
        // "Whenever you tap this creature for mana, it deals 1 damage to each opponent" (Zhur-Taa Druid): this creature, whatever has become of it, not the player.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference is { Binding: null, Text: "it" or "its" or "it's", Antecedent: "this creature" or "this land" or "this artifact" or "this permanent" } && ctx.Source is { } saidOf && ctx.State.Object(saidOf) is not null)
            return [TargetRef.Of(saidOf)];
        // "At the beginning of combat on your turn, choose up to one target mount or vehicle you control. Until end of
        // turn, that permanent becomes …": an object phrase in a trigger about a player is the objects just acted on.
        if (ctx.TriggerSubject is { IsPlayer: true } && reference.Text is { } thing && thing.StartsWith("that ", StringComparison.Ordinal)
            && thing is not ("that player" or "that opponent" or "that player's" or "that much" or "that many")
            && ctx.Last?.Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } justActedOn)
            return justActedOn;
        // "When this creature enters, … look at the top three cards of your library, then put one of those cards into
        // your hand": a plural word after a step that acted on objects is those, not the one thing the trigger is about.
        if (ctx.TriggerSubject is { IsObject: true } single && reference.Binding is null && reference.Antecedent is null && reference.Text is { } many
            && (many is "them" || many.StartsWith("those ", StringComparison.Ordinal))
            && ctx.Last?.Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } several && !(several.Count == 1 && several[0].Equals(single)))
            return several;
        // "… reveals that many cards from their hand. You choose one of them" with none revealed (Vizkopa Confessor): none of none, not the thing the trigger is about.
        if (ctx is { TriggerSubject.IsObject: true, Last.Count: 0, Affected.Count: 0 } && reference is { Binding: null, Antecedent: null, Text: "those" })
            return [];
        // "Whenever a pirate you control attacks, … exile the top card of your library. You may play it this turn": "it" right
        // after one other card was exiled is that card, not the attacker the trigger is about (Breeches, Eager Pillager's land
        // couldn't be played).
        if (ctx.TriggerSubject is { IsObject: true } about && reference.Binding is null && reference.Antecedent is null && reference.Text is "it" or "its"
            && ctx.Last is [{ IsObject: true } exiledOne] && !exiledOne.Equals(about) && ctx.State.Object(exiledOne.Object.Value) is { Zone: Zone.Exile }
            && ctx.State.Object(about.Object.Value) is not { Zone: Zone.Exile })
            return [exiledOne];
        if (ctx.TriggerSubject is { IsObject: true } own && own.Object == ctx.Source && reference is { Binding: null, Text: { } other } && OtherThanItself(other, own.Object.Value, ctx) is { } meant)
            return meant;
        if (ctx.TriggerSubject is { } subject && (reference.Antecedent is null || reference.Text.StartsWith("that") || reference.Text is "it" or "its" or "they" or "them" or "their"
            // "Whenever equipped creature attacks, defending player reveals cards … until they reveal a land card. The creature gets +1/+0 …"
            // (Trepanation Blade), "… draw a card and reveal it. The creature gets +x/+x" (Pact Weapon): not the card.
            || reference is { Binding: not null, Text: "the creature" } && subject.IsObject))
        {
            // "Whenever a player casts a spell, if it's not their turn, this creature deals 4 damage to them": one spell isn't "them".
            if ((reference.Text is "that player" or "they" or "their" || reference.Text is "them" && IsSpell(ctx.State, subject)) && !subject.IsPlayer)
            {
                // "That player" about a spell or ability the trigger is about ("becomes the target of a spell or ability an opponent controls"): its controller.
                var controller = ControllerOf(subject, ctx);
                // About something of yours, whose controller the text would call "you", "they" is another player:
                if (controller == ctx.Controller)
                {
                    // "When a spell or ability an opponent controls causes you to discard this card, that player loses 5 life" (Psychic Purge).
                    if (subject.IsObject && subject.Object == ctx.Source && ctx.State.Object(ctx.Source.Value) is not { Zone: Zone.Battlefield or Zone.Stack }
                        && ctx.State.ThisTurnEventList.OfType<Discarded>().LastOrDefault(x => x.Card == ctx.Source) is { By: { } causing } && causing != ctx.Controller)
                        return [TargetRef.Of(causing)];
                    // "Whenever this creature attacks, defending player chooses an untapped creature they control", "it deals
                    // damage to target player equal to the number of nonbasic lands that player controls", "… to each opponent
                    // and each creature they control": the player the effect names.
                    if (ctx.NamedPlayer is { } namedPlayer && Players(namedPlayer, ctx) is { Count: > 0 } players)
                        return players.Select(TargetRef.Of).ToImmutableList();
                    // "When this creature enters, return target permanent to its owner's hand, then that player discards a
                    // card": about the source itself, the player the effect has acted on or targeted.
                    if (subject.IsObject && subject.Object == ctx.Source && ThatPlayer(ctx) is { Count: > 0 } that)
                        return that.Select(TargetRef.Of).ToImmutableList();
                    // "Whenever a nonland permanent an opponent owns enters the battlefield under your control, they lose life equal to
                    // its mana value" (Brainstealer Dragon): that owner.
                    if (subject.IsObject && reference.Text is "they" or "their"
                        && (ctx.State.Object(subject.Object.Value) ?? ctx.State.LastKnownOf(subject.Object.Value)) is { } lent && lent.Owner != ctx.Controller)
                        return [TargetRef.Of(lent.Owner)];
                }
                return controller is { } player ? [TargetRef.Of(player)] : [];
            }
            return [subject];
        }
        // "Target player … permanents they control": a player word with nothing before it is that player.
        if (ctx.Last is null or { Count: 0 } && reference.Text is "they" or "their" or "them" or "that player")
        {
            var that = ThatPlayer(ctx);
            // "For each opponent, … that player controls" before any opponent is in hand (choosing targets as the spell is cast): the opponents.
            if (that.Count == 0 && reference.Antecedent is "opponent" or "opponents")
                return ctx.State.OpponentsOf(ctx.Controller).Select(TargetRef.Of).ToImmutableList();
            return that.Select(TargetRef.Of).ToImmutableList();
        }
        // "Exile that creature instead if its controller has three or more poison counters": an object word nothing bound, in a spell with one object targeted, is that target.
        // (Nor is a player "that spell": "that spell's controller may draw a card" (Vex), with that player in hand who took it up.)
        if ((ctx.Last is null or { Count: 0 } || reference.Text is "ThatSpell" && !ctx.Last.Any(x => x.IsObject)) && reference.Text is not ("they" or "their" or "them" or "that player")
            && ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Distinct().ToList() is { Count: 1 } onlyTarget)
            return onlyTarget.ToImmutableList();
        // "This deals 2 damage to each of two target creatures. Destroy those creatures instead if you have no cards in hand" (Twinstrike): with one "target" in the spell, all it took.
        if (ctx.Last is null or { Count: 0 } && reference is { Binding: null, Text: { } severalNamed } && severalNamed.StartsWith("those ", StringComparison.Ordinal)
            && ctx.TargetsBySelector.Values.Select(x => x.Where(t => t.IsObject).ToImmutableList()).Where(x => x.Count > 0).ToList() is [var targetedTogether])
            return targetedTogether;
        // "Enchanted creature doesn't untap …" / "{u}: enchanted creature's owner shuffles it into their library": an
        // object word of an attached permanent's ability that nothing else answers is what it's attached to.
        if (ctx.Last is null or { Count: 0 } && reference.Text is "it" or "its" or "that creature" or "that permanent" or "that land" or "that artifact"
            && ctx.Source is { } wornBy && ctx.State.Object(wornBy) is { Zone: Zone.Battlefield, AttachedTo: { } wearer })
            return [TargetRef.Of(wearer)];
        // "Choose any number of target cards. This deals damage to you …. Put them onto the battlefield": an object word
        // after an effect that acted on no object is what was chosen.
        if (ctx.Chosen is { Count: > 0 } chosen && chosen.Any(x => x.IsObject) && ctx.Last is { Count: > 0 } && !ctx.Last.Any(x => x.IsObject)
            && reference.Text is not ("they" or "their" or "that player" or "that player's" or "that opponent"))
            return chosen;
        return TargetBeforeTheDraw(reference.Text, ctx) ?? ctx.Last ?? [];
    }

    /// <summary>
    /// "Target creature gets -4/-0 until end of turn. Draw a card. … tap that creature" (Code of Constraint): a card in a hand or a library is no
    /// creature, so after a draw that creature is the one targeted. Null where the steps before did something else.
    /// </summary>
    static ImmutableList<TargetRef> TargetBeforeTheDraw(string text, EffectContext ctx)
    {
        var noun = text?.EndsWith("'s", StringComparison.Ordinal) == true ? text[..^2] : text;
        if (noun is not ("that creature" or "that artifact" or "that enchantment" or "that land" or "that permanent" or "that planeswalker")
            || ctx.Last is not { Count: > 0 } drawn || !drawn.All(x => x.IsObject && ctx.State.Object(x.Object.Value) is { Zone: Zone.Hand or Zone.Library }))
            return null;
        var targets = ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Distinct().ToList();
        if (targets.Count != 1 || drawn.Contains(targets[0]) || ctx.State.Object(targets[0].Object.Value) is not { Zone: not (Zone.Hand or Zone.Library or Zone.Stack) } what)
            return null;
        return noun is "that permanent" || (what.Zone == Zone.Battlefield ? Characteristics.Of(ctx.State, what).Types : what.Card.Types).Contains(char.ToUpperInvariant(noun[5]) + noun[6..]) ? [.. targets] : null;
    }

    /// <summary>Whether a trigger's subject is a spell: on the stack, or gone from there to somewhere other than the battlefield (countered in response).</summary>
    static bool IsSpell(GameState state, TargetRef subject) =>
        subject.Object is { } id && state.Object(id) is { } card && (card.Zone == Zone.Stack || card.Zone != Zone.Battlefield && state.LastOnStackOf(id) is not null);
}

/// <summary>A target the player chooses when casting or activating: the selector that asks for it, where it appears, and the binding it gives.</summary>
/// <param name="Sized">"X target creatures": what says how many, where it isn't a number — the x chosen, or what "where x is …" defines.</param>
/// <param name="ChosenBy">"Its controller chooses target permanent …": the player who chooses it, where that isn't the ability's controller.</param>
public sealed record TargetSlot(Selector Selector, string Binding, bool UpTo, int Count, Quantity Sized = null, Selector ChosenBy = null, Quantity XDefined = null, Selector Shares = null)
{
    /// <summary>Said to be another than a target before it, and so not "another" than the source (<see cref="SecondTarget"/>).</summary>
    public bool AfterAnother { get; init; }

    /// <summary>What "another" is another than, where that isn't the source (<see cref="SecondTarget.ThanTheDealer"/>).</summary>
    public Selector OtherThan { get; init; }
}

public static class TargetSlots
{
    /// <summary>Whether a target is said to be another than those before it: "another target creature", "two other target creatures", "target creature other than …".</summary>
    public static bool SaysOther(IrNode selector) => selector switch
    {
        ObjectSelector named => named.Other || named.Filter?.Qualifiers?.Any(x => x is { Vocabulary: "CountSuffix", Quality: "Other" }) == true
            || named.Filter?.With?.Any(x => x is Related { Relation: Relation.OtherThan }) == true,
        Union either => either.Members.Any(SaysOther),
        _ => false,
    };

    /// <summary>
    /// Every target selector among the effects, in walk order; players and objects alike. A selector bound to a
    /// name another one already has is the same target again ("target creature gets +1/+1 and gains flying"), not
    /// another slot.
    /// </summary>
    public static IEnumerable<TargetSlot> Of(IEnumerable<IrNode> roots) => SecondTarget.Marked(Listed(roots), SecondTarget.ThanTheDealer(roots));

    static IEnumerable<TargetSlot> Listed(IEnumerable<IrNode> roots)
    {
        var seen = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        var bound = new HashSet<string>();
        bool Fresh(IrNode node, string binding) => seen.Add(node) && (binding is null || bound.Add(binding));
        // "Up to x target creatures, where x is your devotion to black": what x is, for the slot it sizes.
        var defined = new Dictionary<IrNode, Quantity>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var let in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<LetVariable>().Where(x => x.Name is "X" or "x" && x.Definition is not null))
                foreach (var sized in MTGRulesIR.Lowering.NodeWalker.Nodes(let.Effect, x => x is not Ability).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Count: Variable { Name: "X" or "x" } }))
                    defined.TryAdd(sized, let.Definition);
        // "Counter target spell with mana value x or less, where x is the number of faeries you control" (Spellstutter Sprite):
        // the x in what a target may be is what the definition counts as targets are chosen, not a chosen x.
        var xInFilter = new Dictionary<IrNode, Quantity>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var let in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<LetVariable>().Where(x => x.Name is "X" or "x" && x.Definition is not null))
                foreach (var aimed in MTGRulesIR.Lowering.NodeWalker.Nodes(let.Effect, x => x is not Ability).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Filter: not null }))
                    if (MTGRulesIR.Lowering.NodeWalker.Nodes(aimed.Filter, x => x is not Ability).Any(n => n is Variable { Name: "X" or "x" }))
                        xInFilter.TryAdd(aimed, let.Definition);
        // "Until end of turn, whenever a creature you control attacks and isn't blocked, you may have it deal damage … to a
        // target creature": a trigger that lasts for a time chooses its targets each time it triggers, not as it's set up.
        var later = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var lasting in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<Lasting>())
                if (lasting.Effect is Delayed { Effect: { } fires })
                    later.UnionWith(MTGRulesIR.Lowering.NodeWalker.Nodes(fires, x => x is not Ability));
        // A delayed trigger set up once for an event chooses its targets when it triggers too (603.7c): "when you discard a
        // nonland card this way, … to target creature" (Glacial Dragonhunt chose its target as it was cast, setting off
        // Bonecrusher Giant). (Not one at a time: "target player draws a card at the beginning of the next turn's upkeep" is
        // the spell's own target, Sapphire Charm. A sentence that begins with its time, "at the beginning of the next combat phase
        // this turn, target creature you control …" (Feral Encounter), has its targets chosen then.)
        foreach (var root in roots)
            foreach (var delayed in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<Delayed>())
                if (delayed is { When: PlayerAction or ObjectEvent or SpellCastEvent } or { TargetsThen: true } && delayed.Effect is { } fires)
                    later.UnionWith(MTGRulesIR.Lowering.NodeWalker.Nodes(fires, x => x is not Ability).Where(n => n is ObjectSelector { Quantifier: Quantifier.Target } or PlayerSelector));
        // "You may pay {1}{g} any number of times. When you pay this cost one or more times, … up to that many target lands":
        // a reflexive trigger chooses its targets when it triggers, after the payment (603.12, Game.ReflexiveItem).
        foreach (var root in roots)
            foreach (var done in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<WhenDone>())
                later.UnionWith(MTGRulesIR.Lowering.NodeWalker.Nodes(done.Effect, x => x is not Ability));
        // "Deals x damage divided as you choose among any number of targets" (Conflagrate): each target gets at least 1
        // (601.2d), so no more targets than the damage.
        var dividedAmong = new Dictionary<IrNode, Quantity>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var divided in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<DealDamage>())
                if (divided is { Divided: not null, Portions: [{ Amount: { } total, To: ObjectSelector { Count: Special { Kind: "AnyNumber" } } among }] })
                    dividedAmong.TryAdd(among, total);
        // "Where x is the number of Mountains you control as you cast this spell": as many as that comes to.
        foreach (var root in roots)
            foreach (var let in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<LetVariable>().Where(x => x.Name is "X" or "x" && x.Definition is not null))
                if (let.Effect switch { DealDamage { Portions: [{ Amount: Variable, To: { } to }] } => to, DistributeCounters { Counters.Count: Variable, Among: { } to } => to, _ => null } is { } among && (dividedAmong.ContainsKey(among) || let.Effect is DistributeCounters))
                    dividedAmong[among] = let.Definition;
        // "Whenever an artifact, creature, or enchantment enters, its controller chooses target permanent another player
        // controls …": a target the ability's controller doesn't choose.
        var choosers = new Dictionary<IrNode, Selector>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var choose in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<ChooseEffect>())
                if (choose.Chooser is PlayerSelector { Kind: PlayerKind.ControllerOf } chooser)
                    foreach (var from in choose.From ?? [])
                        if (from is ObjectSelector { Quantifier: Quantifier.Target })
                            choosers.TryAdd(from, chooser);
        // "Up to three other target creatures from the battlefield and/or creature cards from graveyards" (Angel of Serenity): three
        // in all, so what one part took is gone from the number of the others.
        var shares = new Dictionary<IrNode, Selector>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
            foreach (var both in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<Union>())
                if (both is { Conjunction: Connective.AndOr, Members: [ObjectSelector { Quantifier: Quantifier.Target, UpTo: true, Count: Variable or Fixed { Value: > 1 } } start, ObjectSelector { Quantifier: Quantifier.Target, UpTo: true } rest] }
                    && Equals(start.Count, rest.Count) && start.Filter?.Zone?.Zone != rest.Filter?.Zone?.Zone)
                    shares.TryAdd(rest, start);
        // "Return target Aura or Equipment card … to the battlefield attached to a creature you control" (One Last Job): what is attached is
        // the card returned, one target and not two.
        foreach (var root in roots)
            foreach (var moved in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability).OfType<ChangeZone>())
                if (moved.Objects is ObjectSelector { Quantifier: Quantifier.Target })
                    foreach (var attach in moved.With?.OfType<Attach>() ?? [])
                        if (attach.Attachment is ObjectSelector { Quantifier: Quantifier.Target } same && !ReferenceEquals(same, moved.Objects))
                            seen.Add(same);
        foreach (var root in roots)
            // An ability the effect grants or a token has ("gains '{t}: this creature fights another target creature'") chooses its targets when it's used.
            foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability && !later.Contains(x)))
                switch (node)
                {
                    // "Target permanent or suspended card", "target nonland permanent or suspended card": one target, of
                    // either kind - the parts name the same target. (Its parts then add no slots of their own.)
                    case Union { Conjunction: Connective.Or, Members: [ObjectSelector { Quantifier: Quantifier.Target, Binding: { } shared } first, _, ..] } either
                        when either.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Target } part && part.Binding == shared) && Fresh(node, shared):
                        yield return new TargetSlot(either, shared, first.UpTo, 1);
                        break;
                    // "Target opponent, creature an opponent controls, or planeswalker an opponent controls" under one name: a player or
                    // an object, one target too (All Will Be One had only the opponent to choose).
                    case Union { Conjunction: Connective.Or, Members: [PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: { } named }, _, ..] } playerOr
                        when playerOr.Members.Skip(1).All(x => x is ObjectSelector { Quantifier: Quantifier.Target } part && part.Binding == named) && Fresh(node, named):
                        yield return new TargetSlot(playerOr, named, false, 1);
                        break;
                    // "Counter target activated ability, triggered ability, or noncreature spell", "deals 7 damage to target opponent,
                    // creature an opponent controls, or planeswalker an opponent controls": one target of any of the kinds, though the
                    // parts carry no name. The parts are this slot's, not slots of their own.
                    case Union { Conjunction: Connective.Or, Members: [_, _, ..] } anyOf
                        when anyOf.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Target, Binding: null, Count: null or Fixed { Value: 1 } } or PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: null })
                             && anyOf.Members.All(x => !seen.Contains(x)) && Fresh(node, null):
                        foreach (var part in anyOf.Members)
                            seen.Add(part);
                        yield return new TargetSlot(anyOf, null, anyOf.Members.OfType<ObjectSelector>().Any(x => x.UpTo), 1);
                        break;
                    case ObjectSelector { Quantifier: Quantifier.Target } objects when Fresh(node, objects.Binding):
                        // "Any number of target artifact cards from target player's graveyard": the player is chosen first, the
                        // cards from among theirs.
                        if (objects.Filter?.Zone?.Owner is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } owner && Fresh(owner, owner.Binding))
                            yield return new TargetSlot(owner, owner.Binding, owner.UpTo == true, 1);
                        // "Up to x target cards from your graveyard, where x is the number of black permanents target opponent controls" (Reap):
                        // there is nothing to count before the player is chosen.
                        if (defined.TryGetValue(objects, out var countedBy))
                            foreach (var counted in MTGRulesIR.Lowering.NodeWalker.Nodes(countedBy).OfType<PlayerSelector>().Where(x => x.Kind is PlayerKind.TargetPlayer or PlayerKind.TargetOpponent))
                                if (Fresh(counted, counted.Binding))
                                    yield return new TargetSlot(counted, counted.Binding, counted.UpTo == true, 1);
                        // "Each of one or two target creatures": up to two, at least one.
                        yield return new TargetSlot(objects, objects.Binding, objects.UpTo || objects.Count is Special { Kind: "AnyNumber" },
                            objects.Count switch { Special { Kind: "AnyNumber" or "OneOrMore" } => int.MaxValue, Special { Kind: "OneOrTwo" } => 2, Special { Kind: "OneTwoOrThree" } => 3, Fixed { Value: var n } => n, _ => 1 },
                            objects.Count is Variable { Name: "X" or "x" } variable ? defined.GetValueOrDefault(objects) ?? variable
                            // "Choose target creature, then another target creature for each time this spell was kicked": counted as it's cast. "Up to twice x target cards" too.
                            : objects.Count is Arithmetic or CountOf or Special { Kind: "TimesKicked" or "TwiceX" } ? objects.Count
                            : dividedAmong.GetValueOrDefault(objects),
                            // "Target creature of an opponent's choice": that player picks.
                            choosers.GetValueOrDefault(objects) ?? objects.Filter?.With?.OfType<ChosenBy>().FirstOrDefault()?.Player,
                            xInFilter.GetValueOrDefault(objects), shares.GetValueOrDefault(objects));
                        break;
                    case KeywordAction { Actions: [{ Keyword: "Earthbend" }, ..] } when Fresh(KeywordActions.EarthbendTarget, null):
                        yield return new TargetSlot(KeywordActions.EarthbendTarget, null, false, 1);
                        break;
                    // "Earthbend 1, then earthbend 1" (Dai Li Agents): a target for each, which may be the same land.
                    case KeywordAction { Actions: [{ Keyword: "Earthbend" }, ..] } when Fresh(KeywordActions.NextEarthbendTarget, null):
                        yield return new TargetSlot(KeywordActions.NextEarthbendTarget, null, false, 1);
                        break;
                    // "Distribute three +1/+1 counters among one, two, or three target creatures": one slot for up to that many.
                    case DistributeCounters { Targeted: true, Among: ObjectSelector among } distribute when Fresh(among, among.Binding):
                        // Each target gets at least one counter (601.2d): "four +1/+1 counters among any number of target creatures"
                        // takes four at most (Verdurous Gearhulk).
                        // "Among up to two target creatures", "among any number of target creatures": as few as none.
                        yield return new TargetSlot(among, among.Binding, distribute.Range == "AnyNumber" || distribute.Range?.StartsWith("UpTo", StringComparison.Ordinal) == true || dividedAmong.ContainsKey(among), Math.Min(distribute.Range switch { "OneOrTwo" or "UpToTwo" => 2, "OneTwoOrThree" or "UpToThree" => 3, "UpToFour" => 4, _ => int.MaxValue },
                            distribute.Counters?.Count is Fixed { Value: > 0 and var counters } ? counters : int.MaxValue), dividedAmong.GetValueOrDefault(among));
                        break;
                    case PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } player when Fresh(node, player.Binding):
                        yield return new TargetSlot(player, player.Binding, player.UpTo == true, 1);
                        break;
                }
    }

    /// <summary>
    /// The chosen targets by the slot they were chosen for: <paramref name="counts"/> says how many each slot took
    /// ("up to two target creatures" may take two, an "up to one" none); without it, one each in order.
    /// </summary>
    public static Dictionary<IrNode, ImmutableList<TargetRef>> BySlot(IReadOnlyList<TargetSlot> slots, IReadOnlyList<TargetRef> targets, IReadOnlyList<int> counts)
    {
        var bySelector = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        if (counts is null || counts.Count != slots.Count)
        {
            for (var i = 0; i < slots.Count && i < targets.Count; i++)
                bySelector[slots[i].Selector] = [targets[i]];
            return bySelector;
        }
        var at = 0;
        for (var i = 0; i < slots.Count; i++)
        {
            var taken = targets.Skip(at).Take(counts[i]).ToImmutableList();
            at += counts[i];
            if (taken.Count > 0)
                bySelector[slots[i].Selector] = taken;
        }
        return bySelector;
    }

    /// <summary>Whether a player may be the target a player selector's condition ("who …") describes; one the condition can't be judged for may.</summary>
    static bool Proviso(PlayerSelector selector, PlayerId player, EffectContext ctx) =>
        selector.Where is null || Conditions.Evaluate(selector.Where, ctx with { Subject = TargetRef.Of(player) }) != false;

    /// <summary>
    /// "Target instant spell, sorcery spell, activated ability, or triggered ability" written as a spell or ability of one of
    /// those qualities: the abilities as what they are on the stack, their qualities taken from those the spells are judged by.
    /// </summary>
    static ObjectFilter NamingAbilities(ObjectFilter filter)
    {
        static bool IsAbility(Term kind) => kind is { Value: nameof(ObjectKind.Ability), Vocabulary: nameof(ObjectKind) };
        static bool IsCategory(Qualifier quality) => quality is { Vocabulary: "AbilityCategory", Quality: "Activated" or "Triggered", Negated: false };
        if (filter?.Kinds?.Any(IsAbility) != true)
            return filter;
        var named = (filter.Qualifiers ?? []).Concat((filter.With ?? []).OfType<QualifierChoice>().SelectMany(x => x.Options)).Where(IsCategory).Select(x => x.Quality).Distinct().ToList();
        var with = (filter.With ?? []).Select(x => x is QualifierChoice choice ? choice with { Options = choice.Options.Where(o => !IsCategory(o)).ToList() } : x)
            .Where(x => x is not QualifierChoice { Options.Count: 0 }).ToList();
        return filter with
        {
            Kinds = [.. filter.Kinds.Where(x => !IsAbility(x)), new Term(named.Count == 1 ? $"{named[0]}Ability" : "ActivatedOrTriggeredAbility", "StackAbilityKind")],
            Qualifiers = filter.Qualifiers?.Where(x => !IsCategory(x)).ToList() is { Count: > 0 } others ? others : null,
            With = with.Count > 0 ? with : null,
        };
    }

    /// <summary>
    /// A spell is on the stack by the time its targets are chosen (601.2a, c): "return target instant or sorcery card from your graveyard to your
    /// hand", cast with flashback (Sorceress's Schemes), can't target itself. Asked while the card still lies where it's cast from. An ability
    /// such a card has of its own ("when you cycle this card, return target …") may.
    /// </summary>
    static bool CastFromThere(GameObject obj, TargetSlot slot) =>
        obj.Zone is not (Zone.Battlefield or Zone.Stack) && !obj.Card.IsPermanentCard
        && !obj.Card.Abilities.Where(x => x is not (SpellAbility or Mode)).Any(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(node => ReferenceEquals(node, slot.Selector)));

    /// <summary>What may be chosen for a slot: objects matching its filter in its zone, players for player targets, both for "any target".</summary>
    /// <param name="asTriggered">The zone-change count of what the trigger is about as it triggered, where its targets are checked again (<see cref="EffectContext.AsItWas"/>).</param>
    public static ImmutableList<TargetRef> Candidates(TargetSlot slot, Game game, PlayerId controller, ObjectId? source, int x = 0, Dictionary<IrNode, ImmutableList<TargetRef>> chosen = null, TargetRef? about = null, int amount = 0,
        ImmutableDictionary<string, ImmutableList<TargetRef>> bound = null, int asTriggered = -1)
    {
        var state = game.State;
        // "Target creature card with mana value x or less": judged with the x chosen; "target land that player
        // controls" after "choose target opponent": with the targets chosen before it; "whenever this creature deals
        // combat damage to a player, destroy target artifact that player controls": with what the trigger is about.
        // "Whenever this creature becomes untapped, … target permanent you control and target permanent an opponent controls
        // that shares a card type with it": a name bound to a target chosen before is that target, not what the trigger is about.
        // ("… with mana value less than or equal to their total power": what the trigger's own words name, first.)
        var earlier = bound is null ? new Dictionary<string, ImmutableList<TargetRef>>() : new Dictionary<string, ImmutableList<TargetRef>>(bound);
        foreach (var (node, picked) in chosen ?? [])
            if (((node as ObjectSelector)?.Binding ?? (node as PlayerSelector)?.Binding) is { } named)
                earlier[named] = picked;
        if (slot.XDefined is { } xDefinition)
            x = Quantities.Evaluate(xDefinition, new EffectContext(game, controller, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x,
                TriggerSubject: about, Last: about is { } counted ? [counted] : null, LastAmount: amount)) ?? x;
        var ctx = new EffectContext(game, controller, source, chosen ?? new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x,
            Bindings: earlier, TriggerSubject: about, Last: about is { } subject ? [subject] : null, LastAmount: amount) { SubjectAsTriggered = about is { IsObject: true } then && asTriggered >= 0 ? (then.Object.Value, asTriggered) : null };

        switch (slot.Selector)
        {
            // A player with shroud can't be a target, nor one with hexproof an opponent's.
            // "Target player dealt damage by this creature this turn", "target opponent previously dealt damage by it": only one
            // the condition holds for (one it can't judge is left a target).
            case PlayerSelector { Kind: PlayerKind.TargetOpponent } opponent:
                return state.OpponentsOf(controller).Where(p => Game.Targetable(state, p, controller, source, about is not null) && Proviso(opponent, p, ctx)).Select(TargetRef.Of).ToImmutableList();
            case PlayerSelector player:
                return state.PlayersInGame.Where(p => Game.Targetable(state, p, controller, source, about is not null) && Proviso(player, p, ctx)).Select(TargetRef.Of).ToImmutableList();
            // "Target player, planeswalker, or sliver creature" (Cautery Sliver): what each of them could be.
            case ObjectSelector { Filter: { With: { } listed } several } either when listed.Any(x => x is QualifiedKind { Kind: var kind } && (kind.Value == nameof(ObjectKind.Player) || kind.Vocabulary == "PlayerIdentity")):
                return Filters.Alternatives(several).SelectMany(one => Candidates(slot with { Selector = either with { Filter = one } }, game, controller, source, x, chosen, about, amount, bound, asTriggered)).Distinct().ToImmutableList();
            // "Target creature defending player controls" of a spell (Yare): there's no defending player outside combat (506.2).
            case ObjectSelector { Filter.Controller.Player: PlayerSelector { Kind: PlayerKind.DefendingPlayer } } when about is null && !Game.IsCombatStep(state.Step):
                return [];
            case ObjectSelector objects:
            {
                var filter = NamingAbilities(objects.Filter);
                List<TargetRef> candidates = [];
                // "Target activated ability", "target spell or ability": the abilities on the stack, and for the latter the spells too.
                if (filter?.Kinds?.Where(k => k.Vocabulary == "StackAbilityKind").ToList() is { Count: > 0 } abilityKinds)
                {
                    candidates.AddRange(game.StackAbilities(filter, ctx).Select(item => TargetRef.OfAbility(item.Id)));
                    // ("Target activated ability, triggered ability, or legendary spell", "target triggered ability or colorless spell":
                    // the spells the alternative names too.)
                    if (!abilityKinds.Any(k => k.Value.Contains("Spell")) && !filter.Kinds.Any(k => k is { Value: nameof(ObjectKind.Spell), Vocabulary: nameof(ObjectKind) }) && filter.With?.OfType<QualifiedKind>().Any(q => q.Kind.Value == nameof(ObjectKind.Spell)) != true)
                        return candidates.ToImmutableList();
                    filter = filter with { Kinds = filter.Kinds.Where(k => k.Vocabulary != "StackAbilityKind").Append(new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))).ToList() };
                }
                var anyTarget = filter?.Kinds?.Any(x => x.Value == nameof(ObjectKind.Any)) == true;
                bool IsPlayerKind(Term x) => x.Value == nameof(ObjectKind.Player) || x.Vocabulary == "PlayerIdentity";
                var playersToo = anyTarget || filter?.Kinds?.Any(IsPlayerKind) == true;
                var opponentsOnly = filter?.Qualifiers?.Any(q => q.Quality == "Opponent") == true || filter?.Kinds?.Any(x => x.Vocabulary == "PlayerIdentity" && x.Value == "Opponent") == true;

                // "Target opponent who has more life than you do", "who controls more creatures than you do", "any target that was dealt
                // damage this turn" (Needle Drop): only such players. "Any number of target players other than that player": not that one.
                var measured = filter?.With?.Where(x => x is Compared or Satisfying or Related { Relation: Relation.OtherThan, To: PlayerSelector }).ToList() is { Count: > 0 } comparisons ? new ObjectFilter(With: [.. comparisons]) : null;
                // "That player chooses target player who controls more creatures than they do and is their opponent": an opponent of the player the ability is about, who chooses.
                var chooser = filter?.Qualifiers?.Any(q => q is { Vocabulary: "TargetPlayerProviso", Quality: "IsTheirOpponent" }) == true && about is { IsPlayer: true } theirs ? theirs.Player.Value : controller;
                if (playersToo)
                    candidates.AddRange(state.PlayersInGame.Where(p => (!opponentsOnly || p != controller) && (chooser == controller || p != chooser) && Game.Targetable(state, p, chooser, source, about is not null) && (measured is null || Resolver.PlayerFilterMatches(measured, p, ctx))).Select(TargetRef.Of));

                var objectKinds = filter?.Kinds?.Where(x => !IsPlayerKind(x)).ToList();
                var objectFilter = anyTarget
                    // Keep the filter's own predicates ("any target that was dealt damage this turn", Needle Drop).
                    ? filter with { Kinds = [new Term("Creature", "CardType"), new Term("Planeswalker", "CardType"), new Term("Battle", "CardType")] }
                    : playersToo ? filter with { Kinds = objectKinds } : filter;

                var otherThan = slot.OtherThan is { } dealer && Resolver.Objects(dealer, ctx) is [var dealing] ? dealing : source;
                if (!playersToo || anyTarget || objectKinds is { Count: > 0 })
                    foreach (var obj in Resolver.Candidates(objectFilter, ctx))
                        if (Filters.Matches(state, objectFilter, obj, controller, source, objects.Other && !slot.AfterAnother ? otherThan : null, ctx: ctx) && !Protected(state, obj, controller, source, about is not null)
                            && !BarredFromOnlyKind(state, obj, objectFilter)
                            // "Whenever a creature you control … dies, … return up to one other target creature card from your graveyard" (Illicit
                            // Masquerade): other than that creature; what says so lies in no graveyard itself.
                            && !(objects.Other && obj.Zone == Zone.Graveyard && about?.Object == obj.Id)
                            && !(obj.Id == source && CastFromThere(obj, slot)))
                            candidates.Add(TargetRef.Of(obj.Id));

                return candidates.ToImmutableList();
            }
            // "Target permanent or suspended card": what either part could be.
            case Union either:
                return either.Members.SelectMany(part => Candidates(slot with { Selector = part }, game, controller, source, x, chosen, about, amount)).Distinct().ToImmutableList();
            default:
                return [];
        }
    }

    /// <summary>
    /// "This creature can't be the target of spells that can target only walls or of abilities that can target only walls": a target
    /// slot that names only that creature type (a CantBeTargeted rule of the object's with a "TargetingOnly" qualifier of the type).
    /// </summary>
    static bool BarredFromOnlyKind(GameState state, GameObject obj, ObjectFilter filter)
    {
        if (filter?.Kinds is not [{ Vocabulary: "CreatureType", Value: var only }])
            return false;
        foreach (var (effect, holder) in Characteristics.ActiveStatics(state))
            if (holder.Id == obj.Id && effect is CantBeTargeted { Objects: null or Self, ByQualifiers: { } qualifiers } && qualifiers.Any(q => q.Vocabulary == "TargetingOnly" && q.Quality == only))
                return true;
        return false;
    }

    /// <summary>Whether nothing about the permanent (hexproof, shroud, protection, "can't be the target of") keeps a card of the player's from aiming at it. For the bots, which weigh cards still in hand.</summary>
    public static bool CouldTarget(GameState state, GameObject obj, PlayerId by, ObjectId? source) => !Protected(state, obj, by, source);

    static bool Protected(GameState state, GameObject obj, PlayerId by, ObjectId? source, bool triggered = false)
    {
        var traits = Characteristics.Of(state, obj);
        var targeter = source is { } targeting ? state.Object(targeting) : null;
        // Protection, ward, shroud and hexproof are a permanent's: a card's in a graveyard don't work there (Reanimate at a
        // Spirit of the Night, protection from black). Restrictions effects place ("cards in graveyards can't be the
        // targets of spells") still hold.
        var permanent = obj.Zone == Zone.Battlefield;
        if (targeter is not null && (permanent && (Keywords.ProtectedFrom(state, obj, traits, targeter) || WardedFrom(state, obj, targeter)) || traits.Restrictions.Any(x => x.StartsWith("BeTargetedBy|") && Barred(state, x, obj, targeter))))
            return true;
        // "Can't be the target of spells" leaves abilities free to target it, and the other way round.
        var kind = targeter is null || IsSpell(targeter) ? "BeTargetedBySpells" : "BeTargetedByAbilities";
        // "Can be the target of spells and abilities you control as though it didn't have hexproof", "… shroud": for that player.
        // A hexproof from a quality is a hexproof ability, so it gives way too.
        bool Despite(string keyword) => traits.Restrictions.Contains(Characteristics.TargetableBy("TargetableDespite" + keyword, by));
        return permanent && traits.HasKeyword("Shroud") && !Despite("Shroud") || traits.Cant("BeTargeted") || traits.Cant(kind) || !triggered && traits.Cant(Characteristics.TargetedBySpellsOrActivated)
            || (permanent && (traits.Keywords.Contains("Hexproof") || HexproofFrom(state, obj, traits, targeter)) && !Despite("Hexproof") || traits.Cant(Characteristics.ByOpponents) || traits.Cant(kind + "OfOpponents")) && obj.Controller != by
            // "Target creature can't be the target of spells or abilities your opponents control" (Vines of Vastwood) said of an opponent's: of their own.
            || state.PlayersInGame.Any(you => you != by && you != obj.Controller && (traits.Cant(Characteristics.TargetableBy(Characteristics.ByOpponents, you)) || traits.Cant(Characteristics.TargetableBy(kind + "OfOpponents", you))));
    }

    /// <summary>
    /// "Hexproof from black": black spells, and abilities from black sources, can't target it (of an opponent's, which
    /// the caller judges); "hexproof from planeswalkers", "from instants", "from monocolored", "from each of its colors" likewise.
    /// </summary>
    static bool HexproofFrom(GameState state, GameObject obj, Characteristics traits, GameObject targeter)
    {
        if (targeter is null)
            return false;
        Characteristics theirs = null;
        foreach (var keyword in traits.Keywords)
            if (keyword.StartsWith(KeywordAbilities.HexproofFrom, StringComparison.Ordinal)
                && Keywords.QualityCovers(state, keyword[KeywordAbilities.HexproofFrom.Length..], targeter, theirs ??= Characteristics.Of(state, targeter), obj.Controller, obj, traits))
                return true;
        return false;
    }

    /// <summary>
    /// A one-shot "can't be the targets of blue spells your opponents control this turn", held as a restriction that
    /// spells itself out: "BeTargetedBy|Opponents|Spells|Blue" (see the interpreter's CantBeTargeted).
    /// </summary>
    public static bool Barred(GameState state, string restriction, GameObject obj, GameObject targeter)
    {
        var parts = restriction.Split('|');
        if (parts.Length != 4 || parts[1] == "Opponents" && targeter.Controller == obj.Controller)
            return false;
        var qualifiers = parts[3].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.StartsWith('!') ? new Qualifier(x[1..], true) : new Qualifier(x)).ToList();
        return QualifiedBy(state, parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries), qualifiers, targeter);
    }

    /// <summary>
    /// Whether what targets is a spell rather than an ability of <paramref name="targeter"/>: it is on the stack, or
    /// its targets are being looked for as it is cast (an instant, sorcery or aura card not yet there).
    /// </summary>
    static bool IsSpell(GameObject targeter) =>
        targeter.Zone == Zone.Stack || targeter.Zone != Zone.Battlefield && (!targeter.Card.IsPermanentCard || targeter.Card.IsAura);

    /// <summary>Whether the targeting spell, or the source of the targeting ability, is one the qualified rule speaks of.</summary>
    static bool QualifiedBy(GameState state, IReadOnlyList<string> by, IReadOnlyList<Qualifier> qualifiers, GameObject targeter)
    {
        var isSpell = IsSpell(targeter);
        if (by.Count > 0 && !by.Any(x => x is "SpellsOrAbilities" || (isSpell ? x is "Spells" or "Spell" : x is "Abilities" or "Ability")))
            return false;
        var relevant = qualifiers.Where(q => q.Quality.StartsWith("From") != isSpell).ToList();
        if (relevant.Count == 0)
            relevant = qualifiers.ToList();
        var traits = Characteristics.Of(state, targeter);
        return relevant.All(q => QualityFits(q.Quality.StartsWith("From") ? q.Quality[4..] : q.Quality, targeter, traits) != q.Negated);
    }

    /// <summary>
    /// "Can't be the target of nongreen spells or abilities from nongreen sources", "enchanted creature can't be the target of
    /// abilities from artifact sources": a standing rule whose qualifiers describe the targeting spell, or (the "from" ones) the
    /// source of the targeting ability.
    /// </summary>
    static bool WardedFrom(GameState state, GameObject obj, GameObject targeter)
    {
        foreach (var (effect, holder) in Characteristics.ActiveStatics(state))
        {
            if (effect is not CantBeTargeted { ByQualifiers: { Count: > 0 } qualifiers } rule || qualifiers.Any(q => q.Vocabulary == "TargetingOnly"))
                continue;
            var covers = rule.Objects switch
            {
                null or Self => obj.Id == holder.Id,
                // "Enchanted creature": what the rule's source is attached to.
                ObjectSelector { Quantifier: Quantifier.Attached } => holder.AttachedTo == obj.Id,
                ObjectSelector selector => Filters.Matches(state, selector.Filter, obj, holder.Controller, holder.Id, selector.Other ? holder.Id : null),
                _ => false,
            };
            if (!covers)
                continue;
            // "… of black or red spells your opponents control": not of its controller's own.
            if (rule.Controller is not null && targeter.Controller == holder.Controller)
                continue;
            if (QualifiedBy(state, rule.By ?? [], qualifiers, targeter))
                return true;
        }
        return false;
    }

    static bool QualityFits(string quality, GameObject obj, Characteristics traits) =>
        Colors.OfName(quality) is { } color ? traits.Colors.Contains(color)
            : quality == "Colorless" ? traits.Colors.Count == 0
            : traits.Types.Contains(quality) || traits.Subtypes.Contains(quality) || obj.Card.Types.Contains(quality) || obj.Card.Subtypes.Contains(quality);
}
