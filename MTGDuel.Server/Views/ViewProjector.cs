using MTGEngine.Core;

namespace MTGDuel.Server.Views;

/// <summary>
/// What one player may see of a game: every public object with its current characteristics, their own hand, the
/// cards they've been shown, and of everything else only that it's there (an opponent's hand as hidden ids, libraries
/// as counts). With <c>revealAll</c> (a debug switch) nothing is hidden.
/// </summary>
public static class ViewProjector
{
    /// <param name="PrintingOf">The printing whose art a player's deck shows for a card ("m10:146"), or null for the default.</param>
    public sealed record Context(string MatchId, int GameNumber, Func<PlayerId, int> SeatOf, Func<PlayerId, ClockView> ClockOf, IReadOnlyDictionary<ObjectId, List<string>> Skipped,
        Func<PlayerId, string, string> PrintingOf = null);

    /// <summary>
    /// The counters as a player reads them: a Class's levels gained ("class-level" counters, one fewer than its level) as its
    /// level (Ranger Class at level 2 read "1 class-level").
    /// </summary>
    /// <summary>The view's name for a Class's level, its count the level itself.</summary>
    public const string ClassLevel = "class level";

    public static IReadOnlyDictionary<string, int> Shown(IReadOnlyDictionary<string, int> counters)
    {
        // The engine's own bookkeeping isn't shown: Crater Hellion read "1 echo-paid" once its echo was paid.
        if (counters.Keys.Any(x => x is "echo-paid" or "deathtouch-damage"))
            counters = counters.Where(x => x.Key is not ("echo-paid" or "deathtouch-damage")).ToDictionary(x => x.Key, x => x.Value);
        return counters.TryGetValue("class-level", out var gained)
            ? counters.Where(x => x.Key != "class-level").Append(new KeyValuePair<string, int>(ClassLevel, gained + 1)).ToDictionary(x => x.Key, x => x.Value)
            : counters;
    }

    public static SeatView Project(GameState state, PlayerId viewer, Context context, bool revealAll = false)
    {
        var objects = new List<ObjectView>();
        var players = new List<PlayerView>();
        foreach (var player in state.Players)
        {
            var knownLibrary = player.Library.Where(id => revealAll || state.Object(id)?.IsKnownTo(viewer) == true).ToList();
            players.Add(new PlayerView(
                player.Id.Value,
                context.SeatOf(player.Id),
                player.Name,
                player.Life,
                player.Poison,
                player.Energy,
                player.Library.Count,
                player.Hand.Select(x => x.Value).ToList(),
                player.Graveyard.Select(x => x.Value).ToList(),
                player.Exile.Select(x => x.Value).ToList(),
                knownLibrary.Select(x => x.Value).ToList(),
                Mana(player.Pool),
                player.LandsPlayedThisTurn,
                player.Lost,
                context.ClockOf(player.Id),
                player.Speed,
                player.CitysBlessing,
                MayPlay(state, player.Id, viewer),
                state.Monarch == player.Id,
                state.Initiative == player.Id,
                // Counters a player has beyond poison and energy (experience, rad, ...).
                player.Counters is { Count: > 0 } counters ? counters.Where(x => x.Value > 0).ToDictionary(x => x.Key, x => x.Value) : null,
                state.CompanionOf(player.Id)?.Id.Value));
            foreach (var id in player.Hand.Concat(player.Graveyard).Concat(player.Exile).Concat(knownLibrary))
                if (state.Object(id) is { } obj)
                    objects.Add(View(state, obj, viewer, context, revealAll));
        }
        foreach (var obj in state.Objects.Values.Where(x => x.Zone is Zone.Battlefield or Zone.Stack or Zone.Command).OrderBy(x => x.Id.Value))
            objects.Add(View(state, obj, viewer, context, revealAll));
        // The viewer's own sideboard, outside the game: not on the board, but named where a wish offers its cards. Of the other's, the companion they revealed.
        foreach (var obj in state.PlayerIds.SelectMany(state.OutsideOf).Where(x => x.Owner == viewer || x.IsKnownTo(viewer)))
            objects.Add(View(state, obj, viewer, context, revealAll));

        var stack = state.Stack.Reverse().Select(item => StackItem(state, item, viewer, revealAll)).ToList();
        return new SeatView(context.MatchId, context.GameNumber, viewer.Value, state.Turn, state.ActivePlayer.Value, state.Step.ToString(), state.Priority.Value,
            players, objects, stack, state.Over, state.Winner?.Value, revealAll);
    }

