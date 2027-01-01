namespace MTGEngine.Core;

/// <summary>Quantities as numbers in the game now; null when the engine can't evaluate one.</summary>
public static class Quantities
{
    /// <summary>
    /// What "each other" is other than in the count of a pump: the creature it's given to ("each legendary creature you control gets
    /// +1/+1 for each other legendary creature you control", "enchanted creature gets … for each other creature you control"), or
    /// null for its source: of itself, and of an aura or equipment that counts its own kind (Ancestral Mask).
    /// </summary>
    public static ObjectId? OtherThan(Pump pump, ObjectId pumped) =>
        pump.Objects is null or Self
        || pump is { Objects: ObjectSelector { Quantifier: Quantifier.Attached }, PerEach: CountOf { Of: ObjectSelector { Filter.Kinds: { } counted } } } && counted.Any(x => x.Value is "Enchantment" or "Artifact" or "Aura" or "Equipment")
            ? null : pumped;

    /// <summary>Colors among the objects named by a selector, in color order.</summary>
    internal static IEnumerable<Color> ColorsAmong(Selector among, EffectContext ctx)
    {
        var colors = Resolver.Objects(among, ctx).Select(ctx.State.Object).OfType<GameObject>()
            .SelectMany(x => Characteristics.Of(ctx.State, x).Colors).ToHashSet();
        return Colors.All.Where(colors.Contains);
    }

