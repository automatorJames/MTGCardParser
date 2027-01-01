namespace MTGEngine.Core;

/// <summary>Keyword actions as effects: scry, surveil, investigate, bolster, proliferate, explore, adapt, monstrosity, populate.</summary>
public static class KeywordActions
{
    /// <summary>The prompt for proliferate's choice.</summary>
    public const string ProliferatePrompt = "Proliferate: choose permanents and players to get another of each counter they have";

    /// <summary>What proliferate may choose (701.34a): permanents with a counter, and players with one.</summary>
    public static ImmutableList<TargetRef> ProliferateCandidates(GameState state) =>
        [.. state.Battlefield.Where(x => !x.PhasedOut && x.CounterMap.Any(c => c.Value > 0 && !Game.IsMarkerCounter(c.Key))).Select(x => TargetRef.Of(x.Id)),
         .. state.PlayersInGame.Where(p => state.Player(p) is var ps && (ps.Poison > 0 || ps.Energy > 0 || ps.Counters?.Any(c => c.Value > 0) == true)).Select(TargetRef.Of)];

    /// <summary>
    /// The sensible picks for proliferate: one's own permanents unless they hold only -1/-1 counters, an opponent's that
    /// hold -1/-1 counters and no +1/+1 or loyalty ones, opponents with poison or rad counters, oneself unless only with those.
    /// </summary>
    public static List<TargetRef> ProliferateDefault(GameState state, PlayerId me, IEnumerable<TargetRef> candidates)
    {
        static bool Harmful(string kind) => kind is "-1/-1" or "poison" or "rad" or "age" or "doom" or "depletion";
        var picks = new List<TargetRef>();
        foreach (var candidate in candidates)
        {
            IEnumerable<string> kinds = candidate.Object is { } id && state.Object(id) is { } obj
                ? obj.CounterMap.Where(c => c.Value > 0 && !Game.IsMarkerCounter(c.Key)).Select(c => c.Key)
                : candidate.Player is { } p && state.Player(p) is var ps
                    ? [.. (ps.Poison > 0 ? ["poison"] : Array.Empty<string>()), .. (ps.Energy > 0 ? ["energy"] : Array.Empty<string>()), .. ps.Counters?.Where(c => c.Value > 0).Select(c => c.Key) ?? []]
                    : [];
            var kindList = kinds.ToList();
            var mine = candidate.Object is { } oid ? state.Object(oid)?.Controller == me : candidate.Player == me;
            var good = kindList.Count(k => !Harmful(k));
            var bad = kindList.Count(Harmful);
            if (mine ? good > 0 && bad == 0 || good > bad : bad > 0 && good == 0)
                picks.Add(candidate);
        }
        return picks;
    }

    /// <summary>The restriction of a creature that can't become suspected.</summary>
    public const string BecomeSuspected = "BecomeSuspected";

    public static readonly HashSet<string> Supported = ["Paradigm", "VentureIntoUndercity", "Airbend", "Firebend", "Forage", "Scry", "Surveil", "Investigate", "Bolster", "Proliferate", "Explore", "Adapt", "Monstrosity", "Populate", "Fateseal", "Connive", "Learn", "Venture", "Amass", "Clash", "Discover", "Manifest", "Cloak", "ManifestDread", "Cascade", "Detain", "Incubate", "Transform", "Earthbend", "Behold", "Flip", "Blight", "Recruit", "Endure", "Suspect", "Exert", "CollectEvidence", "Exploit", "Support", "Cipher", "Empower", "Ripple", "ReduceSpeedByOneToMinOne", "TheRingTemptsYou", "TimeTravel", "Goad", "BecomeTheMonarch", "TakeTheInitiative"];