    /// <summary>The cards in exile <paramref name="player"/> may play now, each once; null when there are none.</summary>
    static List<MayPlayView> MayPlay(GameState state, PlayerId player, PlayerId viewer)
    {
        List<MayPlayView> found;
        try
        {
            found = Game.Permitted(state, player)
                .Where(x => x.Card.Zone == Zone.Exile)
                .GroupBy(x => x.Card.Id)
                .Select(g =>
                {
                    var source = g.Select(x => x.Permission.Source).FirstOrDefault(id => id is { } s && state.Object(s) is { Zone: Zone.Battlefield });
                    // The latest any of them allows; none at all when one has no end.
                    var until = g.Any(x => x.Permission.ExpiresAfterTurn is null) ? null : Until(state, g.Max(x => x.Permission.ExpiresAfterTurn).Value, viewer);
                    return new MayPlayView(g.Key.Value, source?.Value, until);
                })
                .ToList();
        }
        catch (Exception)
        {
            // A view never stops the game.
            return null;
        }
        return found.Count > 0 ? found : null;
    }

    /// <summary>
    /// When a permission held until a turn's end runs out, as <paramref name="viewer"/> reads it: the engine keeps "until
    /// your next turn" and "until the end of your next turn" as a number per player until that turn begins.
    /// </summary>
    static string Until(GameState state, int turn, PlayerId viewer)
    {
        foreach (var p in state.Players)
        {
            var whose = p.Id == viewer ? "your" : $"{p.Name}'s";
            if (turn == Interpreter.UntilNextTurnOf(p.Id))
                return $"Until {whose} next turn";
            if (turn == Interpreter.UntilEndOfNextTurnOf(p.Id))
                return $"Until the end of {whose} next turn";
            if (turn == Interpreter.UntilNextEndStepOf(p.Id))
                return $"Until {whose} next end step";
            if (turn == Interpreter.UntilNextUpkeepOf(p.Id))
                return $"Until {whose} next upkeep";
            if (turn == Interpreter.UntilEndOfNextUpkeepOf(p.Id))
                return $"Until the end of {whose} next upkeep";
        }
        if (turn == Interpreter.UntilThisUpkeepEnds)
            return "Until the end of this upkeep";
        return turn <= state.Turn ? "This turn" : turn == state.Turn + 1 ? "Until the end of next turn" : $"Until the end of turn {turn}";
    }

    public static bool Visible(GameState state, GameObject obj, PlayerId viewer) =>
        obj.Zone switch
        {
            Zone.Library => obj.IsKnownTo(viewer),
            Zone.Hand or Zone.Outside => obj.Owner == viewer || obj.IsKnownTo(viewer),
            // (Exiled face down unseen, Bomat Courier's: not even by its controller.)
            _ => !obj.FaceDown || obj.Controller == viewer && !(obj.Zone == Zone.Exile && obj.KnownTo is { Count: 0 }) || obj.IsKnownTo(viewer),
        };

    /// <summary>The names of the other player's cards that <paramref name="viewer"/> sees now, wherever they are: as printed, whatever they have become a copy of, and no tokens.</summary>
    public static IEnumerable<string> SeenBy(GameState state, PlayerId viewer) => state.Objects.Values
        .Where(x => x.Owner != viewer && x.Zone != Zone.Outside && Visible(state, x, viewer) && !(x.OriginalCard ?? x.Card).IsToken)
        .Select(x => (x.FrontFace ?? x.OriginalCard ?? x.Card).Name);

    /// <summary>A Room's doors, the first half's then the second's: whether each is unlocked. Null for anything else, a Room lying face down among them (a 2/2 creature with no doors).</summary>
    public static IReadOnlyList<bool> Doors(GameObject obj)
    {
        if (obj.FaceDown || (obj.FrontFace ?? obj.Card).Layout != CardLayout.Room)
            return null;
        var both = Game.FullyUnlocked(obj);
        var one = Game.UnlockedDoorsOf(obj) == 1;
        // The half cast is the one unlocked: the second when the room shows its back.
        return [both || one && !obj.Transformed, both || one && obj.Transformed];
    }