    static readonly ImmutableHashSet<string> _basicLandTypes = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    /// <summary>A mana cost as a value: the same symbols in any order are the same cost.</summary>
    static string CostKey(ManaCost cost) =>
        string.Join("|", cost.Generic, cost.X, cost.Colorless, cost.Snow, cost.Life,
            string.Join(",", (cost.Colored ?? ImmutableDictionary<Color, int>.Empty).Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => $"{x.Key}{x.Value}")),
            string.Join(",", (cost.Hybrid ?? []).Select(x => string.Concat(x.OrderBy(c => c))).Order()),
            string.Join(",", cost.TwoOrColors.Order()),
            string.Join(",", cost.Phyrexians.Select(x => string.Concat(x.OrderBy(c => c))).Order()));
    static readonly ImmutableHashSet<string> _permanentTypes = ["Artifact", "Battle", "Creature", "Enchantment", "Land", "Planeswalker"];

    static readonly string[] _partyRoles = ["Cleric", "Rogue", "Warrior", "Wizard"];

    /// <summary>The most party roles the creatures can fill, each creature filling one.</summary>
    static int PartySize(List<Characteristics> creatures)
    {
        int Best(int role, HashSet<int> used)
        {
            if (role == _partyRoles.Length)
                return 0;
            var best = Best(role + 1, used);
            for (var i = 0; i < creatures.Count; i++)
                if (!used.Contains(i) && (creatures[i].Subtypes.Contains(_partyRoles[role]) || creatures[i].HasKeyword("Changeling")))
                {
                    used.Add(i);
                    best = Math.Max(best, 1 + Best(role + 1, used));
                    used.Remove(i);
                }
            return best;
        }
        return Best(0, []);
    }

    /// <summary>Whether damage dealt is of the kind a tally counts: "noncombat damage dealt to your opponents this turn".</summary>
    static bool OfKind(DamageOrLifeTotal tally, DamageDealt dealt) =>
        tally.Kind switch { "Combat" => dealt.Combat, "Noncombat" => !dealt.Combat, _ => true };

    /// <summary>
    /// "For each aura you controlled that was attached to it", "if an aura you controlled was attached to it", read once "it"
    /// has left the battlefield: what was attached to it as it left (GameState.AttachedAsItLeft), each as it was then. Null
    /// where the selector names no such object, or it's still on the battlefield.
    /// </summary>
    internal static int? AttachedAsItLeft(Selector of, EffectContext ctx)
    {
        if (of is not ObjectSelector { Filter: { With: { } with } filter } || with.OfType<Related>().FirstOrDefault(r => r is { Relation: Relation.AttachedTo, To: Reference or ObjectSelector }) is not { } onIt)
            return null;
        var hosts = Resolver.Objects(onIt.To, ctx);
        if (hosts.Count == 0 || hosts.Any(id => ctx.State.Object(id) is { Zone: Zone.Battlefield }))
            return null;
        var rest = filter with { With = with.Where(x => !ReferenceEquals(x, onIt)).ToList(), Zone = null };
        return hosts.SelectMany(ctx.State.AttachedAsItLeft).Count(was => Filters.Matches(ctx.State, rest, was, ctx.Controller, ctx.Source, ctx: ctx));
    }

    /// <summary>
    /// "Sacrifice any number of other creatures, then exile the top x cards of your library, where x is their total power":
    /// a permanent that has just left the battlefield counts as it last was there, counters and all (and a token that has
    /// ceased to exist counts too).
    /// </summary>
    static GameObject TotaledAsItWas(ObjectId id, string characteristic, GameState state)
    {
        var obj = state.Object(id);
        if (characteristic is not ("Power" or "Toughness"))
            return obj;
        if (obj is null)
            return state.LastKnownOf(id);
        return obj.Zone != Zone.Battlefield && state.LastKnownOf(id) is { } known && known.ZoneChangeCount == obj.ZoneChangeCount - 1 ? known : obj;
    }

    /// <summary>The least of "two or more" … "five or more" (Special "TwoOrMore" …), or null for any other kind.</summary>
    public static int? AtLeast(string kind) => kind switch
    {
        "TwoOrMore" => 2,
        "ThreeOrMore" => 3,
        "FourOrMore" => 4,
        "FiveOrMore" => 5,
        _ => null,
    };

    /// <summary>How many times the ability resolving now has resolved this turn, this time included (by its source otherwise).</summary>
    internal static int TimesResolved(EffectContext ctx)
    {
        if (ctx.Source is not { } source)
            return 0;
        var counts = ctx.State.AbilityResolutionsThisTurn;
        if (counts is null)
            return 0;
        if (ctx.Game is { } game && ctx.State.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Source: { } itemSource } item && itemSource == source)
            return counts.GetValueOrDefault(GameState.ResolutionKey(item));
        var prefix = $"{source.Value}:";
        return counts.Where(x => x.Key.StartsWith(prefix, StringComparison.Ordinal)).Sum(x => x.Value);
    }

    public static int? Evaluate(Quantity quantity, EffectContext ctx)
    {
        switch (quantity)
        {
            case null:
                return 1;
            case Fixed fixedValue:
                return fixedValue.Value;
            case Variable { Name: "X" or "x" }:
                return ctx.X;
            // "For each creature it devoured": counted as it entered (Game.EnterBattlefield).
            // "The amount of mana spent to cast this creature" read as a count of mana spent (Mockingbird's copy was limited to
            // mana value 0, and no creature was offered).
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.ManaSpent) }], With: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, Controller: null } } }:
                return Evaluate(new AmountOfManaSpent(new Self()), ctx);
            case CountOf { Of: ObjectSelector { Filter.With: { } eaten } eatenOf } when eaten.OfType<Related>().Any(r => r.Relation == Relation.DevouredBy):
            {
                if (ctx.Source is not { } devourer || ctx.State.Object(devourer) is not { } eater)
                    return 0;
                // "The number of goblins it devoured": those of the creatures it devoured that fit, as they last were.
                if (eatenOf.Filter is { Kinds: { Count: > 0 } eatenKinds } && !eatenKinds.All(k => k.Value == "Creature") && eater.Chosen("DevouredIds") is { } ids)
                    return ids.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => ctx.State.LastKnownOf(new ObjectId(int.Parse(x))) ?? ctx.State.Object(new ObjectId(int.Parse(x))))
                        .Count(x => x is not null && Filters.Matches(ctx.State, eatenOf.Filter with { With = null, Zone = null }, x, ctx.Controller, devourer));
                return int.TryParse(eater.Chosen("Devoured"), out var devoured) ? devoured : 0;
            }
            // "Reveal cards … until you reveal an artifact card. Put that card onto the battlefield and the rest on the bottom …. Deals damage to you equal to the
            // number of cards revealed this way" (Audacious Reshapers, Madcap Experiment): all of them, each judged as the card it was in the library.
            case CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter: { Qualifiers: [{ Quality: "RevealedThisWay", Negated: false }, ..] shown } shownFilter } }
                when !shown.Any(q => q.Vocabulary == "Distinction") && ctx.Bindings?.GetValueOrDefault(Interpreter.RevealedThisWay) is { Count: > 0 } turnedUp:
                return turnedUp.Count(x => x.IsObject && ctx.State.Object(x.Object.Value) is { } card && Resolver.PoolMatches(shownFilter, card.Zone == Zone.Battlefield ? card with { Zone = Zone.Library } : card, ctx));
            // "For each spell and ability countered this way" (Glen Elendra's Answer): the abilities among them.
            case CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: { } counteredKinds, Qualifiers: [{ Quality: "CounteredThisWay" }] } } } when counteredKinds.Any(k => k.Value == nameof(ObjectKind.Ability)):
                return (ctx.Last ?? []).Count(x => x.IsAbility || x.IsObject && ctx.State.Object(x.Object.Value) is not { Zone: Zone.Stack } && counteredKinds.Any(k => k.Value == nameof(ObjectKind.Spell)));
            // "For each poison counter your opponents have": counters players have; "they have" is the player the ability is about.
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Counter) }], Controller: { Relation: "Has", Player: { } havers } } } had }:
            {
                var kind = had.Filter.Qualifiers?.FirstOrDefault(q => q.Vocabulary == "CounterKind")?.Quality;
                IEnumerable<PlayerId> players = havers is Self
                    ? (ctx.TriggerSubject is { IsPlayer: true } about ? [about.Player.Value] : ctx.Last?.Where(x => x.IsPlayer).Select(x => x.Player.Value) ?? [])
                    : Resolver.Players(havers, ctx);
                return players.Distinct().Sum(p => ctx.State.Player(p).CountersOf(kind));
            }
            // "For each storage counter removed this way", "the number of aim counters removed this way": what the cost or the step took.
            // "For each +1/+1 counter you've put on creatures under your control this turn": the counters put this turn, on what
            // the "on" names as it is or last was.
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Counter) }], Qualifiers: { } putThisTurn } putFilter } }
                when putThisTurn.Any(q => q is { Vocabulary: "History", Quality: "PutThisTurn" }):
            {
                var putKind = putThisTurn.FirstOrDefault(q => q.Vocabulary == "CounterKind")?.Quality;
                var onto = putFilter.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.On)?.To as ObjectSelector;
                var events = ctx.State.ThisTurnEventList.ToList();
                // (Whoever controls it now: under your control as the counter was put on it. One that changed hands since was its owner's,
                // unless the turn says otherwise.)
                GameObject AsItWas(GameObject given, int at) => events.Skip(at).Any(x => x is ControlChanged later && later.Object == given.Id)
                    ? given with { Controller = events.Take(at).Reverse().Select(x => x is ControlChanged sooner && sooner.Object == given.Id ? sooner.Controller : (PlayerId?)null).FirstOrDefault(x => x is not null) ?? given.Owner } : given;
                return events.Select((x, i) => (Put: x as CountersChanged, At: i))
                    .Where(x => x.Put is { Delta: > 0 } put && (putKind is null || put.Kind == putKind) && (put.By is null || put.By == ctx.Controller)
                        && (onto is null || (ctx.State.Object(put.Object) ?? ctx.State.LastKnownOf(put.Object)) is { } given
                            && Filters.Matches(ctx.State, (onto.Filter ?? new ObjectFilter()) with { Zone = null }, AsItWas(given, x.At) with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx)))
                    .Sum(x => x.Put.Delta);
            }
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Counter) }], Qualifiers: { } removedThisWay } } }
                when removedThisWay.Any(q => q is { Vocabulary: "AffectedThisWay", Quality: "RemovedThisWay" }):
                return ctx.Source is { } remover && int.TryParse((ctx.State.Object(remover) ?? ctx.State.LastKnownOf(remover))?.Chosen(Game.CountersRemoved), out var removedCount) ? removedCount : ctx.LastAmount;
            case CountOf { Of: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Counter) }] } counters }:
            {
                var kind = counters.Filter.Qualifiers?.FirstOrDefault(q => q.Vocabulary == "CounterKind")?.Quality;
                var on = counters.Filter.With?.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.On)?.To;
                // "The number of poison counters on that player": a player's counters.
                if (on is PlayerSelector having)
                    return Resolver.Players(having, ctx).Distinct().Sum(p => ctx.State.Player(p).CountersOf(kind));
                // The same of a player named before ("they get a number of poison counters equal to the difference").
                if (on is Reference { Text: "that player" } && Resolver.Players(on, ctx) is { Count: > 0 } named)
                    return named.Distinct().Sum(p => ctx.State.Player(p).CountersOf(kind));
                var holders = on is null ? ctx.State.Battlefield.Select(x => x.Id).ToImmutableList() : Resolver.Objects(on, ctx);
                // (Of a token that died, which has ceased to exist: as it last was.)
                if (holders.Count == 0 && on is Self && ctx.Source is { } ceased && ctx.State.LastKnownOf(ceased) is not null)
                    holders = [ceased];
                int Count(GameObject x) => kind is null ? x.CountersInAll : x.CountersOf(kind);
                // "This token's power and toughness are each equal to the number of slime counters on Gutter Grime": none once that has
                // left the battlefield, and what comes back is another one.
                if (on is Creator)
                    return holders.Where(id => ctx.State.Object(ctx.Source.Value).Chosen("CreatedWith") == Interpreter.MakerNote(ctx.State, id, false)).Select(ctx.State.Object).Where(x => x.Zone == Zone.Battlefield).Sum(Count);
                // "The number of +1/+1 counters on this creature" as it dies: as it last was on the battlefield. A card that has
                // counters where it is now ("the number of voyage counters on it", exiled) was given them there: those.
                return holders.Select(id => ctx.State.Object(id) is { } live && (live.Zone == Zone.Battlefield || Count(live) > 0) ? live : ctx.State.LastKnownOf(id) ?? ctx.State.Object(id)).Where(x => x is not null)
                    .Sum(Count);
            }
            // "The number of creatures in your party": up to one each of cleric, rogue, warrior and wizard.
            case CountOf { Of: ObjectSelector { Filter.With: { } with } party } when with.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.InPartyOf) is { } inParty:
            {
                var players = Resolver.Players(inParty.To, ctx);
                return players.Sum(player => PartySize(ctx.State.Battlefield.Where(x => x.Controller == player).Select(x => Characteristics.Of(ctx.State, x)).Where(x => x.IsCreature).ToList()));
            }
            // Strive: "for each target beyond the first", of the targets chosen as the spell is cast.
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Target) }], Qualifiers: [{ Quality: nameof(Distinction.BeyondTheFirst) }] } } }:
                return Math.Max(0, ctx.TargetsBySelector.Values.Sum(x => x.Count) - 1);
            // "Spells you cast cost {1} less to cast for each target": every target chosen, once for each time it's chosen.
            // "Costs {1} less to cast for each creature it targets": the different creatures among them.
            case CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Target) }] } aimedAt } }:
            {
                var chosen = ctx.TargetsBySelector.Values.SelectMany(x => x).ToList();
                if (aimedAt is { Qualifiers: null or { Count: 0 }, With: null or { Count: 0 } })
                    return chosen.Count;
                var rest = aimedAt with { Kinds = null };
                return chosen.Where(x => x.IsObject).Select(x => x.Object.Value).Distinct()
                    .Count(id => ctx.State.Object(id) is { } aimed && Filters.Matches(ctx.State, rest, aimed, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "For each creature blocking it beyond the first": the blockers, less one.
            case CountOf { Of: ObjectSelector { Filter: { Qualifiers: { } beyond } blocking } blockers } when beyond.Any(q => q.Quality == nameof(Distinction.BeyondTheFirst)):
                return Math.Max(0, Resolver.Objects(blockers with { Filter = blocking with { Qualifiers = [.. beyond.Where(q => q.Quality != nameof(Distinction.BeyondTheFirst))] } }, ctx).Count - 1);
            // "The number of cards you've drawn this turn", "other spells you've cast this turn", "permanents you've sacrificed this turn".
            case CountOf { Of: ObjectSelector { Filter.With: { } with } acted } when with.OfType<ActedOn>().FirstOrDefault() is { Span: "ThisTurn" or null } actedOn:
            {
                var players = Resolver.Players(actedOn.By, ctx).ToHashSet();
                var rest = acted.Filter with { Kinds = null, Zone = null, With = with.Where(x => x is not ActedOn).ToList() };
                // "Each spell a player casts costs {1} more for each other spell that player has cast this turn" (Damping Sphere): other than the
                // one being priced, which isn't cast yet; the Sphere itself is one.
                if (ctx.Pricing && actedOn.Action == "Cast")
                    (acted, rest) = (acted with { Other = false }, rest with { Qualifiers = rest.Qualifiers?.Where(x => x is not { Quality: nameof(Distinction.Other), Negated: false }).ToList() });
                // (A permanent sacrificed is judged as it last was: a token has ceased to exist.)
                bool Fits(ObjectId? id) =>
                    id is { } some && ((actedOn.Action == "Sacrificed" ? ctx.State.LastKnownOf(some) : null) ?? ctx.State.Object(some)) is { } obj && !(acted.Other && some == ctx.Source)
                    && Filters.Matches(ctx.State, rest, obj with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx);
                var events = ctx.State.ThisTurnEventList;
                return actedOn.Action switch
                {
                    "Cast" => events.OfType<SpellCast>().Count(x => players.Contains(x.Item.Controller) && ctx.State.AsCast(x) is { } spell && !(acted.Other && spell.Id == ctx.Source)
                        && Filters.Matches(ctx.State, rest, spell with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx)),
                    "Drawn" => events.OfType<Drew>().Count(x => players.Contains(x.Player) && x.Card is not null),
                    "Discarded" or "CycledOrDiscarded" => events.OfType<Discarded>().Count(x => players.Contains(x.Player) && Fits(x.Card)),
                    "Sacrificed" => events.OfType<Sacrificed>().Count(x => players.Contains(x.Player) && Fits(x.Object)),
                    // "The number of times you descended this turn": permanent cards put into your graveyard from anywhere.
                    "Descended" => events.OfType<ZoneMoved>().Count(x => x.To == Zone.Graveyard && ctx.State.Object(x.Object) is { } card && players.Contains(card.Owner) && card.Card.IsPermanentCard && !card.IsToken),
                    // "The number of artifacts that were put into graveyards from the battlefield this turn": each as it last was there, tokens too.
                    "PutIntoAGraveyardFromTheBattlefield" => events.OfType<ZoneMoved>().Count(x => x.From == Zone.Battlefield && x.To == Zone.Graveyard
                        && (ctx.State.Object(x.Object) ?? ctx.State.LastKnownOf(x.Object)) is { } buried
                        && Filters.Matches(ctx.State, rest with { Kinds = acted.Filter.Kinds }, (ctx.State.LastKnownOf(x.Object) ?? buried) with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx)),
                    // "The number of cards that were put into target player's graveyard from their library this turn" (Cruel Calculations),
                    // "from your hand or library", "from anywhere": cards, and so no tokens.
                    "PutIntoAGraveyardFromLibrary" or "PutIntoAGraveyardFromHandOrLibrary" or "PutIntoAGraveyardFromAnywhere" => events.OfType<ZoneMoved>().Count(x =>
                        x.To == Zone.Graveyard
                        && (x.From == Zone.Library || x.From == Zone.Hand && actedOn.Action == "PutIntoAGraveyardFromHandOrLibrary" || actedOn.Action == "PutIntoAGraveyardFromAnywhere")
                        && (ctx.State.Object(x.Object) ?? ctx.State.LastKnownOf(x.Object)) is { IsToken: false } put && players.Contains(put.Owner)),
                    _ => null,
                };
            }
            // "For each zubera that died this turn", "the number of creatures that died this turn": each creature put into a graveyard
            // from the battlefield this turn, as it last was there (a filter with no zone would ask the battlefield, where none of
            // them is any longer).
            // "Each creature put into your graveyard from the battlefield this turn" (Asmira, Fresh Meat): tokens too, and those that have
            // left the graveyard since, by whose graveyard it was.
            case CountOf { Of: ObjectSelector { Filter: { Zone: null or { Zone: "Graveyard", Owner: not null }, With: { } with } died } dying }
                when with.Any(x => x is Satisfying { Condition: Happened { Event: ObjectEvent { Subject: null, Events: ["Died"] }, Span: "ThisTurn" } }):
            {
                var rest = died with { Zone = null, With = with.Where(x => x is not Satisfying { Condition: Happened { Event: ObjectEvent { Subject: null, Events: ["Died"] } } }).ToList() };
                var whoseGraveyard = died.Zone?.Owner is { } graves ? Resolver.Players(graves, ctx).ToHashSet() : null;
                // "Each creature that died under your control this turn" (Callous Sell-Sword): those its controller had as they died.
                var diedUnder = with.OfType<Satisfying>().Select(x => x.Condition).OfType<Happened>().Select(x => x.Event).OfType<ObjectEvent>()
                    .FirstOrDefault(x => x.UnderControlOf is not null)?.UnderControlOf is { } underWhom ? Resolver.Players(underWhom, ctx).ToHashSet() : null;
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Count(x => x is { From: Zone.Battlefield, To: Zone.Graveyard }
                    && (ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)) is { } was && Characteristics.Of(ctx.State, was with { Zone = Zone.Battlefield }).IsCreature
                    && (diedUnder is null || diedUnder.Contains(was.Controller))
                    && (whoseGraveyard is null || whoseGraveyard.Contains(was.Owner))
                    && !(dying.Other && x.Object == ctx.Source)
                    && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "For each creature that attacked this turn" (Rowdy Research): each that did, those that have since left the battlefield too.
            case CountOf { Of: ObjectSelector { Filter: { Zone: null, With: { } with } fought } attacked }
                when with.Any(x => x is Satisfying { Condition: Happened { Event: ObjectEvent { Subject: null, UnderControlOf: null, Events: ["Attacked"] }, Span: "ThisTurn" } }):
            {
                var rest = fought with { With = with.Where(x => x is not Satisfying { Condition: Happened { Event: ObjectEvent { Subject: null, Events: ["Attacked"] } } }).ToList() };
                return ctx.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Attackers).Distinct().Count(id =>
                    (ctx.State.Object(id) is { Zone: Zone.Battlefield } there ? there : ctx.State.LastKnownOf(id)) is { } was
                    && !(attacked.Other && id == ctx.Source)
                    && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "For each creature that left the battlefield under your control this turn" (Kutzil's Flanker): each time one left, as it
            // last was there, wherever it went.
            case CountOf { Of: ObjectSelector { Filter: { Zone: null, With: { } with } goneFilter } }
                when with.OfType<Satisfying>().FirstOrDefault(x => x.Condition is Happened { Span: "ThisTurn", Event: ObjectEvent { Subject: null, Events: ["LeftTheBattlefield"] } }) is { } leftThisTurn:
            {
                var leftUnder = ((ObjectEvent)((Happened)leftThisTurn.Condition).Event).UnderControlOf is { } underTheirs ? Resolver.Players(underTheirs, ctx).ToHashSet() : null;
                var rest = goneFilter with { With = with.Where(x => !ReferenceEquals(x, leftThisTurn)).ToList() };
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Count(x => x.From == Zone.Battlefield
                    && (ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)) is { } was && (leftUnder is null || leftUnder.Contains(x.LeftController ?? was.Owner))
                    && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "For each creature you controlled that dealt combat damage to a player this turn" (Excess): each such source once, as it
            // is or last was on the battlefield, under the controller named, those that have left since too.
            case CountOf { Of: ObjectSelector { Filter: { Zone: null, With: { } with } dealers } }
                when with.OfType<Satisfying>().FirstOrDefault(x => x.Condition is Happened { Span: "ThisTurn", Event: ObjectEvent { Subject: null, Events: ["DealtCombatDamageToAPlayer"], UnderControlOf: not null } }) is { } dealtCombat:
            {
                var under = Resolver.Players(((ObjectEvent)((Happened)dealtCombat.Condition).Event).UnderControlOf, ctx).ToHashSet();
                var rest = dealers with { With = with.Where(x => !ReferenceEquals(x, dealtCombat)).ToList() };
                return ctx.State.ThisTurnEventList.OfType<DamageDealt>().Where(x => x.Combat && x.Target.IsPlayer && x.Source is not null).Select(x => x.Source.Value).Distinct()
                    .Count(id => (ctx.State.Object(id) is { Zone: Zone.Battlefield } live ? live : ctx.State.LastKnownOf(id) ?? ctx.State.Object(id)) is { } was
                        && under.Contains(was.Controller)
                        && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "The number of untapped lands they controlled at the beginning of this turn": the permanents as the turn began,
            // under whoever controlled them and tapped or not as they were then, of a kind as they are now or last were.
            case CountOf { Of: ObjectSelector { Filter: { Qualifiers: { } atStart } startFilter } } when atStart.Any(q => q is { Vocabulary: "History", Quality: "AtBeginningOfTurn" }):
            {
                var startControllers = startFilter.Controller is { Relation: "Control", Player: { } startPlayer } ? Resolver.Players(startPlayer, ctx).ToHashSet() : null;
                var tapState = atStart.FirstOrDefault(q => q.Vocabulary == "TapState");
                var rest = startFilter with { Controller = null, Zone = null, Qualifiers = [.. atStart.Where(q => q.Vocabulary is not ("History" or "TapState"))] };
                return History.AtTurnStart(ctx.State).Count(x =>
                    (startControllers is null || startControllers.Contains(x.Controller))
                    && (tapState is null || x.Tapped == (tapState.Quality == "Tapped") != tapState.Negated)
                    && (ctx.State.Object(x.Object) is { Zone: Zone.Battlefield } live ? live : ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)) is { } was
                    && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            // "For each land you had enter the battlefield under your control this turn", "the number of creatures that entered
            // the battlefield under your control this turn": each time one entered, counting those that have left since (as
            // they last were), not only those still there.
            case CountOf { Of: ObjectSelector { Other: false, Filter: { With: { } with } enteredFilter } }
                when with.OfType<Satisfying>().FirstOrDefault(x => x.Condition is Happened { Span: "ThisTurn", Event: ObjectEvent { Subject: null, Events: ["Entered" or "EntersTheBattlefield"] } }) is { } enteredThisTurn
                    && enteredFilter.Qualifiers?.Any(q => q.Quality == "Other") != true:
            {
                var entered = (ObjectEvent)((Happened)enteredThisTurn.Condition).Event;
                var under = entered.UnderControlOf is { } underControl ? Resolver.Players(underControl, ctx).ToHashSet() : null;
                var rest = enteredFilter with { Zone = null, With = with.Where(x => !ReferenceEquals(x, enteredThisTurn)).ToList() };
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Count(x => x.To == Zone.Battlefield && (under is null || under.Contains(x.Controller))
                    && (ctx.State.Object(x.Object) is { Zone: Zone.Battlefield } live ? live : ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)) is { } was
                    && Filters.Matches(ctx.State, rest, was with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx));
            }
            case CountOf count:
                return AttachedAsItLeft(count.Of, ctx) ?? Resolver.Targets(count.Of, ctx).Count;
            // "The greatest number of creatures you control that have a creature type in common": a creature of every
            // type is one of each kind.
            // "The greatest number of creatures a player controls": the most of them that share a controller.
            case MostInCommon { Aspect: "Controller" } mostControlled:
                return Resolver.Objects(mostControlled.Of, ctx).Select(ctx.State.Object).Where(x => x is not null).GroupBy(x => x.Controller).Select(x => x.Count()).DefaultIfEmpty(0).Max();
            // "Ten or more cards in a single graveyard": the most that one player owns.
            case MostInCommon { Aspect: "Owner" } mostOwned:
                return Resolver.Objects(mostOwned.Of, ctx).Select(ctx.State.Object).Where(x => x is not null).GroupBy(x => x.Owner).Select(x => x.Count()).DefaultIfEmpty(0).Max();
            // "Three or more lands with the same name": the most of them that share a name.
            case MostInCommon { Aspect: "Name" } sameName:
                return Resolver.Objects(sameName.Of, ctx).Select(ctx.State.Object).Where(x => x is not null).SelectMany(x => Filters.NamesOf(x).Distinct(StringComparer.OrdinalIgnoreCase)).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => x.Count()).DefaultIfEmpty(0).Max();
            case MostInCommon most:
            {
                var traits = Resolver.Objects(most.Of, ctx).Select(ctx.State.Object).Where(x => x is not null).Select(x => Characteristics.Of(ctx.State, x)).ToList();
                // "The greatest number of them that share a color": the most of any one color (a colorless one shares none).
                if (most.Aspect == "Color")
                    return traits.SelectMany(x => x.Colors).GroupBy(x => x).Select(x => x.Count()).DefaultIfEmpty(0).Max();
                var ofEvery = traits.Count(x => x.HasKeyword("Changeling"));
                return ofEvery + traits.Where(x => !x.HasKeyword("Changeling")).SelectMany(x => x.Subtypes.Where(s => !Characteristics.IsLandType(s)))
                    .GroupBy(x => x).Select(x => x.Count()).DefaultIfEmpty(0).Max();
            }
            case CountersItHad had:
                return ctx.Source is { } holder && ctx.State.Object(holder) is { } held
                    ? (held.Zone == Zone.Battlefield ? held : ctx.State.LastKnownOf(holder) ?? held).CountersOf(had.Kind)
                    : 0;
            case BlockersBeyondFirst:
                return ctx.Source is { } blocked ? Math.Max(0, ctx.State.Battlefield.Count(x => x.Blocks(blocked)) - 1) : 0;
            // "For each {g}{g} spent to cast it."
            case SpentToCast paid:
                return ctx.Source is { } paidFor && ctx.State.Object(paidFor)?.SpentToCast is { } paidWith && Colors.OfName(paid.Color) is { } paidIn ? paidWith.Of(paidIn) / Math.Max(1, paid.Per) : 0;
            case ColorsSpentToCast:
                return ctx.Source is { } spent && ctx.State.Object(spent)?.SpentToCast is { } pool ? Colors.All.Count(c => pool.Of(c) > 0) : 0;
            // "You gain life equal to the life lost this way": what the step before did.
            // "Where x is the amount of mana that player paid this way": what "pay any amount of mana" paid.
            // "The amount of mana that player lost this way" (ManaDrained; fixed as a delayed trigger is set up).
            case AmountThisWay { Kind: "DamageDealt" } when ctx.DamageOfTrigger is { } struck:
                return struck;
            case AmountThisWay { Kind: "LifeLost" or "DamageDealt" or "DamagePrevented" or "ManaPaid" or "CardsDrawn" or "ManaLost" }:
                return ctx.LastAmount;
            // "The number of counters removed this way" (Sarulf, Realm Eater): what a cost or a step took from what does it.
            case AmountThisWay { Kind: "CountersRemoved" }:
                return ctx.Source is { } removedBy && int.TryParse((ctx.State.Object(removedBy) ?? ctx.State.LastKnownOf(removedBy))?.Chosen(Game.CountersRemoved), out var countersRemoved) ? countersRemoved : ctx.LastAmount;
            case AmountThisWay { Kind: "ExcessDamage" }:
                return ctx.Excess;
            // "You gain life equal to the damage dealt, but not more life than the player's life total before the damage was
            // dealt, the planeswalker's loyalty before the damage was dealt, or the creature's toughness" (Drain Life).
            case AmountThisWay { Kind: "DamageDealtUpToWhatItHad" }:
            {
                var dealt = ctx.LastAmount;
                if (ctx.Last is not [var hit])
                    return dealt;
                if (hit.IsPlayer)
                    return Math.Min(dealt, Math.Max(0, ctx.State.Player(hit.Player.Value).Life + dealt));
                if (hit.IsObject && ctx.State.Object(hit.Object.Value) is { } recipient)
                {
                    var traits = Characteristics.Of(ctx.State, recipient);
                    if (traits.IsCreature)
                        return Math.Min(dealt, Math.Max(0, traits.Toughness));
                    if (traits.Types.Contains("Planeswalker"))
                        return Math.Max(0, dealt - ctx.Excess);
                }
                return dealt;
            }
            // "The total mana value of other spells you've cast this turn": each spell cast, with the X it was cast for, wherever it is now.
            case TotalOf { Characteristic: "ManaValue", Of: ObjectSelector { Filter.With: { } castPredicates } castOnes } when castPredicates.OfType<ActedOn>().FirstOrDefault() is { Action: "Cast", Span: "ThisTurn" or null } castBy:
            {
                var casters = Resolver.Players(castBy.By, ctx).ToHashSet();
                var others = castOnes.Filter with { Kinds = null, Zone = null, With = castPredicates.Where(x => x is not ActedOn).ToList() };
                return ctx.State.ThisTurnEventList.OfType<SpellCast>().Where(x => casters.Contains(x.Item.Controller))
                    .Select(x => (x.Item, Spell: x.Item.Spell is { } spell && !(castOnes.Other && spell == ctx.Source) ? ctx.State.AsCast(x) : null))
                    .Where(x => x.Spell is not null && Filters.Matches(ctx.State, others, x.Spell with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx))
                    .Sum(x => (x.Spell with { Zone = Zone.Graveyard }).ManaValue + x.Item.X * (x.Spell.Card.ManaCost?.X ?? 0));
            }
            // "The greatest mana value among instant and sorcery spells you've cast this turn": likewise.
            case Extreme { Characteristic: "ManaValue", Which: "Greatest", Among: ObjectSelector { Filter.With: { } greatestPredicates } greatestOnes } when greatestPredicates.OfType<ActedOn>().FirstOrDefault() is { Action: "Cast", Span: "ThisTurn" or null } greatestBy:
            {
                var casters = Resolver.Players(greatestBy.By, ctx).ToHashSet();
                var others = greatestOnes.Filter with { Kinds = null, Zone = null, With = greatestPredicates.Where(x => x is not ActedOn).ToList() };
                return ctx.State.ThisTurnEventList.OfType<SpellCast>().Where(x => casters.Contains(x.Item.Controller) && x.Item.Spell is not null)
                    .Select(x => (x.Item, Spell: ctx.State.AsCast(x)))
                    .Where(x => x.Spell is not null && Filters.Matches(ctx.State, others, x.Spell with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx))
                    .Select(x => (x.Spell with { Zone = Zone.Graveyard }).ManaValue + x.Item.X * (x.Spell.Card.ManaCost?.X ?? 0)).DefaultIfEmpty(0).Max();
            }
            // "The total power of daleks that died this turn": each as it last was on the battlefield.
            case TotalOf { Of: ObjectSelector { Filter: { Zone: null, With: [Satisfying { Condition: Happened { Event: ObjectEvent { Subject: null, UnderControlOf: null, Events: ["Died"] }, Span: "ThisTurn" } }] } fallen } } died:
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Where(x => x is { From: Zone.Battlefield, To: Zone.Graveyard })
                    .Select(x => (ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)) is { } was ? was with { Zone = Zone.Battlefield } : null)
                    .Where(x => x is not null).Select(x => (Was: x, Traits: ctx.State.LastKnownTraitsOf(x.Id) ?? Characteristics.Of(ctx.State, x)))
                    .Where(x => x.Traits.IsCreature && Filters.Matches(ctx.State, fallen with { With = null }, x.Was, ctx.Controller, ctx.Source, ctx: ctx))
                    .Sum(x => Filters.CharacteristicValue(died.Characteristic, x.Was, x.Traits));
            // "Sacrifice any number of other creatures, then exile the top x cards of your library, where x is their total power" (Kylox, Visionary
            // Inventor) with none sacrificed: none, and not the power of the creature the trigger is about.
            case TotalOf { Of: Reference { Binding: null, Text: "those creatures" } } when ctx is { Affected: { Count: 0 }, Last: { Count: 0 } }:
                return 0;
            case TotalOf total:
                return Resolver.Objects(total.Of, ctx).Select(id => total.Of is ObjectSelector { Quantifier: Quantifier.Those } or Reference ? TotaledAsItWas(id, total.Characteristic, ctx.State) : ctx.State.Object(id)).Where(x => x is not null)
                    .Sum(x => Filters.CharacteristicValue(total.Characteristic, x, Characteristics.Of(ctx.State, x)));
            case LifeTotal life:
                return Resolver.Players(life.Player, ctx) is [var player, ..] ? ctx.State.Player(player).Life : null;
            // "For each time it has attacked this turn."
            case TimesAttacked times:
            {
                var attacker = times.Of is null or Reference
                    ? (ctx.TriggerSubject is { IsObject: true } counted ? counted.Object : ctx.Source)
                    : Resolver.Objects(times.Of, ctx) is [var named, ..] ? named : null;
                return attacker is { } who ? ctx.State.ThisTurnEventList.OfType<AttackersDeclared>().Count(x => x.Attackers.Contains(who)) : 0;
            }
            // "The damage already dealt to it this turn", "the damage dealt to you this turn by artifacts": this turn's
            // damage to those objects or players, from sources of a kind where one is named (as they are now, or last were).
            case DamageOrLifeTotal { Unit: "Damage", Change: "Dealt", When: "ThisTurn" } tally when tally.By is not null || tally.To is not null:
            {
                var players = tally.Player is null ? null : Resolver.Players(tally.Player, ctx).ToHashSet();
                var objects = tally.To is null ? null : Resolver.Objects(tally.To, ctx).ToHashSet();
                // "If Chandra has dealt 3 or more damage this turn": by the source itself, to anything (no recipient named).
                bool From(ObjectId? dealer) =>
                    tally.By is Self ? dealer is { } own && own == ctx.Source
                    : tally.By is not ObjectSelector by
                    // A spell that has since left the stack: as it last was there ("damage dealt this turn by red instant spells").
                    || dealer is { } id && (ctx.State.Object(id) is { Zone: Zone.Battlefield or Zone.Stack } live ? live
                        : ctx.State.LastOnStackOf(id) is { } spell ? spell with { Zone = Zone.Stack } : ctx.State.LastKnownOf(id) ?? ctx.State.Object(id)) is { } source
                        && Filters.Matches(ctx.State, by.Filter, source, ctx.Controller, ctx.Source, by.Other ? ctx.Source : null, ctx: ctx);
                var anyone = players is null && objects is null;
                return ctx.State.ThisTurnEventList.OfType<DamageDealt>()
                    .Where(x => (anyone || (x.Target.IsPlayer ? players?.Contains(x.Target.Player.Value) == true : x.Target.IsObject && objects?.Contains(x.Target.Object.Value) == true)) && From(x.Source) && OfKind(tally, x))
                    .Sum(x => x.Amount);
            }
            case TurnsTaken turns:
                return (turns.Player is null ? ctx.Controller : Resolver.Players(turns.Player, ctx) is [var taker, ..] ? taker : (PlayerId?)null) is { } turnTaker ? ctx.State.Player(turnTaker).TurnsBegun : null;
            case UnlockedDoors { DistinctNames: true } named:
                return Resolver.Objects(named.Rooms, ctx).Select(ctx.State.Object).Where(x => x is { Zone: Zone.Battlefield }).SelectMany(Game.UnlockedDoorNames).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            case UnlockedDoors doors:
                return Resolver.Objects(doors.Rooms, ctx).Select(ctx.State.Object).Where(x => x is { Zone: Zone.Battlefield }).Sum(x => Game.UnlockedDoorsOf(x));
            case Speed speed:
                return (speed.Player is null ? ctx.Controller : Resolver.Players(speed.Player, ctx) is [var racer, ..] ? racer : (PlayerId?)null) is { } driver ? ctx.State.Player(driver).Speed : null;
            case UnspentMana unspent:
            {
                var manaHolder = unspent.Player is null ? ctx.Controller : Resolver.Players(unspent.Player, ctx) is [var first, ..] ? first : (PlayerId?)null;
                if (manaHolder is not { } who)
                    return null;
                var unspentPool = ctx.State.Player(who).Pool;
                return unspent.Color is null ? unspentPool.Total : Colors.OfName(unspent.Color) is { } color ? unspentPool.Of(color) : unspent.Color == "Colorless" ? unspentPool.Colorless : 0;
            }
            case Negated negated:
                return -Evaluate(negated.Of, ctx);
            case Product product:
                return Evaluate(product.Left, ctx) * Evaluate(product.Right, ctx);
            case Arithmetic arithmetic:
            {
                var left = Evaluate(arithmetic.Left, ctx);
                var right = Evaluate(arithmetic.Right, ctx);
                return arithmetic.Operator switch
                {
                    "Plus" or "+" => left + right,
                    "Minus" or "-" => left - right,
                    "Times" or "Multiply" or "*" => left * right,
                    // "The difference between your life total and target player's life total."
                    "Difference" => left is { } a && right is { } b ? Math.Abs(a - b) : null,
                    // "2 or the greatest power among Dinosaurs you control, whichever is greater."
                    "Max" => left is null ? right : right is null ? left : Math.Max(left.Value, right.Value),
                    // "For each of its creature types, to a maximum of 10."
                    "Min" => left is { } capped && right is { } cap ? Math.Min(capped, cap) : null,
                    // "For every seven cards in your graveyard": whole sevens.
                    "DividedBy" => left is { } whole && right is > 0 and var parts ? whole / parts : null,
                    // "Draws 2ˣ cards."
                    "Power" => left is { } raised && right is >= 0 and <= 30 and var exponent ? (int)Math.Min(int.MaxValue, Math.Pow(raised, exponent)) : null,
                    _ => null,
                };
            }
            case Adjusted adjusted:
            {
                var value = Evaluate(adjusted.Base, ctx);
                var adjustment = adjusted.Adjustment is null ? 0 : Evaluate(adjusted.Adjustment, ctx);
                return adjusted.Factor switch
                {
                    "Twice" or "Double" => value * 2 + (adjusted.Minus ? -adjustment : adjustment),
                    null => value + (adjusted.Minus ? -adjustment : adjustment),
                    _ => null,
                };
            }
            case Scaled scaled:
            {
                var value = Evaluate(scaled.Base, ctx);
                if (value is null)
                    return null;
                return scaled.Factor switch
                {
                    "Half" => scaled.Rounding is "Up" or "RoundedUp" ? (value.Value + 1) / 2 : value.Value / 2,
                    "Twice" => value * 2,
                    "ThreeTimes" => value * 3,
                    "AThird" => scaled.Rounding is "Up" or "RoundedUp" ? (value.Value + 2) / 3 : value.Value / 3,
                    "ATenth" => scaled.Rounding is "Up" or "RoundedUp" ? (value.Value + 9) / 10 : value.Value / 10,
                    "ASeventh" => scaled.Rounding is "Up" or "RoundedUp" ? (value.Value + 6) / 7 : value.Value / 7,
                    _ => null,
                };
            }
            // "Damage to that player equal to their total power": the sum over them all.
            case CharacteristicOf { Characteristic: "TotalPower" } together:
                return Evaluate(new TotalOf(together.Of, "Power"), ctx);
            case CharacteristicOf characteristic:
            {
                var objects = Resolver.Objects(characteristic.Of, ctx);
                // "Whenever you cast a spell with one or more targets, draw that many cards" (Voracious Bibliophile): the targets
                // it has on the stack.
                if (characteristic.Characteristic == "TargetCount")
                    return objects.Count == 0 ? 0 : ctx.State.Stack.LastOrDefault(x => x.Spell == objects[0])?.Targets?.Distinct().Count() ?? 0;
                // "When this creature dies, it deals damage equal to its power", of a token that died: it has ceased to exist, and is
                // asked as it last was (608.2h).
                if (objects.Count == 0 && characteristic.Of is Self && ctx.Source is { } ceased && ctx.State.Object(ceased) is null && ctx.State.LastKnownOf(ceased) is { } asItWas)
                {
                    if (characteristic.Characteristic is "Power" or "Toughness" && ctx.State.LastKnownTraitsOf(ceased) is { } itsTraits)
                        return Filters.CharacteristicValue(characteristic.Characteristic, asItWas, itsTraits);
                    objects = [ceased];
                }
                // "Sacrifice this creature: it deals damage equal to its power …" of one that has come back since (persist): another object, so as
                // the one that did it last was (400.7, 608.2h).
                if (objects.Count == 0 && characteristic.Of is Self && ctx.BlinkedSource is { } back && back == ctx.Source && ctx.State.LastKnownOf(back) is { } before && ctx.State.LastKnownTraitsOf(back) is { } traitsBefore)
                    return Filters.CharacteristicValue(characteristic.Characteristic, before, traitsBefore);
                // "The amassed army's power" (Grishnákh, Brash Instigator) once that Army has died: as it last was (608.2h).
                if (objects.Count == 0 && characteristic.Of is PinnedObjects { Ids: [var pinned], ZoneChanges: [var since] } && ctx.State.LastKnownOf(pinned) is { } asItLastWas
                    && (since < 0 || asItLastWas.ZoneChangeCount == since) && ctx.State.LastKnownTraitsOf(pinned) is { } lastTraits)
                    return Filters.CharacteristicValue(characteristic.Characteristic, asItLastWas, lastTraits);
                // "Gain life equal to that creature card's toughness" when no card was chosen: nothing.
                if (objects.Count == 0)
                    return characteristic.Of is ObjectSelector { Quantifier: Quantifier.Those } or Reference ? 0 : null;
                // "Reveal cards from the top of your library until you reveal a nonland card. {this} deals damage equal to that
                // card's mana value": among all the cards a reveal-until turned up, the one it stopped at (what it left as Last).
                if (objects.Count > 1 && characteristic.Of is ObjectSelector { Quantifier: Quantifier.Those }
                    && ctx.Last?.Where(x => x.IsObject).Select(x => x.Object.Value).ToList() is [var stoppedAt] && objects.Contains(stoppedAt))
                    objects = [stoppedAt];
                var obj = ctx.State.Object(objects[0]) ?? ctx.State.LastKnownOf(objects[0]);
                // "The power of the creature that died", "the sacrificed creature's toughness": of a permanent that has
                // just left the battlefield, as it last was there, counters and all.
                if (obj is { Zone: not Zone.Battlefield } gone && characteristic.Characteristic is "Power" or "Toughness" or "Colors"
                    && ctx.State.LastKnownOf(gone.Id) is { } known && known.ZoneChangeCount == gone.ZoneChangeCount - 1)
                {
                    // As it was then, with the effects of what left alongside it (608.2h).
                    if (ctx.State.LastKnownTraitsOf(gone.Id) is { } then && characteristic.Characteristic is "Power" or "Toughness")
                        return then.IsCreature ? Filters.CharacteristicValue(characteristic.Characteristic, known, then) : 0;
                    obj = known;
                }
                // "The exiled spell's mana value" (Synthesis Pod), "that spell's" of one just countered: as it was on the stack, its x as chosen (202.3e, 608.2h).
                if (obj is { Zone: not (Zone.Battlefield or Zone.Stack), Card.ManaCost.X: > 0 } off && characteristic.Characteristic == "ManaValue"
                    && ctx.State.LastOnStackOf(off.Id) is { } onStack && onStack.ZoneChangeCount == off.ZoneChangeCount - 1
                    // (Or countered before the trigger of its being cast resolves: Veiled Sentry, Kaervek the Merciless.)
                    && (ctx.Binds.GetValueOrDefault("#cost")?.Contains(TargetRef.Of(off.Id)) == true || ctx.Game?.MovedWhileResolving(off.Id) == true
                        || characteristic.Of is Reference { Binding: null, Text: "ThatSpell" or "that spell" }))
                    obj = onStack;
                // Station: the tapped creature's power, or its toughness while it "stations permanents using its toughness".
                if (obj is not null && characteristic.Characteristic == KeywordAbilities.StationPower)
                {
                    // (Gone since, as it last was: 702.184a, 608.2h.)
                    var traits = obj.Zone != Zone.Battlefield && ctx.State.LastKnownOf(obj.Id) is { } crewed && crewed.ZoneChangeCount >= obj.ZoneChangeCount - 1
                        && ctx.State.LastKnownTraitsOf(obj.Id) is { } asItLeft ? asItLeft : Characteristics.Of(ctx.State, obj);
                    return traits.Has("StationsByToughness") ? traits.Toughness : traits.Power;
                }
                if (obj is not null && characteristic.Characteristic == Choices.NumberOfTheChosenColors)
                {
                    var chooserOf = ctx.Source is { } source ? ctx.State.Object(source) ?? ctx.State.LastKnownOf(source) : null;
                    var colors = Characteristics.Of(ctx.State, obj).Colors;
                    return Choices.ChosenColors(chooserOf).Distinct().Count(colors.Contains);
                }
                // "Exile target creature card from your graveyard. … power equal to that card's power" (Soul Separator): as it last was in the
                // graveyard, where a Tarmogoyf counted itself too (608.2h).
                if (obj is { Zone: Zone.Exile } taken && characteristic.Characteristic is "Power" or "Toughness" && ctx.Game?.MovedWhileResolving(taken.Id) == true
                    && ctx.State.ThisTurnEventList.OfType<ZoneMoved>().LastOrDefault(x => x.Object == taken.Id) is { From: Zone.Graveyard })
                {
                    var (buried, owner) = (taken with { Zone = Zone.Graveyard }, ctx.State.Player(taken.Owner));
                    var then = ctx.State.WithPlayer(owner with { Exile = owner.Exile.Remove(taken.Id), Graveyard = owner.Graveyard.Add(taken.Id) }).WithObject(buried);
                    return Filters.CharacteristicValue(characteristic.Characteristic, buried, Characteristics.Of(then, buried));
                }
                // A permanent that isn't a creature has no power or toughness, whatever is printed on it (208.3): a vehicle, a god without its devotion.
                if (obj is { Zone: Zone.Battlefield } && characteristic.Characteristic is "Power" or "Toughness" && !Characteristics.Of(ctx.State, obj).IsCreature)
                    return 0;
                return obj is null ? null : Filters.CharacteristicValue(characteristic.Characteristic, characteristic.Characteristic == "ManaValue" ? Characteristics.AsCopied(ctx.State, obj) : obj, Characteristics.Of(ctx.State, obj));
            }
            // "For each {e} you've paid or lost this turn": the controller's energy that went down, paid or taken.
            case Special { Kind: "EnergyPaidOrLostThisTurn" }:
                return ctx.State.ThisTurnEventList.OfType<EnergyChanged>().Where(x => x.Player == ctx.Controller && x.Delta < 0).Sum(x => -x.Delta);
            // "Your starting life total".
            // "If the ring has tempted you four or more times this game".
            case Special { Kind: "TimesRingTempted" }:
                return ctx.State.Player(ctx.Controller).RingTempted;
            case Special { Kind: "StartingLifeTotal" }:
                return ctx.State.Player(ctx.Controller).BeganWith ?? ctx.State.StartingLife;
            // "If this ability has been activated four or more times this turn": the most any one ability of the source was.
            // "If 4 or more damage was dealt to it this turn": to the source, on the battlefield or since it left.
            case Special { Kind: "DamageDealtToThisThisTurn" }:
                return ctx.Source is { } damaged ? ctx.State.ThisTurnEventList.OfType<DamageDealt>().Where(x => x.Target.IsObject && x.Target.Object == damaged).Sum(x => x.Amount) : 0;
            // "For each time it regenerated this turn."
            case Special { Kind: "TimesRegeneratedThisTurn" }:
                return ctx.Source is { } regenerating ? ctx.State.ThisTurnEventList.OfType<Regenerated>().Count(x => x.Object == regenerating) : 0;
            case Special { Kind: "TimesActivatedThisTurn" }:
                return ctx.Source is { } activating ? ctx.State.Activations.Where(x => x.Key.StartsWith($"{activating}:")).Select(x => x.Value).DefaultIfEmpty(0).Max() : 0;
            // "The number of times this creature has mutated".
            case Special { Kind: "TimesMutated" }:
                return ctx.Source is { } mutating ? ctx.Game?.TimesMutated(mutating) ?? 0 : 0;
            // "For each time it was kicked": how many times the kicker or multikicker was paid as the spell was cast.
            // "For each additional {1}{g} you paid": the times an additional cost paid any number of times was (Game.PlanAdditional).
            // "The mana value of the exiled card used to craft it", "the total power of the exiled cards used to craft it".
            case Special { Kind: "ManaValueOfCraftMaterials" }:
                return CraftMaterials(ctx).Sum(x => x.ManaValue);
            case Special { Kind: "TotalPowerOfCraftMaterials" }:
                return CraftMaterials(ctx).Sum(x => x.Card.Power ?? 0);
            case Special { Kind: "TimesAdditionalCostPaid" }:
                return ctx.Source is { } paidSpell ? (ctx.State.Object(paidSpell) ?? ctx.State.LastKnownOf(paidSpell))?.CastWith?.Count(x => x.StartsWith(Game.TimesPaidPrefix, StringComparison.Ordinal)) ?? 0 : 0;
            // "The number of times you chose a mode for that spell": what the trigger is about, as it was cast.
            case Special { Kind: "TimesModesChosenForThatSpell" }:
                return ctx.TriggerSubject is { IsObject: true } modalRef && (ctx.State.Object(modalRef.Object.Value) ?? ctx.State.LastKnownOf(modalRef.Object.Value))?.CastWith is { } castWith
                    ? castWith.Where(x => x.StartsWith(Game.ModesChosenPrefix, StringComparison.Ordinal)).Select(x => int.TryParse(x[Game.ModesChosenPrefix.Length..], out var n) ? n : 0).Sum()
                    : 0;
            // "Half the damage dealt by one of those sorcery spells this turn": per spell that player cast this turn (as it was on the
            // stack), the damage it dealt this turn; with several, the one the ability's controller chooses.
            case DamageDealtByOneSpell bySpell:
            {
                if (Resolver.Players(bySpell.Player, ctx) is not [var caster, ..])
                    return 0;
                var dealtBy = ctx.State.ThisTurnEventList.OfType<SpellCast>()
                    .Where(x => x.Item.Controller == caster && x.Item.Spell is { } cast
                        && (ctx.State.LastOnStackOf(cast) ?? ctx.State.Object(cast)) is { } spell
                        && Filters.Matches(ctx.State, bySpell.Spells, spell with { Zone = Zone.Stack }, ctx.Controller, ctx.Source, ctx: ctx))
                    .Select(x => (Name: (ctx.State.LastOnStackOf(x.Item.Spell.Value) ?? ctx.State.Object(x.Item.Spell.Value)).Card.Name,
                        Damage: ctx.State.ThisTurnEventList.OfType<DamageDealt>().Where(d => d.Source == x.Item.Spell).Sum(d => d.Amount)))
                    .ToList();
                if (dealtBy.Count == 0)
                    return 0;
                if (dealtBy.Select(x => x.Damage).Distinct().Count() == 1 || ctx.Game is null)
                    return dealtBy[0].Damage;
                var pick = ctx.Game.Decide(new ChooseOne(ctx.Controller, "Choose one of those spells", dealtBy.Select(x => $"{x.Name} ({x.Damage} damage)").ToImmutableList())).Index;
                return dealtBy[Math.Clamp(pick, 0, dealtBy.Count - 1)].Damage;
            }
            // "For each additional {1}{r} you paid": the payments of that multikicker (Casting: "Kicker:{1}{r}#n").
            case TimesKickedWith with:
                return ctx.Source is { } kickedWith ? (ctx.State.Object(kickedWith)?.CastWith ?? ctx.Game?.CastingOptions)?.Count(x => x.StartsWith($"{MTGRulesIR.Lowering.WhichKicker.Prefix}{with.Cost.ToLowerInvariant()}#", StringComparison.Ordinal)) ?? 0 : 0;
            // "Four or more": as many as that at least (the choice of how many more is made where they're chosen, Resolver.ForEffect).
            case Special { Kind: var orMore } when AtLeast(orMore) is { } least:
                return least;
            // How many times a squad cost was paid as the permanent was cast ("create that many tokens that are copies of it").
            case Special { Kind: "TimesSquadPaid" }:
                return ctx.Source is { } squadSource ? ctx.State.Object(squadSource)?.CastWith?.Count(x => x.StartsWith("Squad", StringComparison.Ordinal)) ?? 0 : 0;
            // "Put that many stun counters on it": the votes it got.
            case VotesOn on:
            {
                var voted = Resolver.Objects(on.Object, ctx);
                return (ctx.State.Votes ?? []).Count(x => x.Object is { } id && voted.Contains(id));
            }
            // "Where x is a number from 0 to 5 chosen at random" (read once, as X is let); with no game to draw from, the middle.
            case RandomNumber random when Evaluate(random.Min, ctx) is { } low && Evaluate(random.Max, ctx) is { } high:
                return high <= low ? low : ctx.Game?.Rng.Next(low, high + 1) ?? (low + high) / 2;
            // "For each time vote", "the number of truth votes": the last vote's tally for that option.
            case VoteCount votes:
            {
                var voters = votes.By is null ? null : Resolver.Players(votes.By, ctx);
                return ctx.State.Votes?.Count(x => x.Choice == votes.Option && (voters is null || voters.Contains(x.Voter))) ?? 0;
            }
            // "Whenever you cast a kicked spell, … damage … equal to the number of times that spell was kicked" (Rumbling Aftershocks): the spell
            // cast, as it was when this triggered (it may be countered meanwhile), not the permanent that says it.
            case Special { Kind: "TimesKicked" } when ctx.Binds.TryGetValue(EffectContext.Kicks, out var kicks):
                return kicks.Count;
            case Special { Kind: "TimesKicked" }:
                return ctx.Source is { } kickedSpell ? (ctx.State.Object(kickedSpell)?.CastWith ?? ctx.Game?.CastingOptions)?.Count(x => x.StartsWith("Kicked", StringComparison.Ordinal)) ?? 0 : 0;
            case Special { Kind: "X" }:
                return ctx.X;
            // "The number of cards that were put into your graveyard from your hand or library this turn".
            case Special { Kind: "CardsPutIntoYourGraveyardFromHandOrLibraryThisTurn" }:
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Count(x => x is { To: Zone.Graveyard, From: Zone.Hand or Zone.Library }
                    && (ctx.State.Object(x.Object) ?? ctx.State.LastKnownOf(x.Object))?.Owner == ctx.Controller);
            // "The number of players you attacked this combat": the one opponent, if not only planeswalkers of theirs were, by the last declaration of attackers.
            // "The number of players being attacked", as the attack stands now, whoever asks (Pack Attack, Dimir Strandcatcher, Iron Mastiff).
            case Special { Kind: "PlayersBeingAttacked" }:
                return ctx.State.Battlefield.Select(x => Game.AttackTargetOf(ctx.State, x)).Where(x => x is { IsPlayer: true }).Distinct().Count();
            case Special { Kind: "PlayersYouAttackedThisCombat" }:
                return ctx.State.ThisTurnEventList.OfType<AttackersDeclared>().LastOrDefault(x => x.Player == ctx.Controller) is { } declared
                    && declared.Attackers.Any(a => declared.Targets is null || !declared.Targets.TryGetValue(a, out var at) || at.IsPlayer) ? 1 : 0;
            // "Repeat this process. {this} deals 1 damage to you for each card put into your hand this way" (Demonlord Belzenlok): all of
            // them once the last time through is done, and none while the process is to be repeated.
            case Special { Kind: "CardsPutIntoHandThisWay" }:
                return ctx.Game is not { RepeatsRemaining: 0 } over ? 0
                    : over.Log.Reverse().TakeWhile(x => x is not ResolutionBegan).Count(x => x is ZoneMoved { To: Zone.Hand } put && ctx.State.Object(put.Object)?.Owner == ctx.Controller);
            // The toughness of the creature sacrificed for this one's emerge cost.
            case Special { Kind: "EmergeSacrificeToughness" }:
                return ctx.Source is { } emerged && (ctx.State.Object(emerged) ?? ctx.State.LastKnownOf(emerged))?.CastWith?.FirstOrDefault(x => x.StartsWith("EmergedToughness:", StringComparison.Ordinal)) is { } noted
                    && int.TryParse(noted["EmergedToughness:".Length..], out var eatenToughness) ? eatenToughness : 0;
            // "1 plus the number of instant and sorcery spells cast before that spell this turn" (Sentinel Tower): by any player.
            case Special { Kind: "OneMoreThanInstantsAndSorceriesCastBeforeIt" or "YourInstantsAndSorceriesCastBeforeIt" } countedBefore:
            {
                // "Each other instant and sorcery spell you've cast before it this turn" (Thousand-Year Storm): yours alone.
                var yours = countedBefore.Kind == "YourInstantsAndSorceriesCastBeforeIt";
                var castBefore = 0;
                foreach (var each in ctx.State.ThisTurnEventList.OfType<SpellCast>())
                {
                    if (each.Item.Spell is not { } thatSpell || ctx.TriggerSubject is { IsObject: true } castNow && castNow.Object == thatSpell && !castAgainLater(each))
                        break;
                    if ((ctx.State.Object(thatSpell) ?? ctx.State.LastKnownOf(thatSpell)) is { } earlier && (!yours || each.Item.Controller == ctx.Controller) && earlier.Card.Types.Any(x => x is "Instant" or "Sorcery"))
                        castBefore++;
                }
                return yours ? castBefore : castBefore + 1;
                // The same card cast twice this turn (flashback): the later cast is the one the trigger is about.
                bool castAgainLater(SpellCast cast) =>
                    ctx.State.ThisTurnEventList.OfType<SpellCast>().Reverse().First(x => x.Item.Spell == cast.Item.Spell) is { } last && !ReferenceEquals(last, cast);
            }
            // "Note the mana value of each card as it's put into exile. … the greatest number noted for it this turn": while it has been on the battlefield.
            case Special { Kind: "GreatestManaValueNotedThisTurn" }:
                return ctx.Source is not { } noter || ctx.State.Object(noter) is not { Zone: Zone.Battlefield } ? 0
                    : ctx.State.ThisTurnEventList.Reverse().TakeWhile(x => x is not ZoneMoved { To: Zone.Battlefield } arrival || arrival.Object != noter).OfType<ZoneMoved>()
                        .Where(x => x.To == Zone.Exile && x.From != Zone.Exile).Select(x => ctx.State.Object(x.Object)).Where(x => x is { IsToken: false }).Select(x => x.ManaValue).DefaultIfEmpty(0).Max();
            case Special { Kind: "GreatestPowerAsCast" }:
                return ctx.Source is { } casting && ctx.State.Object(casting)?.CastWith?.FirstOrDefault(x => x.StartsWith("GreatestPower:", StringComparison.Ordinal)) is { } greatestNoted
                    && int.TryParse(greatestNoted["GreatestPower:".Length..], out var greatestPower) ? greatestPower : 0;
            // "For each modified creature you controlled as you cast this spell": noted then (Game.Cast).
            case AsCast asCast:
                return ctx.Source is { } theSpell && ctx.State.Object(theSpell)?.CastWith?.FirstOrDefault(x => x.StartsWith($"{nameof(AsCast)}:", StringComparison.Ordinal)) is { } countNoted
                    && int.TryParse(countNoted[(nameof(AsCast).Length + 1)..], out var countThen) ? countThen : Evaluate(asCast.Of, ctx);
            // "The greatest amount of damage dealt by a source to a permanent or player this turn".
            case Special { Kind: "GreatestDamageThisTurn" }:
                return ctx.State.ThisTurnEventList.OfType<DamageDealt>().Select(x => x.Amount).DefaultIfEmpty(0).Max();
            // "Each spell you've cast this turn from anywhere other than your hand": each casting, by where that one was from (a
            // spell cast from hand and then by its flashback counts once).
            case Special { Kind: "SpellsCastFromElsewhereThisTurn" }:
            {
                var (castings, elsewhere) = (0, false);
                foreach (var evt in ctx.State.ThisTurnEventList)
                    if (evt is CastOptionsChosen options)
                        elsewhere = !options.Options.Contains("FromHand");
                    else if (evt is SpellCast { Item: { Spell: not null } item } && item.Controller == ctx.Controller && elsewhere)
                        castings++;
                return castings;
            }
            case Special { Kind: "ThatMany" or "ThatMuch" or "ThatNumber" }:
                return ctx.LastAmount;
            // "If you win two or more flips", "for each flip you won": what the last coin-flipping effect won, however much
            // was done since.
            case Special { Kind: "FlipsWon" }:
                return ctx.Game?.FlipsWon;
            case Special { Kind: "FlipsLost" }:
                return ctx.Game?.FlipsLost;
            case Special { Kind: "HighestAmongPlayers" }:
                return ctx.State.PlayersInGame.Max(p => ctx.State.Player(p).Life);
            // "The highest life total among your opponents", "the number of cards in the hand of the opponent with the most cards in hand."
            case Special { Kind: "HighestAmongOpponents" }:
                return ctx.State.OpponentsOf(ctx.Controller).Select(p => ctx.State.Player(p).Life).DefaultIfEmpty(0).Max();
            case Special { Kind: "MostCardsInAnOpponentsHand" }:
                return ctx.State.OpponentsOf(ctx.Controller).Select(p => ctx.State.Player(p).Hand.Count).DefaultIfEmpty(0).Max();
            // "Draws cards equal to the greatest number of cards a player discarded this way": the largest share any one
            // player has of what the step before took.
            case Special { Kind: "MostByAPlayer" }:
                return (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => ctx.State.Object(x.Object.Value)).Where(x => x is not null)
                    .GroupBy(x => x.Owner).Select(x => x.Count()).DefaultIfEmpty(0).Max();
            case Special { Kind: "TheDifference" }:
                return ctx.Game?.LastDifference;
            case Special { Kind: "TwiceThatMany" }:
                return ctx.LastAmount * 2;
            // "Discard any number of cards, then draw that many cards plus one."
            case Special { Kind: "ThatManyPlusOne" }:
                return ctx.LastAmount + 1;
            // "You gain x plus 1 life, where x is …", "deals x plus 2 damage".
            case Special { Kind: "XPlusOne" }:
                return ctx.X + 1;
            case Special { Kind: "XPlusTwo" }:
                return ctx.X + 2;
            case Special { Kind: "XPlusThree" }:
                return ctx.X + 3;
            case Special { Kind: "XMinusOne" }:
                return Math.Max(0, ctx.X - 1);
            case Special { Kind: "LowestAmongPlayers" }:
                return ctx.State.PlayersInGame.Min(p => ctx.State.Player(p).Life);
            case Special { Kind: "TimesResolvedThisTurn" }:
                return TimesResolved(ctx);
            // "Where x is the number of creatures that were exiled under your opponents' control this turn": each move from the
            // battlefield to exile this turn of a creature an opponent controlled as it left.
            // "If it's the first time counters have been put on that creature this turn" (1), "… +1/+1 counters …": how many
            // times this turn counters (of the kind) were put on what the trigger is about, this time included.
            case Special { Kind: "TimesCountersPutOnItThisTurn" or "TimesPlusOneCountersPutOnItThisTurn" } times:
            {
                if (ctx.TriggerSubject is not { Object: { } putOn })
                    return 0;
                bool Put(GameEvent x) => x is CountersChanged { Delta: > 0 } change && change.Object == putOn && (times.Kind == "TimesCountersPutOnItThisTurn" || change.Kind == "+1/+1");
                // (Asked again as the trigger resolves (603.4), the time that set it off is still the first, though another trigger has
                // put counters on it since: two Stalwart Successors.)
                return ctx.State.ThisTurnEventList.Count(Put) - (ctx.Game?.SinceItTriggered(ctx.Source, Put) ?? 0);
            }
            // "If you had no cards in hand at the beginning of this turn": the hand now, less what came into it this turn and
            // with what left it put back.
            // "Draw cards equal to its total toxic value": the toxic amounts the creature just chosen has, added up.
            case Special { Kind: "TotalToxicValue" }:
                return (ctx.Last ?? []).Where(x => x.IsObject).Select(x => ctx.State.Object(x.Object.Value)).Where(x => x is { Zone: Zone.Battlefield })
                    .Sum(x => Characteristics.Of(ctx.State, x).Keywords.Where(k => k.StartsWith("Toxic:", StringComparison.Ordinal)).Sum(k => int.TryParse(k[6..], out var n) ? n : 0));
            case Special { Kind: "CardsInYourHandAtTurnStart" }:
            {
                var you = ctx.Controller;
                PlayerId? OwnerOf(ObjectId id) => (ctx.State.Object(id) ?? ctx.State.LastKnownOf(id))?.Owner;
                var events = ctx.State.ThisTurnEventList;
                var came = events.OfType<Drew>().Count(x => x.Player == you && x.Card is not null)
                    + events.OfType<ZoneMoved>().Count(x => x.To == Zone.Hand && x.From != Zone.Hand && OwnerOf(x.Object) == you)
                    + events.OfType<ObjectCreated>().Count(x => x.Object.Zone == Zone.Hand && x.Object.Owner == you);
                var left = events.OfType<ZoneMoved>().Count(x => x.From == Zone.Hand && x.To != Zone.Hand && OwnerOf(x.Object) == you);
                return Math.Max(0, ctx.State.Player(you).Hand.Count - came + left);
            }
            case Special { Kind: "CreaturesExiledFromOpponentsThisTurn" }:
            {
                var opponents = ctx.State.OpponentsOf(ctx.Controller).ToHashSet();
                return ctx.State.ThisTurnEventList.OfType<ZoneMoved>().Count(z => z.From == Zone.Battlefield && z.To == Zone.Exile
                    && z.LeftController is { } left && opponents.Contains(left)
                    && (ctx.State.LastKnownOf(z.Object) ?? ctx.State.Object(z.Object)) is { } was && was.Card.IsCreature);
            }
            // "Equal to the life paid as it entered", "where x is the life paid as this artifact entered": what its "pay any amount" paid.
            case Special { Kind: "AmountPaidAsEntered" }:
                return ctx.Source is { } paidSrc && int.TryParse(ctx.State.Object(paidSrc)?.Chosen("AmountPaid"), out var paidAmount) ? paidAmount : 0;
            // "The life you lost when it entered": a number noted on a permanent that has since left, as it last was.
            case Special { Kind: "ChosenNumber" }:
                return ctx.Source is { } numSrc && int.TryParse(ctx.State.Object(numSrc)?.Chosen("Number") ?? ctx.State.LastKnownOf(numSrc)?.Chosen("Number"), out var chosenNum) ? chosenNum : ctx.LastAmount;
            case Special { Kind: "DifferentlyNamedDungeonsCompleted" }:
                return ctx.State.Player(ctx.Controller).CompletedDungeonNames?.Count ?? 0;
            case CreatureTypesNoted types:
                return Resolver.Objects(types.For, ctx).Select(id => ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)).Where(x => x is not null)
                    .Sum(x => (x.Chosen(Game.NotedTypes) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Length);
            // "If you had 200 or more cards in your starting deck": the cards you own that didn't begin outside the game.
            case Special { Kind: "CardsInYourStartingDeck" }:
                return ctx.State.All.Count(x => x.Owner == ctx.Controller && !x.IsToken && x.Zone != Zone.Outside);
            // "For each spell or ability that caused one or more players to guess or to group cards or permanents into a pile this turn."
            case Special { Kind: "GuessesAndPilesThisTurn" }:
                return ctx.State.ThisTurnEventList.OfType<ChoiceMade>().Where(x => x.Prompt == Game.GuessedOrPiled).Select(x => x.Choice).Distinct().Count();
            // "If three or more cards have been exiled with this artifact" (Colfenor's Urn): over the whole game, wherever they are now.
            case Special { Kind: "CardsEverExiledWithThis" }:
                return ExileLinks.Of(ctx.State, ctx.Source, ctx).Count();
            case Special { Kind: "LastDieRoll" }:
                return ctx.Game?.LastDieRoll ?? 0;
            case Special { Kind: "EvenDieRolls" }:
                return ctx.Game?.LastDice.Count(x => x % 2 == 0) ?? 0;
            case Special { Kind: "OddDieRolls" }:
                return ctx.Game?.LastDice.Count(x => x % 2 != 0) ?? 0;
            case Special { Kind: "RollsOfFourOrMore" }:
                return ctx.Game?.LastDice.Count(x => x >= 4) ?? 0;
            case Special { Kind: "RollsOfSixOrMore" }:
                return ctx.Game?.LastDice.Count(x => x >= 6) ?? 0;
            case Special { Kind: "RollsOfTenOrMore" }:
                return ctx.Game?.LastDice.Count(x => x >= 10) ?? 0;
            // "Each creature that crewed it this turn", "if an assassin crewed it this turn": wherever they are now, as they were when they were tapped for it.
            case Special { Kind: "CreaturesThatCrewedIt" or "AssassinsThatCrewedIt" } crews:
                return ctx.State.ThisTurnEventList.OfType<Crewed>().Where(x => !x.Saddle && x.Vehicle == ctx.Source && (crews.Kind == "CreaturesThatCrewedIt" || x.Assassin)).Select(x => x.Creature).Distinct().Count();
            // "If life was paid to activate it, you may pay that much life again", "if one or more permanents were sacrificed to
            // activate it": of the ability whose activation is the event - the last one activated, as the trigger is judged.
            case Special { Kind: "LifePaidToActivate" or "SacrificedToActivate" } toActivate:
            {
                var about = ctx.Binds?.GetValueOrDefault(Game.ActivatedAbilityBinding) is [{ IsAbility: true } bound, ..]
                    ? ctx.State.Stack.FirstOrDefault(x => x.Id == bound.Ability.Value)
                    : ctx.State.Stack.Where(x => x.Kind == StackKind.Activated).MaxBy(x => x.Id);
                return toActivate.Kind == "LifePaidToActivate" ? about?.LifePaid ?? 0 : about?.SacrificedToActivate ?? 0;
            }
            case Special { Kind: "SixesRolled" }:
                return ctx.Game?.LastDice.Count(x => x == 6) ?? 0;
            // "Equal to the total power of creatures they controlled that were exiled this way" (Oversimplify).
            case Special { Kind: "PowerExiledThisWayYouControlled" }:
                return (ctx.Binds.GetValueOrDefault(Interpreter.ThisWayKey("ExiledThisWay")) ?? ctx.Affected ?? []).Where(x => x.IsObject)
                    .Select(x => TotaledAsItWas(x.Object.Value, "Power", ctx.State)).Where(x => x is not null && x.Zone == Zone.Battlefield && x.Controller == ctx.Controller)
                    .Sum(x => Characteristics.Of(ctx.State, x).Power);
            case Special { Kind: "OtherDieRoll" }:
                return ctx.Game?.OtherDieRoll ?? 0;
            case Special { Kind: "CardTypesSharedWithExiled" }:
            {
                if (ctx.Source is not { } exiler || ctx.TriggerSubject is not { IsObject: true } spellRef || ctx.State.Object(spellRef.Object.Value) is not { } castSpell)
                    return 0;
                var exiledTypes = ExileLinks.Of(ctx.State, exiler, ctx)
                    .Where(l => ctx.State.Object(l.Card) is { Zone: Zone.Exile })
                    .SelectMany(l => ctx.State.Object(l.Card)!.Card.Types)
                    .ToHashSet();
                return castSpell.Card.Types.Count(exiledTypes.Contains);
            }
            // "Whenever you lose life, … for each 1 life you lost": the life of the event that set the ability off.
            case DamageOrLifeTotal { Unit: "Life", Change: "Lost" or "Gained", When: null or "ThisWay" }:
                return ctx.LastAmount;
            // "Where X is the difference between the chosen creatures' powers" (Spry and Mighty).
            case Special { Kind: "PowerDifferenceOfChosen" }:
            {
                var chosen = (ctx.Chosen ?? ctx.Affected ?? ctx.Last ?? [])
                    .Where(x => x.IsObject).Select(x => ctx.State.Object(x.Object.Value)).Where(x => x is not null).Take(2).ToList();
                if (chosen.Count < 2)
                    return 0;
                return Math.Abs(Characteristics.Of(ctx.State, chosen[0]).Power - Characteristics.Of(ctx.State, chosen[1]).Power);
            }
            // "For each opponent who controlled a creature returned this way" (Faerie Slumber Party).
            case Special { Kind: "OpponentsWhoControlledAffected" }:
            {
                var opponents = ctx.State.OpponentsOf(ctx.Controller).ToHashSet();
                var matched = new HashSet<PlayerId>();
                foreach (var r in ctx.Affected ?? ctx.Last ?? [])
                {
                    if (!r.IsObject) continue;
                    var id = r.Object.Value;
                    var moved = ctx.State.ThisTurnEventList.OfType<ZoneMoved>().LastOrDefault(z => z.Object == id && z.From == Zone.Battlefield);
                    var ctrl = moved?.LeftController ?? ctx.State.LastKnownOf(id)?.Controller ?? ctx.State.Object(id)?.Controller;
                    if (ctrl is { } c && opponents.Contains(c))
                        matched.Add(c);
                }
                return matched.Count;
            }
            case Special { Kind: "TwiceX" }:
                return ctx.X * 2;
            // "For each 1 damage prevented this way": what the shield just stopped.
            case DamageOrLifeTotal { Unit: "Damage", Change: "Prevented", When: "ThisWay" }:
                return ctx.LastAmount;
            case DamageOrLifeTotal { When: "ThisTurn", Player: { } whose } total when total.Unit == "Life" && total.Change is "Gained" or "Lost" || total.Unit == "Damage" && total.Change == "Dealt":
            {
                var players = Resolver.Players(whose, ctx).ToHashSet();
                var events = ctx.State.ThisTurnEventList;
                return total.Change switch
                {
                    "Gained" => events.OfType<LifeChanged>().Where(x => x.Delta > 0 && players.Contains(x.Player)).Sum(x => x.Delta),
                    "Lost" => events.OfType<LifeChanged>().Where(x => x.Delta < 0 && players.Contains(x.Player)).Sum(x => -x.Delta),
                    _ => events.OfType<DamageDealt>().Where(x => x.Target.IsPlayer && players.Contains(x.Target.Player.Value) && OfKind(total, x)).Sum(x => x.Amount),
                };
            }
            case Special { Kind: "All" }:
                return int.MaxValue;
            // "Whenever this creature's cumulative upkeep is paid, it gets +1/+0 … for each {b} or {r} spent this way": the mana
            // its latest payment this turn took (the trigger resolves before another payment for it can be made).
            case AmountOfManaSpent { For: Reference { Text: "this way" }, From: null } spentThisWay when spentThisWay.Kind is null || Colors.OfName(spentThisWay.Kind) is not null:
            {
                var payment = ctx.Source is { } payingFor ? ctx.State.ThisTurnEventList.OfType<CumulativeUpkeepPaid>().LastOrDefault(x => x.Object == payingFor && x.Paid) : null;
                return payment?.Spent is not { } took ? 0 : spentThisWay.Kind is { } colorName ? took.Of(Colors.OfName(colorName).Value) : took.Total;
            }
            // "The amount of mana spent to cast this spell".
            case AmountOfManaSpent { From: null } spentOn when spentOn.Kind is null or "Snow" || Colors.OfName(spentOn.Kind) is not null:
            {
                // (A spell that has left the stack, countered or resolved, as it last was there; one with no payment recorded had none.)
                var spells = Resolver.Objects(spentOn.For ?? new Self(), ctx);
                // "That spell", gone from the stack: no longer a spell to name, but the one the trigger is about.
                if (spells.Count == 0 && spentOn.For is ObjectSelector { Quantifier: Quantifier.Those } or Reference && ctx.TriggerSubject is { Object: { } subject } && ctx.State.LastOnStackOf(subject) is not null)
                    spells = [subject];
                var paid = spells.Select(id => ctx.State.Object(id) is { SpentToCast: not null } now ? now : ctx.State.LastOnStack?.GetValueOrDefault(id))
                    .Where(x => x?.SpentToCast is not null).ToList();
                if (paid.Count == 0 && spells.Any(id => ctx.State.Object(id) is not null))
                    return 0;
                return paid.Count == 0 ? null
                    : spentOn.Kind == "Snow" ? paid[0].SpentToCast.Snow
                    : spentOn.Kind is { } colorName && Colors.OfName(colorName) is { } color ? paid[0].SpentToCast.Of(color) : paid[0].SpentToCast.Total;
            }
            // "For each mana from treasures spent to activate this ability": likewise, of the ability resolving.
            case AmountOfManaSpent { Kind: null, For: SelfAbility, From: ObjectSelector { Filter: var madeBy } }:
                return (ctx.State.Stack.FirstOrDefault(x => x.Id == ctx.Game?.ResolvingItem)?.SpentFromToActivate ?? [])
                    .Where(x => madeBy is null || Filters.Matches(ctx.State, madeBy with { Zone = null }, x.Made, ctx.Controller, ctx.Source)).Sum(x => x.Amount);
            // "For each mana from a treasure spent to cast it": the mana spent that sources of that kind made, as they were then.
            case AmountOfManaSpent { Kind: null, From: ObjectSelector { Filter: var made } } spentFrom:
            {
                // "Enter with … for each mana from a treasure spent to cast them": as it enters, "them" is the one entering (Game.Entered's source).
                var paid = Resolver.Objects(spentFrom.For ?? new Self(), ctx).Select(ctx.State.Object).FirstOrDefault(x => x?.SpentToCast is not null)
                    ?? (ctx.Source is { } entering && ctx.State.Object(entering) is { SpentToCast: not null } itself ? itself : null);
                return paid is null ? null
                    : (paid.SpentFrom ?? []).Where(x => made is null || Filters.Matches(ctx.State, made with { Zone = null }, x.Made, ctx.Controller, ctx.Source)).Sum(x => x.Amount);
            }
            // "Whenever you cast a permanent spell using mana produced by this land": the mana spent on it that this made.
            case AmountOfManaSpent { Kind: null, From: Self } spentFromThis:
            {
                var paid = Resolver.Objects(spentFromThis.For ?? new Self(), ctx).Select(ctx.State.Object).FirstOrDefault(x => x?.SpentToCast is not null);
                return paid is null ? null : (paid.SpentFrom ?? []).Where(x => x.Source == ctx.Source).Sum(x => x.Amount);
            }
            case Bound bound:
                return Evaluate(bound.Value, ctx);
            // "Equal to the number of lands controlled by the player who controls the fewest", "… the number of cards in the
            // hand of the player who has the fewest": how many of them each player in the game has ("that player" being
            // each in turn), the least (or the most) of those.
            case Extreme { Characteristic: "Count", Among: ObjectSelector counted } perPlayer:
            {
                var counts = ctx.State.PlayersInGame
                    .Select(p => Resolver.Objects(counted with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx with { Acting = p, Last = [TargetRef.Of(p)] }).Count)
                    .ToList();
                return counts.Count == 0 ? 0 : perPlayer.Which == "Least" ? counts.Min() : counts.Max();
            }
            case Extreme extreme:
            {
                // "The greatest power among other dragons you control and dragon cards in your graveyard": not this one.
                var values = Resolver.Objects(extreme.Among, ctx).Where(id => !extreme.Other || id != ctx.Source).Select(ctx.State.Object).Where(x => x is not null).Select(x => Filters.CharacteristicValue(extreme.Characteristic, x, Characteristics.Of(ctx.State, x))).ToList();
                if (values.Count == 0)
                    return 0;
                return extreme.Which == "Least" ? values.Min() : values.Max();
            }
            // "Whenever you cast a creature spell, … where x is the number of colors of mana spent to cast it" (Wildgrowth Archaic): on the spell cast.
            case DistinctCount { Aspect: "Color" or "Colors", Among: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.ManaSpent) }] } }
                when ctx.TriggerSubject is { Object: { } cast } && cast != ctx.Source && (ctx.State.Object(cast) is { Zone: Zone.Stack } onStack ? onStack : ctx.State.LastOnStackOf(cast)) is { } castSpell:
                return castSpell.SpentToCast is { } spentOnIt ? Colors.All.Count(c => spentOnIt.Of(c) > 0) : 0;
            // Converge: "the number of colors of mana spent to cast this spell".
            case DistinctCount { Aspect: "Color" or "Colors", Among: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.ManaSpent) }] } }:
                return Evaluate(new ColorsSpentToCast(), ctx);
            // "Each card type among permanents you've sacrificed this turn" (Korvold, Gleeful Glutton): each as it last was on the battlefield.
            case DistinctCount { Aspect: "CardType" or "CardTypes", Among: ObjectSelector { Filter.With: [ActedOn { Action: "Sacrificed", Span: "ThisTurn" } gave] } }:
            {
                var givers = Resolver.Players(gave.By, ctx).ToHashSet();
                return ctx.State.ThisTurnEventList.OfType<Sacrificed>().Where(x => givers.Contains(x.Player))
                    .Select(x => ctx.State.LastKnownOf(x.Object) ?? ctx.State.Object(x.Object)).Where(x => x is not null)
                    .SelectMany(x => Characteristics.Of(ctx.State, x).Types).Distinct().Count();
            }
            case DistinctCount distinct:
            {
                // "Among permanents you control and spells you've cast this turn": those spells as they were cast.
                IEnumerable<GameObject> Counted(Selector among) =>
                    among is Union { Members: { } members } ? members.SelectMany(Counted)
                    : among is ObjectSelector { Filter.With: [ActedOn { Action: "Cast", Span: "ThisTurn" } cast] }
                        ? Resolver.Players(cast.By, ctx).ToHashSet() is var casters ? ctx.State.ThisTurnEventList.OfType<SpellCast>().Where(x => casters.Contains(x.Item.Controller) && x.Item.Spell is not null)
                            .Select(ctx.State.AsCast) : []
                    : Resolver.Objects(among, ctx).Select(ctx.State.Object);
                var objects = Counted(distinct.Among).Where(x => x is not null).ToList();
                return distinct.Aspect switch
                {
                    "Color" or "Colors" => objects.SelectMany(x => Characteristics.Of(ctx.State, x).Colors).Distinct().Count(),
                    // "The number of different color pairs among permanents you control that are exactly two colors".
                    "ColorPair" or "ColorPairs" => objects.Select(x => Characteristics.Of(ctx.State, x).Colors).Where(x => x.Count == 2)
                        .Select(x => string.Join(",", x.OrderBy(c => c))).Distinct().Count(),
                    "CardType" or "CardTypes" => objects.SelectMany(x => Characteristics.Of(ctx.State, x).Types).Distinct().Count(),
                    // A creature with changeling is every creature type.
                    "CreatureType" or "CreatureTypes" => objects.Any(x => Characteristics.Of(ctx.State, x).HasKeyword("Changeling")) ? 300
                        : objects.SelectMany(x => Characteristics.Of(ctx.State, x).Subtypes).Where(x => !Characteristics.IsLandType(x)).Distinct().Count(),
                    "Name" or "Names" => objects.Select(x => x.Card.Name).Distinct().Count(),
                    // Domain: Plains, Island, Swamp, Mountain and Forest among them.
                    "BasicLandTypes" or "BasicLandType" => objects.SelectMany(x => Characteristics.Of(ctx.State, x).Subtypes).Where(_basicLandTypes.Contains).Distinct().Count(),
                    "ManaValues" or "ManaValue" => objects.Select(x => x.ManaValue).Distinct().Count(),
                    // "Each different mana cost among nonland cards": {2}{B} and {1}{B}{B} are different, the order of symbols isn't.
                    "ManaCosts" or "ManaCost" => objects.Select(x => CostKey(x.Card.ManaCost)).Distinct().Count(),
                    "Power" or "Powers" => objects.Select(x => Characteristics.Of(ctx.State, x).Power).Distinct().Count(),
                    // "The number of planeswalker types among planeswalkers you control": a planeswalker's subtypes are its planeswalker types.
                    "PlaneswalkerTypes" => objects.Where(x => Characteristics.Of(ctx.State, x).Types.Contains("Planeswalker")).SelectMany(x => Characteristics.Of(ctx.State, x).Subtypes).Distinct().Count(),
                    "PermanentTypes" => objects.SelectMany(x => Characteristics.Of(ctx.State, x).Types).Where(_permanentTypes.Contains).Distinct().Count(),
                    // "Three or more different kinds of counters among creatures you control."
                    "CounterKinds" or "CounterKind" => objects.SelectMany(x => (x.Counters ?? ImmutableDictionary<string, int>.Empty).Where(c => c.Value > 0 && !Game.IsMarkerCounter(c.Key)).Select(c => c.Key)).Distinct().Count(),
                    _ => null,
                };
            }
            case Devotion devotion:
            {
                // "Choose a color. Add … equal to your devotion to that color" (Nykthos): the color the source's controller chose.
                var chosenColor = ctx.Source is { } chooser ? (ctx.State.Object(chooser) ?? ctx.State.LastKnownOf(chooser))?.Chosen("Color") : null;
                var colors = devotion.Colors.Select(x => x is "ThatColor" or "TheChosenColor" ? chosenColor : x).Select(Colors.OfName).Where(x => x is not null).Select(x => x.Value).ToList();
                // "For each white mana symbol in its mana cost": one object's cost — the one a static ability is counting
                // for, or the ability's own.
                var counted = devotion.Of is null
                    ? ctx.State.Battlefield.Where(x => x.Controller == ctx.Controller)
                    : (Resolver.Objects(devotion.Of, ctx) is { Count: > 0 } resolved
                        ? resolved
                        : devotion.Of is Reference ? (ctx.TriggerSubject is { IsObject: true } its ? [its.Object.Value] : ctx.Source is { } own ? [own] : []) : [])
                        .Select(id => ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)).Where(x => x is not null);
                var devotionTotal = counted.Sum(x => colors.Sum(c => x.ManaCostNow.Colored.GetValueOrDefault(c)) + x.ManaCostNow.Hybrid.Count(h => h.Any(colors.Contains)) + x.ManaCostNow.TwoOrColors.Count(colors.Contains) + x.ManaCostNow.Phyrexians.Count(p => p.Any(colors.Contains)));
                // "Your devotion to each color and each combination of colors is increased by one" (a player's devotion, not one object's).
                // Read from the permanents' printed abilities: devotion decides whether a god is a creature, so going through the
                // active statics (which compute characteristics) would come back here.
                if (devotion.Of is null && colors.Count > 0)
                    foreach (var altar in ctx.State.Battlefield.Where(x => !x.FaceDown))
                        foreach (var more in Game.PrintedAbilities(altar).OfType<StaticAbility>().Select(x => x.Effect).OfType<DevotionIncrease>())
                            if (Resolver.Players(ctx.State, more.Player ?? new PlayerSelector(PlayerKind.You), altar.Controller, altar.Id).Contains(ctx.Controller))
                                devotionTotal += Evaluate(more.Amount, ctx) ?? 0;
                return devotionTotal;
            }
            default:
                return null;
        }
    }

    /// <summary>The cards exiled to craft the source, as it is now (Game.CraftedInto): none if it wasn't crafted, or has moved since.</summary>
    internal static IEnumerable<GameObject> CraftMaterials(EffectContext ctx)
    {
        if (ctx.Source is not { } id || ctx.State.Object(id) is not { } crafted)
            return [];
        // (As it enters, before the move is made, it's the object it will be.)
        var mark = $"{id.Value}:{crafted.ZoneChangeCount + (crafted.Zone == Zone.Battlefield ? 0 : 1)}";
        return ctx.State.All.Where(x => x.Chosen(Game.CraftedInto) == mark);
    }
}

