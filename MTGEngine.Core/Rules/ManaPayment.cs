namespace MTGEngine.Core;

/// <summary>
/// Paying mana costs from the pool and from untapped mana sources: basic lands by their type, and permanents with a
/// "{T}: add …" ability (also one that hurts its controller as well, a pain land's). Finds an assignment of sources to the cost's symbols (colored first, then hybrid, then
/// generic) and taps them. Mana abilities don't use the stack.
/// </summary>
public static class ManaPayment
{
    /// <summary>What a payment is for, so mana that can be spent only on some things is used only for those: the spell being cast, or the object whose ability is being activated.</summary>
    public sealed record Purpose(GameObject Spell = null, GameObject Activating = null);

    /// <summary>Whether a mana restriction ("spend this mana only to cast creature spells", "can't be spent to cast nonartifact spells") lets its mana pay for <paramref name="purpose"/>.</summary>
    public static bool Allows(ManaRestriction restriction, Purpose purpose, GameState state, GameObject source) =>
        Allows(restriction, purpose, state, source.Controller, source.Id);

    public static bool Allows(ManaRestriction restriction, Purpose purpose, GameState state, PlayerId controller, ObjectId sourceId)
    {
        bool Use(Playable use) => use.Verb switch
        {
            "Cast" => purpose?.Spell is { } spell && (use.What is not ObjectSelector { Filter: var filter } || Filters.Matches(state, filter with { Zone = null }, spell with { Zone = Zone.Stack }, controller, sourceId)),
            // "Activate an ability of an elemental": the ability's source fits.
            "Activate" => purpose?.Activating is { } activating
                && (use.What is not ObjectSelector { Filter.With: { } with } || with.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.AbilityOf) is not { To: ObjectSelector { Filter: { } of } }
                    || Filters.Matches(state, of with { Zone = null }, activating, controller, sourceId)),
            _ => false,
        };
        return restriction.Rule == "NotFor" ? !restriction.Uses.Any(Use) : restriction.Uses.Any(Use);
    }

    /// <summary>The pool's mana that can pay for <paramref name="purpose"/>: the unrestricted, and restricted mana whose restriction allows it.</summary>
    public static ManaPool Usable(GameState state, PlayerId player, Purpose purpose)
    {
        var you = state.Player(player);
        var pool = you.Pool;
        foreach (var mana in you.RestrictedList)
            if (Allows(mana.Restriction, purpose, state, mana.Controller, mana.Source))
                pool = mana.Color is { } color ? pool.Add(color, mana.Amount) : pool.AddColorless(mana.Amount);
        return pool;
    }

    /// <summary>
    /// A permanent that can be tapped for mana now, with the colors it could make (null entry = colorless). Colors made by
    /// an ability that also hurts its controller ("{T}: add {u} or {b}. this land deals 1 damage to you") come after the
    /// others, so the painless ones are used where they'll do, and <see cref="Riders"/> holds what else each does.
    /// </summary>
    public sealed record Source(ObjectId Id, ImmutableArray<Color?> Options, int Amount = 1, bool Snow = false, bool Delve = false, ImmutableArray<(Color? Color, IReadOnlyList<Effect> Rider)> Riders = default, bool Convoke = false)
    {
        /// <summary>What else tapping this for <paramref name="color"/> does, or null when it only makes mana.</summary>
        public IReadOnlyList<Effect> RiderFor(Color? color) => Riders.IsDefault ? null : Riders.FirstOrDefault(x => x.Color == color).Rider;
    }

    /// <summary>Whether payment taps for this ability's mana as a cost needs it, so activating it alone only floats mana: it only taps, and only adds mana of set kinds (perhaps hurting its controller too).</summary>
    /// <summary>"Add one mana of any color among legendary creatures and planeswalkers you control."</summary>
    public const string AnyColorAmong = "AnyColorAmong";

    /// <summary>"Add one mana of any of the exiled card's colors": the colors of the cards exiled with the permanent as it now is.</summary>
    public const string ExiledCardsColors = "ExiledCardsColors";

    /// <summary>
    /// "Add one mana of any color in your commander's color identity." The engine has no commander, and a player without
    /// one gets no mana from this.
    /// </summary>
    public const string CommanderColorIdentity = "CommanderColorIdentity";

    /// <summary>The colors a mana ability may choose among when they depend on the game: among permanents, of the cards exiled with its source, of a commander.</summary>
    public static IEnumerable<Color> ColorsOf(GameState state, GameObject source, ManaChoice choice) =>
        choice switch
        {
            { Choice: AnyColorAmong, Producer: ObjectSelector among } => ColorsAmong(state, source, among),
            { Choice: ExiledCardsColors } => state.ExileLinkList.Where(x => x.Source == source.Id && x.SourceZoneChanges == source.ZoneChangeCount)
                .Select(x => state.Object(x.Card)).Where(x => x is { Zone: Zone.Exile })
                .SelectMany(x => Characteristics.Of(state, x).Colors).Distinct().OrderBy(x => x),
            _ => [],
        };

    /// <summary>Whether the colors of a mana choice are read from the game as the mana is made (ColorsOf).</summary>
    public static bool ColorsFromTheGame(ManaChoice choice) =>
        choice is { Choice: AnyColorAmong, Producer: ObjectSelector } or { Choice: ExiledCardsColors or CommanderColorIdentity };

    /// <summary>The colors among the permanents <paramref name="among"/> names, from <paramref name="source"/>'s side.</summary>
    public static IEnumerable<Color> ColorsAmong(GameState state, GameObject source, ObjectSelector among) =>
        state.Battlefield.Where(x => among.Filter is null || Filters.Matches(state, among.Filter with { Zone = null }, x, source.Controller, source.Id))
            .SelectMany(x => Characteristics.Of(state, x).Colors).Distinct().OrderBy(x => x);

    public static bool PaysAutomatically(ActivatedAbility ability)
    {
        if (!ability.Costs.All(x => x is TapSelf))
            return false;
        var effect = ability.Effect is LetVariable { Effect: AddMana inner } ? inner : ability.Effect;
        if (effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is AddMana first && steps.Skip(1).All(IsPain))
            effect = first;
        return effect is AddMana add && add.Options.All(x => x is ManaAmount { Count: null } or ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" or "TheChosenColor" } or ManaChoice { Choice: AnyColorAmong, Producer: ObjectSelector, Count: null or Fixed { Value: 1 } } or ManaChoice { Choice: ExiledCardsColors or CommanderColorIdentity, Count: null or Fixed { Value: 1 } });
    }

    /// <summary>An effect a mana ability may have besides the mana for payment to use it: harm to its own controller alone, done as it's tapped.</summary>
    static bool IsPain(Effect effect) =>
        effect switch
        {
            DealDamage damage => damage.Portions.All(x => x.To is PlayerSelector { Kind: PlayerKind.You }),
            LoseLife lose => lose.Player is PlayerSelector { Kind: PlayerKind.You },
            // "{t}: add {b} or {r}. This land doesn't untap during your next untap step."
            DoesntUntap { Objects: null or Self, Step.Next: true, If: null } => true,
            _ => false,
        };

    public static ImmutableList<Source> Sources(GameState state, PlayerId player, bool convoke = false, Purpose purpose = null)
    {
        List<Source> sources = [];

        foreach (var obj in state.Battlefield.Where(x => x.Controller == player && !x.Tapped))
        {
            var traits = Characteristics.Of(state, obj);
            if (traits.IsCreature && obj.EnteredThisTurn && !traits.HasKeyword("Haste"))
                continue;
            if (traits.Cant("Activate"))
                continue;

            List<Color?> options = [];
            List<(Color?, IReadOnlyList<Effect>)> painful = [];
            var amount = 1;

            foreach (var subtype in traits.Subtypes)
                if (Colors.OfBasicLandType(subtype) is { } color)
                    options.Add(color);

            for (var index = 0; index < traits.Abilities.Count; index++)
            {
                if (traits.Abilities[index] is not ActivatedAbility ability)
                    continue;
                if (!ability.Costs.All(x => x is TapSelf))
                    continue;
                // "Add x mana in any combination of colors, where x is …": the mana, read as one.
                var effect = ability.Effect is LetVariable { Effect: AddMana inner } ? inner : ability.Effect;
                IReadOnlyList<Effect> rider = null;
                if (effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is AddMana first && steps.Skip(1).All(IsPain))
                    (effect, rider) = (first, steps.Skip(1).ToList());
                if (effect is not AddMana add)
                    continue;
                List<Color?> made = rider is null ? options : [];
                // "Spend this mana only to …" follows the mana ability it restricts.
                if (index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is StaticAbility { Effect: ManaRestriction restriction } && !Allows(restriction, purpose, state, obj))
                    continue;
                foreach (var option in add.Options)
                    switch (option)
                    {
                        case ManaAmount { Count: null } mana:
                        {
                            var colors = mana.Symbols.Select(SymbolColor).ToList();
                            if (colors.All(x => x.Known))
                            {
                                amount = Math.Max(amount, colors.Count);
                                foreach (var c in colors.Where(c => colors.Count == 1))
                                    made.Add(c.Color);
                                if (colors.Count > 1 && colors.Select(x => x.Color).Distinct().Count() == 1)
                                    made.Add(colors[0].Color);
                            }
                            break;
                        }
                        case ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" }:
                            made.AddRange(Colors.All.Select(x => (Color?)x));
                            break;
                        case ManaChoice fromTheGame when ColorsFromTheGame(fromTheGame):
                            made.AddRange(ColorsOf(state, obj, fromTheGame).Select(x => (Color?)x));
                            break;
                        case ManaChoice { Choice: "TheChosenColor" } when Colors.OfName(obj.Chosen("Color")) is { } chosen:
                            made.Add(chosen);
                            break;
                    }
                if (rider is not null)
                    painful.AddRange(made.Select(c => (c, rider)));
            }

            // Painful colors only where no painless ability makes them, after the painless ones.
            var painless = options.ToHashSet();
            var riders = painful.Where(x => !painless.Contains(x.Item1)).DistinctBy(x => x.Item1).ToImmutableArray();
            options.AddRange(riders.Select(x => x.Item1));

            if (options.Count > 0)
                sources.Add(new Source(obj.Id, options.Distinct().ToImmutableArray(), amount, obj.Card.Supertypes.Contains("Snow"), Riders: riders.Length > 0 ? riders : default));
        }

        // Convoke: each untapped creature (summoning sick or not) can pay for {1} or one mana of its color.
        if (convoke)
            foreach (var creature in state.Battlefield.Where(x => x.Controller == player && !x.Tapped && sources.All(s => s.Id != x.Id)))
                if (Characteristics.Of(state, creature) is { IsCreature: true } traits)
                    sources.Add(new Source(creature.Id, [.. traits.Colors.Select(c => (Color?)c), null], Convoke: true));

        // Improvise: each untapped artifact can pay for {1}. Delve: each card exiled from your graveyard pays for {1}.
        if (purpose?.Spell is { } spell)
        {
            if (Game.SpellHas(state, spell, "Improvise", player))
                foreach (var artifact in state.Battlefield.Where(x => x.Controller == player && !x.Tapped && sources.All(s => s.Id != x.Id)))
                    if (Characteristics.Of(state, artifact).Types.Contains("Artifact"))
                        sources.Add(new Source(artifact.Id, [null]));
            if (Game.SpellHas(state, spell, "Delve", player))
                foreach (var card in state.Player(player).Graveyard.Where(x => x != spell.Id))
                    sources.Add(new Source(card, [null], Delve: true));
        }

        return sources.ToImmutableList();
    }

    /// <summary>The kinds of mana a permanent's mana abilities could produce (a basic land type's color, the symbols it adds; null for colorless), tapped or not.</summary>
    public static ImmutableHashSet<Color?> Produces(GameState state, GameObject obj)
    {
        var traits = Characteristics.Of(state, obj);
        var kinds = ImmutableHashSet.CreateBuilder<Color?>();
        foreach (var subtype in traits.Subtypes)
            if (Colors.OfBasicLandType(subtype) is { } basic)
                kinds.Add(basic);
        foreach (var ability in traits.Abilities.OfType<ActivatedAbility>())
            if ((ability.Effect is LetVariable { Effect: AddMana inner } ? inner : ability.Effect) is AddMana add)
                foreach (var option in add.Options)
                    switch (option)
                    {
                        case ManaAmount mana:
                            foreach (var symbol in mana.Symbols)
                                if (SymbolColor(symbol) is { Known: true } known)
                                    kinds.Add(known.Color);
                            break;
                        case ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" }:
                            kinds.UnionWith(Colors.All.Select(x => (Color?)x));
                            break;
                        case ManaChoice fromTheGame when ColorsFromTheGame(fromTheGame):
                            kinds.UnionWith(ColorsOf(state, obj, fromTheGame).Select(x => (Color?)x));
                            break;
                    }
        return kinds.ToImmutable();
    }

    static (bool Known, Color? Color) SymbolColor(string symbol)
    {
        var inner = symbol.Trim('{', '}');
        if (inner.Equals("C", StringComparison.OrdinalIgnoreCase))
            return (true, null);
        var color = Colors.OfSymbol(inner);
        return (color is not null, color);
    }

    /// <summary>The sources to tap, and the color each makes, to pay <paramref name="cost"/> together with the pool; null when it can't be paid.</summary>
    public static ImmutableList<(Source Source, Color? Color)> Plan(GameState state, PlayerId player, ManaCost cost, bool convoke = false, Purpose purpose = null)
    {
        // {2/U}: each way the symbols may be taken, the colors first.
        if (cost.TwoOrColors.Count > 0)
            return cost.WaysToPay().Select(way => Plan(state, player, way, convoke, purpose)).FirstOrDefault(x => x is not null);
        var pool = Usable(state, player, purpose);
        if (pool.Pay(cost) is not null)
            return [];

        var sources = Sources(state, player, convoke, purpose);
        // Requirements: colored symbols, hybrid symbols, then generic (any color or colorless) and colorless-only.
        List<ImmutableArray<Color?>> requirements = [];
        foreach (var (color, amount) in cost.Colored)
            for (var i = 0; i < amount; i++)
                requirements.Add([color]);
        foreach (var option in cost.Hybrid)
            requirements.Add(option.Select(x => (Color?)x).ToImmutableArray());
        for (var i = 0; i < cost.Colorless; i++)
            requirements.Add([null]);
        for (var i = 0; i < cost.Generic; i++)
            requirements.Add([..Colors.All.Select(x => (Color?)x), null]);

        // Use the pool first: remove requirements the pool can satisfy.
        var poolColored = pool.Colored.ToBuilder();
        var poolColorless = pool.Colorless;
        List<ImmutableArray<Color?>> remaining = [];
        foreach (var requirement in requirements.OrderBy(x => x.Length))
        {
            var paid = false;
            foreach (var option in requirement)
            {
                if (option is { } color && poolColored.GetValueOrDefault(color) > 0)
                {
                    poolColored[color] = poolColored[color] - 1;
                    paid = true;
                    break;
                }
                if (option is null && poolColorless > 0)
                {
                    poolColorless--;
                    paid = true;
                    break;
                }
            }
            if (!paid)
                remaining.Add(requirement);
        }

        if (remaining.Count == 0 && cost.Snow == 0)
            return [];

        // Snow symbols need snow sources, so the others are paid from non-snow sources where they can be. The permanent
        // whose ability is being paid for goes last: a creature land animating itself would rather stay untapped to attack.
        sources = sources.OrderBy(x => x.Snow).ThenBy(x => x.Delve).ThenBy(x => purpose?.Activating?.Id == x.Id).ToImmutableList();
        if (remaining.Count + cost.Snow > sources.Count)
            return null;
        var used = new bool[sources.Count];
        var plan = new List<(Source, Color?)>();
        var ordered = remaining.OrderBy(x => x.Length).ToList();
        if (!Assign(ordered, 0, sources, used, plan, new int[ordered.Count]))
            return null;
        for (var snow = 0; snow < cost.Snow; snow++)
        {
            var index = Enumerable.Range(0, sources.Count).FirstOrDefault(i => !used[i] && sources[i].Snow, -1);
            if (index < 0)
                return null;
            used[index] = true;
            plan.Add((sources[index], sources[index].Options[0]));
        }
        return plan.ToImmutableList();
    }

    /// <summary>
    /// Sources for the requirements from <paramref name="index"/> on, by backtracking. Requirements that are the same
    /// (three generic symbols) take sources in increasing order, so the search doesn't try every ordering of the same
    /// sources among them, which made a cost that can't be paid take exponentially long to rule out.
    /// </summary>
    static bool Assign(List<ImmutableArray<Color?>> requirements, int index, ImmutableList<Source> sources, bool[] used, List<(Source, Color?)> plan, int[] chosen)
    {
        if (index == requirements.Count)
            return true;

        var requirement = requirements[index];
        var start = index > 0 && requirement.SequenceEqual(requirements[index - 1]) ? chosen[index - 1] + 1 : 0;
        for (var i = start; i < sources.Count; i++)
        {
            if (used[i])
                continue;
            foreach (var option in sources[i].Options)
            {
                if (!requirement.Contains(option))
                    continue;
                used[i] = true;
                chosen[index] = i;
                plan.Add((sources[i], option));
                if (Assign(requirements, index + 1, sources, used, plan, chosen))
                    return true;
                plan.RemoveAt(plan.Count - 1);
                used[i] = false;
                break;
            }
        }
        return false;
    }

    public static bool CanPay(GameState state, PlayerId player, ManaCost cost, bool convoke = false, Purpose purpose = null) => Plan(state, player, cost, convoke, purpose) is not null;

    /// <summary>The largest X for which <paramref name="cost"/> is payable.</summary>
    public static int MaxX(GameState state, PlayerId player, ManaCost cost, Purpose purpose = null)
    {
        var x = 0;
        while (x < 30 && CanPay(state, player, cost.WithX(x + 1), purpose: purpose))
            x++;
        return x;
    }
}