    /// <summary>A player's library from the top, every card shown: for after the game.</summary>
    public static IReadOnlyList<ObjectView> Library(GameState state, PlayerId player, Context context) =>
        state.Player(player).Library.Select(state.Object).Where(x => x is not null).Select(x => View(state, x, player, context, revealAll: true)).ToList();

    static ObjectView View(GameState state, GameObject obj, PlayerId viewer, Context context, bool revealAll)
    {
        if (!revealAll && !Visible(state, obj, viewer))
        {
            // A face-down permanent shows as what it is to everyone: a 2/2 with no name, as its counters and the effects on
            // it (all public) make it now.
            if (obj.Zone != Zone.Battlefield)
                return new ObjectView(obj.Id.Value, obj.Zone.ToString(), obj.Owner.Value, obj.Controller.Value, true);
            Characteristics hidden = null;
            try
            {
                hidden = Characteristics.Of(state, obj);
            }
            catch (Exception)
            {
                // A view never stops the game; a plain 2/2 stands in.
            }
            return new ObjectView(obj.Id.Value, obj.Zone.ToString(), obj.Owner.Value, obj.Controller.Value, true, FaceDown: true, Types: ["Creature"],
                Power: hidden?.Power ?? 2, Toughness: hidden?.Toughness ?? 2, BasePower: 2, BaseToughness: 2,
                Tapped: obj.Tapped, Damage: obj.Damage, Attacking: obj.Attacking, Blocking: obj.BlockingAll.Select(x => x.Value).ToList(),
                AttackTarget: obj.Attacking && Game.AttackTargetOf(state, obj) is { } attacked ? Target(attacked) : null,
                Counters: obj.Counters is { Count: > 0 } onIt ? onIt : null, Buffs: Buffs(state, obj, viewer),
                // (What effects gave it, and a cloaked one's ward: a face-down creature has no abilities of its own to give away.)
                Keywords: hidden is null ? null : Order(hidden.Keywords),
                Sick: obj.EnteredThisTurn && hidden?.HasKeyword("Haste") != true, PhasedOut: obj.PhasedOut);
        }
        var card = obj.Card;
        // A card shows its back face only on the battlefield or the stack. Elsewhere it's turned only for the moment it's
        // being cast as its back face or second half (Ice of Fire // Ice, while its targets are chosen): it's still the
        // whole card there (rule 709.3a).
        var midCast = obj.Transformed && obj.Zone is not (Zone.Battlefield or Zone.Stack) && obj.FrontFace is not null;
        if (midCast)
            card = obj.FrontFace;
        Characteristics traits = null;
        if (obj.Zone is Zone.Battlefield or Zone.Stack)
        {
            try
            {
                traits = Characteristics.Of(state, obj);
            }
            catch (Exception)
            {
                // A view never stops the game; the printed values stand in.
            }
        }
        var types = traits?.Types ?? card.Types;
        var creature = types.Contains("Creature");
        // (A copy is drawn as what it copied, not as the card under it: a Mockingbird looked no different from any other.)
        var cardName = (obj.FrontFace ?? card).Name;
        return new ObjectView(
            obj.Id.Value,
            obj.Zone.ToString(),
            obj.Owner.Value,
            obj.Controller.Value,
            false,
            Name: card.Name,
            CardName: cardName,
            BackFace: obj.Transformed && !midCast,
            FaceDown: obj.FaceDown,
            Token: obj.IsToken,
            // (A token has no mana cost, which isn't a cost of {0}: Cragflame. One that's a copy of a card shows that card's.)
            ManaCost: card.ManaCost?.ToString() is var cost && obj.IsToken && cost == "{0}" ? null : cost,
            Supertypes: Order(traits?.Supertypes ?? card.Supertypes),
            Types: Order(types),
            Subtypes: Order(traits?.Subtypes ?? card.Subtypes),
            Colors: (traits?.Colors ?? card.Colors).Select(x => x.ToString()).Order().ToList(),
            Keywords: Order(traits?.Keywords ?? card.Keywords),
            Power: creature ? traits?.Power ?? card.Power : card.Power,
            Toughness: creature ? traits?.Toughness ?? card.Toughness : card.Toughness,
            BasePower: card.Power,
            BaseToughness: card.Toughness,
            Loyalty: types.Contains("Planeswalker") && obj.Zone == Zone.Battlefield ? obj.CountersOf("loyalty") : card.Loyalty,
            Counters: obj.Counters is { Count: > 0 } counters && Shown(counters) is { Count: > 0 } shown ? shown : null,
            // Damage stays marked only on a creature (120.3, 120.6): a planeswalker's or battle's took counters off instead, and
            // showing it as marked ("2 loyalty, 1 damage" after Niv-Mizzet's ping) misleads.
            Damage: creature ? obj.Damage : 0,
            Tapped: obj.Tapped,
            Sick: creature && obj.Zone == Zone.Battlefield && obj.EnteredThisTurn && traits?.HasKeyword("Haste") != true,
            Attacking: obj.Attacking,
            Blocking: obj.Blocking is null ? null : obj.BlockingAll.Select(x => x.Value).ToList(),
            AttachedTo: obj.AttachedTo?.Value,
            AttachedToPlayer: obj.AttachedToPlayer?.Value,
            PhasedOut: obj.PhasedOut,
            Skipped: context.Skipped.TryGetValue(obj.Id, out var skipped) ? skipped : null,
            Printing: obj.IsToken ? null : context.PrintingOf?.Invoke(obj.Owner, cardName),
            Holding: obj.Zone == Zone.Battlefield ? Holding(state, obj) : null,
            Doors: obj.Zone == Zone.Battlefield ? Doors(obj) : null,
            AttackTarget: obj.Attacking && Game.AttackTargetOf(state, obj) is { } at ? Target(at) : null,
            Limits: obj.Zone == Zone.Battlefield && traits is not null ? Limits(state, obj, traits) : null,
            LostAbilities: obj.Zone == Zone.Battlefield && traits?.LostAbilities == true,
            Active: obj.Zone == Zone.Battlefield && traits?.LostAbilities != true && !obj.FaceDown ? Active(state, obj, card) : null,
            Buffs: obj.Zone == Zone.Battlefield && creature ? Buffs(state, obj, viewer) : null,
            Text: obj.Zone == Zone.Command ? obj.Chosen(Interpreter.EmblemTextKey) : null,
            House: obj.Zone == Zone.Command && obj.Chosen(Game.OfTheHouse) is { } how && how != Game.Worn ? true : null,
            Copier: obj.OriginalCard is { } own && own.Name != cardName && !obj.FaceDown ? own.Name : null,
            TokenAbilities: obj.IsToken ? card.Abilities.Count : null);
    }