/// <summary>Conditions as true or false in the game now; null when the engine can't evaluate one.</summary>
public static class Conditions
{
    /// <summary>How many of the counters "if it had one or more … counters on it" asks about what it's about had, as it last was on the battlefield if it has left.</summary>
    internal static int CountersHad(HasCountersCondition had, EffectContext ctx)
    {
        var state = ctx.State;
        var holders = Resolver.Targets(had.Holder, ctx);
        // (A token that died has ceased to exist.)
        if (holders.Count == 0 && had.Holder is Self && ctx.Source is { } ceased)
            holders = [TargetRef.Of(ceased)];
        return holders.Where(x => x.IsObject).Select(x => x.Object.Value)
            .Select(id => state.Object(id) is { Zone: Zone.Battlefield } still ? still : state.LastKnownOf(id) ?? state.Object(id))
            .Sum(x => x is null ? 0 : had.Counters.Kind is { } kind ? x.CountersOf(kind) : x.CountersInAll);
    }

    static readonly string[] _permanentTypes = ["Artifact", "Battle", "Creature", "Enchantment", "Land", "Planeswalker"];

    /// <summary>The most of <paramref name="objects"/> that have one color, card type, creature type or name in common.</summary>
    internal static int MostSharing(IEnumerable<GameObject> objects, string aspect, GameState state) =>
        // "Three cards with different names": how many names there are among them.
        aspect == "DifferentNames" ? objects.Select(x => x.Card.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() :
        // "Two nonland cards with the same name": a name in common.
        aspect == "Name" ? objects.SelectMany(Filters.NamesOf).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => x.Count()).DefaultIfEmpty(0).Max() :
        objects.Select(x => Characteristics.Of(state, x))
            .SelectMany(traits => aspect switch
            {
                // "Two cards that share all their card types": the very same types.
                "AllCardTypes" => [string.Join(' ', traits.Types.Order(StringComparer.Ordinal))],
                "Color" => traits.Colors.Select(x => x.ToString()),
                "CreatureType" => traits.Types.Contains("Creature") || traits.Types.Contains("Kindred") ? traits.Subtypes : [],
                "PermanentType" => traits.Types.Where(x => _permanentTypes.Contains(x)),
                _ => traits.Types,
            })
            .GroupBy(x => x).Select(x => x.Count()).DefaultIfEmpty(0).Max();