    /// <summary>The Jace token empower makes when its controller has no Jace: a blue planeswalker with "[-1]: surveil 1" and "[-3]: draw a card".</summary>
    static readonly TokenSpec _jaceToken = new(Types: ["Planeswalker"], Subtypes: ["Jace"], Colors: ["Blue"],
        Abilities: [new LoyaltyAbility(new Fixed(-1), new KeywordAction([new KeywordInstance("Surveil", new Fixed(1))])), new LoyaltyAbility(new Fixed(-3), new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))]);

    /// <summary>What a player could behold: a permanent they control, or a card in their hand, that matches.</summary>
    /// <summary>How many to behold: one, or as many as "behold three elementals" counts.</summary>
    public static int BeholdCount(ObjectSelector beheld, EffectContext ctx) =>
        beheld is { Quantifier: Quantifier.Count, Count: { } count } ? Math.Max(1, Quantities.Evaluate(count, ctx) ?? 1) : 1;

    /// <summary>
    /// "Choose a creature type and behold two creatures of that type": the types that many beholdable creatures share, while nothing is
    /// chosen yet (the filter's "of the chosen type" set aside); null when the filter names no chosen type or one is chosen already.
    /// </summary>
    public static List<string> BeholdTypes(ObjectSelector beheld, EffectContext ctx)
    {
        if (beheld.Filter?.With is not { } with || !with.Any(x => x is OfChosen { Characteristic: "OfTheChosenType", Negated: false })
            || ctx.Source is not { } source || ctx.State.Object(source)?.Chosen("CreatureType") is not null)
            return null;
        var open = beheld with { Filter = beheld.Filter with { With = with.Where(x => x is not OfChosen).ToList() } };
        var wanted = BeholdCount(beheld, ctx);
        return Beholdable(open, ctx).Select(x => ctx.State.Object(x.Object.Value)).Where(x => x is not null)
            .SelectMany(x => Characteristics.Of(ctx.State, x).Subtypes)
            .GroupBy(x => x).Where(x => x.Count() >= wanted).Select(x => x.Key).Order(StringComparer.Ordinal).ToList();
    }

    public static ImmutableList<TargetRef> Beholdable(ObjectSelector beheld, EffectContext ctx) =>
        ctx.State.Battlefield.Where(x => x.Controller == ctx.Controller && Filters.Matches(ctx.State, beheld.Filter, x, ctx.Controller, ctx.Source, ctx: ctx))
            .Concat(ctx.State.InZone(Zone.Hand, ctx.Controller).Where(x => x.Id != ctx.Source && Resolver.PoolMatches(beheld.Filter, x, ctx)))
            .Select(x => TargetRef.Of(x.Id)).ToImmutableList();

    /// <summary>Earthbend's target, which the keyword names without a selector of its own: "target land you control".</summary>
    public static readonly ObjectSelector EarthbendTarget = new(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Land", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.You))));

    /// <summary>The target of a second earthbend of the same spell or ability ("earthbend 3, then earthbend 3"): no card has a third.</summary>
    public static readonly ObjectSelector NextEarthbendTarget = EarthbendTarget with { };

    /// <summary>Once one earthbend is done (or its target was gone), the next one is about its own target.</summary>
    static EffectContext PastEarthbend(EffectContext ctx) =>
        !ctx.TargetsBySelector.TryGetValue(NextEarthbendTarget, out var next) ? ctx
            : ctx with { TargetsBySelector = new Dictionary<IrNode, ImmutableList<TargetRef>>(ctx.TargetsBySelector, ReferenceEqualityComparer.Instance) { [EarthbendTarget] = next } };

    /// <summary>What an airbent card's owner may cast it for from exile.</summary>
    static readonly ManaCost _airbendCost = ManaCost.Parse("{2}");

    /// <summary>What an earthbent land does when it dies or is exiled: returns to the battlefield tapped.</summary>
    static readonly TriggeredAbility _earthbentReturn = new(new ObjectEvent(new Self(), ["Dies", "IsPutIntoExileFromTheBattlefield"]),
        new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), Tapped: true));

    public static EffectContext Execute(KeywordAction action, EffectContext ctx)
    {
        var game = ctx.Game;
        foreach (var keyword in action.Actions)
        {
            var amount = Quantities.Evaluate(keyword.Amount, ctx) ?? 1;
            ObjectId? actedOn = null;
            ObjectId? eaten = null;
            var handled = true;
            switch (keyword.Keyword)
            {
                // What an evolve, training or enlist ability says once it is done: "whenever this creature evolves", "… trains", "… enlists a creature" (KeywordAbilities).
                // "Whenever equipped creature mentors a creature": the creature its mentor ability put the counter on is the other.
                case "Mentored":
                    actedOn = ctx.Source;
                    eaten = ctx.TargetsBySelector.Values.SelectMany(x => x).FirstOrDefault(x => x.IsObject).Object;
                    break;
                case "Evolved" or "Trained" or "Enlisted":
                    actedOn = ctx.Source;
                    break;

                // "Flip it": a flip card turns to its flipped half, once.
                case "Flip":
                    foreach (var id in action.Objects is null ? (ctx.Source is { } flipping ? [flipping] : []) : Resolver.ForEffect(action.Objects, ctx))
                        game.Transform(id, toBack: true);
                    break;

                // Firebend: nothing beyond the event, for "whenever you firebend" (the firebending trigger's mana is its own step).
                case "Firebend":
                    break;
                // "If you would scry a number of cards, draw that many cards instead" (Eligeth, Crossroads Augur).
                case "Scry" when ScriesAsDraws(game, ctx.Controller):
                    game.Draw(ctx.Controller, amount + Bonus(game, ctx, "Scry"));
                    break;
                // "If you would scry a number of cards, scry that many cards plus one instead" (Kenessos, Priest of Thassa).
                case "Scry":
                    Scry(game, ctx.Controller, amount + Bonus(game, ctx, "Scry"), toGraveyard: false);
                    break;
                // Airbend: exile it; while it's exiled, its owner may cast it for {2} rather than its mana cost.
                case "Airbend" when action.Objects is { } airbent:
                {
                    List<TargetRef> gone = [];
                    foreach (var id in Resolver.ForEffect(airbent, ctx))
                    {
                        // ("Airbend up to one other target creature or spell": a spell from the stack too, Aang, Swift Savior.)
                        if (game.State.Object(id) is not { Zone: Zone.Battlefield or Zone.Stack })
                            continue;
                        game.MoveToZone(id, Zone.Exile);
                        if (game.State.Object(id) is not { Zone: Zone.Exile } exiled)
                            continue;
                        gone.Add(TargetRef.Of(id));
                        if (!exiled.IsToken && !exiled.Card.IsLand)
                            game.Emit(new PermissionGranted(new PlayPermission(id, exiled.Owner, exiled.ZoneChangeCount, null, false, Cost: _airbendCost)));
                    }
                    ctx = ctx with { Last = gone.ToImmutableList(), Affected = gone.ToImmutableList() };
                    break;
                }
                // "Venture into the dungeon": the first room or the next, chosen; one dungeon is modelled (Game.Venture).
                case "Venture":
                    game.Venture(ctx.Controller, ctx);
                    break;
                // The initiative's upkeep trigger (725.2, Game.RunStep).
                case "VentureIntoUndercity":
                    game.Venture(ctx.Controller, ctx, undercity: true);
                    break;
                // "The Ring tempts you": the Ring's next ability, and a Ring-bearer chosen (Game.TemptWithRing).
                case "TheRingTemptsYou":
                    game.TemptWithRing(ctx.Controller);
                    break;
                // "You become the monarch", "target opponent becomes the monarch" (Game.BecomeMonarch; the monarch's draw and its
                // taking in combat are the game's).
                // "You take the initiative" (Game.TakeInitiative: and venture into Undercity).
                case "TakeTheInitiative":
                    game.TakeInitiative(action.Objects is null ? ctx.Controller : Resolver.Players(action.Objects, ctx).DefaultIfEmpty(ctx.Controller).First(), ctx);
                    break;
                case "BecomeTheMonarch":
                    game.BecomeMonarch(action.Objects is null ? ctx.Controller : Resolver.Players(action.Objects, ctx).DefaultIfEmpty(ctx.Controller).First());
                    break;
                // Amass [Zombies] N: N +1/+1 counters on an army you control, which is also of that type; a 0/0 black army token first if you control none.
                case "Amass":
                {
                    var state = ctx.State;
                    // (Of several armies, the one its controller chooses, rule 701.47a.)
                    var armies = state.Battlefield.Where(x => x.Controller == ctx.Controller && Characteristics.Of(state, x) is { IsCreature: true } troop && troop.IsOfNamedType("Army")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var army = (armies.Count > 1 ? game.Decide(new ChooseTargets(ctx.Controller, $"Amass: put {amount} +1/+1 counters on which army?", armies, 1, 1, ctx.Source)).FirstOffered(armies, armies[0]) : armies.FirstOrDefault()).Object
                        ?? game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Army"], Colors: ["Black"], Power: new Fixed(0), Toughness: new Fixed(0)), ctx.Controller);
                    // "Amass zombies 1", "amass orcs 2": the army is also of that type; a line that names none is read as zombies, the original kind.
                    var kind = keyword.Parameter is { Length: > 1 } named ? CardDefinition.Normalize(named.TrimEnd('s')) : "Zombie";
                    if (game.State.Object(army) is { } armyNow && !Characteristics.Of(game.State, armyNow).IsOfNamedType(kind))
                        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(army, 0, 0, [], null, TypeChange: new TypeChange(Subtypes: [kind], InAddition: true))));
                    if (amount > 0)
                        game.Emit(new CountersChanged(army, "+1/+1", amount));
                    ctx = ctx with { Last = [TargetRef.Of(army)], Affected = [TargetRef.Of(army)] };
                    break;
                }
                case "Surveil":
                {
                    var (kept, away) = Scry(game, ctx.Controller, amount + Bonus(game, ctx, "Surveil"), toGraveyard: true);
                    var binned = away.Select(TargetRef.Of).ToImmutableList();
                    ctx = ctx with { Last = binned, Affected = binned, LastAmount = kept.Count };
                    break;
                }
                // Incubate N: a double-faced Incubator artifact token with N +1/+1 counters and "{2}: transform this token", whose back is a 0/0 Phyrexian artifact creature.
                case "Incubate":
                {
                    var hatch = new ActivatedAbility([new PayMana(["{2}"])], new Transform(new Self()));
                    var front = CardDefinition.FromToken(new TokenSpec(Types: ["Artifact"], Subtypes: ["Incubator"], Abilities: [hatch]));
                    var back = new CardDefinition("Phyrexian", ManaCost.Free, [], ["Artifact", "Creature"], ["Phyrexian"], 0, 0, null, [], [], [], IsToken: true);
                    var incubator = game.CreateCopyToken(front with { Back = back, Layout = CardLayout.Transform }, ctx.Controller);
                    if (amount > 0)
                        game.Emit(new CountersChanged(incubator, "+1/+1", amount));
                    ctx = ctx with { Last = [TargetRef.Of(incubator)], Affected = [TargetRef.Of(incubator)] };
                    break;
                }
                // "Transform an Incubator token you control" (Sunder the Gateway).
                case "Transform":
                {
                    var targets = action.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.ForEffect(action.Objects, ctx);
                    foreach (var id in targets)
                        game.Transform(id);
                    break;
                }
                case "Investigate":
                    for (var i = 0; i < amount; i++)
                        game.CreateToken(new TokenSpec(Types: ["Artifact"], Subtypes: ["Clue"], Predefined: "Clue"), ctx.Controller);
                    break;
                case "Bolster":
                {
                    var mine = ctx.State.Battlefield.Where(x => x.Controller == ctx.Controller && Characteristics.Of(ctx.State, x).IsCreature).ToList();
                    if (mine.Count == 0)
                        break;
                    var least = mine.Min(x => Characteristics.Of(ctx.State, x).Toughness);
                    var candidates = mine.Where(x => Characteristics.Of(ctx.State, x).Toughness == least).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var chosen = candidates.Count == 1 ? candidates[0] : game.Decide(new ChooseTargets(ctx.Controller, "Bolster", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
                    if (chosen.IsObject)
                    {
                        game.Emit(new CountersChanged(chosen.Object.Value, "+1/+1", amount, ctx.Controller));
                        ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [TheOneBolstered.Binding] = [chosen] } };
                    }
                    break;
                }
                // Time travel: "for each suspended card you own and each permanent you control with a time counter on it, you may add
                // or remove a time counter" ("time travel three times": that many times). The last counter off a suspended card casts it (Suspend).
                case "TimeTravel":
                {
                    for (var times = keyword.Amount is null ? 1 : amount; times > 0; times--)
                        foreach (var obj in game.State.InZone(Zone.Exile).Where(x => x.Owner == ctx.Controller && Game.IsSuspended(game.State, x))
                            .Concat(game.State.Battlefield.Where(x => x.Controller == ctx.Controller && x.CountersOf("time") > 0)).ToList())
                        {
                            var choice = game.Decide(new ChooseOne(ctx.Controller, $"Time travel: {obj.Card.Name}", ImmutableList.Create("Add a time counter", "Remove a time counter", "Leave it"))).Index;
                            if (choice is 0 or 1 && game.State.Object(obj.Id) is { } still && still.ZoneChangeCount == obj.ZoneChangeCount)
                                game.Emit(new CountersChanged(obj.Id, "time", choice == 0 ? 1 : -1));
                        }
                    break;
                }
                // "If you do, when it enters, they draw a card" (Scrapshooter): the gift promised as the permanent was cast.
                case "Gift" when ctx.Source is { } promised && (Interpreter.SourceAsItWas(ctx) ?? ctx.State.Object(promised) ?? ctx.State.LastKnownOf(promised)) is { } promising:
                    game.GiveGift(promising with { Controller = ctx.Controller });
                    handled = false;
                    break;
                case "Proliferate":
                {
                    // "If you would proliferate, proliferate twice instead."
                    // 701.34a: the player chooses any number of permanents and players with counters, and each gets one more of
                    // each kind it has (Experimental Augury gave the opponent's poison a counter with no choice offered).
                    for (var times = game.ProliferateTimes(ctx.Controller); times > 0; times--)
                    {
                        var candidates = ProliferateCandidates(game.State);
                        if (candidates.Count == 0)
                            break;
                        var picked = game.Decide(new ChooseTargets(ctx.Controller, ProliferatePrompt, candidates, 0, candidates.Count, ctx.Source)).Targets ?? [];
                        // "Permanents you control that had a counter put on them this way."
                        ctx = ctx with { Affected = [.. candidates.Where(picked.Contains)] };
                        foreach (var pick in candidates.Where(picked.Contains))
                        {
                            if (pick.Object is { } id && game.State.Object(id) is { Zone: Zone.Battlefield } obj)
                                foreach (var kind in obj.CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).Select(x => x.Key).ToList())
                                    game.Emit(new CountersChanged(obj.Id, kind, 1, ctx.Controller));
                            else if (pick.Player is { } player)
                            {
                                var state = game.State.Player(player);
                                if (state.Poison > 0)
                                    game.Emit(new PoisonChanged(player, 1));
                                if (state.Energy > 0)
                                    game.Emit(new EnergyChanged(player, 1));
                                foreach (var kind in state.Counters?.Where(x => x.Value > 0).Select(x => x.Key).ToList() ?? [])
                                    game.Emit(new PlayerCountersChanged(player, kind, 1));
                            }
                        }
                    }
                    break;
                }
                // "Target creature you control explores", "it explores", "each Merfolk creature you control explores": each in turn, an event of its own.
                case "Explore" when action.Objects is { } exploring:
                    foreach (var explorer in Resolver.Objects(exploring, ctx).ToList())
                        if (ctx.State.Object(explorer) is { Zone: Zone.Battlefield } || exploring is not ObjectSelector { Quantifier: Quantifier.Target } && ctx.State.LastKnownOf(explorer) is not null)
                            Exploring.Explore(game, explorer, ctx.Controller);
                    handled = false;
                    break;
                case "Explore":
                    Exploring.Explore(game, ctx.Source is { } itself && ctx.State.Object(itself) is { Zone: Zone.Battlefield } ? itself : ctx.Last?.FirstOrDefault(x => x.IsObject).Object ?? ctx.Source, ctx.Controller);
                    handled = false;
                    break;
                case "Adapt":
                    if (ctx.Source is { } adapting && ctx.State.Object(adapting) is { } creature)
                    {
                        var ignoreCounters = ctx.State.Temporary.FirstOrDefault(t => t.Target == adapting && t.ActiveIn(ctx.State) && t.Restrictions?.Contains("AdaptAsThoughNoCounters") == true);
                        if (creature.CountersOf("+1/+1") == 0 || ignoreCounters is not null)
                        {
                            if (ignoreCounters is not null)
                                game.Emit(new TemporaryEffectEnded(ignoreCounters));
                            game.Emit(new CountersChanged(adapting, "+1/+1", amount));
                        }
                    }
                    break;
                // Earthbend N: target land you control becomes a 0/0 creature with haste that's still a land, with N +1/+1
                // counters; when it dies or is exiled, it returns to the battlefield tapped.
                case "Earthbend":
                {
                    if (!ctx.TargetsBySelector.TryGetValue(EarthbendTarget, out var lands) || lands.FirstOrDefault(x => x.IsObject) is not { IsObject: true } land
                        || ctx.State.Object(land.Object.Value) is not { Zone: Zone.Battlefield })
                    {
                        ctx = PastEarthbend(ctx);
                        break;
                    }
                    var id = land.Object.Value;
                    Interpreter.Execute(new Animate(new Self(), new Fixed(0), new Fixed(0), Types: ["Creature"], Keywords: [new KeywordInstance("Haste")], InAddition: true), ctx with { Source = id });
                    game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], null, Abilities: [_earthbentReturn])));
                    if (amount > 0)
                        game.Emit(new CountersChanged(id, "+1/+1", amount));
                    ctx = PastEarthbend(ctx) with { Last = [land], Affected = [land] };
                    break;
                }
                // Behold: choose a matching permanent you control or reveal a matching card from your hand ("… and exile it").
                case "Behold" when action.Objects is ObjectSelector beheld:
                {
                    // "Choose a creature type and behold two creatures of that type": the type first, among those there are enough of.
                    if (BeholdTypes(beheld, ctx) is { Count: > 0 } types)
                    {
                        var type = types.Count == 1 ? types[0] : types[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose a creature type", [.. types])).Index, 0, types.Count - 1)];
                        game.Emit(new ChoiceRecorded(ctx.Source.Value, "CreatureType", type));
                    }
                    var candidates = Beholdable(beheld, ctx);
                    if (candidates.Count == 0)
                        break;
                    // (701.4a: a card of the hand is revealed.)
                    void Show(List<TargetRef> these)
                    {
                        if (these.Select(x => x.Object.Value).Where(x => game.State.Object(x) is { Zone: Zone.Hand }).ToImmutableList() is { Count: > 0 } held)
                            game.Emit(new Revealed(held));
                    }
                    // "Behold three elementals": that many different ones.
                    var wanted = Math.Min(candidates.Count, BeholdCount(beheld, ctx));
                    if (wanted > 1)
                    {
                        var several = game.Decide(new ChooseTargets(ctx.Controller, "Behold", candidates, wanted, wanted)).Targets?.Where(candidates.Contains).Distinct().Take(wanted).ToList() ?? [];
                        several.AddRange(candidates.Except(several).Take(wanted - several.Count));
                        Show(several);
                        ctx = ctx with { Last = [.. several], Affected = [.. several] };
                        break;
                    }
                    var chosen = candidates.Count == 1 ? candidates[0] : game.Decide(new ChooseTargets(ctx.Controller, "Behold", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
                    Show([chosen]);
                    ctx = ctx with { Last = [chosen], Affected = [chosen] };
                    break;
                }
                // Detain: until your next turn, the permanents can't attack or block and their activated abilities can't be activated.
                case "Detain" when action.Objects is { } detained:
                {
                    var until = Interpreter.UntilNextTurnOf(ctx.Controller);
                    foreach (var id in Resolver.Objects(detained, ctx))
                        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], until, Restrictions: ["Attack", "Block", "Activate"])));
                    break;
                }
                case "Monstrosity":
                    if (ctx.Source is { } monster && ctx.State.Object(monster) is { } beast && beast.CountersOf("monstrous") == 0)
                    {
                        game.Emit(new CountersChanged(monster, "+1/+1", amount));
                        game.Emit(new CountersChanged(monster, "monstrous", 1) { X = amount });
                    }
                    break;
                case "Populate":
                {
                    var tokens = ctx.State.Battlefield.Where(x => x.Controller == ctx.Controller && x.IsToken && Characteristics.Of(ctx.State, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (tokens.Count == 0)
                        break;
                    var chosen = tokens.Count == 1 ? tokens[0] : game.Decide(new ChooseTargets(ctx.Controller, "Populate", tokens, 1, 1)).FirstOffered(tokens, tokens[0]);
                    // "Populate. The token created this way gains haste" (Determined Iteration): the new token is what was affected.
                    if (chosen.IsObject && ctx.State.Object(chosen.Object.Value) is { } original)
                    {
                        var made = TargetRef.Of(game.CreateCopyToken(original.Card, ctx.Controller));
                        ctx = ctx with { Last = [made], Affected = [made] };
                    }
                    break;
                }
                case "Fateseal":
                {
                    foreach (var opponent in ctx.State.OpponentsOf(ctx.Controller).ToList())
                        Scry(game, opponent, amount, toGraveyard: false, chooser: ctx.Controller);
                    break;
                }
                // Clash: each clashing player reveals their top card and may put it on the bottom; you win with the greater mana value.
                case "Clash":
                {
                    var opponents = ctx.State.OpponentsOf(ctx.Controller).ToList();
                    if (opponents.Count == 0)
                        break;
                    var opponent = opponents.Count == 1 ? opponents[0] : opponents[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Clash with", opponents.Select(x => x.ToString()).ToImmutableList())).Index, 0, opponents.Count - 1)];
                    int Reveal(PlayerId player)
                    {
                        if (ctx.State.Player(player).Library is not [var top, ..])
                            return -1;
                        var card = ctx.State.Object(top);
                        if (game.Decide(new YesNo(player, $"Clash: put {card.Card.Name} on the bottom of your library?")).Yes)
                            game.MoveToZone(top, Zone.Library, position: int.MaxValue);
                        return card.ManaValue;
                    }
                    var mine = Reveal(ctx.Controller);
                    var theirs = Reveal(opponent);
                    game.WonLastFlip = mine > theirs;
                    game.LastOptionalTaken = game.WonLastFlip;
                    // "Whenever you clash and win."
                    if (game.WonLastFlip)
                        game.Emit(new KeywordActionTaken("ClashWon", ctx.Controller));
                    // "Whenever you clash" is as true of the other player, who may have won it (Rebellion of the Flamekin). Who did goes with the event.
                    if (theirs > mine)
                        game.Emit(new KeywordActionTaken("ClashWon", opponent));
                    game.Emit(new KeywordActionTaken("Clash", opponent, Amount: theirs > mine ? 1 : 0));
                    amount = mine > theirs ? 1 : 0;
                    break;
                }
                // Discover N: exile from the top until a nonland card with mana value N or less; cast it free or put it into
                // your hand; the rest go on the bottom in a random order.
                // Cascade: the same, for a nonland card that costs less than the spell; one not cast goes on the bottom too.
                case "Discover":
                case "Cascade":
                {
                    List<ObjectId> exiled = [];
                    ObjectId? found = null;
                    while (ctx.State.Player(ctx.Controller).Library is [var top, ..])
                    {
                        game.MoveToZone(top, Zone.Exile);
                        if (ctx.State.Object(top) is { } card && !card.Card.IsLand && card.ManaValue <= amount)
                        {
                            found = top;
                            break;
                        }
                        exiled.Add(top);
                    }
                    // "As you cascade, you may put a land card from among the exiled cards onto the battlefield tapped": once for each
                    // permanent that says so, before the nonland card is cast or not.
                    if (keyword.Keyword == "Cascade")
                        foreach (var puts in Characteristics.ActiveStatics(ctx.State).Where(x => x.Effect is CascadePutsALand && x.Source.Controller == ctx.Controller).Select(x => (CascadePutsALand)x.Effect).ToList())
                        {
                            var lands = exiled.Where(id => ctx.State.Object(id) is { Zone: Zone.Exile, Card.IsLand: true }).Select(TargetRef.Of).ToImmutableList();
                            if (lands.Count == 0 || game.Decide(new ChooseTargets(ctx.Controller, "Put a land card from among the exiled cards onto the battlefield", lands, 0, 1)).Targets?.FirstOrDefault(lands.Contains) is not { IsObject: true } planted)
                                continue;
                            exiled.Remove(planted.Object.Value);
                            game.MoveToZone(planted.Object.Value, Zone.Battlefield, ctx.Controller, tapped: puts.Tapped);
                        }
                    if (found is { } discovered)
                    {
                        if (!(game.CastableFree(discovered, ctx.Controller) && game.Decide(new YesNo(ctx.Controller, $"{keyword.Keyword}: cast {ctx.State.Object(discovered).Card.Name} without paying its mana cost?")).Yes && game.CastFree(discovered, ctx.Controller)))
                        {
                            if (keyword.Keyword == "Cascade")
                                exiled.Add(discovered);
                            else
                                game.MoveToZone(discovered, Zone.Hand);
                        }
                    }
                    foreach (var id in exiled.OrderBy(_ => game.Rng.Next()).ToList())
                        game.MoveToZone(id, Zone.Library, position: int.MaxValue);
                    // "If the discovered card's mana value is less than 10": the one it ended on, cast or in your hand.
                    if (keyword.Keyword == "Discover" && found is { } ended)
                        ctx = ctx with { Last = [TargetRef.Of(ended)], Affected = [TargetRef.Of(ended)] };
                    break;
                }
                // Manifest: the top card of your library (or what's named) onto the battlefield face down as a 2/2 creature.
                // Cloak: the same, with ward {2} while it's face down.
                case "Manifest" or "Cloak":
                {
                    // "Cloak a card from your hand" (Vannifar): which one is the player's.
                    var cards = action.Objects is { } named ? Resolver.ForEffect(named, ctx) : ctx.State.Player(ctx.Controller).Library.Take(amount).ToImmutableList();
                    List<TargetRef> manifested = [];
                    foreach (var card in cards.ToList())
                        if (game.Manifest(card, ctx.Controller, keyword.Keyword == "Cloak", tapped: keyword.Parameter == "Tapped") is { } id)
                            manifested.Add(TargetRef.Of(id));
                    ctx = ctx with { Last = manifested.ToImmutableList(), Affected = manifested.ToImmutableList() };
                    break;
                }
                // Manifest dread: look at the top two cards of your library, manifest one and put the other into your graveyard.
                case "ManifestDread":
                {
                    var top = ctx.State.Player(ctx.Controller).Library.Take(2).ToImmutableList();
                    if (top.Count == 0)
                        break;
                    // The player looks at them (they alone), so they know what they're choosing between.
                    game.Emit(new Revealed(top, ctx.Controller));
                    var choice = top.Count == 1 ? null : game.Decide(new ChooseTargets(ctx.Controller, "Manifest dread: the card to manifest", top.Select(TargetRef.Of).ToImmutableList(), 1, 1)).Targets;
                    var pick = choice?.Where(x => x.IsObject && top.Contains(x.Object.Value)).Select(x => x.Object.Value).FirstOrDefault() is { } chosen && top.Contains(chosen) ? chosen : top[0];
                    foreach (var other in top.Where(x => x != pick).ToList())
                    {
                        game.MoveToZone(other, Zone.Graveyard);
                        // "A card you put into your graveyard this way" (a ManifestsDread trigger's subject).
                        eaten = other;
                    }
                    if (game.Manifest(pick, ctx.Controller) is { } dread)
                        ctx = ctx with { Last = [TargetRef.Of(dread)], Affected = [TargetRef.Of(dread)] };
                    break;
                }
                // Learn: "you may reveal a Lesson card you own from outside the game and put it into your hand, or discard a card to draw a card" (701.48a).
                case "Learn":
                {
                    // "As long as this card is in your graveyard, if you would learn, you may instead return this card to the battlefield."
                    var returner = ctx.State.Player(ctx.Controller).Graveyard.FirstOrDefault(id => ctx.State.Object(id)?.Card.Abilities
                        .Any(x => CardDefinition.Unwrap(x) is StaticAbility { Effect: ReturnInsteadOfLearning }) == true);
                    if (returner != default && game.Decide(new YesNo(ctx.Controller, $"Return {ctx.State.Object(returner).Card.Name} to the battlefield instead of learning?")).Yes)
                    {
                        game.MoveToZone(returner, Zone.Battlefield);
                        ctx = ctx with { Last = [TargetRef.Of(returner)] };
                        break;
                    }
                    var lessons = ctx.State.OutsideOf(ctx.Controller).Where(x => x.Card.Subtypes.Contains("Lesson")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (lessons.Count > 0 && game.Decide(new YesNo(ctx.Controller, "Learn: put a Lesson card from outside the game into your hand?")).Yes)
                    {
                        var lesson = game.Decide(new ChooseTargets(ctx.Controller, "Learn: the Lesson card", lessons, 1, 1)).FirstOffered(lessons, lessons[0]);
                        game.Emit(new Revealed([lesson.Object.Value]));
                        game.MoveToZone(lesson.Object.Value, Zone.Hand);
                        break;
                    }
                    var hand = ctx.State.Player(ctx.Controller).Hand;
                    if (hand.Count > 0 && game.Decide(new YesNo(ctx.Controller, "Learn: discard a card to draw a card?")).Yes)
                    {
                        var pick = game.Decide(new ChooseTargets(ctx.Controller, "Learn: discard", hand.Select(TargetRef.Of).ToImmutableList(), 1, 1)).Targets?.FirstOrDefault(x => x.IsObject && hand.Contains(x.Object.Value));
                        game.Discard(ctx.Controller, pick?.Object ?? hand[0], ctx.Controller);
                        game.Draw(ctx.Controller, 1);
                    }
                    break;
                }
                // Connive: draw a card, then discard a card; if a nonland card was discarded, the conniver gets a +1/+1 counter.
                case "Connive":
                {
                    var connivers = action.Objects is { } who ? Resolver.Objects(who, ctx) : ctx.Source is { } own ? [own] : [];
                    foreach (var conniver in connivers.ToList())
                    {
                        var player = ctx.State.Object(conniver)?.Controller ?? ctx.Controller;
                        game.BeforeActing("Connive", conniver);
                        game.Draw(player, amount);
                        var hand = ctx.State.Player(player).Hand;
                        if (hand.Count == 0)
                        {
                            game.Emit(new KeywordActionTaken("Connive", player, conniver, null, amount));
                            continue;
                        }
                        var take = Math.Min(amount, hand.Count);
                        var discarded = (take >= hand.Count ? hand : game.Decide(new ChooseTargets(player, "Connive: discard", hand.Select(TargetRef.Of).ToImmutableList(), take, take))
                            .Targets?.Where(x => x.IsObject && hand.Contains(x.Object.Value)).Select(x => x.Object.Value).Distinct().Take(take) ?? hand.Take(take)).ToList();
                        // The discard isn't optional: an answer short of it (none picked) is made up from the hand.
                        discarded.AddRange(hand.Where(id => !discarded.Contains(id)).Take(take - discarded.Count));
                        var nonland = discarded.Count(id => ctx.State.Object(id) is { } card && !card.Card.IsLand);
                        // ("Target creature connives": an opponent's ability causes the discard.)
                        foreach (var id in discarded)
                            game.Discard(player, id, ctx.Controller);
                        if (nonland > 0 && ctx.State.Object(conniver) is { Zone: Zone.Battlefield })
                            game.Emit(new CountersChanged(conniver, "+1/+1", nonland));
                        // "Whenever a creature you control connives": each creature that did, once all of that is done.
                        game.Emit(new KeywordActionTaken("Connive", player, conniver, null, amount));
                    }
                    handled = false;
                    break;
                }
                // Forage: exile three cards from your graveyard or sacrifice a Food. With neither to do, nothing is done
                // (and "if you do" doesn't follow).
                case "Forage":
                {
                    var forager = ctx.Controller;
                    var foods = ctx.State.Battlefield.Where(x => x.Controller == forager && Characteristics.Of(ctx.State, x).Subtypes.Contains("Food")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var buried = ctx.State.Player(forager).ZoneList(Zone.Graveyard).Select(TargetRef.Of).ToImmutableList();
                    if (foods.Count == 0 && buried.Count < 3)
                    {
                        handled = false;
                        break;
                    }
                    if (foods.Count > 0 && (buried.Count < 3 || game.Decide(new YesNo(forager, "Forage: sacrifice a Food (rather than exile three cards from your graveyard)?")).Yes))
                    {
                        var chosen = foods.Count == 1 ? null : game.Decide(new ChooseTargets(forager, "Forage: sacrifice a Food", foods, 1, 1)).Targets?.Where(foods.Contains).ToList();
                        game.Sacrifice(forager, (chosen is { Count: > 0 } ? chosen[0] : foods[0]).Object.Value);
                    }
                    else
                    {
                        var chosen = buried.Count == 3 ? null : game.Decide(new ChooseTargets(forager, "Forage: exile three cards from your graveyard", buried, 3, 3)).Targets?.Where(buried.Contains).Distinct().Take(3).ToList();
                        foreach (var card in chosen is { Count: 3 } ? chosen : buried.Take(3).ToList())
                            game.MoveToZone(card.Object.Value, Zone.Exile);
                    }
                    break;
                }
                // Blight N: put N -1/-1 counters on a creature you control (nothing happens with none to put them on).
                case "Blight":
                {
                    var own = ctx.State.Battlefield.Where(x => x.Controller == ctx.Controller && Characteristics.Of(ctx.State, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (own.Count == 0)
                        break;
                    var pick = own.Count == 1 ? own[0] : game.Decide(new ChooseTargets(ctx.Controller, $"Blight {amount}: choose a creature you control", own, 1, 1)).FirstOffered(own, own[0]);
                    game.Emit(new CountersChanged(pick.Object.Value, "-1/-1", amount, ctx.Controller));
                    actedOn = pick.Object;
                    ctx = ctx with { Last = [pick], Affected = [pick] };
                    break;
                }
                // Recruit: draw a card, then discard a card; if a nonland card was discarded, create a 1/1 white Human Soldier token.
                case "Recruit":
                {
                    game.Draw(ctx.Controller, 1);
                    var hand = ctx.State.Player(ctx.Controller).Hand.Select(TargetRef.Of).ToImmutableList();
                    if (hand.Count == 0)
                        break;
                    var pick = hand.Count == 1 ? hand[0] : game.Decide(new ChooseTargets(ctx.Controller, "Discard", hand, 1, 1)).FirstOffered(hand, hand[0]);
                    var discarded = pick.Object.Value;
                    var nonland = ctx.State.Object(discarded)?.Card.IsLand == false;
                    game.Discard(ctx.Controller, discarded, ctx.Controller);
                    if (nonland)
                        actedOn = game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Human", "Soldier"], Colors: ["White"], Power: new Fixed(1), Toughness: new Fixed(1)), ctx.Controller);
                    break;
                }
                // Endure N: put N +1/+1 counters on it, or create an N/N white Spirit creature token.
                case "Endure":
                {
                    ObjectId? enduring = action.Objects is null ? ctx.Source : Resolver.ForEffect(action.Objects, ctx) is [var first, ..] ? first : null;
                    var onIt = enduring is { } id && ctx.State.Object(id) is { Zone: Zone.Battlefield }
                        && game.Decide(new ChooseOne(ctx.Controller, $"Endure {amount}", ImmutableList.Create("Put +1/+1 counters on it", $"Create a {amount}/{amount} white Spirit token"))).Index == 0;
                    if (onIt)
                    {
                        game.Emit(new CountersChanged(enduring.Value, "+1/+1", amount, ctx.Controller));
                        actedOn = enduring;
                    }
                    else
                        actedOn = game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Spirit"], Colors: ["White"], Power: new Fixed(amount), Toughness: new Fixed(amount)), ctx.Controller);
                    break;
                }
                // Collect evidence N: exile cards with total mana value N or greater from your graveyard.
                case "CollectEvidence":
                    ctx = Interpreter.Execute(new CollectEvidence(amount), ctx);
                    break;
                // Exert: it won't untap during its controller's next untap step.
                // Exploit: the entering creature's controller may sacrifice a creature; the exploiter and what it ate are the event's.
                // Cipher's trigger: a copy of the encoded card (the source) cast without paying its mana cost.
                case "Cipher":
                {
                    if (ctx.Source is { } encodedId && game.State.Object(encodedId) is { Zone: Zone.Exile } encoded)
                    {
                        var copy = game.CopyCard(encoded, ctx.Controller);
                        if (!game.CastFree(copy, ctx.Controller))
                            game.Emit(new Note($"{encoded.Card.Name}: the copy could not be cast"));
                    }
                    break;
                }
                // Paradigm's emblem: a copy of the card the first such spell left in exile, cast without paying its mana cost.
                case "Paradigm":
                {
                    if (ctx.Source is { } emblem && int.TryParse(game.State.Object(emblem)?.Chosen(Game.ParadigmCard), out var held)
                        && game.State.Object(new ObjectId(held)) is { Zone: Zone.Exile } exiled)
                    {
                        var copy = game.CopyCard(exiled, ctx.Controller);
                        if (!game.CastFree(copy, ctx.Controller))
                            game.Emit(new Note($"{exiled.Card.Name}: the copy could not be cast"));
                    }
                    break;
                }
                // Ripple N: the top N cards revealed; each with this spell's name may be cast free, and the rest go to the bottom of the library.
                case "Ripple":
                {
                    if (ctx.Source is not { } rippling || game.State.Object(rippling) is not { } spell)
                        break;
                    var top = game.State.Player(ctx.Controller).Library.Take(amount).ToList();
                    foreach (var id in top)
                        if (game.State.Object(id) is { Zone: Zone.Library } card && card.Card.Name == spell.Card.Name && game.CastableFree(id, ctx.Controller) && game.Decide(new YesNo(ctx.Controller, $"Ripple: cast {card.Card.Name} without paying its mana cost?")).Yes)
                            game.CastFree(id, ctx.Controller);
                    foreach (var id in top)
                        if (game.State.Object(id) is { Zone: Zone.Library })
                            game.MoveToZone(id, Zone.Library, position: int.MaxValue);
                    break;
                }
                // Empower N: N loyalty counters on a Jace token you control, of several the one you choose; it is created first if you control
                // none. (A Jace card isn't one: Jace Beleren had got them.)
                case "Empower":
                {
                    var state = game.State;
                    var jaces = state.Battlefield.Where(x => x.IsToken && x.Controller == ctx.Controller && x.Card.IsPlaneswalker && Characteristics.Of(state, x).Subtypes.Contains("Jace")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var jace = jaces.Count == 0 ? game.CreateToken(_jaceToken, ctx.Controller)
                        : jaces.Count == 1 ? jaces[0].Object.Value
                        : (game.Decide(new ChooseTargets(ctx.Controller, "Empower: choose a Jace token", jaces, 1, 1)).Targets?.Where(jaces.Contains).Cast<TargetRef?>().FirstOrDefault() ?? jaces[0]).Object.Value;
                    if (amount > 0)
                        game.Emit(new CountersChanged(jace, "loyalty", amount));
                    ctx = ctx with { Last = [TargetRef.Of(jace)], Affected = [TargetRef.Of(jace)] };
                    break;
                }
                // The bounced permanent's controller loses 1 speed (never below 1) if their speed is greater than every other player's.
                case "ReduceSpeedByOneToMinOne":
                {
                    var state = game.State;
                    var target = (ctx.Affected ?? ctx.Last ?? []).FirstOrDefault(x => x.IsObject);
                    PlayerId? opp = null;
                    if (target.IsObject)
                    {
                        var moved = state.ThisTurnEventList.OfType<ZoneMoved>().LastOrDefault(z => z.Object == target.Object.Value && z.From == Zone.Battlefield);
                        opp = moved?.LeftController ?? state.LastKnownOf(target.Object.Value)?.Controller ?? state.Object(target.Object.Value)?.Controller;
                    }
                    if (opp is { } p && state.Player(p).Speed is > 1 and var spd && state.PlayersInGame.Where(o => o != p).All(o => spd > state.Player(o).Speed))
                        game.Emit(new SpeedChanged(p, Math.Max(1, spd - 1), state.Turn));
                    break;
                }
                // Support N: a +1/+1 counter on each of up to N other creatures, chosen as it happens.
                case "Support":
                {
                    var state = game.State;
                    var candidates = state.Battlefield.Where(x => x.Id != ctx.Source && Characteristics.Of(state, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var supported = candidates.Count == 0 ? new List<TargetRef>()
                        : game.Decide(new ChooseTargets(ctx.Controller, $"Support {amount}: choose up to {amount} other creatures", candidates, 0, Math.Min(amount, candidates.Count))).Targets?.Where(candidates.Contains).Distinct().Take(amount).ToList() ?? new List<TargetRef>();
                    foreach (var target in supported)
                        game.Emit(new CountersChanged(target.Object.Value, "+1/+1", 1, ctx.Controller));
                    ctx = ctx with { Affected = supported.ToImmutableList(), Last = supported.ToImmutableList() };
                    break;
                }
                case "Exploit":
                {
                    var state = game.State;
                    var creatures = state.Battlefield.Where(x => x.Controller == ctx.Controller && Characteristics.Of(state, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (creatures.Count > 0 && game.Decide(new YesNo(ctx.Controller, "Exploit: sacrifice a creature?")).Yes)
                    {
                        var picked = game.Decide(new ChooseTargets(ctx.Controller, "Exploit: choose a creature to sacrifice", creatures, 1, 1)).FirstOffered(creatures, creatures[0]);
                        if (game.Sacrifice(ctx.Controller, picked.Object.Value))
                        {
                            eaten = picked.Object.Value;
                            actedOn = ctx.Source;
                            ctx = ctx with { Last = [picked], Affected = [picked] };
                        }
                    }
                    break;
                }
                case "Exert":
                {
                    ImmutableList<ObjectId> exerted = action.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.ForEffect(action.Objects, ctx);
                    foreach (var id in exerted)
                        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true) { UntapStepOf = ctx.Controller }));
                    if (exerted.Count > 0)
                    {
                        actedOn = exerted[0];
                        ctx = ctx with { Last = exerted.Select(TargetRef.Of).ToImmutableList(), Affected = exerted.Select(TargetRef.Of).ToImmutableList() };
                    }
                    break;
                }
                // Goad: until your next turn, the creature attacks each combat if able, and a player other than you if able (with two
                // players, there is none, so it attacks each combat).
                case "Goad" when action.Objects is { } goading:
                {
                    var goaded = Resolver.ForEffect(goading, ctx).Where(id => game.State.Object(id) is { Zone: Zone.Battlefield }).ToImmutableList();
                    foreach (var id in goaded)
                        // ("The token is goaded for the rest of the game": with no end.)
                    {
                        var goad = new TemporaryEffect(id, 0, 0, [], null, Restrictions: ["MustAttack", "Goaded"]);
                        const string whileItHas = "WhileItHas:";
                        game.Emit(new TemporaryEffectAdded(keyword.Parameter switch
                        {
                            "RestOfGame" => goad,
                            // "It's goaded for as long as they control it": the one who controls it now.
                            "WhileTheyControlIt" => goad with { While = new Controls(new PlayerSelector(PlayerKind.You), new Self()), WhileSource = id, WhileController = game.State.Object(id).Controller, WhileSourceZoneChanges = game.State.Object(id).ZoneChangeCount },
                            // "Goaded for as long as this saga remains on the battlefield."
                            "WhileThisRemains" => goad with { WhileSource = ctx.Source, WhileSourceZoneChanges = ctx.Source is { } goader && game.State.Object(goader) is { } remains ? remains.ZoneChangeCount : 0 },
                            // "For as long as that creature has a duty counter on it."
                            { } held when held.StartsWith(whileItHas, StringComparison.Ordinal) =>
                                goad with { While = new HasCountersCondition(new Self(), new CounterSpec(held[whileItHas.Length..], new Fixed(1))), WhileSource = id, WhileController = ctx.Controller },
                            _ => goad with { UntilEndOfTurn = Interpreter.UntilNextTurnOf(ctx.Controller) },
                        }));
                    }
                    if (goaded.Count > 0)
                        ctx = ctx with { Last = goaded.Select(TargetRef.Of).ToImmutableList(), Affected = goaded.Select(TargetRef.Of).ToImmutableList() };
                    break;
                }
                // Suspect: a suspected creature has menace and can't block, for as long as it stays.
                case "Suspect":
                {
                    ImmutableList<ObjectId> suspects = action.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.ForEffect(action.Objects, ctx);
                    // "Enchanted creature … can't become suspected" (Airtight Alibi).
                    suspects = suspects.Where(id => ctx.State.Object(id) is not { } named || !Characteristics.Of(ctx.State, named).Cant(BecomeSuspected)).ToImmutableList();
                    foreach (var id in suspects)
                        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, ["Menace"], null, Restrictions: ["Block", "Suspected"])));
                    if (suspects.Count > 0)
                        ctx = ctx with { Last = suspects.Select(TargetRef.Of).ToImmutableList(), Affected = suspects.Select(TargetRef.Of).ToImmutableList() };
                    break;
                }
                // Start your engines! (702.179d): inherent triggered ability increases the active player's speed by 1.
                case "IncreaseSpeed":
                    if (game.State.Player(ctx.Controller) is { Speed: > 0 and < 4 } racer && racer.SpeedRaisedOnTurn != game.State.Turn)
                        game.Emit(new SpeedChanged(ctx.Controller, racer.Speed + 1, game.State.Turn));
                    break;
                default:
                    handled = false;
                    game.Skip(keyword, $"keyword action {keyword.Keyword}");
                    break;
            }
            // "Whenever a creature you control explores", "whenever you clash": the action as an event of its own.
            if (handled)
                game.Emit(new KeywordActionTaken(keyword.Keyword, ctx.Controller, actedOn, eaten, amount));
        }
        return ctx;
    }

    /// <summary>"You may look at an additional two cards each time you surveil": what the controller's permanents add to an action's amount.</summary>
    /// <summary>"If you would scry a number of cards, draw that many cards instead": the replacement as a permanent states it.</summary>
    public static bool IsScryAsDraw(Replacement replacement) =>
        replacement is { Would: WouldHappen { Subject: PlayerSelector { Kind: PlayerKind.You }, What: KeywordAction { Actions: [{ Keyword: "Scry" }], Objects: null } },
            Instead: Instead { Effect: Draw { Player: PlayerSelector { Kind: PlayerKind.You }, Count: Special { Kind: "ThatMany" } } } };

    static bool ScriesAsDraws(Game game, PlayerId player) =>
        game.State.Battlefield.Any(x => x.Controller == player
            && Characteristics.AbilitiesOf(game.State, x).Any(a => a is ReplacementAbility { Effect: Replacement replacement } && IsScryAsDraw(replacement)));

    static int Bonus(Game game, EffectContext ctx, string action) =>
        Characteristics.ActiveStatics(game.State).Where(x => x.Source.Controller == ctx.Controller)
            .SelectMany(x => (x.Effect is Sequence sequence ? sequence.Steps : [x.Effect]).OfType<KeywordActionBonus>().Where(b => b.Action == action)
                .Select(b => Quantities.Evaluate(b.Extra, EffectContext.Snapshot(game.State, x.Source.Controller, x.Source.Id)) ?? 0))
            .Sum();

    public static (ImmutableList<ObjectId> Kept, ImmutableList<ObjectId> Away) Scry(Game game, PlayerId player, int count, bool toGraveyard, PlayerId? chooser = null)
    {
        var library = game.State.Player(player).Library;
        var top = library.Take(count).ToImmutableList();
        if (top.Count == 0)
            return ([], []);
        var who = chooser ?? player;
        var away = game.Decide(new ChooseTargets(who, toGraveyard ? "Surveil: cards to put into your graveyard" : "Scry: cards to put on the bottom", top.Select(TargetRef.Of).ToImmutableList(), 0, top.Count))
            .Targets?.Where(x => x.IsObject).Select(x => x.Object.Value).Where(top.Contains).Distinct().ToImmutableList() ?? [];
        var kept = top.Where(x => !away.Contains(x)).ToImmutableList();
        // 701.18a: put the cards kept on top (and for scry, those put on the bottom) in any order.
        if (kept.Count > 1)
        {
            var toMoveTop = Interpreter.InChosenLibraryOrder(game, who, kept, onTop: true);
            foreach (var id in toMoveTop)
                game.MoveToZone(id, Zone.Library, position: 0);
            kept = [.. toMoveTop.Reverse()];
        }
        if (!toGraveyard && away.Count > 1)
            away = Interpreter.InChosenLibraryOrder(game, who, away, onTop: false);
        game.Emit(new Scryed(player, kept, away, toGraveyard));
        foreach (var id in away)
            game.MoveToZone(id, toGraveyard ? Zone.Graveyard : Zone.Library, position: int.MaxValue);
        return (kept, away);
    }
}