    /// <summary>
    /// The cards a permanent has exiled until it leaves the battlefield ("exile target creature an opponent controls until
    /// this leaves the battlefield"), still in exile: they come back when it goes, so the table shows them under it.
    /// </summary>
    static List<int> Holding(GameState state, GameObject obj)
    {
        var held = state.LinkedExileList
            .Where(x => x.Source == obj.Id && x.SourceZoneChanges == obj.ZoneChangeCount)
            .SelectMany(x => x.Exiled)
            .Where(x => state.Object(x.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == x.ZoneChangeCount)
            .Select(x => x.Card.Value)
            .ToList();
        return held.Count > 0 ? held : null;
    }

    /// <summary>The engine's restrictions a player would want marked on a permanent, as they read.</summary>
    static readonly (string Code, string Label)[] _limitLabels =
    [
        ("Attack", "Can't attack"), ("Block", "Can't block"), ("BeBlocked", "Can't be blocked"), ("MustAttack", "Attacks each combat"),
        ("MustBlock", "Blocks each combat"), ("Activate", "Can't activate"), ("ActivateNonMana", "Can't activate"), ("AssignCombatDamage", "Deals no combat damage"),
        ("BeTargeted", "Can't be targeted"), ("BeSacrificed", "Can't be sacrificed"), ("BeRegenerated", "Can't be regenerated"), ("CrewVehicles", "Can't crew"),
    ];

    /// <summary>
    /// What a permanent can't do now, or must ("Can't attack" while Patchwork Beastie lacks delirium, "Can't block" under
    /// Pacifism), for the card to show plainly; null when nothing applies.
    /// </summary>
    static List<string> Limits(GameState state, GameObject obj, Characteristics traits)
    {
        var codes = new HashSet<string>(traits.Restrictions);
        try
        {
            codes.UnionWith(Game.CombatLimitsOf(state, obj, traits));
        }
        catch (Exception)
        {
            // A view never stops the game: a condition that can't be judged here just isn't marked.
        }
        var labels = _limitLabels.Where(x => codes.Contains(x.Code)).Select(x => x.Label).Distinct().ToList();
        return labels.Count > 0 ? labels : null;
    }

    /// <summary>What adds to a creature's power and toughness besides its counters, what one source gives in the same way added together; null for nothing.</summary>
    static List<BuffView> Buffs(GameState state, GameObject obj, PlayerId viewer)
    {
        try
        {
            string From(ObjectId? from) =>
                from is not { } id || (state.Object(id) ?? state.LastKnownOf(id)) is not { } source ? null
                : id == obj.Id ? "own ability"
                : source.FaceDown && !Visible(state, source, viewer) ? "a face-down card" : source.Card.Name.Split(" // ")[0];
            var buffs = Characteristics.Changes(state, obj)
                .GroupBy(x => (Kind: x.Passing ? "turn" : x.From is { } id && state.Object(id)?.AttachedTo == obj.Id ? "attached" : "static", x.From))
                .Select(g => new BuffView(g.Key.Kind, From(g.Key.From), g.Sum(x => x.Power), g.Sum(x => x.Toughness)))
                .Where(x => (x.Power, x.Toughness) != (0, 0)).ToList();
            return buffs.Count > 0 ? buffs : null;
        }
        catch (Exception)
        {
            return null;  // A view never stops the game.
        }
    }

    /// <summary>The card's ability words that name a state (delirium, threshold, raid) and hold now for who has it; null for none.</summary>
    static List<string> Active(GameState state, GameObject obj, CardDefinition card)
    {
        List<string> active = null;
        foreach (var (word, holds) in card.States)
            try
            {
                if (Conditions.Evaluate(holds, EffectContext.Snapshot(state, obj.Controller, obj.Id)) == true)
                    (active ??= []).Add(Spoken(word));
            }
            catch (Exception)
            {
                // A view never stops the game: a condition that can't be judged here just isn't marked.
            }
        return active;
    }

    /// <summary>"PackTactics" as it reads: "Pack tactics"; "Descend4": "Descend 4".</summary>
    static string Spoken(string word)
    {
        var spaced = System.Text.RegularExpressions.Regex.Replace(word, "(?<=[a-z])(?=[A-Z0-9])", " ");
        return spaced[..1] + spaced[1..].ToLowerInvariant();
    }

    static List<string> Order(IEnumerable<string> values) => values?.Order(StringComparer.Ordinal).ToList() ?? [];

    static StackItemView StackItem(GameState state, StackItem item, PlayerId viewer, bool revealAll)
    {
        var source = item.Source is { } id ? state.Object(id) ?? state.LastKnownOf(id) : null;
        var spell = item.Spell is { } s ? state.Object(s) : null;
        var hidden = spell is not null && !revealAll && !Visible(state, spell, viewer);
        var text = hidden ? "a face-down spell" : item.Description ?? (spell is not null ? spell.Card.Name : source?.Card.Name);
        return new StackItemView(
            item.Id,
            item.Controller.Value,
            item.Kind.ToString(),
            (item.Spell ?? item.Source)?.Value,
            hidden ? null : (spell ?? source)?.Card.Name,
            hidden ? null : (spell ?? source) is { } shown ? (shown.FrontFace ?? shown.OriginalCard ?? shown.Card).Name : null,
            text,
            item.Targets.Select(x => x.Object is { } aimed && state.Object(aimed) is null && state.LastKnownOf(aimed) is { } known
                ? Target(x) with { Gone = known.Card.Name } : Target(x)).ToList(),
            item.X);
    }

    public static TargetView Target(TargetRef target) => new(target.Object?.Value, target.Player?.Value, target.Ability);

    public static ManaView Mana(ManaPool pool) => new(
        pool.Colored.GetValueOrDefault(Color.White), pool.Colored.GetValueOrDefault(Color.Blue), pool.Colored.GetValueOrDefault(Color.Black),
        pool.Colored.GetValueOrDefault(Color.Red), pool.Colored.GetValueOrDefault(Color.Green), pool.Colorless);
}