    static int? Ordinal(string ordinal) =>
        ordinal switch { "First" => 1, "Second" => 2, "Third" => 3, "Fourth" => 4, "Fifth" => 5, _ => null };

    /// <summary>
    /// "If a creature is dealt damage this way, it gets +5/+0", "if a werewolf is dealt damage this way, destroy it": what
    /// the condition found, under the name the branch reads it by (an unread name otherwise falls back to guesses).
    /// </summary>
    /// <summary>"A black permanent", "an artifact and an enchantment" as a test of what one controls: the same selector with no name bound.</summary>
    static Selector Unnamed(Selector selector) =>
        selector switch
        {
            ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Binding: not null } some => some with { Binding = null },
            Union union when union.Members.Select(Unnamed).ToList() is var members && !members.SequenceEqual(union.Members) => union with { Members = members },
            _ => selector,
        };

    /// <summary>The object an ability on the stack under <paramref name="stackId"/> is from: on the stack still, or, once countered, as it was put there.</summary>
    internal static GameObject AbilitySource(EffectContext ctx, int stackId) => AbilityItem(ctx, stackId)?.Source is { } id ? ctx.State.Object(id) : null;

    /// <summary>An ability as it is on the stack, or as it was put there where it has left it.</summary>
    internal static StackItem AbilityItem(EffectContext ctx, int stackId)
    {
        var found = ctx.State.Stack.FirstOrDefault(x => x.Id == stackId);
        if (ctx.Game is { } game)
            for (var i = game.Log.Count - 1; i >= 0 && found is null; i--)
                found = game.Log[i] switch
                {
                    Triggered { Item: var item } when item.Id == stackId => item,
                    AbilityActivated { Item: var item } when item.Id == stackId => item,
                    SpellCopied { Item: var item } when item.Id == stackId => item,
                    _ => null,
                };
        return found;
    }

    static List<GameObject> Bound(ObjectSelector selector, List<GameObject> found, EffectContext ctx)
    {
        if (selector.Binding is { } binding)
            ctx.Binds[binding] = found.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        return found;
    }

    /// <summary>Whether a triggered ability of the source itself is what resolves now: what it asks of its source is known of it even once that has left.</summary>
    static bool ResolvesFor(EffectContext ctx) =>
        ctx.Game is { ResolvingItem: >= 0 } game && ctx.State.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Kind: StackKind.Triggered } item && item.Source is { } source && source == ctx.Source;

    public static bool? Evaluate(Condition condition, EffectContext ctx)
    {
        var state = ctx.State;
        // How the source was cast is known of it as it was, whatever became of its card (Archangel of Wrath killed and returned to hand with her triggers on the stack).
        IEnumerable<GameObject> OfItself(Selector spell) => spell is null or Self && Interpreter.SourceAsItWas(ctx) is { } itWas ? [itWas] : null;
        switch (condition)
        {
            case null:
                return true;
            case SourceTapped:
                return ctx.Source is { } tappedSource && ctx.State.Object(tappedSource) is { Tapped: true };
            case AtMaxSpeed:
                return ctx.State.Player(ctx.Controller).Speed >= 4;
            // "Each player who doesn't have max speed": the player judged, where one is.
            case HasMaxSpeed max:
                return (max.Player is null ? [ctx.Subject is { IsPlayer: true } who ? who.Player.Value : ctx.Controller] : Resolver.Players(max.Player, ctx)) is { Count: > 0 } racers && racers.All(x => ctx.State.Player(x).Speed >= 4);
            case ItsAnExtraTurn extraTurn:
                return ctx.State.ExtraTurn != extraTurn.Negated;
            case IsSolved:
                return ctx.Source is { } solvable && (ctx.State.Object(solvable) is not { Zone: Zone.Battlefield } theCase || Filters.Designated(ctx.State, theCase, "Solved"));
            case AbilityResolvedNthTime nth when Ordinal(nth.Ordinal) is { } wanted:
                return ctx.Source is not null && Quantities.TimesResolved(ctx) == wanted;
            case Evolves:
            {
                if (ctx.Source is not { } evolving || state.Object(evolving) is not { } self || ctx.TriggerSubject is not { IsObject: true } entered || state.Object(entered.Object.Value) is not { } other)
                    return null;
                var mine = Characteristics.Of(state, self);
                var theirs = Characteristics.Of(state, other);
                return theirs.Power > mine.Power || theirs.Toughness > mine.Toughness;
            }
            case And and:
            {
                bool? result = true;
                foreach (var part in and.Conditions)
                {
                    var value = Evaluate(part, ctx);
                    if (value is null)
                        return null;
                    result &= value;
                }
                return result;
            }
            case Not not:
                return !Evaluate(not.Condition, ctx);
            case Or either:
            {
                bool? result = false;
                foreach (var part in either.Conditions)
                {
                    var value = Evaluate(part, ctx);
                    if (value == true)
                        return true;
                    if (value is null)
                        result = null;
                }
                return result;
            }
            case WasCast wasCast:
            {
                // "When this creature enters, if you cast it" (Hypnox), it having left before that resolves: how it was cast is known of
                // it as it last was (608.2h).
                var objects = Resolver.Objects(wasCast.Spell ?? new Self(), ctx).Select(x => HasLeft(x) ? state.LastKnownOf(x) ?? state.Object(x) : state.Object(x)).Where(x => x is not null)
                    // "Exile this spell. If you cast it during your main phase, …" (Emergency Powers): as it was on the stack.
                    .Select(x => x.Zone is not (Zone.Stack or Zone.Battlefield) && state.LastOnStackOf(x.Id) is { } spellWas && spellWas.ZoneChangeCount == x.ZoneChangeCount - 1 ? spellWas : x).ToList();
                if (objects.Count == 0 && ctx.Source is { } goneToken && wasCast.Spell is null or Self or Reference { Text: "it" } && HasLeft(goneToken) && state.LastKnownOf(goneToken) is { } tokenWas)
                    objects = [tokenWas];
                if (objects.Count == 0)
                    return wasCast.Negated;
                bool HasLeft(ObjectId x) => x == ctx.Source && ResolvesFor(ctx) && state.Object(x) is not { Zone: Zone.Battlefield };
                return objects.Any(x => CastSo(x, wasCast)
                    // "Whenever a creature enters, if you cast it" (Wild Pair): not one another player cast and controls.
                    && (wasCast.By is not PlayerSelector { Kind: PlayerKind.You } || wasCast.Spell is null or Self || x.Zone != Zone.Battlefield || x.Controller == ctx.Controller)) != wasCast.Negated;
            }
            case ManaSpent spent:
            {
                // "If no mana was spent to cast it" (Lavinia, Azorius Renegade): none at all, a spell cast free (with nothing
                // recorded spent) among them; "at least 0" countered Greasefang cast for three.
                var none = spent.Amount is Fixed { Value: 0 } && spent.Color is null;
                // "If no colored mana was spent to cast it" (Void Mirror): none of any color, a spell cast free among them.
                var noColored = spent.Amount is Fixed { Value: 0 } && spent.Exactly && spent.Color == "Colored";
                // "If mana from a treasure was spent to activate this ability" (Jetmir's Fixer): asked of the ability resolving.
                var ability = spent.For is SelfAbility ? state.Stack.FirstOrDefault(x => x.Id == ctx.Game?.ResolvingItem) : null;
                var objects = spent.For is SelfAbility ? [] : (OfItself(spent.For) ?? Resolver.Objects(spent.For ?? new Self(), ctx).Select(state.Object)).Where(x => x is not null && (x.SpentToCast is not null || (none || noColored) && x.Zone == Zone.Stack)).ToList();
                if (objects.Count == 0 && ability is null)
                    return false;
                var pool = (ability is not null ? ability.SpentToActivate : objects[0].SpentToCast) ?? ManaPool.Empty;
                if (none)
                    return pool.Total == 0;
                // "If {s} of any of that spell's colors was spent to cast it": how many of its colors snow mana was.
                // "If at least three mana of the same color was spent to cast it" (Clockwork Servant): the most spent of any one color.
                // "If three or more mana from creatures was spent to cast it" (Inga and Esika): only what those made.
                var amount = spent.From is not null ? Quantities.Evaluate(new AmountOfManaSpent(spent.For, From: spent.From), ctx) ?? 0
                    // "If exactly three colors of mana were spent" (Paragon of Modernity): how many colors, not how much mana.
                    : spent.Color == "ColorsOfMana" ? Colors.All.Count(c => pool.Of(c) > 0)
                    : spent.Color is { } colorName ? Colors.OfName(colorName) is { } color ? pool.Of(color) : colorName == "Colorless" ? pool.Colorless : colorName == "Colored" ? Colors.All.Sum(pool.Of) : colorName == "Snow" ? pool.Snow
                    : colorName == "SameColor" ? Colors.All.Max(pool.Of)
                    : colorName == "SnowOfItsColors" && objects.Count > 0 ? (pool.SnowColors ?? []).Count(Characteristics.Of(state, objects[0]).Colors.Contains) : 0 : pool.Total;
                return spent.Amount switch
                {
                    Bound bound when Quantities.Evaluate(bound.Value, ctx) is { } threshold => Filters.Compare(amount, bound.Comparison, threshold),
                    Fixed exactly => spent.Exactly ? amount == exactly.Value : amount >= exactly.Value,
                    null => amount > 0,
                    _ => null,
                };
            }
            // "If it was kicked twice": both of its kickers, or its multikicker twice.
            case WasCastWith { Twice: true, How: "Kicked" } twice:
            {
                var kicked = (OfItself(twice.Spell) ?? Resolver.Objects(twice.Spell, ctx).Select(state.Object)).Where(x => x is not null)
                    .Select(x => x.Zone is Zone.Graveyard or Zone.Exile && state.LastKnownOf(x.Id) is { } known && known.ZoneChangeCount == x.ZoneChangeCount - 1 ? known : x).ToList();
                return kicked.Count == 0 ? null : kicked.Any(x => x.WasCastWith("Kicked2")) != twice.Negated;
            }
            case WasCastWith { Twice: false } cast:
            {
                // A permanent that has left the battlefield ("when it dies, if it was cast for its blitz cost") as it last was there;
                // a spell countered before "if that spell was kicked" is asked, as it last was on the stack.
                var objects = (OfItself(cast.Spell) ?? Resolver.Objects(cast.Spell, ctx).Select(state.Object)).Where(x => x is not null)
                    .Select(x => x.Zone is Zone.Graveyard or Zone.Exile && state.LastOnStackOf(x.Id) is { } spellWas && spellWas.ZoneChangeCount == x.ZoneChangeCount - 1 ? spellWas
                        : x.Zone is Zone.Graveyard or Zone.Exile && state.LastKnownOf(x.Id) is { } known && known.ZoneChangeCount == x.ZoneChangeCount - 1 ? known : x).ToList();
                // "If this spell's additional cost was paid": the optional one, recorded as it was (Casting.PlanAdditional).
                var how = Game.OptionOf(cast.How);
                // "If her sneak cost was paid this turn" (Karai): in this turn's casting of it.
                return objects.Count == 0 ? null : objects.Any(x => x.WasCastWith(how) && (cast.Span != "ThisTurn" || state.ThisTurnEventList.OfType<SpellCast>().Any(c => c.Item.Spell == x.Id))) != cast.Negated;
            }
            // "If you search your library this way" (Unlucky Cabbage Merchant), of the player and not of a permanent.
            case WasAffectedThisWay { Object: PlayerSelector searcher, Action: "SearchesLibrary" }:
                return History.Evaluate(new Happened(new PlayerAction(searcher, "SearchedLibrary"), "ThisWay"), ctx);
            case WasAffectedThisWay affected:
            {
                // "When you reveal a creature card this way": what the reveal revealed, whatever the steps since did with the cards.
                var targets = affected.Action == "Revealed" && ctx.Bindings?.GetValueOrDefault(Interpreter.RevealedThisWay) is { } revealedEarlier ? revealedEarlier
                    // "Discard a card. If you do, draw a card. If a creature card was discarded this way, …": the discard, not the draw since.
                    // (And "mill a card. If a land card is milled this way, create a Treasure token. If a creature card is milled this way, …"
                    // (Old Rutstein): the card milled, not the token made since.)
                    : affected.Action is "Discarded" or "Milled" or "Exiled" or "Destroyed" && ctx.Binds.TryGetValue(Interpreter.ThisWayKey(affected.Action + "ThisWay"), out var doneEarlier) ? doneEarlier
                    // "Sacrifice another creature: put a +1/+1 counter on this creature. If an outlaw was sacrificed this way, …":
                    // the sacrifice, not what the step since did; what the cost sacrificed, where no step sacrificed anything.
                    : affected.Action == "Sacrificed" && ctx.Binds.TryGetValue(Interpreter.ThisWayKey("SacrificedThisWay"), out var sacrificedEarlier) ? sacrificedEarlier
                    : affected.Action == "Sacrificed" && ctx.Binds.TryGetValue("#cost", out var sacrificedAsCost) && sacrificedAsCost.Count > 0 ? sacrificedAsCost
                    // "Put one of them into your hand and the other into your graveyard. If you put an artifact card into your hand this way" (Chrome Courier):
                    // the one in the hand, not the other, which was put away after it.
                    : affected.Action == "PutIntoHand" && ctx.Game is { } putting ? putting.PutIntoHandWhileResolving()
                    : ctx.Affected ?? ctx.Last ?? [];
                // What was sacrificed is asked about as it last was on the battlefield ("if a modified creature was sacrificed this way").
                var pool = targets.Where(x => x.IsObject).Select(x => (affected.Action == "Sacrificed" ? state.LastKnownOf(x.Object.Value) : null) ?? state.Object(x.Object.Value)).Where(x => x is not null).ToList();
                // "Draw a card. Then you may discard a nonland card. When you discard a card this way, …" (Serum-Core Chimera) with none discarded:
                // the card drawn isn't one.
                if (affected.Action == "Discarded")
                    pool = pool.Where(x => state.ThisTurnEventList.Any(e => e is Discarded gone && gone.Card == x.Id)).ToList();
                // "If that spell is countered this way, its controller may put a creature card from their hand onto the battlefield" (Fold into
                // Aether): not one that can't be countered, and so is still there.
                if (affected.Action == "Countered")
                    pool = pool.Where(x => x.Zone != Zone.Stack).ToList();
                // "If a creature card is put into a graveyard this way" (Come Back Wrong): not one exiled instead, nor one that never left.
                if (affected.Action == "PutIntoAGraveyard")
                    pool = pool.Where(x => x.Zone == Zone.Graveyard).ToList();
                // "Return that card to its owner's hand. If that card is returned to its owner's hand this way" (Puppet Master): not one that was
                // gone from the graveyard by then.
                if (affected.Action == "Returned")
                    pool = pool.Where(x => ctx.Game?.MovedWhileResolving(x.Id) != false).ToList();
                // "If a colorless creature is dealt damage this way" (Pathway Arrows): not where all of it was prevented.
                if (affected.Action == "DealtDamage")
                {
                    targets = targets.Where(x => ctx.Game?.DamagedWhileResolving(x) != false).ToImmutableList();
                    pool = pool.Where(x => targets.Contains(TargetRef.Of(x.Id))).ToList();
                }
                return affected.Object switch
                {
                    // "If a player is dealt damage this way, scry 1" (Play with Fire): match players in the affected targets.
                    PlayerSelector players => Resolver.Players(players, ctx).Any(p => targets.Any(x => x.IsPlayer && x.Player == p)),
                    // "If a permanent's ability is countered this way, destroy that permanent", "if an ability of an artifact,
                    // creature, or planeswalker is countered this way, that permanent loses all abilities": the abilities
                    // the step before countered, by their sources, and "that permanent" is the source.
                    ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Ability) }], With: [Related { Relation: Relation.AbilityOf, To: ObjectSelector source }] } } =>
                        Bound(source, targets.Where(x => x.IsAbility).Select(x => AbilitySource(ctx, x.Ability.Value)).Where(x => x is not null).Distinct()
                            .Where(x => Filters.Matches(state, source.Filter ?? new ObjectFilter(), x, ctx.Controller, ctx.Source, ctx: ctx)).ToList(), ctx).Count > 0,
                    // "If two nonland cards that share a color were milled this way": that many of them with one color (or type) in common.
                    ObjectSelector { Filter: { With: { } with } sharing, Count: var wanted } when with.OfType<ShareAspect>().FirstOrDefault() is { } share =>
                        MostSharing(pool.Where(x => Resolver.PoolMatches(sharing with { With = with.Where(p => p is not ShareAspect).ToList() }, x, ctx)), share.Aspect, state)
                            >= Math.Max(2, wanted is null ? 2 : Quantities.Evaluate(wanted, ctx) ?? 2),
                    // ("If another desert was returned this way": not the source itself, Arid Archway.)
                    ObjectSelector { Filter: var filter } selector => Bound(selector, pool.Where(x => (!selector.Other || x.Id != ctx.Source) && Resolver.PoolMatches(filter ?? new ObjectFilter(), x, ctx)).ToList(), ctx).Count > 0,
                    var named => Resolver.Objects(named, ctx).Any(id => pool.Any(x => x.Id == id)),
                };
            }
            case VotedLikeYou voted:
            {
                var votes = state.Votes ?? [];
                var mine = votes.Where(x => x.Voter == ctx.Controller).Select(x => x.Object?.ToString() ?? x.Choice).ToHashSet();
                return Resolver.Players(voted.Player, ctx).Any(p => votes.Where(x => x.Voter == p).Select(x => x.Object?.ToString() ?? x.Choice)
                    .Any(choice => mine.Contains(choice) == voted.Agreed));
            }
            case HandSize hand:
            {
                var players = Resolver.Players(hand.Player, ctx);
                if (players.Count == 0)
                    return null;
                // ("Each player has no cards in hand": all of them, not one.)
                return hand.Player is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } ? players.All(Fits) : players.Any(Fits);
                bool Fits(PlayerId p)
                {
                    var size = state.Player(p).Hand.Count;
                    // "Draw cards equal to the difference": how far apart the hands were.
                    int Noted(int mine, int theirs)
                    {
                        if (ctx.Game is { } game)
                            game.LastDifference = Math.Abs(mine - theirs);
                        return mine;
                    }
                    if (hand.ComparedTo is { } compared)
                    {
                        var comparison = compared.Comparison switch { "More" or "Greater" => Comparison.Greater, "Fewer" or "Less" => Comparison.Less, _ => Comparison.Equal };
                        // ("If that player has more cards in hand than each other player": the others are those other than that player.)
                        var others = compared.Than is PlayerSelector { Kind: PlayerKind.EachOtherPlayer } ? state.PlayersInGame : Resolver.Players(compared.Than, ctx);
                        return others.Where(o => o != p).All(o => Filters.Compare(Noted(size, state.Player(o).Hand.Count), comparison, state.Player(o).Hand.Count));
                    }
                    return hand.Size switch
                    {
                        Fixed exactly => size == exactly.Value,
                        Bound bound when Quantities.Evaluate(bound.Value, ctx) is { } threshold => Filters.Compare(Noted(size, threshold), bound.Comparison, threshold),
                        null => size > 0,
                        _ => false,
                    };
                }
            }
            // "This spell costs {1} less to cast if it targets …": "it" is the spell.
            case Targets targets when targets.Spell is Self or Reference { Text: "it" }:
            {
                var chosen = ctx.TargetsBySelector.Values.SelectMany(x => x).Distinct().ToList();
                // "If it targets two creatures you control": that many of them.
                if (targets.Target is ObjectSelector { Filter: var filter, Count: var needed })
                    return chosen.Count(t => t.IsObject && state.Object(t.Object.Value) is { } obj && Filters.Matches(state, filter, obj, ctx.Controller, ctx.Source, ctx: ctx)) >= ((needed as Fixed)?.Value is > 1 and var many ? many : 1);
                if (targets.Target is PlayerSelector)
                    return chosen.Any(t => t.IsPlayer && Resolver.Players(targets.Target, ctx).Contains(t.Player.Value));
                return null;
            }
            // "If an opponent controls more lands than you", "unless you control more creatures than defending player".
            case CompareControl compare when compare.Objects is ObjectSelector { Filter: var filter }:
            {
                int Count(PlayerId player) => state.Battlefield.Count(x => x.Controller == player && Filters.Matches(state, filter, x, ctx.Controller, ctx.Source, ctx: ctx));
                var subjects = compare.Player is null ? [ctx.Controller] : Resolver.Players(compare.Player, ctx);
                // ("Controls the most creatures or is tied for the most": Hooded Horror.)
                bool Beats(int mine, int theirs) => compare.Bound switch { "AtMost" => mine < theirs, "MostOrTied" => mine >= theirs, _ => mine > theirs };
                return subjects.Any(subject =>
                {
                    var others = compare.ComparedTo is PlayerSelector { Kind: PlayerKind.EachOtherPlayer }
                        ? state.PlayersInGame.Where(p => p != subject).ToList()
                        : Resolver.Players(compare.ComparedTo, ctx).Where(p => p != subject).ToList();
                    if (others.Count == 0)
                        return false;
                    var any = compare.ComparedTo is PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.AnyPlayer };
                    return any ? others.Any(o => Beats(Count(subject), Count(o))) : others.All(o => Beats(Count(subject), Count(o)));
                });
            }
            // "If you controlled a mount as you cast this spell": noted then (Game.Cast), and live only while it's being cast (Soul Transfer's modes).
            case Controls { Tense: nameof(ControlledWhen.AsCast) } asCast:
                return ctx.Source is { } castAs && state.Object(castAs) is { } itself && (itself.Zone == Zone.Battlefield || state.Stack.Any(x => x.Spell == castAs))
                    ? itself.WasCastWith(nameof(ControlledWhen.AsCast)) : Evaluate(asCast with { Tense = null }, ctx);
            // "As long as no opponent controls a white or blue creature" (Kavu Runner): the only ones it is said of.
            case Controls { Player: PlayerSelector { Kind: PlayerKind.NoPlayer } } none:
                return Evaluate(none with { Player = new PlayerSelector(PlayerKind.EachOpponent), Negated = !none.Negated }, ctx);
            // "If a player controls no creatures" (Sothera): either of them, whatever the other has.
            case Controls { Negated: true, Connective: not "Unless", Player: PlayerSelector { Kind: PlayerKind.AnyPlayer } } lacking:
                return Resolver.Players(lacking.Player, ctx).Any(x => Evaluate(lacking with { Player = new PlayerSelector(PlayerKind.You) }, ctx with { Controller = x }) == true);
            case Controls named when Unnamed(named.Objects) is var unnamed && !ReferenceEquals(unnamed, named.Objects):
                // "If you control a black permanent, destroy the creature instead", "tap x target creatures. if you control a
                // creature with power 4 or greater, those creatures don't untap": a test of what's there that names none of it,
                // so what the branch names (the target) isn't overwritten by the permanents the test found.
                return Evaluate(named with { Objects = unnamed }, ctx);
            case Controls controls:
            {
                var players = Resolver.Players(controls.Player, ctx);
                // "You control no suspected skeletons": none of all there are (a count of zero would pick none of them).
                var objects = Resolver.Objects(controls.Objects is ObjectSelector { Count: Fixed { Value: 0 } } none ? none with { Quantifier = Quantifier.All, Count = null } : controls.Objects, ctx)
                    // ("Any other player may pay that spell's mana cost": a player other than the one who controls that spell.)
                    // ("If you controlled that permanent, draw a card" (Geistwave), once it's returned, destroyed or exiled: as it left.)
                    .Select(x => controls.Tense == "Controlled" && state.Object(x) is not { Zone: Zone.Battlefield } && state.LastKnownOf(x) is { } left ? left with { Zone = Zone.Battlefield } : state.Object(x))
                    .Where(x => x is { Zone: Zone.Battlefield } || x is { Zone: Zone.Stack } && controls.Objects is Reference { Text: "that spell" }).ToList();
                // "Three or more creatures with different powers": distinct among the player's own.
                if (controls.Objects is ObjectSelector { Filter: { } distinct } && distinct.With?.Any(x => x is Distinct) == true)
                    objects = Filters.DistinctBy(state.Battlefield.Where(x => players.Contains(x.Controller) && Filters.Matches(state, distinct, x, ctx.Controller, ctx.Source, ctx: ctx)), distinct, state, x => x).ToList();
                var count = objects.Count(x => players.Contains(x.Controller));
                var holds = controls.Objects is ObjectSelector { Count: Bound bound } && Quantities.Evaluate(bound.Value, ctx) is { } threshold
                    ? Filters.Compare(count, bound.Comparison, threshold)
                    : controls.Objects is ObjectSelector { Count: Fixed { Value: 0 } } ? count == 0
                    // "If you control each creature on the battlefield with the greatest power": all that are tied for it.
                    : controls.Objects is ObjectSelector { Quantifier: Quantifier.Each } ? count > 0 && count == objects.Count : count > 0;
                // "Enters tapped unless you control a plains", "can't attack unless defending player controls an island": the condition is that they don't.
                return holds != (controls.Negated ^ controls.Connective == "Unless");
            }
            case CountCondition counted:
            {
                var count = Quantities.AttachedAsItLeft(counted.Of, ctx) ?? Resolver.Targets(counted.Of, ctx).Count;
                var threshold = Quantities.Evaluate(counted.Threshold, ctx);
                return threshold is null ? null : Filters.Compare(count, counted.Comparison, threshold.Value);
            }
            case CompareCount compare:
            {
                // "Unless a player has 13 or less life", "if an opponent has 10 or less life": any one of them will do; "if each
                // player has 10 or less life": every one of them. "If a player has more life than each other player": the others
                // are the ones other than the player asked about.
                if (compare.Count is LifeTotal { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent or PlayerKind.EachPlayer or PlayerKind.EachOpponent } asked }
                    && Resolver.Players(asked, ctx) is { Count: > 1 } players)
                {
                    bool? Holds(PlayerId player) =>
                        Quantities.Evaluate(compare.Threshold, compare.Threshold is LifeTotal { Player: PlayerSelector { Kind: PlayerKind.EachOtherPlayer } } ? ctx with { Controller = player } : ctx) is { } than
                            ? Filters.Compare(state.Player(player).Life, compare.Comparison, than)
                            : null;
                    var each = players.Select(Holds).ToList();
                    if (each.Any(x => x is null))
                        return null;
                    return asked.Kind is PlayerKind.EachPlayer or PlayerKind.EachOpponent ? each.All(x => x == true) : each.Any(x => x == true);
                }
                // "You choose a nonland card from it. Exile that card. If the card's mana value is 1 or less" (Soul Search) with no such card: no mana value, not 0.
                if (compare.Count is CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those } those } && Resolver.Objects(those, ctx).Count == 0)
                    return false;
                var count = Quantities.Evaluate(compare.Count, ctx);
                // "If that player has more life than each other player" (Battle Angels of Tyr): than each player other than that one.
                var threshold = compare is { Count: LifeTotal { Player: { } whose }, Threshold: LifeTotal { Player: PlayerSelector { Kind: PlayerKind.EachOtherPlayer } } } && Resolver.Players(whose, ctx) is [var one]
                    ? Quantities.Evaluate(compare.Threshold, ctx with { Controller = one }) : Quantities.Evaluate(compare.Threshold, ctx);
                return count is null || threshold is null ? null : Filters.Compare(count.Value, compare.Comparison, threshold.Value);
            }
            // "If it shares a creature type with this creature" (Leaf-Crowned Elder's kinship), "if it shares a card type with the exiled card":
            // asked of that object where it is, the top card of a library as well, and not of the permanents.
            case ThereAre { Objects: ObjectSelector { Quantifier: Quantifier.Any, Count: null, Filter: { Kinds: null, Qualifiers: null, Zone: null, Controller: null, With: { } said } asking } }
                when said.OfType<Related>().FirstOrDefault(x => x is { Relation: Relation.Is, To: not Self }) is { } same:
                return Resolver.Objects(same.To, ctx).Select(state.Object).Any(x => x is not null
                    && Filters.Matches(state, asking with { Kinds = [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], With = said.Where(p => p != same).ToList() }, x, ctx.Controller, ctx.Source, ctx: ctx));
            // "If this permanent is attached to a creature you control": what it's attached to must be one (Springheart Nantuko on an
            // opponent's creature copied it).
            case ThereAre { Objects: ObjectSelector { Quantifier: Quantifier.Attached, Filter: { } worn } attached }:
                return Resolver.Objects(attached, ctx).Select(state.Object).Any(x => x is not null && Filters.Matches(state, worn, x, ctx.Controller, ctx.Source, ctx: ctx));
            case ThereAre exist:
            {
                var objects = Resolver.Objects(exist.Objects is ObjectSelector { Count: Fixed { Value: 0 } } none ? none with { Quantifier = Quantifier.All, Count = null } : exist.Objects, ctx);
                if (exist.Objects is ObjectSelector { Count: Fixed { Value: 0 } })
                    return objects.Count == 0;
                if (exist.Objects is ObjectSelector { Count: Bound bound } && Quantities.Evaluate(bound.Value, ctx) is { } threshold)
                    return Filters.Compare(objects.Count, bound.Comparison, threshold);
                return objects.Count > 0;
            }
            // "If two or more creatures are tied for least power, you choose one of them": the choice is made where the one with the least is picked.
            case TiedForExtreme { Characteristic: "Power" or "Toughness" }:
                return false;
            case TiedForExtreme extreme:
            {
                if (extreme.Characteristic == "ManaValue" && ctx.Subject is { IsObject: true } objRef && state.Object(objRef.Object.Value) is { } testedObj)
                {
                    var pool = (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => state.Object(x.Object.Value))
                        .Where(x => x is not null && x.Card.IsCreature).ToList();
                    if (pool.Count == 0)
                        return false;
                    var extremeMv = extreme.Which is "Least" or "Fewest" or "Lowest" ? pool.Min(o => o.ManaValue) : pool.Max(o => o.ManaValue);
                    return testedObj.ManaValue == extremeMv;
                }
                int Measure(PlayerId p) => extreme.Characteristic switch
                {
                    "Creatures" => state.Battlefield.Count(o => o.Controller == p && Characteristics.Of(state, o).IsCreature),
                    "Lands" => state.Battlefield.Count(o => o.Controller == p && Characteristics.Of(state, o).Types.Contains("Land")),
                    "Permanents" => state.Battlefield.Count(o => o.Controller == p),
                    "CardsInHand" => state.Player(p).Hand.Count,
                    "Life" => state.Player(p).Life,
                    _ => 0,
                };
                var scores = state.PlayersInGame.Select(Measure).ToList();
                if (scores.Count == 0)
                    return false;
                var target = extreme.Which is "Least" or "Fewest" or "Lowest" ? scores.Min() : scores.Max();
                var testedPlayer = ctx.Subject is { IsPlayer: true } sp ? sp.Player.Value : (ctx.Acting ?? ctx.Controller);
                return Measure(testedPlayer) == target;
            }
            case IsKind kind:
            {
                // "If the sacrificed permanent was a Treasure" (Evereth, Viceroy of Plunder): as it last was on the battlefield, and a token has ceased to exist since.
                var given = kind.Object is ObjectSelector { Filter.Qualifiers: { } said } && said.Any(q => q is { Vocabulary: "ThisWayAction", Quality: "Sacrificed", Negated: false })
                    || kind.Object is Reference { Text: "the sacrificed creature" or "the sacrificed permanent" };
                GameObject Judged(ObjectId id) => state.Object(id) is { } now && (!given || now.Zone == Zone.Battlefield) ? now
                    : given || kind.Object is ObjectSelector { Filter.Qualifiers: { } done } && done.Any(q => q.Vocabulary == "ThisWayAction")
                        ? state.LastKnownOf(id) is { } then ? then with { Zone = Zone.Battlefield } : state.Object(id) : null;
                var objects = Resolver.Objects(kind.Object, ctx).Select(Judged).Where(x => x is not null).ToList();
                // "If it's a land card" about what was revealed, when nothing was, or "if the top card of target player's graveyard is a creature card" with none there: it isn't.
                if (objects.Count == 0)
                    return kind.Object is ObjectSelector { Quantifier: Quantifier.Those or Quantifier.Attached or Quantifier.Count } or ObjectSelector { Filter.Zone: not null } or Reference ? kind.Negated : null;
                // "Whenever this permanent is dealt damage, if it's a creature, …" (Phyrexian Totem): as it last was, where that damage destroyed it.
                var left = kind.Object is Self && objects is [{ Zone: not (Zone.Battlefield or Zone.Stack) } gone] && state.LastKnownOf(gone.Id) is not null;
                if (left)
                    objects = [state.LastKnownOf(objects[0].Id) with { Zone = Zone.Battlefield }];
                var holds = objects.All(obj =>
                {
                    // "Reveal target face-down permanent. If it's a creature card, …" (Hauntwoods Shrieker): the card it is, not the
                    // 2/2 it's shown as (a manifested Go for the Throat was turned face up).
                    var traits = (left || obj.Zone == Zone.Battlefield && state.Object(obj.Id) is not { Zone: Zone.Battlefield }) && state.LastKnownTraitsOf(obj.Id) is { } lastTraits ? lastTraits
                        : obj is { FaceDown: true, Zone: Zone.Battlefield } && kind.Kinds.Any(k => k.Vocabulary == "CardType")
                        ? Characteristics.Of(state, obj with { FaceDown = false }) : Characteristics.Of(state, obj);
                    // "If that card has the chosen name" of a card in a hand or library: what else is asked is asked of a card (or of a spell on the stack).
                    // ("If that permanent was a Liliana planeswalker" of one destroyed, Liliana's Defeat: the kind is asked beside it.)
                    var asked = kind.Qualified is { } qualified && (qualified.Kinds is null || qualified.Kinds.SequenceEqual(kind.Kinds)) && obj.Zone != Zone.Battlefield
                        ? kind.Qualified with { Kinds = [new Term(obj.Zone == Zone.Stack ? nameof(ObjectKind.Spell) : nameof(ObjectKind.Card), nameof(ObjectKind))] }
                        : kind.Qualified;
                    // "If it's a nonland card": no kind named, only what qualifies it.
                    // "If it's a permanent card" of a card off the battlefield (revealed, milled, in a graveyard): a card of a permanent type.
                    bool PermanentCard(Term k) => k is { Value: nameof(ObjectKind.Permanent), Vocabulary: "CardType" } && obj.Zone != Zone.Battlefield && traits.Types.Any(_permanentTypes.Contains);
                    return (kind.Kinds.Count == 0 && asked is not null || kind.Kinds.Any(k => PermanentCard(k) || Filters.KindMatches(k, obj, traits, state))) && (asked is null || Filters.Matches(state, asked with { Zone = null }, obj, ctx.Controller, ctx.Source, ctx: ctx));
                });
                return holds != kind.Negated;
            }
            // "If it exploited that creature": this one's exploit sacrificed it, a token as well as a card.
            case ObjectIs { Aspects: [{ Value: "ExploitedByThis" }] } exploited:
            {
                var eaten = Resolver.Targets(exploited.Object, ctx).Where(x => x.IsObject).Select(x => x.Object.Value).ToList();
                return state.ThisTurnEventList.OfType<KeywordActionTaken>().Any(x => x.Keyword == "Exploit" && x.Object == ctx.Source && x.Other is { } other && eaten.Contains(other)) != exploited.Negated;
            }
            // "If it wasn't put onto the battlefield with this ability" (Kodama of the East Tree): this one's (Interpreter's ChangeZone).
            case ObjectIs { Aspects: [{ Value: GameObject.PutWithThis }] } putWith:
                return Resolver.Targets(putWith.Object, ctx).Any(x => x.IsObject && ctx.Source is { } putter && state.Object(x.Object.Value)?.Chosen(GameObject.PutWithThis) == putter.Value.ToString()) != putWith.Negated;
            // "If that player is you" (The Ghoul, Gunslinger).
            case ObjectIs { Aspects: [{ Value: "You", Vocabulary: "PlayerIdentity" }] } isYou:
                return Resolver.Players(isYou.Object, ctx).Contains(ctx.Controller) != isYou.Negated;
            case ObjectIs aspect:
            {
                // "If this creature is tapped" of what has the ability, gone as that resolves, is judged as "was" is: as it last was (rule 608.2h).
                // (And "if this creature is enchanted": Dreampod Druid.)
                var past = aspect.Tense == "Was" || aspect is { Object: Self, Aspects: [{ Vocabulary: "TapState" } or { Value: "Enchanted" or "Equipped" or "Fortified" }] } && ResolvesFor(ctx);
                // (A token that was attacking, Zurgo Stormrender, is gone: as it last was.)
                var objects = Resolver.Objects(aspect.Object, ctx).Select(x => state.Object(x) ?? (past ? state.LastKnownOf(x) : null)).Where(x => x is not null).ToList();
                // (And a token, which has ceased to exist.)
                if (objects.Count == 0 && past && aspect.Object is Self && ctx.Source is { } ceased && state.LastKnownOf(ceased) is { } asItWas)
                    objects = [asItWas];
                // "When this creature dies, if it isn't a token, …" of a token that died: it is gone as only a token goes, so a token it was.
                // (Not where nothing was returned: "up to one other target permanent … if it was a token", Sunpearl Kirin.)
                if (objects.Count == 0 && aspect is { Object: Self or Reference { Text: "it was" }, Aspects: [{ Value: "Token" }] } && (aspect.Object is Self || Resolver.Targets(aspect.Object, ctx).Count > 0))
                    return !aspect.Negated;
                // "If it's white" about the equipped creature when nothing is equipped: it isn't.
                if (objects.Count == 0)
                    return aspect.Object is ObjectSelector { Quantifier: Quantifier.Those or Quantifier.Attached } or Reference ? aspect.Negated : null;
                // "If it was attacking", "if it was tapped", of what has left the battlefield: as it last was there.
                GameObject AsItWas(GameObject x) => past && x.Zone != Zone.Battlefield && state.LastKnownOf(x.Id) is { } then ? then : x;
                // "For as long as it's face down": the card's own state, read without its characteristics, which may hang on this.
                if (aspect.Aspects is [{ Value: "FaceDown" or "FaceUp" } face])
                    return objects.All(x => x.FaceDown == (face.Value == "FaceDown")) != aspect.Negated;
                // "For as long as it remains tapped" (Braided Net): likewise.
                if (aspect.Aspects is [{ Vocabulary: "TapState" } tapState])
                    return objects.All(x => AsItWas(x).Tapped == (tapState.Value == "Tapped")) != aspect.Negated;
                if (aspect.Aspects is [{ Vocabulary: "ColorRelation", Value: "SameColors" }])
                {
                    var firstColors = Characteristics.Of(state, objects[0]).Colors;
                    var same = objects.Count >= 2 && objects.Skip(1).All(o => Characteristics.Of(state, o).Colors.SetEquals(firstColors));
                    return same != aspect.Negated;
                }
                if (aspect.Aspects is [{ Vocabulary: "CardAspect", Value: "DistinctNames" }])
                {
                    var distinct = objects.Count >= 2 && objects.Select(o => o.Card.Name).Distinct().Count() == objects.Count;
                    return distinct != aspect.Negated;
                }
                var holds = objects.All(obj =>
                {
                    // "When this dies, if it was a creature" (Enduring Innocence): as it last was on the battlefield, not the card
                    // it is in the graveyard.
                    var traits = aspect.Tense == "Was" && obj.Zone != Zone.Battlefield && state.LastKnownTraitsOf(obj.Id) is { } was
                        ? was : Characteristics.Of(state, obj);
                    // Words of one kind are alternatives ("is red or green", "is attacking or blocking", "is a wolf or werewolf",
                    // "isn't a creature or vehicle"); words of different kinds all hold ("a basic mountain", "white and untapped").
                    return aspect.Aspects.GroupBy(term => term.Vocabulary is "CardType" or "CreatureType" ? "Type" : term.Vocabulary ?? term.Value).All(alike => alike.Any(term => term.Vocabulary switch
                    {
                        "TapState" => term.Value == "Tapped" ? AsItWas(obj).Tapped : !AsItWas(obj).Tapped,
                        // Attacking, blocking, blocked, unblocked, attacking alone: read as a description's qualifier is.
                        "CombatState" => Filters.QualifierMatches(new Qualifier(term.Value, Vocabulary: term.Vocabulary), AsItWas(obj), traits, ctx.Source, state),
                        // "When this creature dies, if it was enchanted" (Gunner Conscript): by what was attached to it as it left.
                        _ when term.Value is "Enchanted" or "Equipped" or "Fortified" && past && state.Object(obj.Id) is not { Zone: Zone.Battlefield } =>
                            state.AttachedAsItLeft(obj.Id).Any(x => term.Value == "Enchanted" ? Filters.IsAuraOnIt(x) : term.Value == "Equipped" ? x.Card.IsEquipment : x.Card.IsFortification),
                        // "If the sacrificed creature was suspected" (Agency Coroner): what made it so went with it.
                        _ when term.Value == "Suspected" && past && state.Object(obj.Id) is not { Zone: Zone.Battlefield } => traits.Cant("Suspected"),
                        nameof(ChosenCharacteristic) => Choices.Matches(term.Value, ctx.Source is { } ch ? state.Object(ch) : null, obj, traits) == true,
                        _ => Filters.KindMatches(term, obj, traits, state) || Filters.QualifierMatches(new Qualifier(term.Value, Vocabulary: term.Vocabulary), obj, traits, ctx.Source, state),
                    }));
                });
                return holds != aspect.Negated;
            }
            case HasKeywordsCondition keywords:
            {
                var objects = Resolver.Objects(keywords.Object, ctx).Select(state.Object).Where(x => x is not null).ToList();
                if (objects.Count == 0)
                    return null;
                bool HasThem(GameObject obj) => keywords.Keywords.All(Characteristics.Of(state, obj).HasKeyword);
                // "As long as a card exiled with it has flying": one of them is enough (Eater of Virtue).
                return (keywords.Object is ObjectSelector { Quantifier: Quantifier.Any } ? objects.Any(HasThem) : objects.All(HasThem)) != keywords.Negated;
            }
            // "If it doesn't have 'at the beginning of your upkeep, destroy this creature unless you pay {1} for each music counter
            // on it,' it gains that ability": the same ability, by what it says, from whichever source gave it.
            case HasAbility has:
            {
                var objects = Resolver.Objects(has.Object, ctx).Select(state.Object).Where(x => x is not null).ToList();
                if (objects.Count == 0)
                    return null;
                var wanted = IrJson.Serialize<Ability>(has.Ability);
                static bool MatchesAbility(Ability x, string wanted)
                {
                    try { return IrJson.Serialize(x) == wanted; }
                    catch (NotSupportedException) { return false; }
                }
                return objects.All(obj => Characteristics.AbilitiesOf(state, obj).Any(x => MatchesAbility(x, wanted))) != has.Negated;
            }
            // "Who has three or more poison counters as you cast this spell" (Geth's Summons): noted then, as what was controlled is (Controls above).
            case HasCountersCondition { Tense: nameof(ControlledWhen.AsCast) } poisoned:
                return ctx.Source is { } castWhile && state.Object(castWhile) is { } beingCast && state.Stack.Any(x => x.Spell == castWhile)
                    ? beingCast.WasCastWith(nameof(ControlledWhen.AsCast)) : Evaluate(poisoned with { Tense = "Has" }, ctx);
            case HasCountersCondition counters:
            {
                // "If it doesn't have a counter of that kind on it": the kind chosen before.
                if (counters.Counters.Kind == Interpreter.OfTheChosenKind)
                    counters = counters with { Counters = counters.Counters with { Kind = Interpreter.CounterKindOf(counters.Counters.Kind, ctx) } };
                var holders = Resolver.Targets(counters.Holder, ctx);
                // "When this creature dies, if it had …" of a token, which has ceased to exist: as it last was. So is one that left
                // with its ability on the stack (Parallax Wave's fading: it had counters or it hadn't, and there is nothing to do it to).
                if (holders.Count == 0 && counters is { Holder: Self } && ctx.Source is { } ceased && state.LastKnownOf(ceased) is not null)
                    holders = [TargetRef.Of(ceased)];
                if (holders.Count == 0)
                    return null;
                // "As long as a creature has a -1/-1 counter on it" (Tenacious Hunter): any one of them.
                var holds = counters.Holder is ObjectSelector { Quantifier: Quantifier.Any } ? holders.Any(HasThem) : holders.All(HasThem);
                return holds != counters.Negated;

                bool HasThem(TargetRef holder)
                {
                    // "If it had a death counter on it": a permanent that has left is judged as it last was on the battlefield.
                    // (A token that died has ceased to exist, and is known only as it last was.)
                    var obj = holder.IsObject ? state.Object(holder.Object.Value) : null;
                    // (And what has the ability, gone to where cards have no counters: "if Denry Klin has counters on it", with it dead as that resolves.)
                    if (holder.IsObject && (counters.Tense == "Had" ? obj is not { Zone: Zone.Battlefield } : counters.Holder is Self && obj is { Zone: Zone.Graveyard or Zone.Hand or Zone.Library }) && state.LastKnownOf(holder.Object.Value) is { } known)
                        obj = known;
                    var amount = counters.Counters.Kind is not { } kind
                        ? holder.IsObject ? obj?.CountersInAll ?? 0 : state.Player(holder.Player.Value).Poison
                        : holder.IsObject ? obj?.CountersOf(kind) ?? 0 : state.Player(holder.Player.Value).CountersOf(kind);
                    // "Fewer than three" (Runaway Steam-Kin), "exactly four" (Ayara's Oathsworn), and suffix bounds.
                    var comparison = (counters.Counters.Prefix, counters.Counters.Bound) switch
                    {
                        ("FewerThan", _) or (_, "Fewer") => Comparison.Less,
                        ("Exactly", _) => Comparison.Equal,
                        (_, "OrFewer" or "AtMost") => Comparison.LessOrEqual,
                        _ => (Comparison?)null,
                    };
                    if (comparison is { } compare && Quantities.Evaluate(counters.Counters.Count, ctx) is { } thresholdCount)
                        return Filters.Compare(amount, compare, thresholdCount);
                    return counters.Counters.Count switch
                    {
                        Bound bound when Quantities.Evaluate(bound.Value, ctx) is { } threshold => Filters.Compare(amount, bound.Comparison, threshold),
                        // "If it had no counters on it".
                        Fixed { Value: 0 } => amount == 0,
                        Fixed fixedValue => amount >= fixedValue.Value,
                        _ => amount > 0,
                    };
                }
            }
            // "Black is the most common color among all permanents or is tied for most common".
            case MostCommonColor common:
            {
                var named = common.Color == "Chosen" ? (ctx.Source is { } colorChooser ? state.Object(colorChooser)?.Chosen("Color") : null) : common.Color;
                if (Colors.OfName(named) is not { } asked)
                    return common.Color == "Chosen" ? false : null;
                // "Among nontoken permanents the chosen player controls": only those on the battlefield.
                var pool = common.Among is null ? state.Battlefield.ToList()
                    : Resolver.Objects(common.Among, ctx).Select(state.Object).Where(x => x is { Zone: Zone.Battlefield }).ToList();
                var counts = Colors.All.ToDictionary(x => x, x => pool.Count(permanent => Characteristics.Of(state, permanent).Colors.Contains(x)));
                // "… but isn't tied for most common": more than every other color.
                return common.Untied ? counts.Where(x => x.Key != asked).All(x => counts[asked] > x.Value) : counts[asked] >= counts.Values.Max();
            }
            // "It shares a color with the most common color among all permanents or a color tied for most common."
            case SharesMostCommonColor shares:
            {
                var counts = Colors.All.ToDictionary(x => x, x => state.Battlefield.Count(permanent => Characteristics.Of(state, permanent).Colors.Contains(x)));
                var most = counts.Values.Max();
                var objects = Resolver.Objects(shares.Object, ctx).Select(state.Object).Where(x => x is not null).ToList();
                return objects.Count == 0 ? null : most > 0 && objects.Any(x => Characteristics.Of(state, x).Colors.Any(c => counts[c] == most));
            }
            case DayNight dayNight:
                return dayNight.State == "Neither" ? state.DayNight is null : string.Equals(state.DayNight, dayNight.State, StringComparison.OrdinalIgnoreCase);

            case StartedTheTurnUntapped started:
            {
                var objects = Resolver.Objects(started.Object, ctx).Select(state.Object).Where(x => x is not null).ToList();
                return objects.Count > 0 && objects.All(x => x.Zone == Zone.Battlefield
                    && History.AtTurnStart(state).Any(y => y.Object == x.Id && y.ZoneChangeCount == x.ZoneChangeCount && !y.Tapped));
            }
            case IsInZone inZone:
            {
                var objects = Resolver.Objects(inZone.Object, ctx).Select(state.Object).Where(x => x is not null).ToList();
                // "If you haven't played it": a reference to nothing (the card was not found, or is gone) is not in the zone.
                // "If this card is suspended": in exile, with suspend and a time counter on it.
                // (And "if this creature is in your graveyard or on the battlefield" is said of what triggered, not of what it became by
                // moving from the one to the other since: Firemane Angel. Only so where it's what the ability asks before anything else, and
                // not of where it has itself put it: Cosima, "you may exile it; if it's exiled, …".)
                if (inZone.Object is Self && ResolvesFor(ctx) && objects is [var thisCard]
                    && state.Stack.First(x => x.Id == ctx.Game.ResolvingItem) is { SourceZoneChanges: >= 0 and var when, Effects: [Conditional { If: var first }, ..] } && thisCard.ZoneChangeCount != when
                    && (ReferenceEquals(first, inZone) || first is Or { Conditions: var either } && either.Any(x => ReferenceEquals(x, inZone))))
                    return false;
                return objects.Count == 0 ? (inZone.Object is Reference or PinnedObjects ? false : null) : Enum.TryParse<Zone>(inZone.Place.Zone, out var zone)
                    && objects.All(x => x.Zone == zone && (inZone.Place.State != "Suspended" || Game.IsSuspended(state, x))
                        // "If this card is exiled with an egg counter on it" (Darigaaz Reincarnated, All Hallow's Eve): not exiled otherwise.
                        && (inZone.Place.WithCounters is not { Kind: { } marked } with || x.CountersOf(marked) >= (Quantities.Evaluate(with.Count, ctx) ?? 1)));
            }
            case DuringCombatNumber { Number: var numbered }:
                return Game.IsCombatStep(state.Step) && Game.CombatsBegun(state) == numbered;
            // (Asked as the spell is offered, Game.AsThoughFlash.)
            case FromModular:
                return ctx.Game?.ModularResolving() == true;
            case WouldTarget:
                return false;
            case IgnoresThis ignores:
                return ctx.Source is { } ignored && Resolver.Players(ignores.Player, ctx) is { Count: > 0 } ignoring
                    && ignoring.All(x => state.Object(ignored)?.Chosen(Game.IgnoredBy(x)) == state.Turn.ToString());
            case AttackedLastCombat before:
                return ctx.Game is null ? null : Resolver.Objects(before.Object, ctx).Any(ctx.Game.AttackedLastCombat);
            case HadToAttack forced:
                return Resolver.Objects(forced.Object, ctx).Any(x => Game.HadToAttack(state, x));
            case TopCardIsChosenKind:
            {
                if (ctx.Source is not { } choosing || state.Player(ctx.Controller).Library is not [var top, ..] || state.Object(choosing)?.Choices is not { } kinds)
                    return false;
                return state.Object(top).Card.IsLand ? kinds.ContainsValue("land") : kinds.ContainsValue("nonland");
            }
            // "Players who chose war": each player's own choice, made as the source entered (ChooseOption).
            case MTGRulesIR.Model.ChoiceMade { Player: { } sided } side:
                return ctx.Source is { } sides && state.Object(sides) is { } recorded && Resolver.Players(sided, ctx).Any(p => recorded.Choices?.GetValueOrDefault(Interpreter.OptionOf(p)) == side.Choice);
            case DuringCombat:
                return Game.IsCombatStep(state.Step);
            // "If it's the first combat phase of the turn": a combat step, with no combat begun before this one.
            case ItsPhase { First: true } first when StepOf(first.Phase.Phase) is { } firstStep:
            {
                var whose = Resolver.Players(first.Phase.Whose, ctx);
                var inIt = firstStep == Step.BeginCombat ? Game.IsCombatStep(state.Step) : firstStep == state.Step;
                var holds = (whose.Count == 0 || whose.Contains(state.ActivePlayer)) && inIt && (ctx.Game?.StepsBegunThisTurn(firstStep) ?? 1) <= 1;
                return holds != first.Negated;
            }
            case ItsPhase phase:
            {
                var whose = Resolver.Players(phase.Phase.Whose, ctx);
                var holds = (whose.Count == 0 || whose.Contains(state.ActivePlayer))
                    // ("If it's your main phase" (Overpowering Attack): either of them, and one added.)
                    && (phase.Phase.Phase is null or "Turn" || phase.Phase.Phase is "MainPhase" && state.IsMainPhase || (phase.Phase.Phase is "CombatPhase" ? Game.IsCombatStep(state.Step) : StepOf(phase.Phase.Phase) == state.Step));
                return holds != phase.Negated;
            }
            case Happened history when History.Supported(history):
                return History.Evaluate(history, ctx);
            case Happened { Event: PlayerAction action } happened when action.Action is "GainedLife" or "LostLife":
            {
                var players = Resolver.Players(action.Player, ctx);
                return players.Any(p => action.Action == "GainedLife" ? state.Player(p).LifeGainedThisTurn > 0 : state.Player(p).LifeLostThisTurn > 0);
            }
            case Happened { Event: NamedEvent { Kind: "YouAttacked" }, Span: "ThisTurn" or null }:
                return (state.AttackedThisTurn ?? []).Any(id => state.Object(id)?.Controller == ctx.Controller);
            case Happened { Event: PlayerAction { Action: "Cast", What: null or ObjectSelector { Filter: null or { Qualifiers: null, With: null } } } cast, Span: "ThisTurn" or null } happened:
            {
                var players = Resolver.Players(cast.Player, ctx);
                if (players.Count == 0)
                    players = state.PlayersInGame.ToImmutableList();
                var spells = players.Sum(p => state.Player(p).SpellsCastThisTurn);
                return cast.Count is Bound bound && Quantities.Evaluate(bound.Value, ctx) is { } threshold ? Filters.Compare(spells, bound.Comparison, threshold) : spells > 0;
            }
            case Did { Effect: Remains remains }:
            {
                var objects = Resolver.Objects(remains.Objects, ctx).Select(state.Object).ToList();
                if (objects.Count == 0)
                    return false;
                return objects.All(x => x is not null && remains.State switch
                {
                    "Tapped" => x.Zone == Zone.Battlefield && x.Tapped,
                    "Untapped" => x.Zone == Zone.Battlefield && !x.Tapped,
                    "OnTheBattlefield" => x.Zone == Zone.Battlefield,
                    "Exiled" => x.Zone == Zone.Exile,
                    "Attached" => x.Zone == Zone.Battlefield && x.AttachedTo is not null,
                    // "For as long as this equipment remains attached to it": to the object the effect is about (a copy's, Game.CopyHolds).
                    "AttachedToIt" => x.Zone == Zone.Battlefield && x.AttachedTo is { } on && ctx.TriggerSubject is { IsObject: true } it && it.Object == on,
                    // "If that equipment was attached to a creature": as it last was on the battlefield.
                    "WasAttached" => (x.Zone == Zone.Battlefield ? x.AttachedTo : state.LastKnownOf(x.Id)?.AttachedTo) is not null,
                    _ => false,
                });
            }
            // "If this permanent is an enchantment", "if it's a land card", "if all lands on the battlefield are islands": what something is now, not something done.
            case Did { Effect: BecomesAspect { Aspects.Count: > 0 } aspect }:
            {
                var objects = Resolver.Objects(aspect.Objects ?? new Self(), ctx).Select(state.Object).Where(x => x is not null).ToList();
                if (objects.Count == 0)
                    return false;
                var holds = objects.All(x => aspect.Aspects.All(term => Filters.KindMatches(term, x, Characteristics.Of(state, x), state)));
                return holds != aspect.Negated;
            }
            // "If you didn't put a card into your hand this way, draw a card" (Inscribed Tablet): whether a card went to its owner's
            // hand from the library since this ability or spell began resolving, not whether an optional step was taken.
            // "Draw a card if you control …. If you don't draw a card this way, …" (Trade Route Envoy), "if you didn't put the revealed card onto the
            // battlefield this way" (Break Out): likewise.
            case Did { Effect: MTGRulesIR.Model.Draw } when ctx.Game is { } drew:
            {
                for (var i = drew.Log.Count - 1; i >= 0 && drew.Log[i] is not ResolutionBegan; i--)
                    if (drew.Log[i] is Drew { Player: var drawer } && drawer == ctx.Controller)
                        return true;
                return false;
            }
            case Did { Effect: ChangeZone { To.Zone: nameof(Zone.Battlefield), Objects: ObjectSelector { Quantifier: Quantifier.Those } } } when ctx.Game is { } putDown:
            {
                for (var i = putDown.Log.Count - 1; i >= 0 && putDown.Log[i] is not ResolutionBegan; i--)
                    if (putDown.Log[i] is ZoneMoved { To: Zone.Battlefield })
                        return true;
                return false;
            }
            // "If the player doesn't discard a card this way, they mill a card" (Chains of Mephistopheles): they had none, whatever was last chosen.
            case Did { Effect: MTGRulesIR.Model.Discard { Player: { } discarder } }:
                return Evaluate(new Happened(new PlayerAction(discarder, "Discard"), "ThisWay"), ctx);
            case Did { Effect: ChangeZone { To.Zone: nameof(Zone.Hand) } } when ctx.Game is { } movedInto:
            {
                var log = movedInto.Log;
                for (var i = log.Count - 1; i >= 0 && log[i] is not ResolutionBegan; i--)
                    if (log[i] is ZoneMoved { From: Zone.Library, To: Zone.Hand })
                        return true;
                return false;
            }
            case Did:
                return ctx.Game?.LastOptionalTaken;
            // "If the gift was promised", "if tribute wasn't paid", "if evidence was collected": choices made as the spell was cast or the permanent entered.
            case MTGRulesIR.Model.ChoiceMade { Choice: "RevealedCard" }:
                return ctx.Source is { } revealedFor && state.Object(revealedFor)?.WasCastWith("RevealedCard") == true;
            case MTGRulesIR.Model.ChoiceMade { Choice: "GiftNotPromised" }:
                return ctx.Source is { } ungifted && (Interpreter.SourceAsItWas(ctx) ?? AsCast(state, ungifted))?.WasCastWith("GiftPromised") != true;
            case MTGRulesIR.Model.ChoiceMade { Choice: "GiftPromised" }:
                return ctx.Source is { } gifted && (Interpreter.SourceAsItWas(ctx) ?? AsCast(state, gifted))?.WasCastWith("GiftPromised") == true;
            case MTGRulesIR.Model.ChoiceMade { Choice: "EvidenceCollected" }:
                return ctx.Source is { } evidenced && AsCast(state, evidenced)?.WasCastWith("EvidenceCollected") == true;
            case MTGRulesIR.Model.ChoiceMade { Choice: "TributeNotPaid" }:
                return ctx.Source is { } untributed && Choices.Holder(state, untributed)?.Chosen("Tribute") == "NotPaid";
            case MTGRulesIR.Model.ChoiceMade { Choice: "TributePaid" }:
                return ctx.Source is { } tributed && Choices.Holder(state, tributed)?.Chosen("Tribute") == "Paid";
            // "If khans was chosen": an option recorded on the source as it entered (ChooseOption).
            case MTGRulesIR.Model.ChoiceMade made:
                return ctx.Source is { } chooser && state.Object(chooser)?.Choices?.ContainsValue(made.Choice) == true;
            // "Any player may have this deal 6 damage to them. If no one does, …".
            case OutcomeCondition { Result: "Did", Player: PlayerSelector { Kind: PlayerKind.NoPlayer } }:
                return ctx.Game is null ? null : !ctx.Game.LastOptionalTaken;
            // "Each player who does draws seven cards", "each player who doesn't loses 3 life": each judged on their own answer.
            case OutcomeCondition { Result: "Did" or "DidNot", Player: Reference { Text: "who" } } answered when ctx.Subject is { IsPlayer: true, Player: { } asked } && ctx.Game?.LastOptionalTakers is { } takers:
                return takers.Contains(asked) == (answered.Result == "Did");
            case OutcomeCondition { Result: "Did" or "DidNot", Player: Reference } when ctx.Binds.ContainsKey(Interpreter.NobodyAsked):
                return false;
            case OutcomeCondition { Result: "Did" }:
                return ctx.Game?.LastOptionalTaken;
            // "Each player sacrifices a creature or planeswalker of their choice. Each player who can't discards a card"
            // (Plaguecrafter): the players who sacrificed nothing in the step before, each judged on their own.
            case OutcomeCondition { Result: "Cannot", Player: Reference { Text: "who" } } when ctx.Subject is { IsPlayer: true, Player: { } unable } && ctx.Affected is { } done:
                return !done.Any(x => x.IsObject && (state.Object(x.Object.Value) ?? state.LastKnownOf(x.Object.Value)) is { } gone && gone.Controller == unable);
            case OutcomeCondition { Result: "DidNot" or "Cannot" }:
                return ctx.Game is null ? null : !ctx.Game.LastOptionalTaken;
            // "As long as this creature is paired with another creature", "unless it's paired with a creature with soulbond".
            case IsPaired paired:
            {
                var objects = paired.Object is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(paired.Object, ctx);
                return objects.Any(id => state.Object(id) is { PairedWith: { } partnerId } && state.Object(partnerId) is { Zone: Zone.Battlefield } partner
                    && (paired.With is not ObjectSelector { Filter: { } wanted } || Filters.Matches(state, wanted, partner, ctx.Controller, ctx.Source, ctx: ctx)));
            }
            // "If you have the city's blessing".
            case HasDesignation { Designation: "CitysBlessing" } blessing:
                return Resolver.Players(blessing.Player ?? new PlayerSelector(PlayerKind.You), ctx).Any(p => state.Player(p).CitysBlessing);
            // "As long as you have an enduring story".
            // "If you're the monarch", "if an opponent is the monarch", "if there is no monarch" (any player, negated).
            // "If carnage gets more votes", "if homage gets more votes or the vote is tied".
            case AttackingItsOwner owned:
                return Resolver.Objects(owned.Object, ctx).Select(state.Object).Any(x => x is not null && Game.AttackTargetOf(state, x) is { } at
                    && (at.IsPlayer ? at.Player.Value == x.Owner : state.Object(at.Object.Value)?.Controller == x.Owner));
            case VoteWon won:
            {
                var votes = state.Votes ?? [];
                var mine = votes.Count(x => x.Choice == won.Option);
                var others = votes.Where(x => x.Choice != won.Option).GroupBy(x => x.Choice).Select(x => x.Count()).DefaultIfEmpty(0).Max();
                return won.OrTied ? mine >= others : mine > others;
            }
            // "If you have the initiative", "if you or a player you're attacking has the initiative".
            case HasDesignation { Designation: "Initiative" } initiative:
                return state.Initiative is { } holder && Resolver.Players(initiative.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(holder);
            // "If you were the monarch as the turn began".
            case HasDesignation { Designation: "MonarchAsTheTurnBegan" } wasMonarch:
                return state.ThisTurnEventList.OfType<TurnBeganWith>().LastOrDefault()?.Monarch is { } reigned
                    && Resolver.Players(wasMonarch.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(reigned);
            case SharesColorWithManaMade { Object: var likened, Producer: var producer }:
            {
                if (Resolver.Objects(producer, ctx) is not [var tapped, ..])
                    return false;
                var made = state.ThisTurnEventList.Reverse().SkipWhile(x => !(x is ManaAdded { Color: not null } m && m.Source == tapped))
                    .TakeWhile(x => !(x is TappedForMana t && t.Object == tapped)).OfType<ManaAdded>().Where(x => x.Source == tapped && x.Color is not null).Select(x => x.Color.Value).ToHashSet();
                return Resolver.Objects(likened, ctx).Select(state.Object).Any(x => x is not null && Characteristics.Of(state, x).Colors.Overlaps(made));
            }
            case HasDesignation { Designation: "Monarch" } monarch:
                return state.Monarch is { } crowned && Resolver.Players(monarch.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(crowned);
            case HasDesignation { Designation: "EnduringStory" } story:
                return Resolver.Players(story.Player ?? new PlayerSelector(PlayerKind.You), ctx).Any(p => state.Player(p).EnduringStory);
            case SelfOnBattlefield:
                return ctx.Source is { } here && state.Object(here)?.Zone == Zone.Battlefield;
            case OutcomeCondition { Result: "GuessedWrong" }:
                return ctx.Game?.GuessedRight is { } right ? !right : null;
            case OutcomeCondition { Result: "GuessedRight" }:
                return ctx.Game?.GuessedRight;
            // "Whenever you clash, … if you won": that clash, and for the one whose trigger it is, whoever began it.
            case OutcomeCondition { Result: "Won" } when Triggers.ClashWonBy(ctx) is { } wonIt:
                return wonIt;
            case OutcomeCondition { Result: "WonFlip" or "Won" }:
                return ctx.Game is null ? null : ctx.Game is { WonLastFlip: true, NoFlip: false };
            case OutcomeCondition { Result: "LostFlip" or "Lost" }:
                return ctx.Game is null ? null : ctx.Game is { WonLastFlip: false, NoFlip: false };
            case DieResult roll:
                return ctx.Game is { } rolled ? rolled.LastDieRoll >= roll.Low && rolled.LastDieRoll <= roll.High : null;
            case OutcomeCondition:
                return null;
            default:
                return null;
        }
    }

    /// <summary>The object whose cast is asked about: as it is, or, gone since it was a permanent or a spell, as it last was one.</summary>
    static GameObject AsCast(GameState state, ObjectId id) =>
        state.Object(id) is not { } now || now.Zone is Zone.Battlefield or Zone.Stack ? state.Object(id)
            : new[] { state.LastOnStackOf(id), state.LastKnownOf(id) }.FirstOrDefault(x => x is not null && x.ZoneChangeCount == now.ZoneChangeCount - 1) ?? now;

    /// <summary>Whether a spell was cast during the phase named: a main phase of its caster's turn, or a turn of someone's (Casting records which).</summary>
    /// <summary>Whether <paramref name="obj"/> was cast, from where and when <paramref name="wasCast"/> says (what it negates aside).</summary>
    public static bool CastSo(GameObject obj, WasCast wasCast) =>
        obj.WasCastWith("Cast") && (wasCast.From is not { Zone: var from } || obj.WasCastWith("From" + from)) && (wasCast.During is not { } during || CastDuringHolds(obj, during));

    public static bool CastDuringHolds(GameObject spell, PhaseRef during) =>
        during.Phase switch
        {
            "MainPhase" or "FirstMainPhase" or "SecondMainPhase" or "PrecombatMainPhase" or "PostcombatMainPhase" => spell.WasCastWith("DuringMainPhase"),
            "SorceryTiming" => spell.WasCastWith("SorceryTiming"),
            "Turn" => during.Whose is PlayerSelector { Kind: PlayerKind.You } ? spell.WasCastWith("DuringYourTurn") : spell.WasCastWith("DuringOpponentsTurn"),
            "Combat" => spell.WasCastWith("DuringCombat"),
            _ => false,
        };

    /// <summary>The phases <see cref="CastDuringHolds"/> can judge.</summary>
    public static bool CastDuringSupported(PhaseRef during) =>
        during.Phase is "Combat" or "MainPhase" or "FirstMainPhase" or "SecondMainPhase" or "PrecombatMainPhase" or "PostcombatMainPhase"
        || during.Phase == "Turn" && during.Whose is PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents };

    public static Step? StepOf(string phase) =>
        phase switch
        {
            "Upkeep" or "UpkeepStep" => Step.Upkeep,
            "Draw" or "DrawStep" => Step.Draw,
            "EndStep" or "End" or "EndOfTurn" => Step.End,
            "Combat" or "BeginningOfCombat" or "CombatPhase" or "BeginningOfCombatStep" => Step.BeginCombat,
            "DeclareAttackers" or "DeclareAttackersStep" => Step.DeclareAttackers,
            "DeclareBlockers" or "DeclareBlockersStep" => Step.DeclareBlockers,
            "CombatDamage" or "CombatDamageStep" => Step.CombatDamage,
            "EndOfCombat" or "EndOfCombatStep" or "CombatEnd" => Step.EndCombat,
            "NextEndStep" or "TheNextEndStep" => Step.End,
            "Untap" or "UntapStep" => Step.Untap,
            "Cleanup" or "CleanupStep" => Step.Cleanup,
            "MainPhase" or "PrecombatMainPhase" or "FirstMainPhase" or "EachMainPhase" => Step.Main1,
            "PostcombatMainPhase" or "SecondMainPhase" => Step.Main2,
            _ => null,
        };
}
