namespace MTGEngine.Core;

/// <summary>A player's starting deck.</summary>
/// <param name="Sideboard">The cards the player owns outside the game, which "a card you own from outside the game" fetches (a wish), and their companion among them.</param>
/// <param name="MinimumCards">The fewest cards a deck may have where this is played: sixty, or forty of a limited deck. Only Yorion, Sky Nomad asks.</param>
public sealed record Deck(string PlayerName, ImmutableList<CardDefinition> Cards, ImmutableList<CardDefinition> Sideboard = null, int MinimumCards = 60);

/// <summary>
/// The rules kernel: turns, steps, priority, playing lands, casting spells, activating abilities, resolving the
/// stack, combat, state-based actions and triggers. Decides which <see cref="GameEvent"/>s happen; the state only
/// changes through <see cref="Emit"/>. Players' choices come from their <see cref="IDecisionMaker"/>s as data.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// The card a name names, for "name a card" answered with any card's name (<see cref="ChooseOne.AnyName"/>): the host
    /// knows every card; without one, only the names the player has seen are offered.
    /// </summary>
    public Func<string, CardDefinition> CardNamed { get; set; }

    readonly IDecisionMaker[] _agents;
    readonly List<GameEvent> _log = [];
    readonly List<(GameEvent Event, GameState Before, GameState After)> _pending = [];
    PlayerId _defender;

    /// <summary>The extra mana the modes just chosen cost ("+ {1} — …"), added to the spell being cast.</summary>
    ManaCost _modeCost = ManaCost.Free;
    /// <summary>The spell being cast and the mana due for it before its modes' costs, while its modes are chosen.</summary>
    (GameObject Spell, ManaCost Due) _modesPaidFor;
    /// <summary>Escalate that isn't mana ("escalate—discard a card"): its action once for each mode chosen beyond the first, paid with the spell.</summary>
    List<Effect> _modeActions = [];
    bool _skippingCombat;
    bool _attackersThisCombat;

    public GameState State { get; private set; }
    public IReadOnlyList<GameEvent> Log => _log;
    public GameRandom Rng { get; }
    public int Seed { get; }
    public Stack<PlayerId> ExtraTurns { get; } = new();

    /// <summary>The extra turn added last: the turn it was added in, by what, and whose it is ("at the beginning of that turn's end step").</summary>
    internal (int Turn, ObjectId? Source, PlayerId Player)? AddedTurn { get; set; }

    /// <summary>Whose turn comes once the extra turns are over: the one who was next when the first of them began (500.7).</summary>
    PlayerId? _afterExtraTurns;

    /// <summary>Turns each player will skip ("skip your next turn"), the next ones first.</summary>
    public Dictionary<PlayerId, int> TurnsToSkip { get; } = new();
    /// <summary>"Skips all combat phases of their next turn": the turn number it was said in, until that player's next turn begins.</summary>
    public Dictionary<PlayerId, int> CombatsSkippedAfter { get; } = new();
    /// <summary>The turn whose combat phases are all skipped, by player (from <see cref="CombatsSkippedAfter"/>).</summary>
    readonly Dictionary<PlayerId, int> _combatsSkippedIn = new();
    public bool LastOptionalTaken
    {
        get => _lastOptionalTaken;
        set => (_lastOptionalTaken, LastOptionalTakers) = (value, null);
    }

    bool _lastOptionalTaken;

    /// <summary>"Each player may discard a card. Each player who doesn't loses 3 life": who took up the last choice given to several; null when it was one player's.</summary>
    public ImmutableHashSet<PlayerId> LastOptionalTakers { get; set; }

    /// <summary>"That player may sacrifice a land. If the player does, they may copy this spell": who took up the last choice.</summary>
    public PlayerId? LastOptionalTaker { get; set; }

    /// <summary>"Draw cards equal to the difference": how far apart the last comparison's two sides were.</summary>
    public int? LastDifference { get; set; }

    /// <summary>The gift promised as a spell was cast, given to an opponent as the spell starts to resolve, or by the ability that triggers as the permanent enters (KeywordAbilities): a card drawn, a tapped 1/1 blue fish, an 8/8 blue octopus, a food, a treasure, an extra turn.</summary>
    internal void GiveGift(GameObject spell)
    {
        var opponents = State.OpponentsOf(spell.Controller).ToList();
        if (opponents.Count == 0)
            return;
        var opponent = opponents[0];
        var gift = spell.Card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(k => CardDefinition.Normalize(k.Keyword) == "Gift")?.Parameter;
        // "Whenever you give a gift."
        Emit(new KeywordActionTaken("GiftGiven", spell.Controller, spell.Id));
        switch (gift)
        {
            case "Card":
                Draw(opponent, 1);
                break;
            case "TappedFish":
                CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Fish"], Colors: ["Blue"], Power: new Fixed(1), Toughness: new Fixed(1), Tapped: true), opponent);
                break;
            case "Octopus":
                CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Octopus"], Colors: ["Blue"], Power: new Fixed(8), Toughness: new Fixed(8)), opponent);
                break;
            case "ExtraTurn":
                ExtraTurns.Push(opponent);
                Emit(new Note($"{opponent} will take an extra turn"));
                break;
            case "Food" or "Treasure" or "Clue":
                CreateToken(new TokenSpec(Predefined: gift), opponent);
                break;
            default:
                Emit(new Note($"gift {gift} not given"));
                break;
        }
    }

    /// <summary>"Repeat this process": how many more passes over the running effect's steps are asked for, which pass is running, and how deep in nested sequences execution is (only the outermost repeats).</summary>
    public int RepeatsRemaining { get; set; }
    public int RepeatPass { get; set; }
    public int ProcessDepth { get; set; }

    /// <summary>"Creatures of the creature type of your choice": choices an effect makes as it's read, by its source and kind, kept while that source's effect runs.</summary>
    public Dictionary<(ObjectId? Source, string Kind), string> ProcessChoices { get; } = new();

    /// <summary>The choice of <paramref name="kind"/> for the running effect: made once (by its controller) and kept until the effect is done.</summary>
    public string ProcessChoice(string kind, EffectContext ctx)
    {
        if (ProcessChoices.TryGetValue((ctx.Source, kind), out var chosen))
            return chosen;
        var options = Choices.Options(kind, ctx.Controller, ctx, null);
        if (options is not { Count: > 0 })
            return null;
        var value = options[Math.Clamp(Decide(new ChooseOne(ctx.Controller, Choices.Prompt(kind), options)).Index, 0, options.Count - 1)];
        Emit(new ChoiceMade(ctx.Controller, kind, value));
        ProcessChoices[(ctx.Source, kind)] = value;
        return value;
    }

    /// <summary>Whether the last condition an effect checked held, for the "otherwise" after it.</summary>
    public bool LastConditionHeld { get; set; }

    /// <summary>How many times the player action a "this turn" condition asked about happened, as last counted (History.Evaluate).</summary>
    public int? LastHappenedCount { get; set; }

    /// <summary>Whether the last library search an effect offered happened, for "if you search your library this way".</summary>
    public bool SearchedThisWay { get; set; }

    /// <summary>Who has searched a library while the spell or ability being resolved has been, for "each player who searched their library this way".</summary>
    internal ImmutableHashSet<PlayerId> SearchersThisWay { get; set; } = [];

    /// <summary>Whether the last coin flip was won, for "if you win the flip".</summary>
    public bool WonLastFlip
    {
        get;
        set => (field, NoFlip) = (value, false);
    }

    /// <summary>"You may flip a coin. If you win the flip, … if you lose the flip, …" (Chaotic Goo), declined: no flip was won or lost, whatever the one before did.</summary>
    internal bool NoFlip { get; set; }

    /// <summary>The turn a lingering stand-in (<see cref="LingersUntilEndOfTurn"/>) lasts through.</summary>
    public const string LingersUntilTurn = "LingersUntilTurn";

    /// <summary>Whether the last guess (<see cref="GuessWhether"/>) was right; null before any.</summary>
    public bool? GuessedRight { get; set; }

    /// <summary>How many flips the last coin-flipping effect won (or how many of its coins came up heads), for "if you win two or more flips".</summary>
    public int FlipsWon { get; set; }

    /// <summary>How many of them it lost: "for each flip you lose".</summary>
    public int FlipsLost { get; set; }

    /// <summary>The last die roll's result, for a die's table of results.</summary>
    public int LastDieRoll { get; set; }
    /// <summary>Each die of the last roll by itself, those ignored left out: "for each even result", "if you rolled 6 exactly seven times".</summary>
    public ImmutableList<int> LastDice { get; set; } = [];
    /// <summary>"Roll two d6 and choose one result": the die not chosen, for "the other result".</summary>
    public int OtherDieRoll { get; set; }
    public Dictionary<string, int> Skips { get; } = new();
    public int MaxHandSize { get; init; } = 7;

    /// <summary>The state the game started from, before its first event: the log applied to it in order is <see cref="State"/>.</summary>
    public GameState Initial { get; }

    Game(GameState state, IDecisionMaker[] agents, int seed)
    {
        State = state;
        Initial = state;
        _agents = agents;
        Seed = seed;
        Rng = new GameRandom(seed);
    }

    /// <summary>
    /// A triggered ability's intervening "if": its whole effect a condition's ("if you gained life this turn, create …"), or a first
    /// step's whose result the rest hangs on ("if a creature died this turn, you may pay {1}. If you do, …"). Not one that closes the sentence (ClosingIf).
    /// </summary>
    static Condition InterveningIf(Effect effect) =>
        effect switch
        {
            Conditional { Else: null, Closing: not true, If: var condition, Then: var then } when !AsksAboutTarget(condition, then) => condition,
            Sequence { Steps: [Conditional { Else: null, Closing: not true, If: var condition, Then: var then }, ..] steps } when !AsksAboutTarget(condition, then) && steps.Skip(1).All(HangsOnTheStepBefore) => condition,
            _ => null,
        };

    /// <summary>"You may return target creature to its owner's hand if its power is less than this creature's power" (Sage-Eye Avengers): of the target, so there's nothing to ask before one is chosen.</summary>
    static bool AsksAboutTarget(Condition condition, Effect then)
    {
        var targets = MTGRulesIR.Lowering.NodeWalker.Nodes(then).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).ToHashSet();
        return targets.Count > 0 && MTGRulesIR.Lowering.NodeWalker.Nodes(condition).OfType<Reference>().Any(x => x.Binding is { } named && targets.Contains(named));
    }

    /// <summary>
    /// A step that does nothing unless the one before did: "if you do, …", or "you may play that card" (what it exiled, "those").
    /// </summary>
    static bool HangsOnTheStepBefore(Effect step) =>
        step switch
        {
            Conditional { If: OutcomeCondition } => true,
            Optional { Effect: var inner } => HangsOnTheStepBefore(inner),
            PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those } } => true,
            _ => false,
        };

    /// <param name="lives">What each player starts at, where they don't all start at <paramref name="startingLife"/>.</param>
    /// <param name="ahead">What each player begins with beyond that (null for one who has nothing).</param>
    /// <param name="house">The rules of the house, for both players.</param>
    public static Game Start(IReadOnlyList<Deck> decks, IReadOnlyList<IDecisionMaker> agents, int seed = 0, int startingLife = 20, int handSize = 7, bool shuffle = true, bool mulligans = false, IReadOnlyList<int> lives = null,
        IReadOnlyList<HeadStart> ahead = null, IReadOnlyList<HouseRule> house = null)
    {
        if (decks.Count != agents.Count || decks.Count < 2)
            throw new ArgumentException("A game needs at least two decks, one agent each.");

        var players = decks.Select((deck, i) => new PlayerState(new PlayerId(i), deck.PlayerName, lives?[i] ?? startingLife,
            ImmutableList<ObjectId>.Empty, ImmutableList<ObjectId>.Empty, ImmutableList<ObjectId>.Empty, ImmutableList<ObjectId>.Empty, ManaPool.Empty, BeganWith: lives?[i])).ToImmutableArray();

        var state = new GameState(players, ObjectMap.Empty, ImmutableList<StackItem>.Empty, 0, new PlayerId(0), Step.Cleanup, new PlayerId(0),
            ImmutableList<TemporaryEffect>.Empty, 1, 1, StartingLife: startingLife);
        var game = new Game(state, agents.ToArray(), seed);

        game.Emit(new GameStarted(seed, decks.Select(x => x.PlayerName).ToImmutableArray()));

        for (var p = 0; p < decks.Count; p++)
            foreach (var card in decks[p].Cards)
            {
                var id = new ObjectId(game.State.NextObjectId);
                game.Emit(new ObjectCreated(new GameObject(id, game.Circled(card, new PlayerId(p), decks[p]), new PlayerId(p), new PlayerId(p), Zone.Library)));
            }

        // Each sideboard, outside the game, its ids apart from the game's.
        var outside = GameState.OutsideIds;
        for (var p = 0; p < decks.Count; p++)
            foreach (var card in decks[p].Sideboard ?? [])
                game.Emit(new ObjectCreated(new GameObject(new ObjectId(outside++), game.Circled(card, new PlayerId(p), decks[p]), new PlayerId(p), new PlayerId(p), Zone.Outside)));
        if (outside > GameState.OutsideIds)
            game.RevealCompanions(decks);

        if (shuffle)
            foreach (var player in game.State.PlayerIds)
                game.Shuffle(player);

        if (ahead is not null || house is not null)
        {
            game.SetOut(ahead, house);
            game._dealing = true;
        }
        int HandOf(PlayerId player) => handSize + Math.Max(0, ahead?[player.Value]?.Cards ?? 0);
        foreach (var player in game.State.PlayerIds)
            game.Draw(player, HandOf(player));
        if (mulligans)
            game.Mulligans(HandOf);
        game._dealing = false;
        game.OpeningHands();

        game._pending.Clear();
        return game;
    }

    /// <summary>
    /// Opening-hand choices: a card with "you may begin the game with it on the battlefield" is put there, and "you may reveal
    /// this card from your opening hand. If you do, …" sets up what follows (a delayed trigger, as the line after says).
    /// </summary>
    /// <summary>The prompt that asks whether to keep an opening hand (it ends with the mulligans taken so far).</summary>
    public const string KeepPrompt = "Keep this opening hand?";

    /// <summary>The prompt that asks for the cards to put on the bottom after mulligans.</summary>
    public const string BottomPrompt = "Put cards from your opening hand on the bottom of your library";

    /// <summary>The question a player is asked, once per ability but the last, to order their triggered abilities that triggered together (603.3b).</summary>
    public const string TriggerOrderPrompt = "Your abilities triggered together: choose the one to resolve first";

    /// <summary>
    /// The London mulligan (rule 103.5): each player in turn order keeps their hand or shuffles it away and draws a new
    /// one of the same size, as often as they like; once they keep, they put a card on the bottom of their library for each
    /// mulligan taken.
    /// </summary>
    void Mulligans(Func<PlayerId, int> handOf)
    {
        foreach (var player in State.PlayerIds)
        {
            var handSize = handOf(player);
            var taken = 0;
            while (true)
            {
                // "Any time you could mulligan and this card is in your hand, you may exile all the cards from your hand, then draw
                // that many cards": asked before each keep, and not a mulligan (no card goes to the bottom for it).
                if (State.Player(player).Hand.Select(State.Object).FirstOrDefault(x => x is not null && x.Card.Abilities.Any(a => a is StaticAbility { Effect: ExileHandWhenYouCouldMulligan })) is { } powder
                    && Decide(new YesNo(player, $"Exile your hand with {powder.Card.Name}, then draw that many cards?")).Yes)
                {
                    var exiled = State.Player(player).Hand.ToList();
                    foreach (var id in exiled)
                        MoveToZone(id, Zone.Exile);
                    Draw(player, exiled.Count);
                    continue;
                }
                if (taken >= handSize || Decide(new YesNo(player, KeepPrompt + (taken == 0 ? "" : $" (mulligans taken: {taken})"))).Yes)
                    break;
                taken++;
                foreach (var id in State.Player(player).Hand.ToList())
                    MoveToZone(id, Zone.Library);
                Shuffle(player);
                Draw(player, handSize);
            }
            if (taken == 0)
                continue;
            var hand = State.Player(player).Hand.Select(TargetRef.Of).ToImmutableList();
            var count = Math.Min(taken, hand.Count);
            var chosen = Decide(new ChooseTargets(player, BottomPrompt, hand, count, count)).Targets ?? [];
            var bottom = chosen.Where(hand.Contains).Distinct().Take(count).ToList();
            // An answer short of the count is filled from the end of the hand.
            bottom.AddRange(hand.Where(x => !bottom.Contains(x)).Reverse().Take(count - bottom.Count));
            foreach (var card in bottom)
                MoveToZone(card.Object.Value, Zone.Library, position: int.MaxValue);
        }
    }

    readonly Dictionary<(PlayerId, string), CardDefinition> _circled = [];

    /// <summary>
    /// "As you create your deck, circle two of the colors below" (Cryptic Spires): the card with its mana ability making only
    /// the two its owner picks as the game starts, the same for each copy. The deck's own colors are offered first.
    /// </summary>
    CardDefinition Circled(CardDefinition card, PlayerId owner, Deck deck)
    {
        if (card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<CirclesColors>().FirstOrDefault() is not { } circles)
            return card;
        if (_circled.TryGetValue((owner, card.Name), out var known))
            return known;
        var left = Colors.All.OrderByDescending(color => deck.Cards.Count(x => x.Colors.Contains(color))).ToList();
        List<string> picked = [];
        for (var i = 0; i < circles.Count; i++)
        {
            var color = left[Math.Clamp(Decide(new ChooseOne(owner, $"Circle color {i + 1} of {circles.Count} on {card.Name}", left.Select(x => x.ToString()).ToImmutableList())).Index, 0, left.Count - 1)];
            left.Remove(color);
            picked.Add(color switch { Color.White => "{w}", Color.Blue => "{u}", Color.Black => "{b}", Color.Red => "{r}", _ => "{g}" });
        }
        return _circled[(owner, card.Name)] = card with
        {
            Abilities = card.Abilities.Select(x => x is ActivatedAbility { Effect: AddMana { Options.Count: 5 } any } tap
                ? tap with { Effect = any with { Options = any.Options.Where(o => o is ManaAmount { Symbols: [var symbol] } && picked.Contains(symbol)).ToList() } } : x).ToImmutableList(),
        };
    }

    void OpeningHands()
    {
        // (A sorcery's lines are its own: Providence.)
        static Effect Said(Ability line) => line is EffectLine { Effect: var said } ? said : (line as SpellAbility)?.Effect;
        foreach (var player in State.PlayerIds)
            foreach (var id in State.Player(player).Hand.ToList())
            {
                if (State.Object(id) is not { Zone: Zone.Hand } card)
                    continue;
                // (Player 0 takes the first turn: "if you're not the starting player" is any other.)
                if (card.Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<BeginGameOnBattlefield>().FirstOrDefault() is { } begin
                    && !(begin.NotStartingPlayer && player == new PlayerId(0)) && Decide(new YesNo(player, $"Begin the game with {card.Card.Name} on the battlefield?")).Yes)
                {
                    MoveToZone(id, Zone.Battlefield, player);
                    // "With a luck counter on it. If you do, exile a card from your hand."
                    if (begin.Then is { } then)
                        Interpreter.Execute(then, new EffectContext(this, player, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, new Dictionary<string, ImmutableList<TargetRef>>()));
                    continue;
                }
                var lines = card.Card.Abilities.ToList();
                for (var i = 0; i + 1 < lines.Count; i++)
                    if (Said(lines[i]) is Optional { Effect: Reveal { What: Self } }
                        && Said(lines[i + 1]) is Conditional { If: OutcomeCondition { Result: "Did" }, Then: var then }
                        && Decide(new YesNo(player, $"Reveal {card.Card.Name} from your opening hand?")).Yes)
                    {
                        Emit(new Note($"{card.Card.Name} revealed from the opening hand"));
                        // "… look at the top four cards of your library. You may put one of those cards back on top of your library. Exile the rest"
                        // (Devourer of Destiny): the sentences after it are the trigger's too.
                        if (then is Delayed { Effect: LookAt } looking && lines.Skip(i + 2).TakeWhile(x => x is EffectLine).Select(Said).ToList() is { Count: > 0 } more)
                            then = looking with { Effect = new Sequence([looking.Effect, .. more]) };
                        Interpreter.Execute(then, new EffectContext(this, player, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, new Dictionary<string, ImmutableList<TargetRef>>()));
                    }
            }
    }

    /// <summary>More events or decisions than any real turn has: the game is looping, and stops with what it was doing rather than hang.</summary>
    const int RunawayEvents = 50_000, RunawayDecisions = 10_000, RunawayObjects = 1_500, RunawayTriggers = 2_000;
    int _triggersThisTurn;
    int _eventsThisTurn, _decisionsThisTurn;

    // What rules ask of the game's past, kept apart from the log: a copy of a game starts with an empty log, and
    // must answer these as the original does.
    readonly List<Step> _stepsBegun = [];
    readonly Dictionary<ObjectId, int> _timesMutated = [];
    readonly List<(ObjectId Source, int Mode, int Turn)> _modesSpent = [];
    readonly HashSet<(PlayerId Player, string Kind)> _floatingManaKinds = [];
    // The creatures that attacked in each player's combat now or last begun, and in the one before it (AttackedLastCombat).
    readonly HashSet<ObjectId> _attackedBefore = [];
    readonly HashSet<ObjectId> _attackedNow = [];

    void Remember(GameEvent evt)
    {
        switch (evt)
        {
            case TurnBegan:
                _stepsBegun.Clear();
                break;
            case StepBegan began:
                _stepsBegun.Add(began.Step);
                if (began.Step == Step.BeginCombat)
                {
                    bool TheirsNow(ObjectId x) => State.Object(x)?.Controller == State.ActivePlayer;
                    _attackedBefore.RemoveWhere(TheirsNow);
                    _attackedBefore.UnionWith(_attackedNow.Where(TheirsNow));
                    _attackedNow.RemoveWhere(TheirsNow);
                }
                _floatingManaKinds.Clear();
                break;
            case AttackersDeclared attacked:
                _attackedNow.UnionWith(attacked.Attackers);
                break;
            case Mutated mutated:
                _timesMutated[mutated.Object] = _timesMutated.GetValueOrDefault(mutated.Object) + 1;
                break;
            case ModesChosen { Source: { } chooser } modes:
                foreach (var mode in modes.Modes)
                    _modesSpent.Add((chooser, mode, State.Turn));
                break;
            case ZoneMoved { To: Zone.Battlefield } entered:
                _modesSpent.RemoveAll(x => x.Source == entered.Object);
                _attackedBefore.Remove(entered.Object);
                _attackedNow.Remove(entered.Object);
                break;
            // Mana from a kind of permanent ("if mana from a treasure was spent to cast it"): what a player's floating mana came from.
            case ManaAbilityActivated activated when (State.Object(activated.Source) ?? State.LastKnownOf(activated.Source)) is { } source:
                foreach (var subtype in source.Card.Types.Concat(source.Card.Subtypes))
                    _floatingManaKinds.Add((source.Controller, subtype));
                break;
            case ManaPaid { Remaining.IsEmpty: true } paid:
                _floatingManaKinds.RemoveWhere(x => x.Player == paid.Player);
                break;
        }
    }

    /// <summary>How many times <paramref name="creature"/> has mutated.</summary>
    public int TimesMutated(ObjectId creature) => _timesMutated.GetValueOrDefault(creature);

    public void Emit(GameEvent evt)
    {
        // A creature cast face down "as a 2/2" by an effect with that rider is turned face up first as it would tap, deal or be dealt damage.
        if (evt is Tapped or DamageDealt && !_unmasking && State.Battlefield.Any(x => x.FaceDown && x.WasCastWith(Masked)))
        {
            Unmask(evt switch { Tapped tapped => [tapped.Object], DamageDealt dealt => [dealt.Source, dealt.Target.Object], _ => [] });
            // Turned face up, a creature that can't be tapped or dealt damage now isn't (a changed object, the same event).
        }
        // "Stun counters can't be removed from permanents your opponents control."
        if (evt is CountersChanged { Kind: StunCounter, Delta: < 0 } unstunning && State.Object(unstunning.Object) is { Zone: Zone.Battlefield } stunned && Barred(stunned.Controller, LosingStunCounters))
            return;
        // "Spells and abilities you control that would add colored mana instead add that much white mana."
        if (evt is ManaAdded { Amount: > 0 } adding && State.Temporary.Count > 0)
            evt = ManaPayment.AddedInstead(State, adding);
        // What a permanent tapped for mana makes is held until the standing changes to it are applied (Activate).
        if (_produced is not null && evt is ManaAdded made)
        {
            _produced.Add(made);
            return;
        }
        // "If one or more +1/+1 counters would be put on a creature you control, that many plus one are put on it instead."
        if (evt is CountersChanged { Delta: > 0 } or PoisonChanged { Delta: > 0 } or EnergyChanged { Delta: > 0 } or PlayerCountersChanged { Delta: > 0 })
        {
            evt = CountersInstead(evt) switch
            {
                PoisonChanged { By: null } given => given with { By = CounterPlacer ?? given.Player },
                EnergyChanged { By: null } given => given with { By = CounterPlacer ?? given.Player },
                PlayerCountersChanged { By: null } given => given with { By = CounterPlacer ?? given.Player },
                var other => other,
            };
            if (evt is null)
                return;
        }
        if (evt is TemporaryEffectAdded { Effect: { While: { } lasting } begun } && NeverBegins(lasting, begun.WhileSource) || evt is ControlEffectCreated { Effect: { While: { } taking } taken } && NeverBegins(taking, taken.Source))
            return;
        // "Creatures your opponents control can't have or gain deathtouch": what gives it to one of them now doesn't.
        if (evt is TemporaryEffectAdded { Effect: { Keywords.Count: > 0 } giving } && WithoutBarred(giving) is { } allowed)
            evt = new TemporaryEffectAdded(allowed);
        var before = State;
        State = Reducer.Apply(State, evt);
        _log.Add(evt);
        Remember(evt);
        // Soulbond pairs a creature as it enters (702.95a), not as it changes hands: what entered since the last check.
        if (evt is ZoneMoved { To: Zone.Battlefield } entered)
            _enteredSinceCheck.Add(entered.Object);
        else if (evt is ObjectCreated { Object.Zone: Zone.Battlefield } created)
            _enteredSinceCheck.Add(created.Object.Id);
        _pending.Add((evt, before, State));
        // 605.4a: a triggered mana ability resolves as soon as the mana ability that set it off has.
        // "Whenever a basic land is tapped for mana of the chosen color" sees the mana it makes, as the ability makes it.
        if (evt is TappedForMana forMana)
            _tappedForMana.Add((evt, forMana.Object, forMana.Player, before, State));
        else if (evt is ManaAdded { Source: { } producer, Amount: > 0 } madeBy && _tappedForMana.Count > 0)
            _tappedForMana.Add((evt, producer, madeBy.Player, before, State));
        else if (evt is ManaAbilityResolved && _tappedForMana.Count > 0)
            ResolveManaTriggers();
        if (evt is ZoneMoved or ObjectCeased)
            ForgetMovedSubjects(evt is ZoneMoved zoneMoved ? zoneMoved.Object : ((ObjectCeased)evt).Object);
        _eventsThisTurn = evt is TurnBegan ? 0 : _eventsThisTurn + 1;
        if (evt is TurnBegan)
        {
            _decisionsThisTurn = _triggersThisTurn = 0;
            _extraPhasesThisTurn.Clear();
        }
        if (_eventsThisTurn > RunawayEvents)
            throw Runaway("events");
        // A trigger loop grows the board, and each round of priority slows with it, so the event limit would take hours to reach.
        if (evt is Triggered && ++_triggersThisTurn > RunawayTriggers)
            throw Runaway("triggers: last " + evt);
        if (evt is LifeChanged { Delta: < 0 } lost)
            RaiseSpeed(lost.Player);
        if (evt is TemporaryEffectAdded && State.Temporary.Count > RunawayObjects)
            throw Runaway("temporary effects: " + string.Join(", ", State.Temporary.GroupBy(x => State.Object(x.Target)?.Card.Name + (x.UntilEndOfTurn is null ? " (no end)" : "")).OrderByDescending(x => x.Count()).Take(5).Select(x => $"{x.Count()} on {x.Key}")) + "; last " + evt);
        if (evt is ObjectCreated && State.Objects.Count > RunawayObjects)
            throw Runaway("objects: " + string.Join(", ", State.All.GroupBy(x => x.Card.Name).OrderByDescending(x => x.Count()).Take(5).Select(x => $"{x.Count()} {x.Key}")));
    }

    /// <summary>
    /// 400.7: "Sacrifice the creature at the beginning of the next end step", "return that card at the beginning of the next end
    /// step": a delayed trigger waiting for a time is about the object as it was then; once that object has changed zones it is a
    /// new object the trigger knows nothing of. Its subject is dropped (the whole trigger, where it was the only one).
    /// </summary>
    /// <summary>The cards the item resolving now has put into a hand, and that are still there ("if you put an artifact card into your hand this way").</summary>
    internal ImmutableList<TargetRef> PutIntoHandWhileResolving()
    {
        List<TargetRef> put = [];
        for (var i = _log.Count - 1; i >= 0; i--)
            if (_log[i] is ResolutionBegan began && began.StackId == _resolvingItem)
                break;
            else if (_log[i] is ZoneMoved { To: Zone.Hand } moved && State.Object(moved.Object) is { Zone: Zone.Hand } && !put.Contains(TargetRef.Of(moved.Object)))
                put.Add(TargetRef.Of(moved.Object));
        return [.. put];
    }

    /// <summary>Whether the item resolving now has moved <paramref name="id"/> itself ("exile it, then return it"): the same object to it.</summary>
    internal bool MovedWhileResolving(ObjectId id)
    {
        for (var i = _log.Count - 1; i >= 0; i--)
            switch (_log[i])
            {
                case ResolutionBegan began when began.StackId == _resolvingItem:
                    return ResolvingDone?.MovedAndThere(State.Object(id)) == true;
                case ZoneMoved moved when moved.Object == id:
                    return true;
            }
        return false;
    }

    /// <summary>What the "when you do" trigger now resolving knows of what was done; null where that isn't what resolves.</summary>
    WhatWasDone ResolvingDone => State.Stack.FirstOrDefault(x => x.Id == _resolvingItem)?.Done;

    /// <summary>How many events of a kind have come since the trigger now resolving, of <paramref name="source"/>, went on the stack; none where that isn't what resolves.</summary>
    internal int SinceItTriggered(ObjectId? source, Func<GameEvent, bool> counts)
    {
        var since = 0;
        for (var i = _resolvingItem < 0 ? -1 : _log.Count - 1; i >= 0 && _log[i] is not TurnBegan; i--)
            if (_log[i] is Triggered { Item: var item } && item.Id == _resolvingItem)
                return item.Source == source ? since : 0;
            else if (counts(_log[i]))
                since++;
        return 0;
    }

    /// <summary>Whether what is resolving has dealt damage to <paramref name="target"/>; null where nothing is.</summary>
    internal bool? DamagedWhileResolving(TargetRef target)
    {
        for (var i = _log.Count - 1; i >= 0; i--)
            if (_log[i] is DamageDealt { Amount: > 0 } dealt && dealt.Target == target)
                return true;
            else if (_log[i] is ResolutionBegan began && began.StackId == _resolvingItem)
                return ResolvingDone?.Damaged.Contains(target) == true;
        return null;
    }

    /// <summary>What the item now resolving has exiled so far, in order ("puts all cards they exiled this way onto the battlefield").</summary>
    internal List<ObjectId> ExiledWhileResolving() => MovedToWhileResolving(Zone.Exile);

    internal List<ObjectId> PutOntoBattlefieldWhileResolving() => MovedToWhileResolving(Zone.Battlefield);

    List<ObjectId> MovedToWhileResolving(Zone zone)
    {
        List<ObjectId> there = [];
        for (var i = _log.Count - 1; i >= 0; i--)
            switch (_log[i])
            {
                case ResolutionBegan began when began.StackId == _resolvingItem:
                    there.AddRange((ResolvingDone?.Moved ?? []).Where(x => x.To == zone).Select(x => x.Object).Reverse());
                    there.Reverse();
                    return there;
                case ZoneMoved moved when moved.To == zone:
                    there.Add(moved.Object);
                    break;
            }
        return [];
    }

    /// <summary>Whether a delayed trigger waits for something to happen to the object it was set up for, or does something to that object alone.</summary>
    static bool AboutThatObject(DelayedTrigger delayed)
    {
        static bool Alone(Effect effect) => effect switch
        {
            Conditional { If: IsInZone { Object: Reference }, Then: { } then, Else: null } => Alone(then),
            Sacrifice { Objects: Reference } or Exile { Objects: Reference } or Destroy { Objects: Reference } => true,
            _ => false,
        };
        return delayed.When switch
        {
            ObjectEvent { Subject: Reference { Binding: not null } or ObjectSelector { Quantifier: Quantifier.Target }, Events: var events } => !events.Any(x => x.Contains("Enter", StringComparison.Ordinal) || x.Contains("Play", StringComparison.Ordinal) || x.Contains("Cast", StringComparison.Ordinal)),
            ObjectEvent { Subject: Self } => delayed.Subject.Value.Object != delayed.Source && Alone(delayed.Effect),
            _ => false,
        };
    }

    /// <summary>
    /// "Draw a card at the beginning of the next turn's upkeep" (Heal), "discard three cards at the beginning of the next end step" (Ideas Unbound): about no object, whatever the spell did to one before.
    /// So are "pay {2}{G}{G}. If you don't, you lose the game" (Summoner's Pact, once the creature it found was cast) and "exile seven cards from your graveyard" (False Memories).
    /// </summary>
    static bool AboutPlayersAlone(Effect effect) =>
        effect is MTGRulesIR.Model.Draw or MTGRulesIR.Model.Discard or GainLife or LoseLife or CreateTokens or GameOutcome
            or Sequence { Steps: [PayCost, Conditional { If: OutcomeCondition, Then: GameOutcome, Else: null }] }
            or Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count, Filter: { Zone.Zone: nameof(Zone.Graveyard), With: null or { Count: 0 }, Qualifiers: null or { Count: 0 } } } }
        && MTGRulesIR.Lowering.NodeWalker.Nodes(effect).All(x => x is not Selector || x is PlayerSelector { Kind: PlayerKind.You or PlayerKind.EachPlayer or PlayerKind.EachOpponent, Of: null }
            // ("Where x is the number of lands you control at that time", Hazezon Tamar, gone by then.)
            || x is ObjectSelector { Quantifier: Quantifier.All } || effect is Exile { Objects: var named } && ReferenceEquals(x, named));

    void ForgetMovedSubjects(ObjectId moved)
    {
        // "When that creature dies this turn, …", "when this aura leaves the battlefield, that creature's controller sacrifices it":
        // back on the battlefield, it is a new object the trigger knows nothing of (400.7).
        if (_log[^1] is ZoneMoved { To: Zone.Battlefield, From: not (Zone.Battlefield or Zone.Stack) })
            foreach (var delayed in State.DelayedTriggers.Where(x => x.Subject is { IsObject: true } about && about.Object == moved && x.Subjects is null && AboutThatObject(x)).ToList())
                Emit(new DelayedTriggerRemoved(delayed.Id));
        foreach (var delayed in State.DelayedTriggers.Where(x => !x.Repeats && x.When is PhaseEvent).ToList())
        {
            var named = delayed.Subject is { IsObject: true } subject && subject.Object == moved;
            var among = delayed.Subjects?.Any(x => x.IsObject && x.Object == moved) == true;
            if (!named && !among || AboutPlayersAlone(delayed.Effect))
                continue;
            // "Destroy it and all creatures it blocked this turn" (Defiant Vanguard): the others still, though it is gone.
            if (named && !among && delayed.Effect is MTGRulesIR.Model.Destroy { Objects: Union { Conjunction: Connective.And, Members: [Self, ObjectSelector { Quantifier: Quantifier.All }] } })
                continue;
            // "Destroy all equipment attached to that creature at end of combat" (Corrosive Ooze), the creature dead by then: what was attached to it as it left.
            if (named && !among && delayed.Effect is MTGRulesIR.Model.Destroy { Objects: ObjectSelector { Quantifier: Quantifier.All, Filter.With: { } worn } }
                && worn.Any(x => x is Related { Relation: Relation.AttachedTo, To: Reference }))
                continue;
            var rest = named && !among ? WithoutTheMoved(delayed.Effect, moved == delayed.Source) : null;
            if (ReferenceEquals(rest, delayed.Effect))
                continue;
            Emit(new DelayedTriggerRemoved(delayed.Id));
            if (delayed.Subjects is { } several && several.Where(x => !(x.IsObject && x.Object == moved)).ToImmutableList() is { Count: > 0 } kept)
                Emit(new DelayedTriggerCreated(delayed with { Subjects = kept, Subject = named ? kept[0] : delayed.Subject }));
            else if (rest is not null)
                Emit(new DelayedTriggerCreated(delayed with { Effect = rest }));
        }
    }

    public DecisionResponse Decide(Decision decision)
    {
        if (++_decisionsThisTurn > RunawayDecisions)
            throw Runaway("decisions: last " + decision);
        if (_payment is not null && decision is ChooseTargets given)
            decision = given with { Paying = _payment };
        // Nothing to choose isn't asked: a discard from an empty hand, none of two cards, an X that can only be 1.
        switch (decision)
        {
            case ChooseTargets nothing when nothing.Candidates.Count == 0 || nothing.Max <= 0:
                return DecisionResponse.Of(Array.Empty<TargetRef>());
            case ChooseNumber only when only.Max <= only.Min:
                return new DecisionResponse(Number: only.Min);
        }
        // "You control target player during that player's next turn": whoever controls the player decides for them.
        var decider = State.DecidingFor(decision.Player);
        // Asked to choose among particular cards in a library or another player's hand (a search, a scry or surveil,
        // manifest dread), a player is looking at them: from now on they know those cards, as looking makes them known.
        // Otherwise they'd choose among cards nothing has shown them.
        if (decision is ChooseTargets { Candidates: var offered })
        {
            var unseen = offered.Where(x => x.IsObject).Select(x => State.Object(x.Object.Value))
                .Where(x => x is not null && (x.Zone == Zone.Library || x.Zone == Zone.Hand && x.Owner != decider) && !x.IsKnownTo(decider))
                .Select(x => x.Id).ToImmutableList();
            if (unseen.Count > 0)
                Emit(new Revealed(unseen, decider));
        }
        var agent = _agents[decider.Value];
        var response = (agent is IGameDecisionMaker withGame ? withGame.Decide(this, decision) : agent.Decide(State, decision)) ?? new DecisionResponse();
        // "With different powers": of two alike picked together, the first.
        if (decision is ChooseTargets { Unlike: { } unlike } && response is { Cancel: false, Objects: null, Targets: { } together })
            response = response with { Targets = Filters.DistinctBy(together.Where(x => x.IsObject).Distinct(), unlike, State, x => State.Object(x.Object.Value) ?? State.LastKnownOf(x.Object.Value)).ToImmutableList() };
        // A pick that needs at least so many, answered with fewer ("as an additional cost to cast this spell, sacrifice a
        // creature" answered with none): the rest are taken from what's offered, in order, as the rules require them chosen
        // (Altar's Reap was cast and drew two with nothing sacrificed). Backing out is the way not to choose.
        if (decision is ChooseTargets { Min: > 0 } needed && !response.Cancel && response.Objects is null && response.Targets is { } answered)
        {
            var chosen = answered.Where(needed.Candidates.Contains).Distinct().ToList();
            if (chosen.Count < needed.Min)
                response = response with { Targets = [.. chosen, .. needed.Candidates.Where(x => !chosen.Contains(x)).Take(needed.Min - chosen.Count)] };
        }
        if (_remembers)
            _answered.Add((decision, response));
        return response;
    }

    InvalidOperationException Runaway(string what)
    {
        var turn = _log.Skip(_log.FindLastIndex(x => x is TurnBegan) is var start and >= 0 ? start : 0).ToList();
        var activated = turn.OfType<AbilityActivated>().GroupBy(x => x.Item.Description).OrderByDescending(x => x.Count()).Take(3).Select(x => $"{x.Count()}x {x.Key}");
        var mana = turn.OfType<ManaAdded>().Count();
        return new($"runaway turn ({what}); most activated this turn: {string.Join("; ", activated)}; mana added {mana} times; last events: " + string.Join(" | ", _log.TakeLast(8)));
    }

    /// <summary>Notes an IR node the engine couldn't act on, and goes on.</summary>
    public void Skip(IrNode node, string why)
    {
        var kind = node?.GetType().Name ?? "null";
        Skips[kind] = Skips.GetValueOrDefault(kind) + 1;
        Emit(new EffectSkipped(kind, why));
    }

    // ---- Running the game -------------------------------------------------------------------------------------

    public void Run(int maxTurns = 100) => RunTurns(maxTurns, null);

    /// <summary>
    /// Plays turns until the game ends or reaches <paramref name="maxTurns"/>; with <paramref name="throughTurn"/>, stops
    /// quietly (the game not ended) once that turn is over, or with <paramref name="pastSkips"/>, while a "skip your next
    /// turn" is still waiting to be applied, one turn later (once), so the skip's cost is played out.
    /// </summary>
    void RunTurns(int maxTurns, int? throughTurn, bool pastSkips = false)
    {
        while (!State.Over)
        {
            if (State.Turn >= throughTurn)
            {
                if (!pastSkips || !TurnsToSkip.Values.Any(x => x > 0))
                    return;
                pastSkips = false;
                throughTurn++;
            }
            if (State.Turn + _turnsBeforeRestarts >= maxTurns)
            {
                Emit(new GameEnded(null, "turn limit"));
                return;
            }

            var extra = ExtraTurns.Count > 0;
            // An extra turn comes directly after this one, the newest first, and the turns then go on from where they were: one
            // taken after the other player's turn (Final Fortune cast in it) doesn't cost the player their own.
            var due = _restartStarter ?? _afterExtraTurns ?? (State.Turn == 0 ? new PlayerId(0) : State.NextInTurnOrder(State.ActivePlayer));
            var next = extra ? ExtraTurns.Pop() : due;
            _afterExtraTurns = extra ? due : null;
            // "If a player would begin an extra turn, that player skips that turn instead."
            if (extra && ExtraTurnSkipped(next))
            {
                Emit(new ChoiceMade(next, "skip turn", "extra"));
                continue;
            }
            // "Skip your next turn", and it's an extra one: that turn is gone, and those due come as they would.
            if (extra && TurnsToSkip.GetValueOrDefault(next) > 0)
            {
                TurnsToSkip[next]--;
                continue;
            }
            // "Skip your next turn": the turn goes to the next player instead (one skip per turn passed over).
            for (var passes = 0; TurnsToSkip.GetValueOrDefault(next) > 0 && passes < State.Players.Length; passes++)
            {
                TurnsToSkip[next]--;
                next = State.NextInTurnOrder(next);
            }
            _restartStarter = null;
            PlayTurn(next, extra);
        }
    }

    /// <summary>The steps of the turn being played, in order; additional phases are inserted as effects add them.</summary>
    List<Step> _turnSteps;
    int _stepIndex;

    /// <summary>The first-strike combat damage step is over: the next combat damage step deals the regular damage.</summary>
    bool _regularDamageNext;
    bool _turnEnding;

    /// <summary>The combat phase was ended: no more priority in the step it ended in.</summary>
    bool _combatEnding;

    /// <summary>"End the turn": what's on the stack is exiled, and the turn jumps to its cleanup step.</summary>
    public void EndTheTurn()
    {
        ExileStack();
        _turnEnding = true;
        if (_turnSteps is not null)
            _stepIndex = Math.Max(_stepIndex, _turnSteps.LastIndexOf(Step.Cleanup) - 1);
    }

    /// <summary>"End the combat phase": what's on the stack is exiled, nothing attacks or blocks any more, and the turn goes on after combat.</summary>
    public void EndTheCombat()
    {
        if (!IsCombatStep(State.Step))
            return;
        ExileStack();
        Emit(new CombatEnded());
        _combatEnding = true;
        _regularDamageNext = false;
        if (_turnSteps is null)
            return;
        while (_stepIndex + 1 < _turnSteps.Count && IsCombatStep(_turnSteps[_stepIndex + 1]) && _turnSteps[_stepIndex + 1] != Step.BeginCombat)
            _stepIndex++;
    }

    void ExileStack()
    {
        foreach (var item in State.Stack.ToList())
            if (item.Spell is { } spell && State.Object(spell) is { Zone: Zone.Stack })
                MoveToZone(spell, Zone.Exile);
            else if (State.Stack.Any(x => x.Id == item.Id))
                Emit(new Countered(item.Id, Item: item));
    }

    /// <summary>The choice kind on a source that noted the counters on <paramref name="card"/> ("note the number and kind of counters that were on that creature").</summary>
    public static string NotedCountersOf(ObjectId card) => $"NotedCounters:{card.Value}";

    /// <summary>The choice kind on a source that noted the mana spent to activate it ("note the type and amount of mana spent to pay this activation cost").</summary>
    public const string NotedMana = "NotedMana";

    /// <summary>What a permanent that notes the type of mana spent notes where a color would be, when the mana was colorless.</summary>
    public const string ColorlessNoted = "Colorless";

    /// <summary>
    /// What the game emits as a player leaves something to chance: discards at random, targets or modes picked at random, coins
    /// flipped, dice rolled; once for all those of one instruction (Chira, All In).
    /// </summary>
    public const string Chance = "TakesAChance";

    internal void TakesAChance(PlayerId player, string how) => Emit(new ChoiceMade(player, Chance, how));

    /// <summary>The sector of the battlefield a creature is assigned to (space sculptor): alpha, beta or gamma.</summary>
    public const string Sector = "Sector";
    public const string SectorBlocks = "SectorBlocks";
    public static readonly ImmutableList<string> Sectors = ["Alpha", "Beta", "Gamma"];

    /// <summary>Space sculptor (rule 704.5): each creature in no sector is assigned to one by its controller, the opponents of the sculptor's controller first.</summary>
    void AssignSectors()
    {
        if (State.Battlefield.FirstOrDefault(x => Characteristics.Of(State, x).Facts.Sculpts) is not { } sculptor)
            return;
        foreach (var creature in State.Battlefield.Where(x => x.Chosen(Sector) is null && Characteristics.Of(State, x).IsCreature).OrderBy(x => x.Controller == sculptor.Controller ? 1 : 0).ToList())
            Emit(new ChoiceRecorded(creature.Id, Sector, Sectors[Math.Clamp(Decide(new ChooseOne(creature.Controller, $"Assign {creature.Card.Name} to which sector?", Sectors)).Index, 0, 2)]));
    }

    /// <summary>The creature types noted for a permanent, comma-joined.</summary>
    public const string NotedTypes = "NotedTypes";

    /// <summary>The activation limit "activate only if this is on the stack" (a spell's own activated ability).</summary>
    public const string OnlyWhileOnStack = "OnlyWhileOnStack";

    /// <summary>Who takes the first turn of a restarted game, until it begins.</summary>
    PlayerId? _restartStarter;

    /// <summary>The turns played in games since restarted, still counted toward the turn limit.</summary>
    int _turnsBeforeRestarts;

    /// <summary>
    /// "Restart the game, leaving in exile …" (rule 727): each card any player owns (not tokens or copies) goes back into a new game,
    /// in its owner's library, shuffled, and each player draws a new hand, but for <paramref name="leaveInExile"/>, which begin it in
    /// exile; <paramref name="starter"/>, who restarted it, takes the first turn. The turn being played ends where it is. Returns the
    /// cards left in exile as they are in the new game.
    /// </summary>
    public ImmutableList<TargetRef> RestartGame(PlayerId starter, IReadOnlyCollection<ObjectId> leaveInExile, int handSize = 7)
    {
        var cards = State.All.Where(x => !x.IsToken && x.Zone != Zone.Command)
            .SelectMany(x => x.MeldedWith is { } melded ? [x, melded] : new[] { x })
            .Select(x => (x.Owner, Card: x.FrontFace ?? x.OriginalCard ?? x.Card, Kept: leaveInExile.Contains(x.Id)))
            .OrderBy(x => x.Owner.Value).ToList();
        _turnsBeforeRestarts += State.Turn;
        Emit(new GameRestarted(starter));
        List<TargetRef> kept = [];
        foreach (var (owner, card, keep) in cards)
        {
            var id = new ObjectId(State.NextObjectId);
            Emit(new ObjectCreated(new GameObject(id, card, owner, owner, keep ? Zone.Exile : Zone.Library)));
            if (keep)
                kept.Add(TargetRef.Of(id));
        }
        foreach (var player in State.PlayerIds)
            Shuffle(player);
        foreach (var player in State.PlayerIds)
            Draw(player, handSize);
        OpeningHands();
        ExtraTurns.Clear();
        _afterExtraTurns = null;
        TurnsToSkip.Clear();
        _pending.Clear();
        _restartStarter = starter;
        _turnEnding = true;
        if (_turnSteps is not null)
            _stepIndex = _turnSteps.Count;
        return kept.ToImmutableList();
    }

    /// <summary>Whether a standing rule has <paramref name="player"/> skip an extra turn they would begin (Ugin's Nexus).</summary>
    bool ExtraTurnSkipped(PlayerId player) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is Skip { Event: "ExtraTurn" } skip
            && Resolver.Players(State, skip.Player ?? new PlayerSelector(PlayerKind.EachPlayer), x.Source.Controller, x.Source.Id).Contains(player));

    /// <summary>The counters an ability's cost or step removed, recorded on its source for "for each counter removed this way".</summary>
    public const string CountersRemoved = "CountersRemoved";

    int _spellsLastTurn = -1;

    /// <summary>The x a trigger knows: its own, or the x its source was cast with, if it's still that object ("when this creature enters, if x is 5 or more, …").</summary>
    int TriggerX(PendingTrigger trigger) =>
        trigger.X ?? (State.Object(trigger.Source.Id) is { Zone: Zone.Battlefield or Zone.Stack } cast && cast.ZoneChangeCount == trigger.Source.ZoneChangeCount ? cast.XPaid : 0);

    public void PlayTurn(PlayerId player, bool extra = false)
    {
        if (TurnSkipped(player))
            return;
        var spellsLastTurn = State.Turn == 0 ? -1 : State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == State.ActivePlayer);
        Emit(new TurnBegan(State.Turn + 1, player, extra));
        Emit(new TurnBeganWith([.. State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], State.Monarch));
        _spellsLastTurn = spellsLastTurn;
        _attackersThisCombat = false;

        _turnSteps = [.. Enum.GetValues<Step>()];
        _turnEnding = false;
        _regularDamageNext = false;
        PlaySteps(0);
    }

    /// <summary>The turn's steps from <paramref name="from"/> on (a copy continuing a turn resumes after the step it was copied in).</summary>
    void PlaySteps(int from)
    {
        for (_stepIndex = from; _stepIndex < _turnSteps.Count; _stepIndex++)
        {
            if (State.Over)
                return;
            _combatEnding = false;
            BeginStep(_turnSteps[_stepIndex]);
        }
        _combatEnding = false;
        _turnSteps = null;
    }

    internal static bool IsCombatStep(Step step) => step is Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers or Step.CombatDamage or Step.EndCombat;

    /// <summary>
    /// "After this phase, there is an additional combat phase", "after this main phase, there is an additional combat phase
    /// followed by an additional main phase": the steps are inserted after the phase the effect resolves in (or after the
    /// second main phase when it says so), once or twice.
    /// </summary>
    /// <summary>How many additional steps each source added this turn, by phase name (see <see cref="MostExtraPhases"/>).</summary>
    readonly Dictionary<(ObjectId? Source, string Phase), int> _extraPhasesThisTurn = [];

    /// <summary>The most additional phases of a kind one source may add in a turn: no card needs as many, and a limit an ability's text sets but nothing enforces can't run away.</summary>
    const int MostExtraPhases = 12;

    /// <summary>How many times <paramref name="step"/> has begun this turn (two for the beginning of combat in an additional combat phase).</summary>
    public int StepsBegunThisTurn(Step step) => _stepsBegun.Count(x => x == step);

    public void AddPhase(AdditionalPhase extra, ObjectId? source = null)
    {
        if (_turnSteps is null || _stepIndex >= _turnSteps.Count)
            return;
        var added = _extraPhasesThisTurn.GetValueOrDefault((source, extra.Phase));
        if (added >= MostExtraPhases)
        {
            Emit(new Note($"{source} already added {added} of {StepNames.InWords(extra.Phase)} this turn"));
            return;
        }
        _extraPhasesThisTurn[(source, extra.Phase)] = added + 1;
        List<Step> steps = extra.Phase switch
        {
            "CombatPhase" or "Combat" => [Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat],
            "Upkeep" or "UpkeepStep" => [Step.Upkeep],
            // "There is an additional beginning phase after this phase": untap, upkeep and draw.
            "BeginningPhase" => [Step.Untap, Step.Upkeep, Step.Draw],
            "MainPhase" or "Main" => [Step.Main2],
            "EndStep" or "End" => [Step.End],
            _ => null,
        };
        if (steps is null)
            return;
        if (extra.FollowedByMainPhase)
            steps.Add(Step.Main2);
        var at = _stepIndex;
        if (extra.Anchor == "AfterSecondMainPhase")
            at = Math.Max(at, _turnSteps.FindIndex(_stepIndex, x => x == Step.Main2));
        else if (IsCombatStep(_turnSteps[_stepIndex]))
            at = Math.Max(at, _turnSteps.FindIndex(_stepIndex, x => x == Step.EndCombat));
        var times = extra.Count == "Two" ? 2 : 1;
        for (var i = 0; i < times; i++)
            _turnSteps.InsertRange(at + 1, steps);
        // The turn's steps aren't state: the log says what was added, for whoever reads it.
        Emit(new Note($"{(source is { } by && State.Object(by) is { } adder ? adder.Card.Name : "an effect")} adds {(times == 2 ? "two " : "")}{StepNames.InWords(extra.Phase)} to this turn"));
        // "At the beginning of that combat": which of the turn's combats this one will be.
        if (steps[0] == Step.BeginCombat)
            AddedCombat = (State.Turn, source, _turnSteps.Take(at + 1).Count(x => x == Step.BeginCombat) + 1);
    }

    /// <summary>The combat an effect last added this turn, as the turn's nth ("there's an additional combat phase after the second main phase. at the beginning of that combat, …").</summary>
    public (int Turn, ObjectId? Source, int Combat)? AddedCombat { get; private set; }

    /// <summary>How many combats have begun this turn.</summary>
    public static int CombatsBegun(GameState state) => state.ThisTurnEventList.Count(x => x is StepBegan { Step: Step.BeginCombat });

    /// <summary>The step "skip your next … step" names, for the steps the engine can skip (a whole combat is its beginning step).</summary>
    /// <summary>Whether <paramref name="replacement"/> is an optional step-skip or turn-skip replacement ("if you would begin your draw step / your turn, you may skip that step/turn instead. if you do, …").</summary>
    public static bool IsStepSkipReplacement(Replacement replacement) =>
        replacement is { Would: PhaseEvent { At.Phase: var phase }, Instead: Instead { Effect: Optional { Effect: Sequence { Steps: [MTGRulesIR.Model.Skip, ..] } } } }
        && (phase == "Turn" || SkippableStep(phase) is not null);

    /// <summary>Whether a permanent's optional turn-skip replacement ("if you would begin your turn while this artifact is tapped, you may skip that turn instead. if you do, untap this artifact") skips this turn.</summary>
    bool TurnSkipped(PlayerId player)
    {
        foreach (var source in State.Battlefield.ToList())
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<ReplacementAbility>())
                if (ability.Effect is Replacement { Would: PhaseEvent { At: { Phase: "Turn" } at }, Duration: var dur, Instead: Instead { Effect: Optional { Effect: Sequence { Steps: { Count: >= 1 } steps } } } }
                    && steps[0] is MTGRulesIR.Model.Skip)
                {
                    var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                    if (dur is While { Condition: { } cond } && Conditions.Evaluate(cond, ctx) != true)
                        continue;
                    var players = at.Whose is { } whose && whose is not PlayerSelector { Kind: PlayerKind.ThatPlayer } ? Resolver.Players(whose, ctx) : [source.Controller];
                    if (players.Contains(player) && Decide(new YesNo(player, "Skip this turn?")).Yes)
                    {
                        foreach (var stepEffect in steps.Skip(1))
                            ctx = Interpreter.Execute(stepEffect, ctx);
                        return true;
                    }
                }
        return false;
    }

    /// <summary>Whether a permanent's standing skip ("skip your draw step", "players skip their upkeep steps") covers this step of this player's.</summary>
    bool StaticallySkipped(PlayerId active, Step step)
    {
        foreach (var (effect, source) in Characteristics.ActiveStatics(State).ToList())
        {
            if (effect is not MTGRulesIR.Model.Skip skip || SkippableStep(skip.Phase?.Phase) != step)
                continue;
            var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
            var players = skip.Player is not null ? Resolver.Players(skip.Player, ctx)
                : skip.Phase.Whose is { } whose and not PlayerSelector { Kind: PlayerKind.ThatPlayer } ? Resolver.Players(whose, ctx)
                : [source.Controller];
            if (players.Contains(active))
                return true;
        }
        // "If you would begin your draw step, you may skip that step instead. If you do, you gain 2 life." (Fasting).
        foreach (var source in State.Battlefield.ToList())
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<ReplacementAbility>())
                if (ability.Effect is Replacement { Would: PhaseEvent { At: var at }, Instead: Instead { Effect: Optional { Effect: Sequence { Steps: { Count: >= 1 } steps } } } }
                    && steps[0] is MTGRulesIR.Model.Skip && SkippableStep(at?.Phase) == step)
                {
                    var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                    var players = at.Whose is { } whose && whose is not PlayerSelector { Kind: PlayerKind.ThatPlayer } ? Resolver.Players(whose, ctx) : [source.Controller];
                    if (players.Contains(active) && Decide(new YesNo(active, $"Skip {step.InWords()}?")).Yes)
                    {
                        foreach (var stepEffect in steps.Skip(1))
                            ctx = Interpreter.Execute(stepEffect, ctx);
                        return true;
                    }
                }
        return false;
    }

    /// <summary>"Planeswalkers you control aren't put into their owners' graveyards for having 0 loyalty": a static over this one.</summary>
    bool ExemptFromZeroLoyalty(GameObject obj) => ExemptFromZeroLoyalty(State, obj);

    /// <summary>"Planeswalkers you control aren't put into their owners' graveyards for having 0 loyalty."</summary>
    public static bool ExemptFromZeroLoyalty(GameState State, GameObject obj) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is StateRuleExemption { Rule: "ZeroLoyalty", Objects: ObjectSelector exempt }
            && Filters.Matches(State, exempt.Filter, obj, x.Source.Controller, x.Source.Id));

    public static Step? SkippableStep(string phase) =>
        phase switch
        {
            "UntapStep" or "Untap" => Step.Untap,
            "UpkeepStep" or "Upkeep" => Step.Upkeep,
            "DrawStep" or "Draw" => Step.Draw,
            "CombatPhase" or "Combat" => Step.BeginCombat,
            _ => null,
        };

    void BeginStep(Step step)
    {
        // The end of combat step is over: creatures leave combat now (511.3), not as it began.
        if (State.Step == Step.EndCombat && step != Step.EndCombat)
            Emit(new CombatEnded());
        var active = State.ActivePlayer;

        // "Skips all combat phases of their next turn": that player's first turn after it was said.
        if (CombatsSkippedAfter.TryGetValue(active, out var saidIn) && State.Turn > saidIn)
        {
            CombatsSkippedAfter.Remove(active);
            _combatsSkippedIn[active] = State.Turn;
        }
        // "You skip your next untap step", or a permanent's "skip your draw step"; skipping combat skips all its steps.
        var skippedNow = State.PlayRestrictionList.FirstOrDefault(x => x.Player == active && x.Verb == SkipsThisTurn + step);
        if (State.SkipList.Contains((active, step)) || StaticallySkipped(active, step) || skippedNow is not null
            || step == Step.BeginCombat && _combatsSkippedIn.GetValueOrDefault(active, -1) == State.Turn)
        {
            Emit(new StepSkipped(active, step));
            if (skippedNow is not null)
                Emit(new PlayRestrictionEnded(skippedNow));
            if (step == Step.BeginCombat)
                _skippingCombat = true;
            // Summoning sickness is control since the turn began (302.6), not the untap step: under Stasis, creatures still
            // become able to attack.
            if (step == Step.Untap)
                Emit(new SummoningSicknessCleared(active));
            return;
        }
        if (_skippingCombat && step is Step.DeclareAttackers or Step.DeclareBlockers or Step.CombatDamage or Step.EndCombat)
            return;
        _skippingCombat = false;

        if (step == Step.BeginCombat)
            _attackersThisCombat = false;
        if (step is Step.DeclareBlockers or Step.CombatDamage && !_attackersThisCombat)
            return;

        Emit(new StepBegan(step, active));

        switch (step)
        {
            case Step.Untap:
                // 502.1, 730.2: day/night checks and resulting transforms happen as the untap step begins.
                if (_spellsLastTurn >= 0)
                {
                    DayNightAtTurnStart(_spellsLastTurn);
                    _spellsLastTurn = -1;
                }
                PhaseAtUntap(active);
                Emit(new SummoningSicknessCleared(active));
                var untappedBefore = State.Battlefield.Count(x => x.Controller == active && x.Tapped);
                var held = HeldByUntapLimits(active);
                // 502.3: what will untap is settled first, and then it all untaps at once (what Kill Switch holds down stays so as it untaps itself).
                foreach (var obj in State.Battlefield.Where(x => x.Controller == active && x.Tapped).ToList()
                    .Where(obj => !held.Contains(obj.Id) && !DoesntUntap(obj) && !(MayStayTapped(obj) && !Decide(new YesNo(active, $"Untap {obj.Card.Name}?")).Yes)
                        && UntapsInUntapStep(obj)).ToList())
                    Untap(obj.Id);
                // "Won't untap during your next untap step" (exert): that step has come, so it ends (an expiry for the turn didn't
                // end it, and Combat Celebrant never untapped again). Not one that lasts while something holds.
                foreach (var stale in State.Temporary.Where(x => x.DoesntUntap && x.While is null && x.Until is null && x.WhileSourceZoneChanges < 0 && (x.UntapStepOf ?? State.Object(x.Target)?.Controller) == active).ToList())
                {
                    Emit(new TemporaryEffectEnded(stale));
                    // "Its controller's next two untap steps": one of them has gone by.
                    if (stale.UntapSteps is > 1 and var steps)
                        Emit(new TemporaryEffectAdded(stale with { UntapSteps = steps - 1 }));
                }
                foreach (var over in State.PlayRestrictionList.Where(x => x.Player == active && x.Verb == HeldInUntapStep).ToList())
                    Emit(new PlayRestrictionEnded(over));
                // "Untap all creatures you control during each other player's untap step."
                foreach (var (effect, source) in Characteristics.ActiveStatics(State).Where(x => x.Effect is Untap { During: DuringPhase { Phase.Phase: "UntapStep" or "Untap" } }).ToList())
                {
                    var untap = (Untap)effect;
                    var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
                    var whose = ((DuringPhase)untap.During).Phase.Whose;
                    if (whose is not null && !Resolver.Players(whose, ctx).Contains(active))
                        continue;
                    foreach (var id in Resolver.Objects(untap.Objects, ctx))
                        Untap(id);
                }
                if (untappedBefore - State.Battlefield.Count(x => x.Controller == active && x.Tapped) is var untapped and > 0)
                    Emit(new UntapStepUntapped(active, untapped));
                // Undiscovered Paradise returns as permanents untap, with no stack item or window to respond.
                foreach (var returning in State.DelayedTriggers.Where(d => d.Controller == active && Triggers.ReturnsDuringUntap(d)).ToList())
                {
                    Emit(new DelayedTriggerRemoved(returning.Id));
                    if (returning.Source is { } source && State.Object(source) is { Zone: Zone.Battlefield } land)
                        MoveToZone(source, Zone.Hand, land.Owner);
                }
                return;

            case Step.Draw:
                if (State.Turn > 1)
                {
                    // The first card a player draws in their draw step ("except the first one you draw in each of your draw steps").
                    _drawStepDraw = true;
                    try { Draw(active, 1); }
                    finally { _drawStepDraw = false; }
                }
                Priority();
                return;

            case Step.DeclareAttackers:
                DeclareAttackers();
                if (_attackersThisCombat)
                    Priority();
                // With none declared, an "at the beginning of the declare attackers step" trigger still goes on the stack;
                // what it puts onto the battlefield attacking keeps the rest of combat (rule 508.8).
                else if (PutTriggersOnStack() && State.Stack.Count > 0)
                {
                    Priority();
                    _attackersThisCombat = State.Battlefield.Any(x => x.Attacking);
                }
                return;

            case Step.DeclareBlockers:
                DeclareBlockers();
                Priority();
                return;

            case Step.CombatDamage:
                if (_regularDamageNext)
                {
                    _regularDamageNext = false;
                    CombatDamage(regular: true);
                }
                else if (CombatDamage(separate: _turnSteps is not null))
                {
                    // The second combat damage step, for the regular damage.
                    _regularDamageNext = true;
                    _turnSteps.Insert(_stepIndex + 1, Step.CombatDamage);
                }
                Priority();
                return;

            // Creatures stay attacking and blocking through the end of combat step, so "activate only during the end of combat
            // step" can still target an attacking creature (Desert); they leave combat as the step ends (511.3, BeginStep).
            case Step.EndCombat:
                Priority();
                return;

            case Step.Cleanup:
                Cleanup();
                return;

            // The player who has the initiative ventures into Undercity at the beginning of their upkeep (725.2): a triggered
            // ability, on the stack with the step's others, which players may respond to.
            case Step.Upkeep:
                if (State.Initiative == active)
                    Emit(new Triggered(new StackItem(State.NextStackId, active, null, StackKind.Triggered,
                        [new KeywordAction([new KeywordInstance("VentureIntoUndercity")])], ImmutableList<TargetRef>.Empty, Description: "The initiative (venture into Undercity)")));
                Priority();
                return;

            // The monarch draws a card at the beginning of their end step (724.2), before the step's other triggers.
            case Step.End:
                if (State.Monarch == active)
                    Draw(active, 1);
                Priority();
                return;

            case Step.Main1:
                foreach (var saga in State.Battlefield.Where(x => x.Controller == active && CopiableCard(x).IsSaga).ToList())
                    Emit(new CountersChanged(saga.Id, "lore", 1));
                Rads(active);
                Priority();
                return;

            default:
                Priority();
                return;
        }
    }

    /// <summary>
    /// Rad counters: "at the beginning of your precombat main phase, if you have one or more rad counters, mill that many
    /// cards. For each nonland card milled this way, you lose 1 life and a rad counter."
    /// </summary>
    void Rads(PlayerId active)
    {
        var rads = State.Player(active).CountersOf("rad");
        // (Once a turn, in the first main phase: not again in an additional one.)
        if (rads <= 0 || _turnSteps is not null && _stepIndex > 0 && _turnSteps.Take(_stepIndex).Contains(Step.Main1))
            return;
        var nonland = 0;
        foreach (var id in State.Player(active).Library.Take(MillInstead(active, rads)).ToList())
        {
            Emit(new Milled(active, id));
            if (!State.Object(id).Card.IsLand)
                nonland++;
            MoveToZone(id, Zone.Graveyard);
        }
        if (nonland == 0)
            return;
        // "You gain life rather than lose life from radiation."
        if (Barred(active, LosingLifeToRadiation))
            ChangeLife(active, nonland, "gain");
        else
            ChangeLife(active, -nonland, "lose");
        Emit(new PlayerCountersChanged(active, "rad", -nonland));
    }

    /// <summary>How many lands <paramref name="player"/> may play this turn: one, plus "you may play an additional land on each of your turns" and "… this turn".</summary>
    internal int LandPlays(PlayerId player)
    {
        var plays = 1 + State.Player(player).ExtraLandsThisTurn;
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is ExtraLandPlays { EachTurn: true } extra && Resolver.Players(State, extra.Player ?? new PlayerSelector(PlayerKind.You), source.Controller, source.Id).Contains(player))
                plays += extra.Count is Special { Kind: "AnyNumber" } ? 1000 : (extra.Count as Fixed)?.Value ?? 1;
        return plays;
    }

    /// <summary>"You may choose not to untap this artifact during your untap step."</summary>
    bool MayStayTapped(GameObject obj) =>
        Characteristics.AbilitiesOf(State, obj).Any(x => x is StaticAbility { Effect: MayNotUntap { Objects: Self or null } });

    /// <summary>
    /// "Players can't untap more than one artifact during their untap steps": of the tapped permanents of the kind that
    /// would untap, the player chooses the ones that do; the others are held.
    /// </summary>
    HashSet<ObjectId> HeldByUntapLimits(PlayerId active)
    {
        HashSet<ObjectId> held = [];
        foreach (var (effect, source) in Characteristics.ActiveStatics(State).Where(x => x.Effect is UntapLimit).ToList())
        {
            var limit = (UntapLimit)effect;
            // "You can't untap more than one land during your untap step": only the players it names.
            if (limit.Players is { } limitedPlayers && !Resolver.Players(State, limitedPlayers, source.Controller, source.Id).Contains(active))
                continue;
            // "Each player chooses artifact, creature, or land during their untap step. That player can untap only permanents of the chosen type this step" (Storage Matrix).
            if (limit.Max is Special { Kind: "ChosenTypeArtifactCreatureOrLand" })
            {
                ImmutableList<string> types = ["Artifact", "Creature", "Land"];
                var pick = types[Math.Clamp(Decide(new ChooseOne(active, "Choose artifact, creature, or land to untap", types)).Index, 0, types.Count - 1)];
                foreach (var obj in State.Battlefield.Where(x => x.Controller == active && x.Tapped && !held.Contains(x.Id)))
                    if (!Characteristics.Of(State, obj).Types.Contains(pick))
                        held.Add(obj.Id);
                continue;
            }
            var most = Quantities.Evaluate(limit.Max, EffectContext.Snapshot(State, source.Controller, source.Id)) ?? 1;
            var limited = State.Battlefield.Where(x => x.Controller == active && x.Tapped && !held.Contains(x.Id) && !DoesntUntap(x) && Filters.Matches(State, limit.Kind, x, source.Controller, source.Id))
                .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            if (limited.Count <= most)
                continue;
            var untapped = Decide(new ChooseTargets(active, "Choose what to untap", limited, most, most)).Targets?.Where(limited.Contains).Distinct().Take(most).ToImmutableList() ?? [];
            if (untapped.Count < most)
                untapped = untapped.AddRange(limited.Except(untapped).Take(most - untapped.Count));
            held.UnionWith(limited.Except(untapped).Select(x => x.Object.Value));
        }
        return held;
    }

    /// <summary>A rule about a player until their next untap step is over: what it names doesn't untap in it.</summary>
    internal const string HeldInUntapStep = "HeldInUntapStep";

    internal const string AsThoughUnblocked = "AssignsDamageAsThoughUnblocked";

    /// <summary>The same without a "may": it assigns its combat damage so, and no one is asked.</summary>
    internal const string AlwaysAsThoughUnblocked = "AlwaysAssignsDamageAsThoughUnblocked";

    /// <summary>A rule about a player for the turn: they skip the next step of the name after this.</summary>
    internal const string SkipsThisTurn = "SkipsThisTurn:";

    /// <summary>What a permanent that "can't become untapped" can't do, as a restriction on it.</summary>
    internal const string BecomeUntapped = "BecomeUntapped";

    /// <summary>Whether a permanent stays tapped in the untap step or, with <paramref name="never"/>, whatever would untap it.</summary>
    bool DoesntUntap(GameObject obj, bool never = false) => StaysTapped(State, obj, never);

    /// <summary>As <see cref="DoesntUntap"/>, for a position alone: an agent judging what a tapped creature is still worth.</summary>
    public static bool StaysTapped(GameState State, GameObject obj, bool never = false) =>
        State.Temporary.Any(x => x.Target == obj.Id && x.DoesntUntap && (x.UntapStepOf is null || x.UntapStepOf == obj.Controller) && (!never || x.Restrictions?.Contains(BecomeUntapped) == true) && x.ActiveIn(State))
        || !never && State.PlayRestrictionList.Any(x => x.Verb == HeldInUntapStep && x.Player == obj.Controller && Filters.Matches(State, ((ObjectSelector)x.What).Filter, obj, x.Controller, x.Source))
        || Characteristics.StaticEffects(State).Any(x => x.Effect is DoesntUntap held && (!never || held.Never == true) && (x.Objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Filter.Qualifiers: { } qualifiers } every
            && qualifiers.Any(q => q.Vocabulary == "AbilityPresence")
            // "Each land with an activated ability that isn't a mana ability doesn't untap": what the permanent is now, every
            // continuous effect applied (a land that lost the ability to "all lands lose all abilities except mana abilities" untaps).
            ? Filters.Matches(State, every.Filter, obj, x.Source.Controller, x.Source.Id, every.Other ? x.Source.Id : null)
            : Characteristics.Covers(State, x.Objects, x.Source, obj)));

    /// <summary>The lasting rule (held with the per-player rules) that changes a player's maximum hand size by the number after it.</summary>
    public const string HandSizeChange = "MaximumHandSizeChange:";

    /// <summary>A player's maximum hand size: seven, as static abilities set it, raise or lower it, or remove it.</summary>
    int MaxHandSizeFor(PlayerId player)
    {
        // "You have no maximum hand size for the rest of the game."
        if (State.LifeGainBanList.Any(x => x.Action == "NoMaximumHandSize" && x.Players.Contains(player)))
            return int.MaxValue;
        var size = MaxHandSize;
        // "Your maximum hand size is reduced by three for the rest of the game."
        foreach (var lasting in State.LifeGainBanList)
            if (lasting.Players.Contains(player) && lasting.Action?.StartsWith(HandSizeChange) == true && int.TryParse(lasting.Action[HandSizeChange.Length..], out var by))
                size += by;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
        {
            if (effect is not (NoMaximumHandSize or MaximumHandSize))
                continue;
            var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
            switch (effect)
            {
                case NoMaximumHandSize { Duration: null } none when Resolver.Players(none.Player, ctx).Contains(player):
                    return int.MaxValue;
                case MaximumHandSize { Size: { } set } fixedSize when Resolver.Players(fixedSize.Player, ctx).Contains(player):
                    size = Quantities.Evaluate(set, ctx) ?? size;
                    break;
                case MaximumHandSize { Change: { } change } changed when Resolver.Players(changed.Player, ctx).Contains(player):
                    size += Quantities.Evaluate(change, ctx) ?? 0;
                    break;
            }
        }
        return Math.Max(0, size);
    }

    /// <summary>The card being discarded to pay for its own cycling ("and it wasn't cycled", <see cref="WasCycled"/>).</summary>
    ObjectId? _beingCycled;

    /// <summary>Whether an aura says the protection it grants doesn't remove it (the Ward cycle).</summary>
    /// <remarks>Or whether another on the same permanent, of the same player's, says so of all of that player's (Benevolent Blessing), or of every aura (Spectra Ward).</remarks>
    bool ProtectionExempt(GameObject aura) =>
        aura.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ProtectionDoesntRemoveThis>().Any()
        || aura.AttachedTo is { } worn && State.Battlefield.Any(x => x.AttachedTo == worn && x.Controller == aura.Controller
            && x.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ProtectionDoesntRemoveThis>().Any(y => y.Yours))
        || aura.Card.IsAura && aura.AttachedTo is { } warded && State.Battlefield.Any(x => x.AttachedTo == warded
            && x.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ProtectionDoesntRemoveThis>().Any(y => y.Auras));

    /// <summary>The turn after whose cleanup an "until end of turn" emblem ceases to exist (Interpreter, CreateEmblem).</summary>
    public const string EmblemExpiresAfterTurn = "EmblemExpiresAfterTurn";

    void Cleanup()
    {
        var active = State.ActivePlayer;
        var hand = State.Player(active).Hand;
        var limit = MaxHandSizeFor(active);
        if (hand.Count > limit)
        {
            var excess = hand.Count - limit;
            var chosen = Decide(new ChooseTargets(active, "Discard down to hand size", hand.Select(TargetRef.Of).ToImmutableList(), excess, excess)).Targets?.Where(x => x.IsObject).Select(x => x.Object.Value).Distinct().Take(excess).ToList();
            if (chosen is null || chosen.Count < excess)
                chosen = hand.Take(excess).ToList();
            foreach (var id in chosen)
                Discard(active, id);
        }

        var keptDamage = State.Battlefield.Where(o => Characteristics.Of(State, o).Cant("HaveDamageRemovedDuringCleanup")).Select(o => o.Id).ToImmutableHashSet();
        Emit(new DamageRemoved(keptDamage.Count > 0 ? keptDamage : null));
        Emit(new TemporaryEffectsExpired(State.Turn));
        foreach (var emblem in State.All.Where(x => x.Zone == Zone.Command && int.TryParse(x.Chosen(EmblemExpiresAfterTurn), out var turn) && turn <= State.Turn).ToList())
            Emit(new ObjectCeased(emblem.Id));
        EmptyPools();
        CheckStateAndTriggers();
        if (!State.StackIsEmpty)
            Priority();
    }

    void EmptyPools()
    {
        foreach (var player in State.Players.Where(x => !x.Pool.IsEmpty || x.RestrictedList.Count > 0))
        {
            var had = player.Pool.Total + player.RestrictedList.Count;
            // "Until end of turn, you don't lose this mana as steps and phases end": that isn't lost, nor does it become colorless; what else there is may be.
            var lasting = LastingMana(player);
            var rest = player.Pool.Without(lasting.Pool);
            // "You don't lose unspent red mana as steps and phases end", "… that mana becomes colorless instead".
            var unspent = UnspentKept(player with { Pool = rest, Restricted = player.RestrictedList.RemoveAll(lasting.Restricted.Contains) });
            var kept = (Pool: lasting.Pool.With(unspent?.Pool), Restricted: lasting.Restricted.AddRange(unspent?.Restricted ?? []));
            if (kept.Pool.IsEmpty && kept.Restricted.Count == 0)
                Emit(new PoolEmptied(player.Id));
            else if (kept.Pool.Total != player.Pool.Total || kept.Restricted.Count != player.RestrictedList.Count
                     || Colors.All.Any(c => kept.Pool.Of(c) != player.Pool.Of(c)) || !kept.Restricted.SequenceEqual(player.RestrictedList))
                Emit(new PoolEmptied(player.Id, kept.Pool, kept.Restricted));
            // "A player losing unspent mana causes that player to lose that much life."
            if (had - State.Player(player.Id).Pool.Total - State.Player(player.Id).RestrictedList.Count is > 0 and var burned && Barred(player.Id, LosingUnspentMana))
                ChangeLife(player.Id, -burned, "lose");
        }
    }

    // ---- Priority and the stack -------------------------------------------------------------------------------

    /// <summary>
    /// Priority until every player passes in succession on an empty stack. A copy of the game made while a player is
    /// choosing an action (<see cref="Copy"/>) resumes here with <paramref name="resume"/>, asking that player again, and
    /// then goes on with the rest of the step: nothing in a step may follow its priority, as the copy wouldn't do it.
    /// </summary>
    void Priority(PriorityPoint resume = null)
    {
        var player = resume?.Player ?? State.ActivePlayer;
        var passes = resume?.Passes ?? 0;
        var stalls = resume?.Stalls ?? 0;
        var inGame = resume?.InGame ?? State.PlayersInGame.Count();

        while (!State.Over)
        {
            ImmutableList<LegalAction> actions;
            if (resume is not null)
            {
                actions = resume.Actions;
                resume = null;
            }
            else
            {
                CheckStateAndTriggers();
                if (State.Over || _combatEnding || _turnEnding && State.Step != Step.Cleanup)
                    return;

                if (State.Player(player).Lost)
                {
                    player = State.NextInTurnOrder(player);
                    continue;
                }

                Emit(new PriorityGiven(player));
                actions = LegalActions(player);
            }
            _priorityPoint = new PriorityPoint(player, passes, stalls, inGame, actions);
            KeepPoint();
            var response = Decide(new ChooseAction(player, actions));
            _priorityPoint = null;
            var action = actions[Math.Clamp(response.Index, 0, actions.Count - 1)];

            if (action is PassPriority)
            {
                _undoableTaps.Clear();
                Emit(new Passed(player));
                passes++;
                if (passes >= inGame)
                {
                    if (State.StackIsEmpty)
                    {
                        EmptyPools();
                        return;
                    }
                    ResolveTop();
                    passes = 0;
                    player = State.ActivePlayer;
                    continue;
                }
                player = State.NextInTurnOrder(player);
                continue;
            }

            passes = 0;
            var before = State;
            _castFellThrough = false;
            _targetingCancelled = false;
            _takingAction = true;
            var logFrom = _log.Count;
            try { Perform(action, player, response); }
            finally { _takingAction = false; }
            NoteUndoable(action, player, logFrom);
            // A cast or activation the player backed out of is no action at all: they keep priority, and it isn't a stall.
            if (_targetingCancelled)
            {
                _targetingCancelled = false;
                continue;
            }
            // An action that changed nothing (a cast that couldn't be paid after all) three times running is taken as a pass.
            // Events that change nothing leave the very same state, so the reference says whether anything happened; a cast
            // of a back face that fell through turned the card and back, a new state with nothing changed, and says so itself.
            stalls = ReferenceEquals(State, before) || _castFellThrough ? stalls + 1 : 0;
            if (stalls >= 3)
            {
                stalls = 0;
                Emit(new Passed(player));
                passes++;
                player = State.NextInTurnOrder(player);
            }
        }
    }

    /// <summary>The restrictions on what <paramref name="player"/> may cast or play now: those set up for a while, and static ones on permanents.</summary>
    /// <summary>What a permanent records of a player ignoring its effect this turn (the turn it's for).</summary>
    internal static string IgnoredBy(PlayerId player) => $"IgnoredBy{player.Value}";

    IEnumerable<PlayRestriction> RestrictionsOn(PlayerId player)
    {
        foreach (var restriction in State.PlayRestrictionList.Where(x => x.Player == player && (x.InTheirTurnAfter is not { } made || State.Turn > made && State.ActivePlayer == player)))
            yield return restriction;
        foreach (var (source, ability) in Characteristics.Restricting(State))
        {
            if (ability.Effect is CastAsThoughFlash { Extra: null } asFlash && source.Controller == player)
            {
                if (ability.While is { } flashCond && Conditions.Evaluate(flashCond, new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) != true)
                    continue;
                yield return new PlayRestriction(player, "Flash", asFlash.Spells, source.Id, source.Controller, null);
                continue;
            }
            // "Any player may cast sliver spells as though they had flash."
            if (ability.Effect is Optional { Effect: CastAsThoughFlash { Extra: null } anyFlash, Chooser: PlayerSelector { Kind: PlayerKind.AnyPlayer } })
            {
                yield return new PlayRestriction(player, "Flash", anyFlash.Spells, source.Id, source.Controller, null);
                continue;
            }
            if (ability.Effect is CantPlay cantPlay)
            {
                // "You can't cast Rakdos unless …" is a rule of the card as it's cast (Forbidden reads it there), and says nothing of other spells once it's on the battlefield.
                if (cantPlay is { Verb: "Cast", What: Self })
                    continue;
                // "That player may sacrifice a permanent … to ignore this effect until end of turn" (IgnoreThisEffect).
                if (source.Chosen(IgnoredBy(player)) == State.Turn.ToString())
                    continue;
                var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (ability.While is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                if (Resolver.Players(cantPlay.Player, ctx).Contains(player))
                    yield return new PlayRestriction(player, cantPlay.Verb, cantPlay.What, source.Id, source.Controller, null,
                        cantPlay.OrActivate is not null and not AbilitiesOf { Sources: not null } and not AbilitiesOf { NonMana: true },
                        cantPlay.MoreThan, cantPlay.OrActivate, (cantPlay.Player as PlayerSelector)?.Binding);
            }
        }
    }

    /// <summary>Whether <paramref name="player"/> may cast <paramref name="card"/> as though it had flash ("you may cast creature spells as though they had flash").</summary>
    bool AsThoughFlash(PlayerId player, GameObject card) =>
        RestrictionsOn(player).Any(x => x.Verb == "Flash" && !NextSpellsSpent(x, player) && GivenFlash(x.What, x, player, card))
        // "This spell has flash as long as you control a desert" (Colossal Rattlewurm).
        || card.Card.Abilities.Any(a => FlashWhile(a) is { } having
            && Conditions.Evaluate(having, new EffectContext(this, player, card.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) == true)
        // "As long as you control a green or blue permanent, you may cast this spell as though it had flash": the card's own rule, under its condition.
        || card.Card.Abilities.Any(a => a is StaticAbility { Effect: CastAsThoughFlash { Spells: null or Self, Extra: null }, While: { } condition }
            && (condition is WouldTarget would ? TargetsAvailable(SpellSlots(Aimed(card.Card, would)), player, card.Id)
                : Conditions.Evaluate(condition, new EffectContext(this, player, card.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) == true
                // "If it's cast using teamwork": where it could be (PlanTeamwork then sees that it is).
                || condition is WasCastWith { How: "Teamwork" } && TeamworkOpen(card.Card, player)));

    /// <summary>Whether <paramref name="card"/> is among the spells said to have flash: "colorless spells and artifact spells" (Liberator) are either.</summary>
    bool GivenFlash(Selector what, PlayRestriction said, PlayerId player, GameObject card) =>
        what switch
        {
            Union { Members: { } members } => members.Any(x => GivenFlash(x, said, player, card)),
            ObjectSelector { Filter: var filter } => Filters.Matches(State, filter with { Zone = null }, card with { Zone = Zone.Stack, Controller = player }, said.Controller, said.Source)
                || (filter.Kinds?.Any(k => k.Value == nameof(ObjectKind.Card)) ?? false) && Filters.Matches(State, filter with { Zone = null }, card, said.Controller, said.Source),
            _ => true,
        };

    /// <summary>The condition under which a card's own words give it flash, on a permanent card or on a sorcery (whose words are read as the spell's).</summary>
    static Condition FlashWhile(Ability ability) =>
        ability switch
        {
            StaticAbility { Effect: Pump { Objects: Self, Remove: false } given, While: { } condition } => (given, condition),
            StaticAbility { Effect: Pump { Objects: Self, Remove: false, Duration: While { Condition: { } condition } } given } => (given, condition),
            SpellAbility { Effect: Pump { Objects: Self, Remove: false, Duration: While { Condition: { } condition } } given } => (given, condition),
            _ => default((Pump Given, Condition Condition)?),
        } is var (pump, when) && pump.Keywords?.Any(x => x.Keyword == "Flash") == true ? when : null;

    /// <summary>The mark on a spell that is exiled as it resolves, with the permanent whose id is its value.</summary>
    public const string ExiledAsItResolves = "ExiledAsItResolves";

    /// <summary>Set while a spell is cast because its caster chose to with priority, not as an effect has it cast.</summary>
    bool _offered;

    /// <summary>The card with its targets narrowed to what <paramref name="would"/> says they must be.</summary>
    static CardDefinition Aimed(CardDefinition card, WouldTarget would) =>
        would.What is not ObjectSelector { Filter: { } must } ? card : card with
        {
            Abilities = card.Abilities.Select(a => a is not SpellAbility ? a : (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(a,
                node => node is ObjectSelector { Quantifier: Quantifier.Target } target ? target with { Filter = (target.Filter ?? new ObjectFilter()) with { Controller = must.Controller } } : node)).ToImmutableList(),
        };

    /// <summary><paramref name="card"/> as it must be cast now when only "as though it had flash if it targets …" lets it be; null otherwise.</summary>
    CardDefinition AimedForFlash(GameObject card, PlayerId player)
    {
        if (card.Card.IsInstant || card.Card.Keywords.Contains("Flash") || player == State.ActivePlayer && State.IsMainPhase && State.StackIsEmpty
            || card.Card.Abilities.OfType<StaticAbility>().Where(x => x.Effect is CastAsThoughFlash).Select(x => x.While).OfType<WouldTarget>().FirstOrDefault() is not { } would)
            return null;
        var without = card with { Card = card.Card with { Abilities = card.Card.Abilities.RemoveAll(a => a is StaticAbility { Effect: CastAsThoughFlash }) } };
        return AsThoughFlash(player, without) ? null : Aimed(card.Card, would);
    }

    /// <summary>
    /// "The next sorcery spell you cast this turn can be cast as though it had flash" (Quicken, Savage Summoning): a permission
    /// for a counted number of spells is used up once that many spells it fits have been cast since it was given, whether or
    /// not they needed it.
    /// </summary>
    bool NextSpellsSpent(PlayRestriction restriction, PlayerId player)
    {
        if (restriction.What is not ObjectSelector { Count: Fixed { Value: var next }, Filter: var filter })
            return false;
        var events = State.ThisTurnEventList;
        var given = events.FindLastIndex(x => x is PlayRestricted { Restriction: var made } && (ReferenceEquals(made, restriction) || made == restriction));
        if (given < 0)
            return false;
        var cast = events.Skip(given + 1).OfType<SpellCast>().Count(x => x.Item.Controller == player && State.AsCast(x) is { } spell
            && Filters.Matches(State, filter with { Zone = null }, spell with { Zone = Zone.Stack, Controller = player }, restriction.Controller, restriction.Source));
        return cast >= next;
    }

    /// <summary>Whether a restriction forbids <paramref name="player"/> casting (or playing, for a land) <paramref name="card"/> now.</summary>
    bool Forbidden(PlayerId player, GameObject card, int x = 0)
    {
        // "You may cast a legendary sorcery only if you control a legendary creature or planeswalker", and a legendary instant
        // likewise (205.4d, Isildur's Fateful Strike).
        if ((card.Card.IsSorcery || card.Card.IsInstant) && card.Card.Supertypes?.Contains("Legendary") == true
            && !State.Battlefield.Any(x => x.Controller == player && !x.PhasedOut && Characteristics.Of(State, x) is var traits
                && traits.Supertypes?.Contains("Legendary") == true && (traits.IsCreature || traits.Types.Contains("Planeswalker"))))
            return true;
        if (!card.Card.IsLand && Barred(player, "CastSpellSharingColorWithLastSpellThisTurn")
            && State.ThisTurnEventList.OfType<SpellCast>().LastOrDefault() is { Item.Spell: { } lastSpellId }
            && (State.Object(lastSpellId) ?? State.LastKnownOf(lastSpellId)) is { } lastSpell)
        {
            var lastColors = Characteristics.Of(State, lastSpell).Colors;
            var cardColors = Characteristics.Of(State, card).Colors;
            if (lastColors.Any(cardColors.Contains))
                return true;
        }
        // "You can't cast this spell unless there are seven or more cards in your graveyard": the card's own rule, wherever it's cast from.
        foreach (var own in card.Card.Abilities.Select(x => x is LabeledAbility labeled ? labeled.Ability : x).OfType<StaticAbility>())
            if (own.Effect is CantPlay { Verb: "Cast", What: Self }
                && (own.While is null || Conditions.Evaluate(own.While, new EffectContext(this, player, card.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) == true))
                return true;
        foreach (var restriction in RestrictionsOn(player))
        {
            if (restriction.Verb is not ("Cast" or "Play") || restriction.Verb == "Cast" && card.Card.IsLand)
                continue;
            // "That player plays with that card revealed in their hand and can't play it" (Firestorm Phoenix): that card alone.
            if (restriction.What is Self && restriction.Source != card.Id)
                continue;
            // Lavinia's "lands that player controls" refers to the particular opponent trying to cast the spell.
            var bindings = restriction.PlayerBinding is { } binding
                ? new Dictionary<string, ImmutableList<TargetRef>> { [binding] = [TargetRef.Of(player)] }
                : null;
            var readFor = new EffectContext(this, restriction.Controller, restriction.Source,
                new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Bindings: bindings);
            // ("More than one noncreature spell each turn": of those it names, each as it was on the stack.)
            if (restriction.MoreThan is { } most
                && State.ThisTurnEventList.OfType<SpellCast>().Count(c => c.Item.Controller == player && (restriction.What is not ObjectSelector { Filter: { } counted }
                    || State.AsCast(c) is not { } earlier
                    || Filters.Matches(State, counted with { Zone = null }, earlier with { Zone = Zone.Stack, Controller = player }, restriction.Controller, restriction.Source, ctx: readFor))) < (Quantities.Evaluate(most, readFor) ?? 1))
                continue;
            // "You can't play lands or cast spells from your hand", "they can't play cards from their hand": only cards where it says.
            if (restriction.What is ObjectSelector { Filter.Zone: { Zone: { } fromName } } && Enum.TryParse<Zone>(fromName, out var from) && card.Zone != from)
                continue;
            // ("Spells cast from graveyards", "from anywhere other than your hand": as cast from where it is now.)
            var asCast = card with { Zone = card.Card.IsLand ? Zone.Battlefield : Zone.Stack, Controller = player, CastWith = (card.CastWith ?? []).Add("From" + card.Zone).Add("Cast") };
            // The X it would be cast for counts in its mana value (601.3, 202.3e): Lavinia, Void Winnower, Brisela.
            if (x > 0)
                asCast = asCast with { Choices = (card.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(GameObject.PaidX, x.ToString()) };
            // "Players can't cast spells with the same name as the exiled card", "… as a nontoken permanent": what the
            // name is compared with is read for the restriction's source, so the filter is matched with a context of its own.
            // ("Cards": any card, as the land or spell it's played as.)
            // (Any card and nothing more, Experimental Frenzy's "you can't play lands or cast spells from your hand": forbidden as it
            // is. Matched as an empty filter, a spell on the stack failed it, and Search cast from its hand under a Frenzy.)
            if (restriction.What is not ObjectSelector { Filter: var filter }
                || filter is { Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Controller: null } && filter.Kinds?.All(k => k is { Value: "Card", Vocabulary: "ObjectKind" }) != false
                || Filters.Matches(State, filter with { Zone = null, Kinds = filter.Kinds?.Where(k => k is not { Value: "Card", Vocabulary: "ObjectKind" }).ToList() is { Count: > 0 } kinds ? kinds : null },
                    asCast, restriction.Controller, restriction.Source, ctx: readFor))
                return true;
        }
        return false;
    }

    public ImmutableList<LegalAction> LegalActions(PlayerId player)
    {
        List<LegalAction> actions = [new PassPriority()];
        var state = State;
        var sorcerySpeed = player == state.ActivePlayer && state.IsMainPhase && state.StackIsEmpty;
        var playerState = state.Player(player);

        foreach (var id in playerState.Hand)
        {
            var obj = state.Object(id);
            if (obj is null)
                continue;
            var card = obj.Card;

            if (Forbidden(player, obj))
            {
                // "Can't cast spells with mana value 3 or less": a spell with X in its cost may be cast for an X that makes it more.
                if (card.ManaCost.X > 0 && !card.IsLand && (sorcerySpeed || card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj))
                    && card.Abilities.OfType<ActivationLimits>().Where(x => x.ForCasting).SelectMany(x => x.Timings).All(t => TimingAllows(t, obj, player))
                    && CanAffordToCast(obj, player) && PayableXOrNone(obj, player, MaxXReduced(obj, player, XCostOf(card))) is > 0 and var openX
                    && Enumerable.Range(1, openX).Any(x => !Forbidden(player, obj, x)) && TargetsAvailable(SpellSlots(card), player, id, openX) && ModesAvailable(card, player, id))
                    actions.Add(new CastSpell(id, openX));
                continue;
            }
            // A modal, split, adventure or omen card's other face, or both halves of a split card fused.
            actions.AddRange(BackFaceActions(obj, player, sorcerySpeed));
            if (card.IsLand)
            {
                if (sorcerySpeed && playerState.LandsPlayedThisTurn < LandPlays(player))
                    actions.Add(new PlayLand(id));
                // A land with morph or disguise (Zoetic Cavern, Branch of Vitu-Ghazi) is cast face down like any other card.
                if (sorcerySpeed && FaceDownPayable(obj, player))
                    actions.Add(new CastSpell(id, 0, Alternative: FaceDownCast));
                continue;
            }

            // Offering: any time an instant could be cast, by sacrificing a creature of the named type.
            actions.AddRange(OfferingActions(obj, player));
            var instantSpeed = card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj) || PaidFlashExtra(card) is not null
                || FlashExtraCost(card) is { } flashCost && AdditionalPayable(flashCost, player, obj.Id, 0);
            var grant = FreeCastGrant(obj, player);
            // "Any player may cast creature spells with mana value 3 or less without paying their mana costs and as though they
            // had flash": when only the permission's flash allows it now, only its free cast is offered.
            var onlyFree = !instantSpeed && !sorcerySpeed && grant.Flash;
            if (!instantSpeed && !sorcerySpeed && !onlyFree)
            {
                // "By paying {e} rather than paying their mana costs. If you cast a spell this way, you may cast it as though it had flash."
                foreach (var (index, alternative) in GrantedAlternatives(obj, player))
                    if (alternative.AsThoughFlash == true && CanAffordAlternative(obj, player, alternative) && TargetsAvailable(SpellSlots(card), player, id))
                        actions.Add(new CastSpell(id, 0, Alternative: index));
                continue;
            }
            if (!card.Abilities.OfType<ActivationLimits>().Where(x => x.ForCasting).SelectMany(x => x.Timings).All(t => TimingAllows(t, obj, player)))
                continue;
            if (!onlyFree && CleaveAction(obj, player) is { } cleave)
                actions.Add(cleave);
            // A spell whose targets depend on x ("with mana value x or less") is judged with the largest x it could be cast for.
            var spellSlots = SpellSlots(card);
            var xCost = XCostOf(card);
            var largestX = xCost.X > 0 && NamesX(spellSlots) ? PayableX(obj, player, MaxXReduced(obj, player, xCost)) : 0;
            // ("Target spell with mana value x": with any it could be cast for.)
            if (!TargetsAvailable(spellSlots, player, id, largestX) && !Enumerable.Range(0, largestX).Any(x => TargetsAvailable(spellSlots, player, id, x)) && !TargetsWithOption(obj, player)
                || !ModesAvailable(card, player, id))
            {
                // Cast face down it has no targets (708.4): Gift of Doom, an aura with morph, where there's nothing to enchant.
                if (!onlyFree && sorcerySpeed && FaceDownPayable(obj, player))
                    actions.Add(new CastSpell(id, 0, Alternative: FaceDownCast));
                continue;
            }
            if (onlyFree)
            {
                if (CanAffordFreeCast(obj, player))
                    actions.Add(new CastSpell(id, 0, Free: true));
                continue;
            }
            // A card with no mana cost can't be cast by paying it (rule 202.1b): Restore Balance only by suspend (or a free cast).
            if (!card.NoManaCost && CanAffordToCast(obj, player) && (xCost.X > 0 ? PayableXOrNone(obj, player, MaxXReduced(obj, player, xCost))
                    : XInAdditionalCost(card) ? AdditionalX(obj, player) : KickerX(card) is { } kickerX ? KickerXMax(obj, player, kickerX) : 0) is >= 0 and var payableX
                && (payableX > 0 || !XCantBeZero(card)))
                actions.Add(new CastSpell(id, payableX));
            // "You may cast spells from your hand without paying their mana costs", "you may cast dragon spells without paying their mana costs": a permanent's
            // standing permission, offered beside paying for it ("any player may …": the permission of whoever controls it, for each player).
            if (grant.Free)
            {
                if (CanAffordFreeCast(obj, player))
                    actions.Add(new CastSpell(id, 0, Free: true));
            }
            // "Once during each of your turns, you may cast an instant or sorcery spell from your hand without paying its mana cost": likewise.
            else if (FreeFromHand(obj, player) is not null && CanAffordFreeCast(obj, player))
                actions.Add(new CastSpell(id, 0, Free: true));
            // Morph and disguise: cast it face down as a 2/2 creature for {3}, at sorcery speed.
            if (sorcerySpeed && FaceDownPayable(obj, player))
                actions.Add(new CastSpell(id, 0, Alternative: FaceDownCast));
            foreach (var (index, alternative) in Alternatives(card).Concat(GrantedAlternatives(obj, player)))
                if (CanAffordAlternative(obj, player, alternative))
                    actions.Add(new CastSpell(id, 0, Alternative: index));
            actions.AddRange(KeywordCastActions(obj, player));
            if (CanSuspend(obj, player, sorcerySpeed))
                actions.Add(new CastSpell(id, 0, Alternative: SuspendCast));
        }

        actions.AddRange(FaceUpActions(player));
        actions.AddRange(UnlockActions(player, sorcerySpeed));
        actions.AddRange(EndEffectActions(player));
        actions.AddRange(BeforehandActions(player));
        actions.AddRange(CompanionActions(player, sorcerySpeed));
        actions.AddRange(SearchTaxActions(player));
        actions.AddRange(ForetellActions(player, sorcerySpeed));
        actions.AddRange(PlotActions(player, sorcerySpeed));
        actions.AddRange(SneakActions(player));

        // Abilities that work from the hand or graveyard (cycling, unearth), and flashback; and from exile, "activate only if this card is suspended".
        var fromExile = playerState.ZoneList(Zone.Exile).Where(id => state.Object(id)?.Card.Abilities.Any(x => x is ZoneAbility { Zone: Zone.Exile }) == true);
        foreach (var obj in playerState.Hand.Concat(playerState.Graveyard).Concat(fromExile).Concat(TheirGraveyards(player)).Select(state.Object).Where(x => x is not null).ToList())
        {
            // The card's own, and after them those a permanent gives it there ("each creature card in your graveyard has unearth {2}{b}").
            // (Of a card in another's graveyard only the casting is offered, TheirGraveyards.)
            var abilities = obj.Zone == Zone.Graveyard && obj.Owner != player ? [] : Characteristics.AbilitiesOf(state, obj);
            for (var index = 0; index < abilities.Count; index++)
            {
                if (abilities[index] is not ZoneAbility zoned || zoned.Zone != obj.Zone)
                    continue;
                // "Activated abilities of sources with the chosen name can't be activated" (Phyrexian Revoker naming Krosan Tusker):
                // in every zone, so not its cycling from the hand either.
                if (BannedByName(obj))
                    continue;
                var limits = index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits following ? following.Timings : [];
                if (limits.Any(t => t.Kind == nameof(TimingKind.SorcerySpeed)) && !sorcerySpeed)
                    continue;
                // "Activate only during your upkeep", "only if you attacked this turn", "only once each turn", "max speed —".
                if (!limits.All(t => TimingAllows(t, obj, player)))
                    continue;
                if (limits.Any(t => t.Kind == nameof(TimingKind.OnceEachTurn)) && state.Activations.GetValueOrDefault($"{obj.Id}:{index}") > 0 || UsedOnlyOnce(obj, index, limits))
                    continue;
                if (Withheld(zoned.Ability.Effect, obj, player))
                    continue;
                // Ninjutsu: once blockers are declared, on your own turn, and still after the damage: an attacker stays unblocked
                // until combat ends (702.49b).
                if (zoned.Ability.Effect is NinjutsuEnter && (state.Step is not (Step.DeclareBlockers or Step.CombatDamage or Step.EndCombat) || state.ActivePlayer != player))
                    continue;
                if (!CanPayCosts(obj, zoned.Ability.Costs, player, zoned.Ability.Effect) || !TargetsAvailable(TargetSlots.Of([zoned.Ability.Effect]).ToList(), player, obj.Id))
                    continue;
                actions.Add(new ActivateAbility(obj.Id, index, Interpreter.Printed(zoned.Ability.Effect)?.TrimEnd('.') ?? Interpreter.Describe(zoned.Ability.Effect)));
            }
            if (obj.Zone == Zone.Graveyard && KeywordCostFor(FlashbackCostOf(obj), player, "Flashback") is { } flashback && !Forbidden(player, obj)
                && (obj.Card.IsInstant || obj.Card.Keywords.Contains("Flash") || sorcerySpeed || AsThoughFlash(player, obj))
                && KeywordCastPayable(flashback, obj, player) && AdditionalCostsOf(obj.Card).All(cost => AdditionalPayable(cost, player, obj.Id, 0))
                && TargetsAvailable(SpellSlots(obj.Card), player, obj.Id))
            {
                // "Flashback—{3}{r}, remove x loyalty counters from among planeswalkers you control. … x can't be 0" (Light Up the Night): X is what the
                // cost can be paid for, and 0 where nothing says it can't be (Devil's Play).
                var flashbackX = HasX(flashback) ? FlashbackX(obj, player, flashback) : 0;
                if (flashbackX >= LeastFlashbackX(obj.Card, flashback))
                    actions.Add(new CastSpell(obj.Id, flashbackX, Alternative: Flashback));
            }
            // Disturb: the back face, a creature or an aura, cast from the graveyard at sorcery speed.
            if (obj.Zone == Zone.Graveyard && KeywordCost(obj.Card, "Disturb") is { } disturb && obj.Card.Back is { } disturbed && !Forbidden(player, obj)
                && !Characteristics.Of(state, obj).LostAbilities
                && (disturbed.Keywords.Contains("Flash") || sorcerySpeed)
                && BesidesManaPayable(disturb, player, obj.Id) && TargetsAvailable(SpellSlots(disturbed), player, obj.Id)
                // As the back face costs to cast: Katilda's Rising Dawn is an aura, so Thalia's tax on noncreature spells applies.
                && (KeywordAbilities.CostOf(disturb) is not PayMana disturbMana
                    || ManaPayment.CanPay(state, player, CostToCast(Reducer.Apply(state, new Transformed(obj.Id)).Object(obj.Id) ?? obj, player, ManaCost.Parse(string.Concat(disturbMana.Symbols)), null), HasConvoke(obj, disturbed, player), new ManaPayment.Purpose(Spell: obj))))
                actions.Add(new CastSpell(obj.Id, 0, Alternative: DisturbCast));
            // More than meets the eye: the back face, cast from the hand for that cost, when the back face could be cast.
            if (obj.Zone == Zone.Hand && KeywordCost(obj.Card, "MoreThanMeetsTheEye") is { } eye && obj.Card.Back is { } converted && !Forbidden(player, obj)
                && !Characteristics.Of(state, obj).LostAbilities
                && (converted.Keywords.Contains("Flash") || sorcerySpeed)
                && BesidesManaPayable(eye, player, obj.Id) && TargetsAvailable(SpellSlots(converted), player, obj.Id)
                && (KeywordAbilities.CostOf(eye) is not PayMana eyeMana
                    || ManaPayment.CanPay(state, player, CostToCast(Reducer.Apply(state, new Transformed(obj.Id)).Object(obj.Id) ?? obj, player, ManaCost.Parse(string.Concat(eyeMana.Symbols)), null), HasConvoke(obj, converted, player), new ManaPayment.Purpose(Spell: obj))))
                actions.Add(new CastSpell(obj.Id, 0, Alternative: ConvertedCast));
            actions.AddRange(GraveyardCastActions(obj, player, sorcerySpeed));
            actions.AddRange(GraveyardKeywordActions(obj, player, sorcerySpeed));
            actions.AddRange(AftermathActions(obj, player, sorcerySpeed));
        }
        actions.AddRange(AdventureCastActions(player, sorcerySpeed));
        actions.AddRange(PreparedCastActions(player, sorcerySpeed));

        foreach (var (permission, obj) in Permitted(player).Concat(StaticPermitted(player)).DistinctBy(x => (x.Card.Id, x.Permission.Free, x.Permission.AsAdventure)).ToList())
        {
            if (permission.AsAdventure)
            {
                if (obj.Card.Back is { } adv && (sorcerySpeed || adv.IsInstant || adv.Keywords.Contains("Flash")))
                {
                    var asAdv = AsBackFace(obj);
                    if (!Forbidden(player, asAdv) && CanAffordToCast(asAdv, player, permission.Free ? permission with { Cost = ManaCost.Free } : permission) && TargetsAvailable(SpellSlots(adv), player, obj.Id))
                        actions.Add(new CastSpell(obj.Id, 0, permission.Free, BackFaceCast));
                }
                continue;
            }
            var card = obj.Card;
            if (card.IsLand)
            {
                // ("Your opponents can't play land cards from graveyards": whatever would let them, Tomik.)
                if (sorcerySpeed && playerState.LandsPlayedThisTurn < LandPlays(player) && !Forbidden(player, obj))
                    actions.Add(new PlayLand(obj.Id));
                continue;
            }
            if (!(card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj)) && !sorcerySpeed)
                continue;
            // "Players can't cast spells from graveyards or libraries" (Grafdigger's Cage): whatever would let them, save for an X that
            // makes it a spell it isn't forbidden to cast.
            if (Forbidden(player, obj) && (permission.Free || card.ManaCost.X == 0
                || !Enumerable.Range(1, Math.Max(0, MaxXReduced(obj, player, XCostOf(card)))).Any(x => !Forbidden(player, obj, x))))
                continue;
            // "Once each turn, you may pay {0} rather than pay the mana cost for a spell you cast from exile": a permanent's alternative
            // cost, for a card cast by permission from where it is.
            // (And the card's own: "you may pay 1 life and exile a blue card from your hand rather than pay this spell's mana cost"
            // applies wherever it's cast from. Never beside a cost the permission names itself, one alternative cost being all.)
            if (permission is { Free: false, Cost: null, ForLife: false, LeastX: 0 } && TargetsAvailable(SpellSlots(card), player, obj.Id))
            {
                foreach (var (index, alternative) in Alternatives(card).Concat(GrantedAlternatives(obj, player)))
                    if (CanAffordAlternative(obj, player, alternative, permission))
                        actions.Add(new CastSpell(obj.Id, 0, Alternative: index));
                // Its own keyword costs too, which apply wherever it's cast from (Skewer the Critics exiled by Light Up the
                // Stage, cast for its spectacle cost); not warp, which says "from your hand".
                actions.AddRange(KeywordCastActions(obj, player).OfType<CastSpell>().Where(x => x.Alternative != WarpCast));
            }
            // "You may cast it without paying its mana cost": what is still due (additional costs, cost increases) must be affordable too.
            if (!CanAffordToCast(obj, player, permission.Free ? permission with { Cost = ManaCost.Free } : permission))
                continue;
            if (!TargetsAvailable(SpellSlots(card), player, obj.Id))
                continue;
            var permittedX = !permission.Free && !permission.ForLife && card.ManaCost.X > 0 ? PayableXOrNone(obj, player, AtMost(MaxXReduced(obj, player, card.ManaCost), permission)) : 0;
            if (permittedX >= permission.LeastX)
                actions.Add(new CastSpell(obj.Id, permittedX, permission.Free));
        }
        actions.AddRange(PermittedBackActions(player, sorcerySpeed).Where(x => !actions.Contains(x)).ToList());
        actions.AddRange(PermittedFaceDownActions(player, sorcerySpeed));

        var noActivating = RestrictionsOn(player).Any(x => x.OrActivate);
        // "Any player may activate this ability" lets others activate it too, "only the controller of the enchanted creature may" that player.
        // An emblem's activated ability ("until end of turn, any time you could activate a mana ability, you may pay 1 life …") is its owner's to activate too.
        // "Any player may activate this ability but only if this is on the stack": a spell's own ability, while it's a spell.
        var spellsWithAbilities = state.Stack.Where(x => x.Spell is not null).Select(x => state.Object(x.Spell.Value))
            .Where(x => x is { Zone: Zone.Stack } && x.Card.Abilities.OfType<ActivationLimits>().Any(l => l.Timings.Any(t => t.Kind == OnlyWhileOnStack)));
        foreach (var obj in state.Battlefield.Concat(state.All.Where(x => x.Zone == Zone.Command && x.Controller == player && x.Card.Types.Contains("Emblem"))).Concat(spellsWithAbilities).Where(x => !noActivating && (x.Controller == player || x.Card.Abilities.OfType<ActivationLimits>().Any(l => l.Timings.Any(t => t.Kind is "AnyPlayer" or OpponentsOnly))
            || ControlsEnchanted(x, player) && x.Card.Abilities.OfType<ActivationLimits>().Any(l => l.Timings.Any(t => t.Kind == EnchantedControllerOnly))
            || x.Owner == player && x.Card.Abilities.OfType<ActivationLimits>().Any(l => l.Timings.Any(t => t.Kind == OwnerOnly)))))
        {
            var traits = Characteristics.Of(state, obj);
            if (!traits.Facts.Activates || traits.LostAbilities || traits.Cant("Activate"))
                continue;
            // "… can't be activated unless they're mana abilities" (Pithing Needle, Faith's Fetters).
            var manaOnly = traits.Cant("ActivateNonMana");
            var abilities = traits.Abilities;
            var index = -1;
            foreach (var ability in abilities)
            {
                index++;
                if (ability is not (ActivatedAbility or LoyaltyAbility) || manaOnly && !OfMana(ability))
                    continue;
                // "This creature loses this ability and becomes an aura …; you may pay {w} to end this effect."
                if (LostWhileRunning(obj, ability))
                    continue;
                // "Activate only as a sorcery" follows the ability it limits (after any sibling ManaRestriction).
                var afterAbility = index + 1;
                if (afterAbility < abilities.Count && abilities[afterAbility] is StaticAbility { Effect: ManaRestriction })
                    afterAbility++;
                var limits = afterAbility < abilities.Count && abilities[afterAbility] is ActivationLimits following ? following.Timings.ToList() : [];
                // An ability only a spell has is activated only while it is one; a permanent's only while it's on the battlefield.
                if (limits.Any(t => t.Kind == OnlyWhileOnStack) != (obj.Zone == Zone.Stack))
                    continue;
                var sorceryOnly = limits.Any(t => t.Kind == nameof(TimingKind.SorcerySpeed));
                var onceEachTurn = limits.Any(t => t.Kind == nameof(TimingKind.OnceEachTurn));
                // "Activate no more than twice each turn."
                var timesEachTurn = limits.FirstOrDefault(t => t.Kind == "TimesEachTurn")?.Times is not { } upTo ? null
                    : upTo is Fixed { Value: var cap } ? cap : Quantities.Evaluate(upTo, new EffectContext(this, obj.Controller, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
                switch (ability)
                {
                    // "Only your opponents may activate this ability": not its controller.
                    case ActivatedAbility when limits.Any(t => t.Kind == OpponentsOnly) && !State.OpponentsOf(obj.Controller).Contains(player):
                        break;
                    // "Only the controller of the enchanted creature may activate this ability."
                    case ActivatedAbility when limits.Any(t => t.Kind == EnchantedControllerOnly) && !ControlsEnchanted(obj, player):
                        break;
                    // "Target creature you control gains '…' Only you may activate this ability" (Martyrdom): who gave it, and nobody who has the creature later.
                    case ActivatedAbility when limits.FirstOrDefault(t => t.Kind == GiverOnly) is { Keyword: { } giver } && giver != player.Value.ToString():
                        break;
                    // "Only this creature's owner may activate this ability."
                    case ActivatedAbility when limits.Any(t => t.Kind == OwnerOnly) && obj.Owner != player:
                        break;
                    case ActivatedAbility activated when obj.Controller == player
                        || limits.Any(t => t.Kind is "AnyPlayer" or OpponentsOnly or EnchantedControllerOnly or OwnerOnly) && !Flatten(activated.Costs).Any(c => c is TapSelf or UntapSelf or ActionCost { Action: MTGRulesIR.Model.Sacrifice { Objects: Self } }):
                        // Mana abilities that only tap are used as payment needs them; others ("{1}: add {r}", "sacrifice this: add {c}",
                        // "add {g} for each elf", which payment doesn't count) are activated for the pool.
                        // (One with a "when you do" is activated for that too, by whoever can't tap it by hand: Shaun & Rebecca, Agents.)
                        if ((activated.Effect is AddMana || activated.Effect is Sequence { Steps: [AddMana, WhenDone] } && TapsForManaByHand.Contains(player)) && ManaPayment.PaysAutomatically(activated))
                            continue;
                        if (traits.Cant("ActivateTapCost") && Flatten(activated.Costs).Any(c => c is TapSelf))
                            continue;
                        if (sorceryOnly && !sorcerySpeed && !ActivatesAnyTime(player, obj, activated.Effect))
                            continue;
                        // "Max speed — {ability}" can be activated only at max speed.
                        if (Withheld(activated.Effect, obj, player))
                            continue;
                        var isBoast = limits.Any(t => t.Kind == "Boast");
                        if (isBoast && state.Activations.GetValueOrDefault($"{obj.Id}:{index}") >= ExtraActivationsAllowed(player, obj, "Boast"))
                            continue;
                        if (!isBoast && onceEachTurn && state.Activations.GetValueOrDefault($"{obj.Id}:{index}") > 0)
                            continue;
                        if (timesEachTurn is { } most && state.Activations.GetValueOrDefault($"{obj.Id}:{index}") >= most || UsedOnlyOnce(obj, index, limits))
                            continue;
                        // An exhaust or power-up ability: only once (or more under "can be activated an additional time"), for as long as the permanent stays.
                        if (limits.Any(t => t.Kind is "Exhaust" or "PowerUp"))
                        {
                            var usedCount = int.TryParse(obj.Chosen($"Exhausted:{index}"), out var parsedUses) ? parsedUses : 0;
                            var maxUses = limits.Any(t => t.Kind == "PowerUp") ? ExtraActivationsAllowed(player, obj, "PowerUp") : 1;
                            if (usedCount >= maxUses && !(limits.Any(t => t.Kind == "Exhaust") && ExhaustsAgain(player)))
                                continue;
                            if (limits.Any(t => t.Kind == "PowerUp") && Barred(player, ActivatePowerUpAbilities))
                                continue;
                        }
                        if (!limits.All(t => TimingAllows(t, obj, player)))
                            continue;
                        if (!CanPayCosts(obj, activated.Costs, player, activated.Effect, convoke: limits.Any(t => t.Kind == "Convoke")))
                            continue;
                        if (limits.Any(t => t.Kind == "XCantBeZero") && Flatten(activated.Costs).OfType<PayMana>().FirstOrDefault(m => ManaCost.Parse(string.Concat(m.Symbols)).X > 0) is { } xMana
                            && ManaPayment.MaxX(state, player, ActivationCost(obj, xMana, activated.Effect, player), new ManaPayment.Purpose(Activating: obj, Ability: activated.Effect)) < 1)
                            continue;
                        // "Remove one or more +1/+1 counters from among artifacts you control": one to remove at least.
                        if (limits.Any(t => t.Kind == "XCantBeZero") && MostXOf(Flatten(activated.Costs).ToList(), player, obj) is < 1)
                            continue;
                        if (!TargetsAvailableForSomeX(activated, obj, player))
                            continue;
                        // Crew N by its keyword: Voyager Glidecar's crew 1 read "Animate" beside its own animating ability, and was taken for that.
                        actions.Add(new ActivateAbility(obj.Id, index, activated.Costs is [TapCreaturesWithPower { Power: var crew, Saddle: var saddle }] && Interpreter.Printed(activated.Effect) is null
                            ? $"{(saddle ? "Saddle" : "Crew")} {crew}"
                            : Interpreter.Printed(activated.Effect)?.TrimEnd('.') ?? (activated is
                                { Costs: [TapSelf], Effect: DealDamage { Source: Self, Portions: [{ Amount: Fixed { Value: var damage }, To: ObjectSelector { Quantifier: Quantifier.Target, Filter.Kinds: [{ Value: "Any" }], Count: null, Other: false } }] } }
                                ? $"{{T}}: Deal {damage} damage to any target"
                                : activated.Costs.Count > 0 ? $"{string.Join(", ", activated.Costs.Select(CostText))}: {Interpreter.Describe(activated.Effect)}" : Interpreter.Describe(activated.Effect))));
                        break;
                    case LoyaltyAbility loyalty when obj.Controller == player:
                    {
                        // Once each turn for all its loyalty abilities together (its other abilities' triggerings aren't counted); twice under a rule that says so.
                        if (!sorcerySpeed && !ActivatesAnyTime(player, obj, loyalty.Effect)
                            || abilities.Select((x, i) => x is LoyaltyAbility ? state.Activations.GetValueOrDefault($"{obj.Id}:{i}") : 0).Sum() + state.Activations.GetValueOrDefault(Reducer.LoyaltyUsesKey(obj.Id))
                                >= LoyaltyActivationsAllowed(player, obj))
                            continue;
                        // "Players can't activate planeswalkers' loyalty abilities."
                        if (Barred(player, "ActivateLoyaltyAbilities"))
                            continue;
                        // "Loyalty abilities of planeswalkers your opponents control cost {1} more to activate."
                        if (ActivationCost(obj, _noMana, loyalty.Effect, player) is { IsFree: false } tax && !ManaPayment.CanPay(state, player, tax))
                            continue;
                        var more = LoyaltyCostMore(player);
                        var change = ((loyalty.Change as Fixed)?.Value ?? 0) + more;
                        if (obj.CountersOf("loyalty") + change < 0)
                            continue;
                        // "Activate only if there are twenty-five or more loyalty counters among jaces you control."
                        if (!limits.All(t => TimingAllows(t, obj, player)))
                            continue;
                        var isMinusX = loyalty.Change is Negated { Of: Variable };
                        var loyaltySlots = TargetSlots.Of([loyalty.Effect]).ToList();
                        if (isMinusX ? !Enumerable.Range(0, Math.Max(0, obj.CountersOf("loyalty") + more) + 1).Any(x => TargetsAvailable(loyaltySlots, player, obj.Id, x))
                            : !TargetsAvailable(loyaltySlots, player, obj.Id))
                            continue;
                        // "[−X]": X is chosen as it's activated (offered as "[−X]", not as the "[0]" an unknown change read as).
                        var label = isMinusX ? "−X" : $"{change - more:+#;-#;0}";
                        actions.Add(new ActivateAbility(obj.Id, index, $"[{label}] {LoyaltyCostless(Interpreter.Printed(loyalty.Effect))?.TrimEnd('.') ?? Interpreter.Describe(loyalty.Effect)}"));
                        break;
                    }
                }
            }
        }

        if (SplitSecond())
            actions.RemoveAll(x => x is CastSpell { Alternative: not (ForetellExile or PlotExile or SuspendCast) } || x is ActivateAbility activate && !IsManaAbility(activate));
        // "Players can cast spells and activate abilities only during their own turns", "each opponent can cast spells only any time they could cast a sorcery".
        if (OutOfTime(player, abilities: false, sorcerySpeed))
            actions.RemoveAll(x => x is CastSpell { Alternative: not (ForetellExile or PlotExile) });
        if (OutOfTime(player, abilities: true, sorcerySpeed))
            actions.RemoveAll(x => x is ActivateAbility);
        // "Players can't … activate abilities that aren't mana abilities", "… abilities of artifacts, creatures, or enchantments".
        if (RestrictionsOn(player).Where(x => x.Abilities is not null).ToList() is { Count: > 0 } barring)
            actions.RemoveAll(x => x is ActivateAbility activate && AbilityBarred(player, activate, barring));
        // Tapping for mana by hand (TapsForManaByHand): each source payment could tap, once for each kind of mana it can make.
        if (TapsForManaByHand.Contains(player))
        {
            foreach (var source in ManaPayment.Sources(state, player).Where(x => !x.Delve && !x.Convoke))
                foreach (var color in source.Options.Distinct())
                    actions.Add(new TapForMana(source.Id, color));
            // A land tapped by hand this priority, its mana unspent, may be untapped again.
            actions.AddRange(UndoActions(player));
        }

        return actions.ToImmutableList();
    }

    /// <summary>
    /// The targets a spell asks for: its effects' target selectors, or for an aura what it enchants. <paramref name="casting"/>: as it is
    /// cast, when "you can't choose an untapped creature as this spell's target as you cast it" narrows them too.
    /// </summary>
    static bool NamesX(IEnumerable<TargetSlot> slots) => slots.Any(slot => MTGRulesIR.Lowering.NodeWalker.Nodes(slot.Selector).Any(n => n is Variable));

    List<TargetSlot> SpellSlots(CardDefinition card, bool casting = true)
    {
        card = AsWorded(card);
        // (As it's cast, with none of its optional costs paid: PaidForTargets sees to the others.)
        var slots = casting && !card.IsPermanentCard ? [.. PlainSlots(card)] : SpellSlotsOf(card);
        if (!casting || card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<CastTargetRestriction>().FirstOrDefault() is not { Filter.Qualifiers: { Count: > 0 } narrower })
            return slots;
        return slots.Select(slot => slot.Selector is ObjectSelector { Filter: { } filter } objects
            ? slot with { Selector = objects with { Filter = filter with { Qualifiers = [.. (filter.Qualifiers ?? []), .. narrower] } } }
            : slot).ToList();
    }

    List<TargetSlot> SpellSlotsOf(CardDefinition card)
    {
        if (card.IsPermanentCard)
        {
            if (card.IsAura && card.Abilities.OfType<EnchantAbility>().FirstOrDefault() is { } enchant)
                return [new TargetSlot(enchant.Target is ObjectSelector objects ? objects with { Quantifier = Quantifier.Target } : enchant.Target, null, false, 1)];
            return [];
        }
        // A modal spell's targets depend on the modes chosen as it's cast, so they're checked then, not here.
        // (Asked of every card in hand at every priority, and the card alone says it.)
        return [.. _spellSlots.GetValue(card, x => TargetSlots.Of(x.SpellEffects.Where(e => e is not ModalEffect)).ToArray())];
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, TargetSlot[]> _spellSlots = new();

    /// <summary>A modal effect with its modes chosen by <paramref name="player"/>: the chosen modes' effects in sequence; any other effect as it is.</summary>
    (Effect Effect, ImmutableDictionary<string, ImmutableList<TargetRef>> Bindings) ResolveModes(Effect effect, PlayerId player, ManaCost entwine = null, ObjectId? source = null, ImmutableHashSet<string>.Builder castOptions = null,
        TargetRef? subject = null, int x = 0, int? thatMany = null)
    {
        if (effect is Sequence { Steps.Count: >= 2 } seq && seq.Steps[^1] is ModalEffect or LetVariable { Effect: ModalEffect })
        {
            var (tail, tailBindings) = ResolveModes(seq.Steps[^1], player, entwine, source, castOptions, subject, x, thatMany);
            return (new Sequence([.. seq.Steps.Take(seq.Steps.Count - 1), tail]), tailBindings);
        }
        int? xLimit = null;
        // "Choose one. X is the number of spells you've cast this turn" (Gnostro): the modes' own X, worked out as the chosen one is done.
        if (effect is LetVariable { Name: "X", Effect: ModalEffect { Count: not "UpToX" } counted } measured)
        {
            var (picked, pickedBindings) = ResolveModes(counted, player, entwine, source, castOptions, subject, x, thatMany);
            return (measured with { Effect = picked }, pickedBindings);
        }
        if (effect is LetVariable { Name: "X", Definition: { } def, Effect: ModalEffect letModal })
        {
            // "Whenever you cast a modal spell, choose up to X, where X is the number of times you chose a mode for that spell": X is read
            // about what the trigger is about.
            xLimit = Math.Max(0, Quantities.Evaluate(def, EffectContext.Snapshot(State, player, source) with { TriggerSubject = subject }) ?? 0);
            effect = letModal;
        }
        if (effect is not ModalEffect modal)
            return (effect, null);

        // "Choose one. If this spell was cast using teamwork, choose both instead.": the way it is being cast is in the options so far.
        var count = modal.InsteadIf is { } when && (when is WasCastWith { Spell: var asked, How: var how } && (asked is Self or null or Reference { Text: "ThisSpell" }
                    // ("When you cast this spell, choose one. If it was kicked, choose both instead", Depth Defiler.)
                    || asked is Reference { Binding: null, Text: "it" } && (subject is null || source is { } itself && subject == TargetRef.Of(itself)))
                ? castOptions?.Contains(how) == true || (source is { } castSource && State.Object(castSource)?.WasCastWith(how) == true)
                : Conditions.Evaluate(when, EffectContext.Snapshot(State, player, source)) == true)
            ? modal.InsteadCount : modal.Count;
        var (min, max) = count switch
        {
            "One" or "UpToOne" => (count == "One" ? 1 : 0, 1),
            "Two" or "Both" => (2, 2),
            "Three" => (3, 3),
            "Four" => (4, 4),
            "Five" => (5, 5),
            "X" => (x, x),
            "UpToFour" => (0, 4),
            // "You may choose two": none, or both of them.
            "NoneOrTwo" => (0, 2),
            "OneOrBoth" or "UpToTwo" => (count == "OneOrBoth" ? 1 : 0, 2),
            "OneOrMore" => (1, modal.Modes.Count),
            "UpToX" => (0, xLimit ?? modal.Modes.Count),
            // "When you pay this cost one or more times, choose up to that many" (Tranquil Frillback): the times paid.
            "UpToThatMany" => (0, thatMany ?? modal.Modes.Count),
            "AnyNumber" => (0, modal.Modes.Count),
            _ => (1, 1),
        };
        if (!modal.Repeatable)
            max = Math.Min(max, modal.Modes.Count);

        List<int> chosen = [];
        var spent = ModesSpentOf(modal, source);
        // "• Gain control of all creatures with power 3 or less until end of turn. …": the mode as printed, where it's known.
        // "An opponent chooses one —": the opponent chooses the mode (two players: the one opponent).
        var modeChooser = modal.Chooser is PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.TargetOpponent } && State.OpponentsOf(player).Select(x => (PlayerId?)x).FirstOrDefault() is { } other ? other : player;
        var options = modal.Texts is { } printed && printed.Count == modal.Modes.Count ? printed : modal.Modes.Select(m => Interpreter.Describe(m.Effect)).ToImmutableList();
        // Several orders of the same things, or a word for each, in one sentence (Rite of Ruin, Phyrexian Splicer): each said by what it does.
        if (options.Distinct().Count() < options.Count)
            options = ChoiceWords.Clear(options, [.. modal.Modes.Select(m => m.Effect)], options[0], true);
        // "You may choose the same mode more than once": resolve in printed order with independent targets per choice.
        List<Effect> RepeatedSteps(List<int> picks) => picks.Order().GroupBy(m => m)
            .SelectMany(g => g.Select((m, n) => n == 0 ? modal.Modes[m].Effect : Modal.Again(modal.Modes[m], n + 1, m + 1).Effect)).ToList();

        // "Choose up to five {p} worth of modes. You may choose the same mode more than once": modes while the pawprints
        // last, done in the order printed, one chosen again done again with targets of its own.
        if (count == "UpToFivePawprints")
        {
            int Price(int mode) => (modal.Modes[mode].Cost as PawprintCost)?.Count ?? 1;
            var budget = 5;
            List<int> picked = [];
            while (budget > 0)
            {
                var affordable = Enumerable.Range(0, modal.Modes.Count).Where(m => Price(m) <= budget && TargetsAvailable(TargetSlots.Of([modal.Modes[m].Effect]).ToList(), player, source)).ToList();
                if (affordable.Count == 0 || picked.Count > 0 && !Decide(new YesNo(player, "Choose another mode?")).Yes)
                    break;
                var mode = affordable[Math.Clamp(Decide(new ChooseOne(modeChooser, $"Choose a mode ({budget} left to spend)", affordable.Select(m => options[m]).ToImmutableList())).Index, 0, affordable.Count - 1)];
                picked.Add(mode);
                budget -= Price(mode);
            }
            Emit(new ModesChosen(player, picked.ToImmutableList(), null));
            castOptions?.Add(ModesChosenPrefix + picked.Count);
            _modeCost = ManaCost.Free;
            var worth = RepeatedSteps(picked);
            return (worth.Count == 1 ? worth[0] : new Sequence(worth), null);
        }
        bool EachHasAPlayer(List<int> picks)
        {
            var players = picks.Select(m => TargetSlots.Of([modal.Modes[m].Effect]).Where(s => s.Selector is PlayerSelector).Take(1)
                .SelectMany(s => TargetSlots.Candidates(s, this, player, source, x)).Where(t => t.IsPlayer).ToList()).ToList();
            bool Settle(int at, List<TargetRef> taken) => at == players.Count || players[at].Any(p => !taken.Contains(p) && Settle(at + 1, [.. taken, p]));
            return Settle(0, []);
        }
        // "Entwine—sacrifice two lands" (Solar Tide, Betrayal of Flesh): a cost that isn't mana, done as the spell is cast. (All the modes are
        // chosen, so each must have its targets.)
        var entwineAction = source is { } entwining && State.Object(entwining) is { } entwiningCard && KeywordCost(entwiningCard.Card, "Entwine") is ActionCost byAction && AdditionalPayable(byAction, player, entwining, x) ? byAction.Action : null;
        var entwined = (entwine is not null || entwineAction is not null) && modal.Modes.All(m => ModePossible(m.Effect, player, source, x, subject))
            && Decide(new YesNo(player, entwine is not null ? $"Pay entwine {entwine}?" : $"Pay entwine: {Interpreter.Describe(entwineAction)}?")).Yes;
        var actionEscalate = source is { } escalator && State.Object(escalator) is { } escalatorCard && KeywordCost(escalatorCard.Card, "Escalate") is ActionCost escalateAction ? escalateAction : null;
        if (entwined)
            chosen.AddRange(Enumerable.Range(0, modal.Modes.Count));
        for (var i = 0; i < max && !entwined; i++)
        {
            var remaining = Enumerable.Range(0, modal.Modes.Count).Where(m => (modal.Repeatable || !chosen.Contains(m)) && !spent.Contains(m)).ToList();
            // A mode can be chosen only if its targets can be ("counter target spell" with nothing on the stack can't), with the X
            // announced (Profane Command's "creature card with mana value x or less" at X 4).
            var possible = remaining.Where(m => ModePossible(modal.Modes[m].Effect, player, source, x, subject)).ToList();
            // (Nor one whose every target is taxed beyond what its caster can pay: Izzet Charm's 2 damage, Icefall Regent the only creature.)
            if (_modesPaidFor is { Spell: { } taxed, Due: var beforeTax })
                possible = possible.Where(m => TargetSlots.Of([modal.Modes[m].Effect]).ToList() is not { Count: > 0 } aimed || PayableForATarget(taxed, player, beforeTax, SpellPurpose(taxed), aimed)).ToList();
            // Spree: a mode whose "+ {2}" can't be paid on top of the spell and the modes chosen isn't offered (Search chose Three
            // Steps Ahead's copy and draw modes with five lands nine times, and each cast was undone).
            if (_modesPaidFor.Spell is { } paying && modal.Modes.All(m => m.Cost is PayMana))
            {
                var due = chosen.Aggregate(_modesPaidFor.Due, (sum, m) => sum.Plus(ManaCost.Parse(string.Concat(((PayMana)modal.Modes[m].Cost).Symbols))));
                possible = possible.Where(m => ManaPayment.CanPay(State, player, CostToCast(paying, player, due.Plus(ManaCost.Parse(string.Concat(((PayMana)modal.Modes[m].Cost).Symbols))), null),
                    HasConvoke(paying, paying.Card, player), new ManaPayment.Purpose(Spell: paying))).ToList();
            }
            // "Each mode must target a different player": only modes that leave each of those chosen a player of its own.
            if (modal.DifferentPlayers)
                possible = possible.Where(m => EachHasAPlayer([.. chosen, m])).ToList();
            if (count == "NoneOrTwo" && i > 0)
                min = 2;
            if (possible.Count > 0 || chosen.Count >= min || modal.DifferentPlayers)
                remaining = possible;
            if (remaining.Count == 0)
                break;
            // Collective Brutality's "escalate—discard a card": another mode only if one more discard can be paid.
            if (chosen.Count >= min && i > 0 && actionEscalate is { } more && !AdditionalPayable(Escalated(more, chosen.Count), player, source ?? default, x))
                break;
            if (chosen.Count >= min && i > 0 && !Decide(new YesNo(player, "Choose another mode?")).Yes)
                break;
            // "Choose up to one —" (Dreamshackle Geist): none at all is a choice too, offered last.
            var none = min == 0 && i == 0;
            // "Choose one at random —" (Summon: Magus Sisters): no one chooses.
            // (One mode only that can be chosen, and one to choose: nothing to ask.)
            var pick = count == "OneAtRandom" ? Rng.Next(remaining.Count)
                : remaining.Count == 1 && !none ? 0
                : Decide(new ChooseOne(modeChooser, "Choose a mode", [.. remaining.Select(m => options[m]), .. none ? [NoMode] : Array.Empty<string>()])
            { Modes = [.. remaining.Select(m => modal.Modes[m].Effect)], ModeSource = source }).Index;
            if (none && pick == remaining.Count)
                break;
            chosen.Add(remaining[Math.Clamp(pick, 0, remaining.Count - 1)]);
        }

        if (count == "OneAtRandom" && chosen.Count > 0)
            TakesAChance(player, "modes");
        // Whatever order they were chosen in, the modes are followed in the order printed (608.2c), and their targets chosen in it.
        chosen.Sort();
        Emit(new ModesChosen(player, chosen.ToImmutableList(), modal.Unchosen is null ? null : source));
        castOptions?.Add(ModesChosenPrefix + chosen.Count);
        _modeCost = chosen.Select(m => modal.Modes[m].Cost).OfType<PayMana>().Aggregate(entwined && entwine is not null ? entwine : ManaCost.Free, (sum, cost) => sum.Plus(ManaCost.Parse(string.Concat(cost.Symbols))));
        // Escalate: its cost once for each mode chosen beyond the first.
        if (source is { } escalating && State.Object(escalating) is { } spellCard && KeywordCost(spellCard.Card, "Escalate") is PayMana escalate)
            for (var extra = 1; extra < chosen.Count; extra++)
                _modeCost = _modeCost.Plus(ManaCost.Parse(string.Concat(escalate.Symbols)));
        _modeActions = actionEscalate is { Action: var escalated } && chosen.Count > 1 ? [.. Enumerable.Repeat(escalated, chosen.Count - 1)] : entwined && entwine is null ? [entwineAction] : [];
        var steps = modal.Repeatable ? RepeatedSteps(chosen) : chosen.Select(m => modal.Modes[m].Effect).ToList();
        return (steps.Count == 1 ? steps[0] : new Sequence(steps), null);
    }

    /// <summary>
    /// An escalate cost that isn't mana, due <paramref name="times"/> times over: "discard a card" for three modes is
    /// two discards; other actions are judged one at a time.
    /// </summary>
    static ActionCost Escalated(ActionCost cost, int times) => cost.Action is Discard { Count: Fixed { Value: var each } } discard
        ? cost with { Action = discard with { Count = new Fixed(each * times) } } : cost;

    /// <summary>
    /// Whether a mode could be chosen: its targets there to choose, and for reconfigure's "unattach from a creature", something
    /// it's attached to.
    /// </summary>
    /// <param name="about">What the trigger whose mode it is is about ("goad target creature that player controls").</param>
    bool ModePossible(Effect mode, PlayerId player, ObjectId? source, int x, TargetRef? about = null) =>
        TargetSlots.Of([mode]).ToList() is var slots && TargetsAvailable(slots, player, source, x, about: about)
        // "Destroy x target artifacts and/or enchantments" (Heliod's Intervention): x of them, or the mode can't be chosen (601.2c).
        && slots.All(s => s is not { UpTo: false, Sized: Variable, Selector: ObjectSelector { UpTo: false } } || TargetSlots.Candidates(s, this, player, source, x, about: about).Count >= x)
        && !(mode is Attach { Attachment: Self, To: null } && source is { } attached && State.Object(attached) is { AttachedTo: null });

    /// <summary>A loyalty ability's printed text without its own "[+1]:" (Lukka, Coppercoat Outcast's was shown "[+1] [+1]: ...").</summary>
    internal static string LoyaltyCostless(string printed) =>
        printed is null ? null : System.Text.RegularExpressions.Regex.Replace(printed, @"^\s*\[[+\-−]?[0-9xX]+\]\s*:\s*", "");

    /// <summary>Whether a modal spell has enough modes whose targets can be chosen ("choose one —" with each mode's target missing can't be cast).</summary>
    bool ModesAvailable(CardDefinition card, PlayerId player, ObjectId source) =>
        AsWorded(card).SpellEffects.OfType<ModalEffect>().All(modal =>
            modal.Modes.Count(m => TargetsAvailable(TargetSlots.Of([m.Effect]).ToList(), player, source)) >= MinimumDistinctModes(modal));

    static int MinimumDistinctModes(ModalEffect modal) => modal.Count switch
    {
        "AnyNumber" or "UpToOne" or "UpToTwo" or "UpToFour" or "UpToX" or "UpToThatMany" or "UpToFivePawprints" or "X" => 0,
        _ when modal.Repeatable => 1,
        "Two" or "Both" => 2,
        "Three" => 3,
        "Four" => 4,
        "Five" => 5,
        _ => 1
    };

    /// <summary>The largest X up to <paramref name="max"/> the spell's additional costs allow too ("as an additional cost, discard x cards").</summary>
    /// <summary>The largest X the spell can be cast for, within what its text allows (0 when its text fixes an X that can't be paid).</summary>
    /// <summary>
    /// The largest X a spell's mana cost can be paid for, X counted in the total its cost reductions come off (601.2f): March of
    /// Wretched Sorrow's {2} less per card exiled pays for X too, not only for generic mana that isn't there before X is.
    /// </summary>
    int MaxXReduced(GameObject obj, PlayerId player, ManaCost xCost)
    {
        // Paid for this spell: mana only for artifact spells counts for Hangarback Walker, a Powerstone's doesn't for a sorcery.
        var purpose = new ManaPayment.Purpose(Spell: obj);
        // (Convoke's creatures pay for X too: Chord of Calling was offered only at X = 0 with three creatures to tap.)
        var convoke = HasConvoke(obj, obj.Card, player);
        var x = ManaPayment.MaxX(State, player, CostToCast(obj, player, xCost, null), purpose, convoke);
        // (What is tapped to waterbend {X} pays for as much of it as X is.)
        while (x < XAskedUpTo && ManaPayment.CanPay(State, player, CostToCast(ForX(obj, x + 1), player, xCost.WithX(x + 1), null), convoke, purpose with { X = x + 1 }))
            x++;
        return ForACheaperTarget(obj, player, xCost, PayableAsPriced(obj, player, xCost, x, convoke, purpose), convoke, purpose);
    }

    int PayableX(GameObject obj, PlayerId player, int max) => Math.Max(0, PayableXOrNone(obj, player, max));

    /// <summary>As <see cref="PayableX"/>, but -1 when the spell's text fixes an X that can't be paid ("x is the number of …"), so it isn't offered.</summary>
    int PayableXOrNone(GameObject obj, PlayerId player, int max)
    {
        var costs = AdditionalCostsOf(obj.Card).ToList();
        var (exact, most) = XRule(State, obj, player);
        if (exact is { } stated)
            return stated <= max && costs.All(cost => AdditionalPayable(cost, player, obj.Id, stated)) ? stated : -1;
        var x = most is { } bound ? Math.Min(max, bound) : max;
        while (x > 0 && !costs.All(cost => AdditionalPayable(cost, player, obj.Id, x)))
            x--;
        return x;
    }

    /// <summary>"Choose one that hasn't been chosen [this turn]": the modes that the permanent's choices have spent, since it entered or since the turn began.</summary>
    HashSet<int> ModesSpentOf(ModalEffect modal, ObjectId? source) =>
        modal.Unchosen is not { } unchosen || source is not { } chooser ? []
            : [.. _modesSpent.Where(x => x.Source == chooser && (unchosen != "NotChosenThisTurn" || x.Turn == State.Turn)).Select(x => x.Mode)];

    /// <summary>
    /// Whether an activated ability has targets to choose: for "{X}: … target creature card with mana value X", with some X
    /// that could be paid for (X is chosen before targets as it's activated); otherwise with X as 0.
    /// </summary>
    bool TargetsAvailableForSomeX(ActivatedAbility activated, GameObject obj, PlayerId player)
    {
        // Reconfigure unattached, with no other creature to attach to: neither mode can be done (Acquisition Octopus paid {2} to "unattach").
        // Nor is there a mode left to choose where "one that hasn't been chosen" has been each of them (Kargan Intimidator).
        if (activated.Effect is ModalEffect { Count: "One" } oneMode && ModesSpentOf(oneMode, obj.Id) is var spent
            && !oneMode.Modes.Where((_, at) => !spent.Contains(at)).Any(m => ModePossible(m.Effect, player, obj.Id, 0)))
            return false;
        var slots = TargetSlots.Of([activated.Effect]).ToList();
        // "Sacrifice a creature you control with mana value X: return target creature card with mana value X plus 1"
        // (Sidisi): X as the mana value of something that could be sacrificed, or discarded.
        if (ValuesOfX(Flatten(activated.Costs), player, obj.Id) is { } values)
            return values.Any(x => TargetsAvailable(slots, player, obj.Id, x));
        // "{x}, {t}: change the target of target spell …. x is twice the mana value of that spell" (Reflecting Mirror): one that can be paid for.
        if (XReadsTargets(activated.Effect) && slots.Count == 1 && Flatten(activated.Costs).OfType<PayMana>().ToList() is { Count: > 0 } byTarget)
            return TargetSlots.Candidates(slots[0], this, player, obj.Id).Any(x => byTarget.All(mana => ManaPayment.CanPay(State, player, ActivationCost(obj, mana, activated.Effect, player, [x]),
                purpose: new ManaPayment.Purpose(Activating: obj, Ability: activated.Effect, TapsItself: activated.Costs.Any(c => c is TapSelf)))));
        if (TargetsAvailable(slots, player, obj.Id))
            return true;
        if (Flatten(activated.Costs).OfType<PayMana>().FirstOrDefault(m => ManaCost.Parse(string.Concat(m.Symbols)).X > 0) is not { } xMana)
            // "{t}, tap x untapped artifacts you control: copy target instant or sorcery spell with mana value x".
            return MostXOf(Flatten(activated.Costs).ToList(), player, obj) is { } payable && Enumerable.Range(1, payable).Any(x => TargetsAvailable(slots, player, obj.Id, x));
        var most = ManaPayment.MaxX(State, player, ActivationCost(obj, xMana, activated.Effect, player), new ManaPayment.Purpose(Activating: obj, Ability: activated.Effect));
        for (var x = 1; x <= most; x++)
            if (TargetsAvailable(slots, player, obj.Id, x))
                return true;
        return false;
    }

    /// <summary>
    /// The most an X can be that an ability's costs name besides mana: "tap x untapped artifacts you control", "remove x charge
    /// counters from this artifact", "sacrifice x lands", "reveal x red cards from your hand", "exile x cards from your
    /// graveyard", "pay x {e}". Null when none of them does.
    /// </summary>
    int? MostXOf(IReadOnlyList<Cost> costs, PlayerId player, GameObject source)
    {
        var ctx = new EffectContext(this, player, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        IEnumerable<GameObject> All(ObjectSelector named) =>
            Resolver.Objects(named with { Quantifier = Quantifier.All, Count = null }, ctx).Select(State.Object).Where(x => x is not null);
        int? most = null;
        foreach (var action in costs.OfType<ActionCost>().Select(x => x.Action))
        {
            int? here = action switch
            {
                Tap { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } tapped } =>
                    All(tapped).Count(x => x.Zone == Zone.Battlefield && !x.Tapped && (x.Id != source.Id || !costs.Any(c => c is TapSelf))),
                RemoveCounters { Objects: null or Self, Counters: { Kind: { } kind, Count: Variable } } => source.CountersOf(kind),
                // (From among them all, or from one of them: "remove x counters from an artifact or creature you control", Moxite Refinery.)
                RemoveCounters { Objects: ObjectSelector among, Counters: { Count: Variable } removed } => All(among).Select(x => removed.Kind is { } kind ? x.CountersOf(kind) : x.CountersInAll).ToList() is var held
                    && among.Quantifier == Quantifier.Any ? held.DefaultIfEmpty().Max() : held.Sum(),
                Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } } sacrifice => SacrificeCandidates(sacrifice, player, source.Id).Count(),
                Reveal { What: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } revealed } => All(revealed).Count(),
                Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } exiled } => All(exiled).Count(),
                // "Exile one or more other artifacts you control with total mana value x" (Fabrication Foundry): at most what all of them come to.
                Exile { Objects: ObjectSelector worth } when AtLeastInAll(worth) is { Value: Variable } inAll => Worth(inAll, CardsWorth(worth, ctx)),
                PayCost { Cost: PayEnergy { Amount: Variable } } => Math.Max(0, State.Player(player).Energy),
                _ => null,
            };
            if (here is { } bound)
                most = Math.Min(most ?? bound, bound);
        }
        // "{x}{b}, {t}, pay x life" (Krumar Initiate): at least 1 is kept, as for a spell (AdditionalX).
        if (costs.Any(x => x is PayLife { Amount: Variable }))
        {
            var spare = CantPayLifeAsCost(player) ? 0 : Math.Max(0, State.Player(player).Life - 1);
            most = Math.Min(most ?? spare, spare);
        }
        return most;
    }

    bool TargetsAvailable(List<TargetSlot> slots, PlayerId player, ObjectId? source, int x = 0, bool conditionsMet = false, TargetRef? about = null)
    {
        // Whether some choice of targets fills every slot, in order, each slot judged with what was chosen before it. A
        // slot's candidates depend on earlier choices only where its selector reads them ("target creature that player
        // controls", "… that planeswalker's controller controls"); so the search branches over every candidate of a slot
        // only when a later slot reads earlier targets, and otherwise any one candidate stands for all of them. That
        // keeps the search exact without trying combinations nothing downstream could tell apart.
        var reads = slots.Select(ReadsEarlierTargets).ToList();
        var chosen = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        bool Fits(int index)
        {
            if (index == slots.Count)
                return true;
            var slot = slots[index];
            var candidates = TargetSlots.Candidates(slot, this, player, source, x, chosen, about);
            if (!slot.UpTo && slot.Count > 1 && slot.Selector is ObjectSelector { Filter.With: { } predicates }
                && predicates.Any(p => p is ShareAspect { Aspect: "Owner" })
                && !candidates.Where(c => c.IsObject).GroupBy(c => State.Object(c.Object.Value).Owner).Any(g => g.Count() >= slot.Count))
                return false;
            // "Two target creatures controlled by the same player", "… the same opponent", "… different players".
            if (!slot.UpTo && slot.Count > 1 && slot.Selector is ObjectSelector { Filter.With: { } held } && held.OfType<SharedController>().FirstOrDefault()?.Which is ("SamePlayer" or "SameOpponent" or "DifferentPlayers") and var which)
            {
                var theirs = candidates.Where(c => c.IsObject).GroupBy(c => State.Object(c.Object.Value).Controller).ToList();
                if (which == "DifferentPlayers" ? theirs.Count < slot.Count : !theirs.Any(g => g.Count() >= slot.Count && (which == "SamePlayer" || g.Key != player)))
                    return false;
            }
            // "Two target creatures that share no creature types": one that has enough others to go with it.
            if (!slot.UpTo && slot.Count > 1 && slot.Selector is ObjectSelector { Filter.With: { } sharing } && sharing.OfType<ShareAspect>().FirstOrDefault(p => p.Aspect != "Owner")?.Aspect is { } aspect)
            {
                var objects = candidates.Where(c => c.IsObject).Select(c => State.Object(c.Object.Value)).ToList();
                if (!objects.Any(one => objects.Count(other => other.Id != one.Id && Filters.SharesAspect(State, one, other, aspect)) >= slot.Count - 1))
                    return false;
            }
            // "Return two target creature cards from your graveyard to your hand": two different ones, or it can't be cast (601.2c).
            // (Only a spell's one slot of a fixed number: where there are several, one may be a kicked "instead" the cast needn't use.)
            if (!slot.UpTo && slot.Sized is null && slot.Selector is ObjectSelector { UpTo: false, Count: Fixed { Value: > 1 and var needed } } && candidates.Count < needed
                && (slots.Count == 1 || conditionsMet || !OnCondition(source).Contains(slot.Selector)))
                return false;
            // "Target creature an opponent controls … another target creature that player controls": another than the one it's judged by.
            if (reads[index] && TargetSlots.SaysOther(slot.Selector) && chosen.Count > 0)
                candidates = candidates.Where(c => !chosen.Values.Any(x => x.Contains(c))).ToImmutableList();
            var branch = reads.Skip(index + 1).Any(later => later);
            foreach (var candidate in branch ? candidates : candidates.Take(1))
            {
                chosen[slot.Selector] = [candidate];
                if (Fits(index + 1))
                    return true;
            }
            chosen.Remove(slot.Selector);
            return slot.UpTo && (branch || candidates.Count == 0) && Fits(index + 1);
        }
        return Fits(0) && (!slots.Skip(1).Any(s => !s.UpTo && TargetSlots.SaysOther(s.Selector)) || reads.Contains(true) || ApartEnough(slots, player, source, x, conditionsMet));
    }

    /// <summary>What the source's abilities do only on a condition ("if this spell was kicked, … instead").</summary>
    HashSet<object> OnCondition(ObjectId? source) =>
        source is { } id && State.Object(id) is { } from
            ? from.Card.Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).Where(n => n is Conditional or Instead).SelectMany(n => MTGRulesIR.Lowering.NodeWalker.Nodes(n)).ToHashSet<object>(ReferenceEqualityComparer.Instance) : [];

    /// <summary>
    /// Whether there are enough different objects or players for a first target and each "another target" after it (601.2c: Incremental
    /// Growth needs three creatures). One said only on a condition ("if it was kicked, another target creature …") isn't counted, unless
    /// <paramref name="conditionsMet"/>: the slots are those of the spell as it would be cast (PaidForTargets).
    /// </summary>
    bool ApartEnough(List<TargetSlot> slots, PlayerId player, ObjectId? source, int x, bool conditionsMet)
    {
        HashSet<object> onCondition = conditionsMet ? [] : OnCondition(source);
        var apart = slots.Where((s, at) => !s.UpTo && s.Sized is null && s.Selector is ObjectSelector && !onCondition.Contains(s.Selector) && (at == 0 || TargetSlots.SaysOther(s.Selector))).ToList();
        var chosen = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        // (A player stands in the matching under a number no object has.)
        return Assignable(apart.SelectMany(s => Enumerable.Repeat((IReadOnlyList<ObjectId>)TargetSlots.Candidates(s, this, player, source, x, chosen).Select(c => c.IsObject ? c.Object.Value : new ObjectId(-1 - c.Player.Value.Value)).ToList(),
            s.Selector is ObjectSelector { UpTo: false, Count: Fixed { Value: > 1 and var several } } ? several : 1)).ToList(), new HashSet<ObjectId>());
    }

    /// <summary>
    /// Whether a target slot's candidates can depend on the targets chosen before it: its selector names "that player",
    /// a controller or owner of something, "those", or refers back to something. Erring towards yes only costs search.
    /// </summary>
    static bool ReadsEarlierTargets(TargetSlot slot) =>
        MTGRulesIR.Lowering.NodeWalker.Nodes(slot.Selector).Any(node => node is Reference
            or PlayerSelector { Kind: PlayerKind.ThatPlayer or PlayerKind.ControllerOf or PlayerKind.OwnerOf }
            or ObjectSelector { Quantifier: Quantifier.Those }
            // "X target cards from target player's graveyard": the player, a target of its own, chosen first.
            || !ReferenceEquals(node, slot.Selector) && node is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent });

    /// <summary>
    /// Players offered <see cref="TapForMana"/> actions, so they can tap their mana sources by hand before paying; payment spends
    /// the pool first and taps the rest as usual. Off for everyone unless set (agents leave mana to payment).
    /// </summary>
    public ImmutableHashSet<PlayerId> TapsForManaByHand { get; set; } = ImmutableHashSet<PlayerId>.Empty;

    bool CanPayCosts(GameObject source, IReadOnlyList<Cost> costs, PlayerId player, Effect effect = null, bool convoke = false)
    {
        var traits = Characteristics.Of(State, source);
        var asked = ActivationTax(source, costs, effect).Concat(CostsAsPaid(costs, player, source)).Concat(ActivationExtraCosts(source, effect, player)).ToList();
        foreach (var cost in asked)
            switch (cost)
            {
                case TapSelf:
                    if (source.Tapped || traits.IsCreature && source.EnteredThisTurn && !traits.HasKeyword("Haste") && !traits.Cant("ActivateAsThoughHaste"))
                        return false;
                    break;
                case UntapSelf:
                    // (Summoning sickness bars {Q} as it does {T}, 302.6.)
                    if (!source.Tapped || traits.IsCreature && source.EnteredThisTurn && !traits.HasKeyword("Haste") && !traits.Cant("ActivateAsThoughHaste"))
                        return false;
                    break;
                case PayMana mana:
                    if (State.Player(player).Energy < EnergyIn(mana) || !ManaPayment.CanPay(State, player, ActivationCost(source, mana, effect, player), convoke: convoke, purpose: new ManaPayment.Purpose(Activating: source, Ability: effect, TapsItself: costs.Any(c => c is TapSelf), Held: HeldForSacrifice(asked, player, source))))
                        return false;
                    break;
                // "Pay 1 life" as a cost, bare or as "{t}, pay 1 life:" lowers it.
                case PayLife or ActionCost { Action: PayCost { Cost: PayLife } }:
                {
                    var life = cost as PayLife ?? (PayLife)((PayCost)((ActionCost)cost).Action).Cost;
                    var due = Quantities.Evaluate(life.Amount, EffectContext.Snapshot(State, player, source.Id));
                    if (due is null || due > 0 && (State.Player(player).Life < due.Value || CantPayLifeAsCost(player, manaAbility: effect is not null && IsManaEffect(effect))))
                        return false;
                    break;
                }
                // A given ability's "sacrifice {this}", "remove a counter from {this}", "tap {this}": the permanent that gives it.
                case ActionCost { Action: Sacrifice { Objects: var named } } when NamedObject(named) is { } giver:
                    if (giver.Zone != Zone.Battlefield || giver.Controller != player || CantSacrificeAsCost(player, giver))
                        return false;
                    break;
                case ActionCost { Action: RemoveCounters { Objects: var named } remove } when NamedObject(named) is { } giver && remove.Counters.Kind is not null:
                    if (remove.Counters.Count is not Special { Kind: "All" or "AnyNumber" } && giver.CountersOf(remove.Counters.Kind) < ((remove.Counters.Count as Fixed)?.Value ?? 1))
                        return false;
                    break;
                case ActionCost { Action: Tap { Objects: var named } } when NamedObject(named) is { } giver:
                    if (giver.Zone != Zone.Battlefield || giver.Tapped)
                        return false;
                    break;
                // "Sacrifice two other creatures", "sacrifice one or more artifacts", "sacrifice a creature and a swamp" go the
                // general way below, which counts.
                case ActionCost { Action: Sacrifice sacrifice } when SacrificesOne(sacrifice):
                    if (sacrifice.Objects is Self ? source.Zone != Zone.Battlefield || CantSacrificeAsCost(player, source) : !SacrificeCandidates(XUnbound(sacrifice), player, source.Id).Any())
                        return false;
                    break;
                // "Discard a creature card", "discard another card named {this}", "discard two nonland cards with the same name".
                case ActionCost { Action: Discard discard }:
                    // "{X}, discard a card with mana value X": one whose mana value can be paid.
                    if (XInFilter(discard) && costs.OfType<PayMana>().Select(x => ActivationCost(source, x, effect, player)).FirstOrDefault(x => x.X > 0) is { } withX
                        && ManaPayment.MaxX(State, player, withX, new ManaPayment.Purpose(Activating: source, Ability: effect)) is var mostX && ValuesOfX(costs, player, source.Id)?.Any(v => v <= mostX) != true)
                        return false;
                    if (Discardable(discard, player, source.Id) is var discardable
                        // ("Discard your hand": with none in it too.)
                        && (SharedBy(discard) is { } share ? Conditions.MostSharing(discardable, share.Aspect, State) : discardable.Count) < (discard.Count is Variable or Special { Kind: "All" } ? 0 : (discard.Count as Fixed)?.Value ?? 1))
                        return false;
                    break;
                // "{X}, {T}, exile an artifact card with mana value X from your graveyard" (Osgir, the Reconstructor): likewise one that can be paid for.
                case ActionCost { Action: Exile exile } when XInFilter(exile):
                    if (ValuesOfX(costs, player, source.Id) is not { } worths || !worths.Any(v => costs.OfType<PayMana>().Select(x => ActivationCost(source, x, effect, player)).FirstOrDefault(x => x.X > 0) is not { } ofX
                        || v <= ManaPayment.MaxX(State, player, ofX, new ManaPayment.Purpose(Activating: source, Ability: effect, TapsItself: costs.Any(c => c is TapSelf)))))
                        return false;
                    break;
                // "Remove all charge counters", "remove any number of storage counters": payable with none.
                case ActionCost { Action: RemoveCounters { Objects: null or Self } remove } when remove.Counters.Kind is not null:
                    if (remove.Counters.Count is not Special { Kind: "All" or "AnyNumber" } && source.CountersOf(remove.Counters.Kind) < ((remove.Counters.Count as Fixed)?.Value ?? 1))
                        return false;
                    break;
                case DiscardThis discardThis:
                    // "Players can't cycle cards."
                    if (source.Zone != Zone.Hand || discardThis.Cycling && Barred(player, "CycleCards"))
                        return false;
                    break;
                case TapCreaturesWithPower crew:
                    if (CrewCandidates(source, player, crew.Saddle).Sum(x => CrewPower(x, crew)) < crew.Power)
                        return false;
                    break;
                case ActionCost { Action: Exile { Objects: ObjectSelector { Filter: { Qualifiers: { } pqs } } exileSel } } when pqs.Any(q => q is { Vocabulary: "Payable", Quality: "AndPayManaCost" }):
                {
                    var exileCtx = EffectContext.Snapshot(State, player, source.Id);
                    var payable = Resolver.Objects(exileSel, exileCtx)
                        .Select(State.Object).Where(o => o is { Card.NoManaCost: false } && ManaPayment.CanPay(State, player, o.Card.ManaCost)).Any();
                    if (!payable)
                        return false;
                    break;
                }
                // "{t}, tap an untapped artifact or creature you control: add {c}" (Moonsnare Prototype): tapping itself pays the
                // {t}, so the other one is another (it tapped for mana alone).
                case ActionCost { Action: Tap { Objects: ObjectSelector another } } when costs.Any(c => c is TapSelf):
                {
                    var tapCtx = EffectContext.Snapshot(State, player, source.Id);
                    var wanted = another.Quantifier == Quantifier.Count ? another.Count is Variable ? 0 : (another.Count as Fixed)?.Value ?? 1 : 1;
                    if (State.Battlefield.Count(o => o.Id != source.Id && !o.Tapped && Filters.Matches(State, another.Filter, o, player, source.Id, ctx: tapCtx)) < wanted)
                        return false;
                    break;
                }
                // "{q}, untap two tapped blue creatures you control": untapping itself pays the {q}, so the two are others (Crackleburr).
                case ActionCost { Action: MTGRulesIR.Model.Untap { Objects: ObjectSelector resting } } when costs.Any(c => c is UntapSelf):
                {
                    var wanted = resting.Quantifier == Quantifier.Count ? (resting.Count as Fixed)?.Value ?? 1 : 1;
                    if (State.Battlefield.Count(o => o.Id != source.Id && o.Tapped && Filters.Matches(State, resting.Filter, o, player, source.Id, ctx: EffectContext.Snapshot(State, player, source.Id))) < wanted)
                        return false;
                    break;
                }
                case ActionCost { Action: var action }:
                    if (!ActionPayable(action, player, source.Id, 0, activating: true))
                        return false;
                    break;
                // "{3}, {t} or {u}, {t}:", "equip—pay {3} or discard a card": payable when one of them is.
                case CostChoice choice:
                    if (!choice.Options.Any(option => CanPayCosts(source, [option], player, effect, convoke)))
                        return false;
                    break;
                default:
                    return false;
            }
        return true;
    }

    /// <summary>
    /// An activated ability's costs with each choice of costs settled: the one option that can be paid, or the one
    /// <paramref name="player"/> picks among several.
    /// </summary>
    List<Cost> ChooseCostOptions(IReadOnlyList<Cost> costs, GameObject source, PlayerId player, Effect effect, bool convoke)
    {
        var chosen = new List<Cost>();
        foreach (var cost in costs)
        {
            if (cost is not CostChoice choice)
            {
                chosen.Add(cost);
                continue;
            }
            var payable = choice.Options.Where(option => CanPayCosts(source, [option], player, effect, convoke)).ToList();
            if (payable.Count == 0)
                return null;
            var picked = payable.Count == 1 ? payable[0]
                : payable[Math.Clamp(Decide(new ChooseOne(player, "Choose a cost to pay", payable.Select(CostText).ToImmutableList())).Index, 0, payable.Count - 1)];
            chosen.Add(picked);
        }
        return chosen;
    }

    /// <summary>A cost as a player reads it in a choice: "{3}, {T}", "pay 2 life", "discard".</summary>
    internal static string CostText(Cost cost) => KeywordAbilities.CostOf(cost) switch
    {
        CompoundCost compound => string.Join(", ", compound.Parts.Select(CostText)),
        PayMana mana => string.Concat(mana.Symbols).ToUpperInvariant(),
        TapSelf => "{T}",
        UntapSelf => "{Q}",
        PayLife { Amount: Fixed { Value: var life } } => $"pay {life} life",
        PayLife { Amount: Scaled { Base: LifeTotal { Player: PlayerSelector { Kind: PlayerKind.You } }, Factor: "Half", Rounding: var rounding } } => $"pay half your life{(rounding is null ? "" : $", rounded {rounding.ToLowerInvariant()}")}",
        // "Cycling—pay 2 life" (Street Wraith read "Cycling paycost"): the cost the action pays.
        ActionCost { Action: PayCost { Cost: var wrapped } } => CostText(wrapped),
        ActionCost { Action: MTGRulesIR.Model.Sacrifice { Objects: ObjectSelector { Filter: var filter } } } =>
            filter?.Qualifiers?.Any(q => q.Quality == "Land" && q.Negated) == true ? "Sacrifice a nonland permanent"
            : filter?.Kinds is [{ Value: var kind }] ? $"Sacrifice a {kind.ToLowerInvariant()}" : "Sacrifice a permanent",
        ActionCost { Action: MTGRulesIR.Model.Discard { Count: Fixed { Value: var n } } } => n == 1 ? "Discard a card" : $"Discard {n} cards",
        ActionCost { Action: MTGRulesIR.Model.Discard } => "Discard a card",
        PayGenericMana { Amount: var generic } => generic is Fixed { Value: var some } ? $"{{{some}}}" : "{X}",
        // "Equip—pay {3} or remove a counter from this equipment" (Gavel of the Righteous): the ways to pay.
        CostChoice { Options: { Count: > 0 } ways } => string.Join(" or ", ways.Select(CostText).Select((x, i) => i == 0 ? x : char.ToLowerInvariant(x[0]) + x[1..])),
        ActionCost { Action: var action } => ChoiceWords.InWords(action)?.ToLowerInvariant() ?? action.GetType().Name.ToLowerInvariant(),
        var other => other.GetType().Name,
    };

    /// <summary>
    /// "You may pay {0} rather than pay the equip cost of the first equip ability you activate each turn" (as long as its
    /// condition holds, for a static that offers it): free for an equipment's controller until they've activated an equip
    /// ability this turn. Paying nothing is never worse, so the alternative is always taken.
    /// </summary>
    /// <summary>"You may pay {0} rather than pay the power-up cost of the first power-up ability you activate during each of your turns."</summary>
    bool FirstPowerUpFree(GameObject source, Effect effect, PlayerId player) =>
        effect is not null && KeywordCostOffered(player, "PowerUp") is PayMana { Symbols: ["{0}"] } && AbilityIs(_powerUp, source, effect)
        && !State.ThisTurnEventList.OfType<AbilityActivated>().Any(x => x.Item is { Kind: StackKind.Activated, AbilityIndex: >= 0 and var index, Source: { } by } && x.Item.Controller == player
            && (State.Object(by) ?? State.LastKnownOf(by)) is { } used && Characteristics.AbilitiesOf(State, used).ElementAtOrDefault(index + 1) is ActivationLimits limits && limits.Timings.Any(t => t.Kind == "PowerUp"));

    bool FirstEquipFree(GameObject source, Effect effect, PlayerId player)
    {
        if (effect is not Attach { Attachment: Self } || source.Controller != player || !Characteristics.Of(State, source).Subtypes.Contains("Equipment"))
            return false;
        static bool FreeEquip(AlternativeCost alternative) => alternative is { Replaces: "Equip", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null };
        var offered = State.Battlefield.Any(holder => holder.Controller == player && Characteristics.AbilitiesOf(State, holder).Any(ability => ability switch
        {
            AlternativeCost alternative => FreeEquip(alternative),
            StaticAbility { Effect: AlternativeCostOffer { Alternative: var alternative } } standing => FreeEquip(alternative)
                && (standing.While is null || Conditions.Evaluate(standing.While, EffectContext.Snapshot(State, player, holder.Id)) == true),
            _ => false,
        }));
        return offered && !State.ThisTurnEventList.OfType<AbilityActivated>().Any(x => x.Item.Controller == player && x.Item.Source is { } equipment
            && x.Item.Effects.Any(e => e is Attach { Attachment: Self })
            && (State.Object(equipment) ?? State.LastKnownOf(equipment)) is { } equipped && Characteristics.Of(State, equipped).Subtypes.Contains("Equipment"));
    }

    /// <summary>
    /// "You may pay {0} rather than pay the echo cost for permanents you control", "as long as you have seven or more cards in
    /// hand, you may pay {0} rather than pay cycling costs": the cost a permanent <paramref name="player"/> controls offers in
    /// place of a keyword's, while its condition holds; null when none does.
    /// </summary>
    internal Cost KeywordCostOffered(PlayerId player, string keyword)
    {
        foreach (var holder in State.Battlefield.Where(x => x.Controller == player).ToList())
            foreach (var ability in Characteristics.AbilitiesOf(State, holder))
                switch (ability)
                {
                    // "… rather than pay the cycling cost of the first card you cycle each turn".
                    case StaticAbility { Effect: AlternativeCostOffer { Alternative: { Replaces: "FirstCycling", Spells: null, If: null } first } } when keyword == "Cycling"
                        && !State.ThisTurnEventList.OfType<AbilityActivated>().Any(x => x.Item.Controller == player && x.Item.Costs?.Any(c => c is DiscardThis { Cycling: true }) == true):
                        return first.Cost;
                    case StaticAbility { Effect: AlternativeCostOffer { Alternative: { Replaces: "FirstForetelling", Spells: null, If: null } firstForetold } } when keyword == Foretelling
                        && !State.ThisTurnEventList.OfType<KeywordActionTaken>().Any(x => x.Keyword == "Foretell" && x.Player == player):
                        return firstForetold.Cost;
                    case AlternativeCost { Spells: null, If: null } alternative when alternative.Replaces == keyword:
                        return alternative.Cost;
                    case StaticAbility { Effect: AlternativeCostOffer { Alternative: { Spells: null, If: null } offer } } standing when offer.Replaces == keyword
                        && (standing.While is null || Conditions.Evaluate(standing.While, EffectContext.Snapshot(State, player, holder.Id)) == true):
                        return offer.Cost;
                }
        return null;
    }

    /// <summary>
    /// An activated ability's costs as <paramref name="player"/> pays them: with "you may pay {0} rather than pay cycling costs"
    /// standing, a cycling ability's cost is only discarding the card (paying nothing is never worse, so it's always taken).
    /// </summary>
    List<Cost> CostsAsPaid(IReadOnlyList<Cost> costs, PlayerId player, GameObject source = null)
    {
        var flat = Flatten(costs).ToList();
        // "Pay enchanted creature's mana cost: …": that object's mana cost as it is now.
        for (var i = 0; i < flat.Count; i++)
            if (flat[i] is PayManaCostOf { Of: ObjectSelector named } && source is not null
                && Resolver.Objects(named, EffectContext.Snapshot(State, player, source.Id)).Select(State.Object).FirstOrDefault(x => x is not null) is { } owner)
                // (Of what has no mana cost, a token say, one that can't be paid: 118.6.)
                flat[i] = new PayMana([owner.Card.NoManaCost || owner.FaceDown ? "{1000000}" : (owner.Card.ManaCost with { X = 0 }).ToString()]);
            // "Equip {x}, where x is that artifact's mana value": that much generic mana, as the source is now.
            // "Pay 3 life for each velocity counter on this enchantment" (Tornado): that many times.
            else if (flat[i] is ActionCost { Action: PayCost { Cost: PayLife { Amount: Fixed { Value: var life } }, PerEach: { } times } } && source is not null)
                flat[i] = new PayLife(new Fixed(life * Math.Max(0, Quantities.Evaluate(times, EffectContext.Snapshot(State, player, source.Id)) ?? 0)));
            // "Pay {1} for each +1/+1 counter on this creature" (Skeleton Scavengers): it was offered for a single {1}.
            else if (flat[i] is ActionCost { Action: PayCost { Cost: PayMana manaEach, PerEach: { } manaTimes } } && source is not null)
                flat[i] = manaEach with { Symbols = [.. Enumerable.Repeat(manaEach.Symbols, Math.Max(0, Quantities.Evaluate(manaTimes, EffectContext.Snapshot(State, player, source.Id)) ?? 0)).SelectMany(x => x).DefaultIfEmpty("{0}")] };
            else if (flat[i] is PayGenericMana generic && source is not null)
                flat[i] = new PayMana([$"{{{Math.Max(0, Quantities.Evaluate(generic.Amount, EffectContext.Snapshot(State, player, source.Id)) ?? 0)}}}"]);
        return flat.Any(x => x is DiscardThis { Cycling: true }) && KeywordCostOffered(player, "Cycling") is PayMana { Symbols: ["{0}"] }
            ? flat.Where(x => x is DiscardThis).ToList()
            : flat;
    }

    /// <summary>An activated ability's mana cost after "this ability costs {1} less to activate for each …" on its permanent.</summary>
    /// <summary>An ability's X defined by what it targets ("x is twice the mana value of that spell"): no choice, read once they're chosen.</summary>
    static bool XReadsTargets(Effect effect) =>
        effect is LetVariable { Name: "X" or "x", Definition: { } definition } && MTGRulesIR.Lowering.NodeWalker.Nodes(definition).Any(n => n is Reference { Text: "ThatSpell" or "that spell" });

    ManaCost ActivationCost(GameObject source, PayMana mana, Effect effect = null, PlayerId? activator = null, ImmutableList<TargetRef> targets = null)
    {
        var cost = ManaCost.Parse(string.Concat(mana.Symbols.Where(x => !IsEnergy(x))));
        // "Spend only red mana on X".
        if (cost.X > 0 && mana.XColor is { } only && Enum.TryParse<Color>(only, out var paidIn))
            cost = cost with { XColor = paidIn };
        // "Spend only mana of the chosen color to activate this ability."
        if (mana.ChosenColorOnly == true && cost.Generic > 0 && Colors.OfName(source.Chosen("Color")) is { } chosenColor)
            cost = cost with { Generic = 0, Colored = cost.Colored.SetItem(chosenColor, cost.Colored.GetValueOrDefault(chosenColor) + cost.Generic) };
        // "{x}, {t}: draw a card. x is the number of cards in an opponent's hand": x as the ability defines it ("x is twice the mana
        // value of that spell": with its targets chosen).
        if (cost.X > 0 && effect is LetVariable { Name: "X" or "x", Definition: { } definition }
            && (targets is { Count: > 0 } || !XReadsTargets(effect)))
        {
            // "x is the mana value of the exiled card", with no card exiled: an undefined cost, which can't be paid.
            if (definition is CharacteristicOf { Of: ObjectSelector { Filter.With: [Related { Relation: Relation.ExiledWith }] } exiled } && Resolver.Objects(exiled, EffectContext.Snapshot(State, source.Controller, source.Id)).Count == 0)
                cost = cost.WithX(1000000);
            else if (Quantities.Evaluate(definition, new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))
                with { Last = targets is { Count: > 0 } ? targets : null, Affected = targets is { Count: > 0 } ? targets : null }) is { } defined)
                cost = cost.WithX(Math.Max(0, defined));
        }
        if (FirstEquipFree(source, effect, activator ?? source.Controller) || FirstPowerUpFree(source, effect, activator ?? source.Controller))
            cost = ManaCost.Free;
        var reduction = 0;
        var floored = 0;
        // On the permanent as a line of its own, or stated within the ability ("{10}, sacrifice this creature: …. this ability costs {x} less to activate, where x is …").
        foreach (var (modification, condition, variable) in source.Card.Abilities.SelectMany(CostModifications).Concat(effect is null ? [] : CostModifications(effect)))
            {
                if (modification.Spells is not SelfAbility || modification.Action != "Activate")
                    continue;
                // What the cost changes by with these targets chosen ("costs {2} less to activate if it targets a colorless
                // creature", "for each +1/+1 counter on the creature it targets").
                var held = 0;
                int ChangeWith(ImmutableList<TargetRef> aimed)
                {
                    held = 0;
                    var aimedAt = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
                    if (aimed is { Count: > 0 })
                        aimedAt[mana] = aimed;
                    var ctx = new EffectContext(this, source.Controller, source.Id, aimedAt);
                    if (aimed is { Count: > 0 })
                        ctx = ctx with { Last = aimed, Affected = aimed };
                    if (variable is { } let && Quantities.Evaluate(let.Definition, ctx) is { } value)
                        ctx = ctx with { X = value };
                    if (condition is not null && Conditions.Evaluate(condition, ctx) != true || modification.Condition is not null && Conditions.Evaluate(modification.Condition, ctx) != true)
                        return 0;
                    // ("... {x} less, where x is the power of the creature it targets": a negative power is 0 here, 107.1b.)
                    var times = modification.PerEach is null ? 1 : Math.Max(0, Quantities.Evaluate(modification.PerEach, ctx) ?? 0);
                    var amount = ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).WithX(Math.Max(0, ctx.X)).Generic * times;
                    held = times;
                    return modification.Change == "Less" ? amount : -amount;
                }

                // Before targets are chosen, a change that reads them is the one the kindest single target would earn, so a
                // choice that makes the ability affordable counts; the cost is judged again with the targets chosen.
                var readsTargets = targets is null && effect is not null
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(modification).Any(n => n is Targets or Reference { Text: "that creature" or "that permanent" or "it" });
                // "If it targets two creatures you control" can only be so of two targets together.
                if (readsTargets && modification.Condition is Targets { Target: ObjectSelector { Count: Fixed { Value: 2 } } } && TargetSlots.Of([effect]).ToList() is [var firstSlot, var secondSlot, ..])
                {
                    var seconds = TargetSlots.Candidates(secondSlot, this, activator ?? source.Controller, source.Id);
                    reduction += TargetSlots.Candidates(firstSlot, this, activator ?? source.Controller, source.Id).SelectMany(x => seconds.Where(y => !y.Equals(x)).Select(y => ChangeWith([x, y]))).DefaultIfEmpty(0).Max();
                }
                else if (readsTargets && TargetSlots.Of([effect]).FirstOrDefault() is { } aimedSlot)
                    reduction += TargetSlots.Candidates(aimedSlot, this, activator ?? source.Controller, source.Id).Select(x => ChangeWith([x])).DefaultIfEmpty(0).Max();
                else
                    reduction += ChangeWith(targets);
                // "Costs {1}{u} less to activate": the blue mana too, or where there's none to take, a generic one (118.7c).
                if (modification.Change == "Less" && held > 0)
                    foreach (var (color, count) in ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).Colored)
                    {
                        var taken = Math.Min(count * held, cost.Colored.GetValueOrDefault(color));
                        if (taken > 0)
                            cost = cost with { Colored = cost.Colored[color] == taken ? cost.Colored.Remove(color) : cost.Colored.SetItem(color, cost.Colored[color] - taken) };
                        reduction += count * held - taken;
                    }
            }

        // "Activated abilities of creatures you control cost {2} less to activate", "activated abilities of creature cards
        // in your graveyard cost {1} less": statics on the battlefield about the abilities of what their filter names.
        foreach (var holder in State.Battlefield.ToList())
        {
            var traits = Characteristics.Of(State, holder);
            if (traits.LostAbilities)
                continue;
            foreach (var ability in traits.Abilities.OfType<StaticAbility>())
                foreach (var (modification, condition, variable) in CostModifications(ability))
                {
                    if (modification.Action != "Activate" || !ReadsActivationFilter(modification.Spells) || modification.Spells is not ObjectSelector { Filter: { } filter })
                        continue;
                    var ctx = new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                    // "Abilities you activate", "abilities your opponents activate".
                    if (filter.Controller is { Player: { } whose } by && Resolver.Players(State, whose, holder.Controller, holder.Id).Contains(activator ?? source.Controller) == by.Negated)
                        continue;
                    // "The first activated ability of an artifact you activate each turn": none of them activated yet this turn.
                    var first = filter.Qualifiers?.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "First" }) == true;
                    // "Equip abilities", "cycling abilities", "that aren't mana abilities".
                    if (filter.Qualifiers?.Any(q => q.Vocabulary is not ("SpellOrdinal" or "SpellTurnScope") && AbilityIs(q, source, effect) == q.Negated) == true)
                        continue;
                    if (first)
                    {
                        var activating = activator ?? source.Controller;
                        var holders = filter.With?.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.AbilityOf)?.To;
                        bool Held(ObjectId? id) => id is { } known && (State.Object(known) ?? State.LastKnownOf(known)) is { } was && was.Controller == activating
                            && (holders is not ObjectSelector { Filter: { } held } || Filters.Matches(State, held with { Zone = null }, was with { Zone = Zone.Battlefield }, holder.Controller, holder.Id));
                        var aimedAt = (filter.With?.OfType<Targeting>().FirstOrDefault()?.Target as ObjectSelector)?.Filter;
                        if (State.ThisTurnEventList.Any(e => e switch
                            {
                                AbilityActivated done => done.Item.Controller == activating && Held(done.Item.Source)
                                    // "The first activated ability … that targets a creature you control": only such ones count.
                                    && (aimedAt is null || (done.Item.Targets ?? []).Any(x => x.IsObject && (State.Object(x.Object.Value) ?? State.LastKnownOf(x.Object.Value)) is { } hit
                                        && Filters.Matches(State, aimedAt with { Zone = null }, hit, holder.Controller, holder.Id))),
                                ManaAbilityActivated mana => aimedAt is null && Held(mana.Source),
                                TappedForMana tapped => aimedAt is null && Held(tapped.Object),
                                _ => false,
                            }))
                            continue;
                    }
                    var belongs = true;
                    foreach (var with in filter.With ?? [])
                        belongs &= with switch
                        {
                            // "Activated abilities of creatures you control".
                            // (Of "sources with the chosen name": those of a card in a hand or graveyard too.)
                            Related { Relation: Relation.AbilityOf } of => of.To is Self ? source.Id == holder.Id : Resolver.Objects(of.To, ctx).Contains(source.Id)
                                || of.To is ObjectSelector { Filter: { Zone: null, Kinds: [{ Value: nameof(ObjectKind.Source) }] } sources } && Filters.Matches(State, sources, source, holder.Controller, holder.Id, ctx: ctx),
                            // "That target this creature": known once targets are chosen, when the cost is judged again. Before that a reduction
                            // counts where some target there is would earn it, and an increase where every one would (Kopala: "{r}: this
                            // creature gets +1/+0" targets nothing, and was held back for want of {2} more).
                            // (Reconfigure attaches or unattaches: the first of them has the target.)
                            Targeting aimed when targets is null => effect is not null
                                && (effect is ModalEffect { Modes: { } either } && modification.Change == "Less" ? either.SelectMany(m => TargetSlots.Of([m.Effect])) : TargetSlots.Of([effect])).FirstOrDefault() is { } aimSlot
                                && TargetSlots.Candidates(aimSlot, this, activator ?? source.Controller, source.Id).ToList() is { Count: > 0 } choices
                                && choices.Count(x => x.IsObject && State.Object(x.Object.Value) is { } could
                                    && (aimed.Target is Self ? could.Id == holder.Id : aimed.Target is ObjectSelector { Quantifier: Quantifier.Attached } ? could.Id == holder.AttachedTo : aimed.Target is ObjectSelector wanted && Filters.Matches(State, wanted.Filter, could, holder.Controller, holder.Id, ctx: ctx)))
                                    >= (modification.Change == "Less" ? 1 : choices.Count),
                            Targeting { Target: Self } => targets.Any(x => x.IsObject && x.Object == holder.Id),
                            // "Equip abilities you activate that target enchanted creature": the one the aura is on.
                            Targeting { Target: ObjectSelector { Quantifier: Quantifier.Attached } } => targets.Any(x => x.IsObject && x.Object == holder.AttachedTo),
                            Targeting { Target: ObjectSelector at } => targets.Any(x => x.IsObject && State.Object(x.Object.Value) is { } hit && Filters.Matches(State, at.Filter, hit, holder.Controller, holder.Id, ctx: ctx)),
                            _ => false,
                        };
                    if (!belongs)
                        continue;
                    if (variable is { } let && Quantities.Evaluate(let.Definition, ctx) is { } value)
                        ctx = ctx with { X = value };
                    if (condition is not null && Conditions.Evaluate(condition, ctx) != true || modification.Condition is not null && Conditions.Evaluate(modification.Condition, ctx) != true)
                        continue;
                    var times = modification.PerEach is null ? 1 : Math.Max(0, Quantities.Evaluate(modification.PerEach, ctx) ?? 0);
                    var amount = ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).WithX(Math.Max(0, ctx.X)).Generic * times;
                    if (modification is { AtLeastOne: true, Change: "Less" })
                        floored += amount;
                    else
                        reduction += modification.Change == "Less" ? amount : -amount;
                }
        }
        cost = cost.AdjustGeneric(-reduction);
        // "This effect can't reduce the mana in that cost to less than one mana": what those take off leaves one, if there was any.
        if (floored > 0 && cost.ManaValue > 0)
            cost = cost.AdjustGeneric(-Math.Min(floored, Math.Min(cost.Generic, cost.ManaValue - 1)));
        // A power-up ability: "reduce the cost by its mana cost if it entered this turn" - colour for colour, and what
        // the cost has no colour for comes off its generic mana.
        if (effect is not null && AbilityIs(_powerUp, source, effect) && State.ThisTurnEventList.OfType<ZoneMoved>().Any(x => x.Object == source.Id && x.To == Zone.Battlefield))
        {
            var printed = source.Card.ManaCost;
            var generic = printed.Generic + printed.Colorless + printed.Snow;
            var colored = cost.Colored.ToBuilder();
            var hybrid = cost.Hybrid;
            foreach (var (color, amount) in printed.Colored)
            {
                var taken = Math.Min(amount, colored.GetValueOrDefault(color));
                if (taken > 0)
                    colored[color] -= taken;
                generic += amount - taken;
            }
            // ({1}{G/U} off {4}{G/U}, Brawn: the hybrid symbol as one of its colors, the one the cost has.)
            foreach (var either in printed.Hybrid)
                if (hybrid.FindIndex(x => x.Intersect(either).Any()) is var same and >= 0)
                    hybrid = hybrid.RemoveAt(same);
                else if (either.FirstOrDefault(x => colored.GetValueOrDefault(x) > 0, (Color)(-1)) is >= 0 and var had)
                    colored[had]--;
                else
                    generic++;
            cost = (cost with { Colored = colored.Where(x => x.Value > 0).ToImmutableDictionary(), Hybrid = hybrid }).AdjustGeneric(-generic);
        }
        // "You may spend mana as though it were mana of any color" / "white mana as though it were red mana".
        cost = ApplySpendRules(cost, activator ?? source.Controller, null, source);
        return cost;
    }

    static readonly Qualifier _powerUp = new("PowerUp", Vocabulary: "AbilityWord");

    /// <summary>
    /// Whether "… abilities … cost {2} less to activate" names its abilities in a way the engine reads: whose they are
    /// ("you activate"), of what ("of creatures you control"), their kind ("equip", "cycling", "ninjutsu", "boast",
    /// "exhaust", "that aren't mana abilities") and what they target.
    /// </summary>
    /// <summary>
    /// "Activated abilities cost {2} more to activate" (Suppression Field, Kopala, Oppressive Rays) for an ability with no mana in its cost
    /// ("{t}: destroy target tapped creature"): a cost of no mana, which <see cref="ActivationCost"/> then raises. Without it nothing was
    /// added, there being no mana to add to. Paid first, while the source is still what the tax speaks of (Gloom, Seal of Cleansing). (A loyalty ability's is asked for where that is activated.)
    /// </summary>
    IEnumerable<Cost> ActivationTax(GameObject source, IReadOnlyList<Cost> costs, Effect effect) =>
        effect is null || costs.Any(x => x is PayMana)
            || !State.Battlefield.Any(holder => Characteristics.Of(State, holder).Abilities.OfType<StaticAbility>().SelectMany(CostModifications)
                .Any(x => x.Modification is { Action: "Activate", Change: not "Less", ExtraCost: null, Spells: ObjectSelector }))
            ? [] : [_noMana];

    /// <summary>Additional non-mana activation costs (e.g. Brutal Suppression: "activated abilities of nontoken Rebels cost an additional 'Sacrifice a land' to activate").</summary>
    List<Cost> ActivationExtraCosts(GameObject source, Effect effect, PlayerId activator)
    {
        List<Cost> extras = [];
        foreach (var holder in State.Battlefield)
        {
            var ctx = EffectContext.Snapshot(State, holder.Controller, holder.Id);
            foreach (var stat in Characteristics.Of(State, holder).Abilities.OfType<StaticAbility>())
            {
                if (stat.While is not null && Conditions.Evaluate(stat.While, ctx) != true)
                    continue;
                if (stat.Effect is not CostModification { Action: "Activate", ExtraCost: { } extra, Spells: ObjectSelector { Filter: { } filter } } mod)
                    continue;
                if (filter.Controller is { Relation: "Activate" or "Control", Player: { } whose } && !Resolver.Players(whose, ctx).Contains(activator))
                    continue;
                if (filter.Qualifiers?.Any(q => q.Vocabulary is not ("SpellOrdinal" or "SpellTurnScope") && AbilityIs(q, source, effect) == q.Negated) == true)
                    continue;
                var belongs = true;
                foreach (var with in filter.With ?? [])
                    belongs &= with switch
                    {
                        Related { Relation: Relation.AbilityOf } of => of.To is Self ? source.Id == holder.Id : Resolver.Objects(of.To, ctx).Contains(source.Id),
                        _ => true,
                    };
                if (!belongs)
                    continue;
                if (mod.Condition is not null && Conditions.Evaluate(mod.Condition, ctx) != true)
                    continue;
                // Drought: as many swamps as there are black symbols in the ability's activation costs.
                if (PerBlackSymbol(mod))
                {
                    var activated = Characteristics.AbilitiesOf(State, source).OfType<ActivatedAbility>().FirstOrDefault(a => ReferenceEquals(a.Effect, effect));
                    var symbols = activated?.Costs.OfType<PayMana>().Sum(m => BlackSymbols(ManaCost.Parse(string.Concat(m.Symbols)))) ?? 0;
                    if (symbols == 0)
                        continue;
                    var sacrifice = (Sacrifice)((ActionCost)extra).Action;
                    extra = new ActionCost(sacrifice with { Objects = ((ObjectSelector)sacrifice.Objects) with { Quantifier = Quantifier.Count, Count = new Fixed(symbols) } });
                }
                extras.Add(extra);
            }
        }
        return extras;
    }

    public static bool ReadsActivationFilter(Selector abilities) =>
        abilities is ObjectSelector { Filter: { } filter }
        && filter.Kinds?.Any(x => x.Value == nameof(ObjectKind.Ability)) == true
        && filter.Controller is null or { Relation: "Activate" or "Control" }
        && (filter.Qualifiers ?? []).All(q => q switch
        {
            { Vocabulary: "AbilityCategory", Quality: "Activated" or "Loyalty", Negated: false } => true,
            { Vocabulary: "AbilityCategory" or "AbilityKindWord", Quality: "Mana" } => true,
            { Vocabulary: "Keyword", Quality: "Equip" or "Cycling" or "Ninjutsu" or "Boast" or "Exhaust", Negated: false } => true,
            { Vocabulary: "AbilityWord", Quality: "PowerUp", Negated: false } => true,
            { Vocabulary: "SpellOrdinal", Quality: "First", Negated: false } or { Vocabulary: "SpellTurnScope", Quality: "EachTurn", Negated: false } => true,
            _ => false,
        })
        && (filter.With ?? []).All(x => x is Related { Relation: Relation.AbilityOf } or Targeting { Target: Self or ObjectSelector });

    static readonly PayMana _noMana = new([]);

    /// <summary>The mana a permanent being tapped for mana has made so far, while standing changes to it are pending; null otherwise.</summary>
    List<ManaAdded> _produced;

    /// <summary>
    /// Whether "{keyword} costs … cost {2} less" is a rule the engine reads where that keyword's cost is paid: flashback
    /// as the spell is cast, morph as the permanent is turned face up, buyback as it's added to the spell.
    /// </summary>
    public static bool KeywordCostRead(CostModification modification) =>
        modification is
        {
            Action: "Pay", PerEach: null, Condition: null,
            Spells: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Ability) }], With: null or { Count: 0 }, Zone: null, Qualifiers: [{ Vocabulary: "Keyword", Negated: false, Quality: "Flashback" or "Morph" or "Buyback" or "Plot" or "Dash" or "Unlock" or Foretelling }] } },
        };

    /// <summary>The keyword a rule about the {2} paid to foretell a card names ("foretelling cards from your hand costs {1} less"), as against the foretell cost a foretold card is later cast for.</summary>
    public const string Foretelling = "Foretelling";

    /// <summary>The activation limit of "only your opponents may activate this ability".</summary>
    public const string OpponentsOnly = "OpponentsOnly";

    /// <summary>"Only the controller of the enchanted creature may activate this ability."</summary>
    public const string EnchantedControllerOnly = "EnchantedControllerOnly";

    /// <summary>"Only this creature's owner may activate this ability."</summary>
    public const string OwnerOnly = "OwnerOnly";

    /// <summary>"Only you may activate this ability", of one a spell gives a creature: its keyword is the player's number, known as it is given.</summary>
    public const string GiverOnly = "GiverOnly";

    bool ControlsEnchanted(GameObject aura, PlayerId player) => aura.AttachedTo is { } host && State.Object(host) is { Zone: Zone.Battlefield } on && on.Controller == player;

    /// <summary>The generic mana the cost of <paramref name="keyword"/> changes by for <paramref name="payer"/> under the standing rules about that keyword's costs (more is positive).</summary>
    internal int KeywordCostChange(PlayerId payer, string keyword)
    {
        var change = 0;
        foreach (var (effect, holder) in Characteristics.ActiveStatics(State))
        {
            if (effect is not CostModification { Spells: ObjectSelector { Filter: { } filter } } modification || !KeywordCostRead(modification) || filter.Qualifiers[0].Quality != keyword)
                continue;
            // "Costs you pay", "costs your opponents pay".
            if (filter.Controller is { Player: { } whose } by && Resolver.Players(State, whose, holder.Controller, holder.Id).Contains(payer) == by.Negated)
                continue;
            var amount = ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).Generic;
            change += modification.Change == "Less" ? -amount : amount;
        }
        return change;
    }

    /// <summary>A keyword's cost as <paramref name="payer"/> pays it: its mana changed by the standing rules about that keyword's costs.</summary>
    internal Cost KeywordCostFor(Cost cost, PlayerId payer, string keyword) =>
        cost is not null && KeywordAbilities.CostOf(cost) is PayMana mana && KeywordCostChange(payer, keyword) is var change and not 0
            ? new PayMana([ManaCost.Parse(string.Concat(mana.Symbols)).AdjustGeneric(change).ToString()])
            : cost;

    /// <summary>Whether a "may activate … twice each turn rather than only once" rule is one the engine reads: loyalty, boast, or power-up abilities.</summary>
    public static bool TwiceRead(ActivateTwice rule) =>
        rule.Abilities is ObjectSelector { Filter: { Qualifiers: [{ Vocabulary: "AbilityCategory", Quality: "Loyalty", Negated: false }] or [{ Vocabulary: "Keyword", Quality: "Boast", Negated: false }] or [{ Vocabulary: "AbilityWord", Quality: "PowerUp", Negated: false }] } filter }
        && (filter.With ?? []).All(x => x is Related { Relation: Relation.AbilityOf });

    /// <summary>How many times <paramref name="player"/> may activate abilities of <paramref name="kind"/> ("Loyalty", "Boast", "PowerUp") on <paramref name="source"/>.</summary>
    int ExtraActivationsAllowed(PlayerId player, GameObject source, string kind)
    {
        bool Fits(ActivateTwice rule, GameObject holder, PlayerId controller)
        {
            if (controller != player || !TwiceRead(rule) || rule.Abilities is not ObjectSelector { Filter: { } filter })
                return false;
            if (filter.Qualifiers?.Any(q => q.Quality == kind && !q.Negated) != true)
                return false;
            var of = (filter.With ?? []).OfType<Related>().ToList();
            if (of.Count == 0)
                return holder.Id == source.Id || (kind == "Loyalty" && !holder.Card.Abilities.Any(x => x is LoyaltyAbility));
            var ctx = new EffectContext(this, controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            return of.All(x => x.To is Self ? source.Id == holder.Id : Resolver.Objects(x.To, ctx).Contains(source.Id));
        }

        var extra = 0;
        // "One of its loyalty abilities once this turn as though none … have been activated" (The Chain Veil): one more for each time it was said.
        var more = 0;
        foreach (var (effect, holder) in Characteristics.ActiveStatics(State))
            if (effect is ActivateTwice { OneMore: false } rule && Fits(rule, holder, holder.Controller))
                extra++;
        foreach (var held in State.Temporary)
            if (held.Standing && held.Abilities is { Count: > 0 } && held.ActiveIn(State) && State.Object(held.Target) is { } holder)
                foreach (var ability in held.Abilities.OfType<StaticAbility>())
                    if (ability.Effect is ActivateTwice rule && Fits(rule, holder, held.WhileController ?? holder.Controller))
                        _ = rule.OneMore ? more++ : extra++;
        // "Twice rather than once" (Loyalty / Boast) caps at 2; "an additional time" (PowerUp) adds per instance.
        return kind == "PowerUp" ? 1 + extra : (extra > 0 ? 2 : 1) + more;
    }

    /// <summary>How many times <paramref name="player"/> may activate loyalty abilities of <paramref name="source"/> each turn: once, or twice under a rule that says so.</summary>
    /// <summary>"Planeswalkers' loyalty abilities you activate cost an additional [+1] to activate": how much loyalty more, over what the ability says.</summary>
    int LoyaltyCostMore(PlayerId player) =>
        State.Battlefield.Where(x => x.Controller == player && !x.FaceDown && x.Card.Abilities.Count > 0).SelectMany(x => Characteristics.AbilitiesOf(State, x)).OfType<StaticAbility>()
            .Sum(x => x.Effect is CostModification change && LoyaltyMore(change) is { } more ? more : 0);

    /// <summary>The loyalty a "cost an additional [+1] to activate" adds; null for any other change to a cost.</summary>
    public static int? LoyaltyMore(CostModification change) =>
        change is { Action: "ActivateLoyalty", Change: "More", Spells: null, Amount.Symbols: [['[', '+', .. var more, ']']] } && int.TryParse(more, out var value) ? value : null;

    int LoyaltyActivationsAllowed(PlayerId player, GameObject source) => ExtraActivationsAllowed(player, source, "Loyalty");

    /// <summary>What a spell is recorded as cast with when life paid for one of its Phyrexian mana symbols.</summary>
    public const string PhyrexianLifePaid = "PhyrexianLifePaid";

    /// <summary>Whether a "may activate … any time you could cast an instant" rule is one the engine reads: its abilities are named by kind and by whose they are.</summary>
    public static bool AnyTimeRead(ActivateAnyTime rule) =>
        ReadsActivationFilter(rule.Abilities) && rule.Abilities is ObjectSelector { Filter: { } filter } && (filter.With ?? []).All(x => x is Related { Relation: Relation.AbilityOf });

    /// <summary>
    /// Whether <paramref name="player"/> may activate the ability of <paramref name="source"/> with this effect any time
    /// they could cast an instant: a permanent's standing rule ("you may activate equip abilities any time you could cast
    /// an instant", "you may activate loyalty abilities of Teferi on any player's turn any time you could cast an
    /// instant"), or one a spell set up for the turn.
    /// </summary>
    bool ActivatesAnyTime(PlayerId player, GameObject source, Effect effect)
    {
        bool Fits(ActivateAnyTime rule, GameObject holder, PlayerId controller)
        {
            if (controller != player || !AnyTimeRead(rule) || rule.Abilities is not ObjectSelector { Filter: { } filter })
                return false;
            if (filter.Qualifiers?.Any(q => AbilityIs(q, source, effect) == q.Negated) == true)
                return false;
            var of = (filter.With ?? []).OfType<Related>().ToList();
            // "Her loyalty abilities": a planeswalker speaking of loyalty abilities means its own.
            if (of.Count == 0)
                return holder.Id == source.Id || !holder.Card.Abilities.Any(x => x is LoyaltyAbility);
            var ctx = new EffectContext(this, controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            return of.All(x => x.To is Self ? source.Id == holder.Id : Resolver.Objects(x.To, ctx).Contains(source.Id));
        }

        foreach (var holder in State.Battlefield.Concat(State.Emblems))
        {
            if (holder.Controller != player || holder.FaceDown)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, holder).OfType<StaticAbility>())
                if (ability.Effect is ActivateAnyTime rule && Fits(rule, holder, holder.Controller)
                    && (ability.While is null || Conditions.Evaluate(ability.While, new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) == true))
                    return true;
        }
        foreach (var held in State.Temporary)
            if (held.Standing && held.Abilities is { Count: > 0 } && held.ActiveIn(State) && State.Object(held.Target) is { } holder)
                foreach (var ability in held.Abilities.OfType<StaticAbility>())
                    if (ability.Effect is ActivateAnyTime rule && Fits(rule, holder, held.WhileController ?? holder.Controller))
                        return true;
        return false;
    }

    /// <summary>
    /// The effect of a mana ability, if it has no targets: mana added ("add {g} for each elf"), or that first and then
    /// something more ("add {c}{c}. this land deals 2 damage to you", "… if there are no mining counters on it, sacrifice it").
    /// </summary>
    public static bool IsManaEffect(Effect effect) =>
        effect is AddMana or LetVariable { Effect: AddMana } or ForEachOf { Effect: AddMana } or DoubleMana or AddNotedMana
        // (An ability with a target is no mana ability, rule 605.1a: "target player adds two mana of any one color".)
        || effect is PlayerDoes { Player: not PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent }, Effect: var inner } && IsManaEffect(inner)
        // ("Any number of target players each lose 2 life …. You add {b}{b} and draw a card", Priest of Forgotten Gods: with no target chosen either.)
        || effect is Sequence { Steps: { } steps } && steps.Any(IsManaEffect) && !TargetSlots.Of([effect]).Any()
        // "Add {c}. If you control an urza's mine and an urza's power-plant, add {c}{c}{c} instead" (Urza's Tower), read as
        // a choice of the two.
        // "Add one mana of that color unless any player pays {1}" (Rhystic Cave).
        || effect is UnlessPaid { Effect: AddMana }
        || effect is Conditional { Then: var then, Else: var otherwise } && IsManaEffect(then) && (otherwise is null || IsManaEffect(otherwise));

    /// <summary>
    /// Whether an activated ability is a mana ability: not one that moves cards to or from a library (605.1a), by its cost ("{t}, mill a card: add {c}")
    /// or its effect ("add {u}{b}. draw a card"). That one uses the stack.
    /// </summary>
    public static bool IsManaAbility(ActivatedAbility ability)
    {
        return IsManaEffect(ability.Effect) && !ability.Costs.Any(x => x is ActionCost { Action: var paid } && MovesLibraryCards(paid)) && !MovesLibraryCards(ability.Effect);

        static bool MovesLibraryCards(Effect effect) => effect is MTGRulesIR.Model.Draw or Mill || effect is Sequence { Steps: { } steps } && steps.Any(MovesLibraryCards);
    }

    /// <summary>A mana ability without a target (605.1a), what "unless they're mana abilities" lets be activated.</summary>
    static bool OfMana(Ability ability) => ability is ActivatedAbility activated && IsManaAbility(activated) && !TargetSlots.Of([activated.Effect]).Any();

    /// <summary>Whether the ability of <paramref name="source"/> with this effect is of the kind a qualifier names.</summary>
    bool AbilityIs(Qualifier kind, GameObject source, Effect effect)
    {
        if (kind.Vocabulary == "AbilityCategory" && kind.Quality == "Activated")
            return true;
        var abilities = Characteristics.AbilitiesOf(State, source).Concat(source.Card.Abilities).ToList();
        if (kind.Quality == "Mana")
            return abilities.Select(x => x is ZoneAbility there ? there.Ability : x).OfType<ActivatedAbility>().FirstOrDefault(x => ReferenceEquals(x.Effect, effect)) is { } itself ? IsManaAbility(itself) : IsManaEffect(effect);
        if (kind.Quality == "Loyalty")
            return abilities.Any(x => x is LoyaltyAbility loyalty && ReferenceEquals(loyalty.Effect, effect));
        var at = abilities.FindIndex(x => (x is ZoneAbility zoned ? zoned.Ability : x) is ActivatedAbility activated && ReferenceEquals(activated.Effect, effect));
        if (at < 0)
            return false;
        var ability = (ActivatedAbility)(abilities[at] is ZoneAbility inZone ? inZone.Ability : abilities[at]);
        return kind.Quality switch
        {
            "Cycling" => Flatten(ability.Costs).Any(x => x is DiscardThis { Cycling: true }),
            "Equip" => effect is Attach { Attachment: Self } && Characteristics.Of(State, source).Subtypes.Contains("Equipment"),
            "Ninjutsu" => effect is NinjutsuEnter,
            "Boast" or "Exhaust" or "PowerUp" => at + 1 < abilities.Count && abilities[at + 1] is ActivationLimits limits && limits.Timings.Any(x => x.Kind == kind.Quality),
            _ => false,
        };
    }

    /// <summary>Storied on a permanent: its controller has an enduring story for the rest of the game once they control three or more artifacts, legendaries and/or sagas.</summary>
    bool Storied()
    {
        var changed = false;
        foreach (var player in State.PlayersInGame.Where(p => !State.Player(p).EnduringStory).ToList())
        {
            var mine = State.Battlefield.Where(x => x.Controller == player).ToList();
            if (!mine.Any(x => x.Card.Keywords.Contains("Storied")))
                continue;
            var storied = mine.Select(x => Characteristics.Of(State, x)).Count(x => x.Types.Contains("Artifact") || x.Supertypes?.Contains("Legendary") == true || x.Subtypes.Contains("Saga"));
            if (storied >= 3)
            {
                Emit(new DesignationGained(player, "EnduringStory"));
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>The untapped creatures besides the vehicle that could crew it.</summary>
    IEnumerable<GameObject> CrewCandidates(GameObject vehicle, PlayerId player, bool saddle = false) =>
        State.Battlefield.Where(x => x.Controller == player && x.Id != vehicle.Id && !x.Tapped && Characteristics.Of(State, x) is { IsCreature: true } traits
            // "Enchanted creature can't attack, block, or crew vehicles."
            && (saddle || !traits.Cant("CrewVehicles")));

    /// <summary>A creature's power as it crews or saddles: its power, and more where it "crews vehicles as though its power were 2 greater".</summary>
    int CrewPower(GameObject creature, TapCreaturesWithPower cost)
    {
        // "This creature crews Vehicles using its toughness rather than its power."
        bool Covers(string action) => action == "SaddlesAndCrews" || action == (cost.Saddle ? "Saddles" : "Crews");
        var traits = Characteristics.Of(State, creature);
        var power = traits.Abilities.Any(x => x is StaticAbility { Effect: CrewsUsingToughness { Objects: null or Self } uses, While: null } && Covers(uses.Action)) ? traits.Toughness : traits.Power;
        foreach (var ability in Characteristics.AbilitiesOf(State, creature))
            if (ability is StaticAbility { Effect: CrewsAsThoughPowerGreater { Objects: null or Self } greater, While: null }
                && (greater.Action == "SaddlesAndCrews" || greater.Action == (cost.Saddle ? "Saddles" : "Crews")))
                power += Quantities.Evaluate(greater.Amount, EffectContext.Snapshot(State, creature.Controller, creature.Id)) ?? 0;
        return power;
    }

    /// <summary>The alternative index that marks casting with flashback.</summary>
    const int Flashback = -2;

    /// <summary>The alternative index that marks casting for a madness cost.</summary>
    const int MadnessCast = -4;

    /// <summary>The madness cost a card was given in the hand, kept on it in exile for casting it.</summary>
    const string MadnessCostChoice = "MadnessCost";

    /// <summary>A card's flashback cost, if it has flashback.</summary>
    static Cost FlashbackCost(CardDefinition card) => KeywordCost(card, "Flashback");

    /// <summary>
    /// A card's flashback cost: its own, or what it was given with ("that card gains flashback {0} until end of turn instead"),
    /// or its mana cost when flashback was given to it ("the flashback cost is equal to its mana cost").
    /// </summary>
    Cost FlashbackCostOf(GameObject card) =>
        // "Cards in graveyards lose all abilities": its own flashback with them.
        Characteristics.Of(State, card) is { LostAbilities: true } traits && !traits.HasKeyword("Flashback") ? null :
        FlashbackCost(card.Card) ?? (Characteristics.Of(State, card).HasKeyword("Flashback")
            ? GrantedInZone(State, card).Where(x => x.Keyword == "Flashback").Select(x => x.Cost).FirstOrDefault(x => x is not null) ?? ItsManaCost(card.Card)
            : null);

    /// <summary>A cost "equal to its mana cost": none for a card with no mana cost (Ancestral Vision), which can't pay it (rule 118.6).</summary>
    static PayMana ItsManaCost(CardDefinition card) => card.NoManaCost ? null : new PayMana([card.ManaCost.ToString()]);

    /// <summary>A card's harmonize cost: its own, or its mana cost when harmonize was given to it ("its harmonize cost is equal to its mana cost").</summary>
    Cost HarmonizeCostOf(GameObject card) =>
        KeywordCost(card.Card, "Harmonize") ?? (Characteristics.Of(State, card).HasKeyword("Harmonize")
            ? GrantedInZone(State, card).Where(x => x.Keyword == "Harmonize").Select(x => x.Cost).FirstOrDefault(x => x is not null) ?? ItsManaCost(card.Card)
            : null);

    /// <summary>"You may cast this spell as though it had flash if you pay {2} more to cast it": the extra, if the card says so.</summary>
    /// <summary>"You may cast this spell as though it had flash if you behold a dragon as an additional cost to cast it": that cost.</summary>
    static Cost FlashExtraCost(CardDefinition card) =>
        card.Abilities.Select(a => a switch
        {
            SpellAbility { Effect: Optional { Effect: CastAsThoughFlash { Spells: null or Self, ExtraCost: { } extra } } } => extra,
            SpellAbility { Effect: CastAsThoughFlash { Spells: null or Self, ExtraCost: { } extra } } => extra,
            StaticAbility { Effect: CastAsThoughFlash { Spells: null or Self, ExtraCost: { } extra }, While: null } => extra,
            _ => null,
        }).FirstOrDefault(x => x is not null);

    static PayMana PaidFlashExtra(CardDefinition card) =>
        card.Abilities.Select(a => a switch
        {
            SpellAbility { Effect: Optional { Effect: CastAsThoughFlash { Spells: null or Self, Extra: { } extra } } } => extra,
            // On a permanent card the line is a static of the card's own (CardDefinition.AsStatic).
            StaticAbility { Effect: CastAsThoughFlash { Spells: null or Self, Extra: { } extra }, While: null } => extra,
            _ => null,
        }).FirstOrDefault(x => x is not null);

    /// <summary>Whether <paramref name="player"/> could cast a sorcery now: their main phase, with the stack empty.</summary>
    bool SorceryTimingNow(PlayerId player) => player == State.ActivePlayer && State.IsMainPhase && State.StackIsEmpty;

    /// <summary>The cost a keyword of <paramref name="card"/> names ("madness {1}{r}"), if it has that keyword.</summary>
    public static Cost KeywordCost(CardDefinition card, string keyword) =>
        CardFacts.KeywordCosts(card).GetValueOrDefault(keyword);

    static bool IsEnergy(string symbol) => symbol.Equals("{e}", StringComparison.OrdinalIgnoreCase);

    /// <summary>How many energy counters a cost's symbols ask for ("pay {e}{e}").</summary>
    static int EnergyIn(PayMana mana) => mana.Symbols.Count(IsEnergy);

    static IEnumerable<Cost> Flatten(IEnumerable<Cost> costs) =>
        costs.SelectMany(x => x switch
        {
            CompoundCost compound => Flatten(compound.Parts),
            // "Pay {e}{e}, exile this:": the energy as a cost's symbols, checked and paid as such.
            ActionCost { Action: PayCost { Cost: PayMana energy, PerEach: null } } when energy.Symbols.Count > 0 && energy.Symbols.All(IsEnergy) => [energy],
            _ => [KeywordAbilities.CostOf(x)],
        });

    /// <summary>Whether a sacrifice cost takes one permanent ("sacrifice a creature") and not a number of them ("sacrifice two other creatures").</summary>
    /// <summary>The one object a reference names by its id ("#object:12": a given ability's "{this}", the permanent giving it).</summary>
    GameObject NamedObject(Selector selector) =>
        selector is Reference { Binding: { } binding } && binding.StartsWith(CardDefinition.ObjectBindingPrefix, StringComparison.Ordinal)
        && int.TryParse(binding.AsSpan(CardDefinition.ObjectBindingPrefix.Length), out var id) ? State.Object(new ObjectId(id)) : null;

    static bool SacrificesOne(Sacrifice sacrifice) =>
        sacrifice.Objects is not (ObjectSelector { Quantifier: Quantifier.Count, Count: not (null or Fixed { Value: 1 }) } or Union);

    /// <summary>
    /// The cards in hand a discard cost may take: "discard a creature card", "discard another card named {this}" (any
    /// card where the cost names none).
    /// </summary>
    /// <remarks>"A card with mana value X": of that <paramref name="x"/>, or while none is chosen (null) whatever some X would let it take.</remarks>
    List<GameObject> Discardable(Discard discard, PlayerId player, ObjectId source, int? x = null)
    {
        var ctx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), X: x ?? 0);
        var filter = x is null ? XUnbound(discard.Filter) : discard.Filter;
        return State.InZone(Zone.Hand, player).Where(o => filter is null || Resolver.PoolMatches(filter, o, ctx)).ToList();
    }

    /// <summary>"Discard two nonland cards with the same name": what the cards discarded must have in common.</summary>
    static ShareAspect SharedBy(Discard discard) => discard.Filter?.With?.OfType<ShareAspect>().FirstOrDefault();

    /// <summary>
    /// <paramref name="count"/> of <paramref name="candidates"/> that have an aspect in common ("two cards with the same
    /// name"), chosen one at a time: each offered only if it shares it with those chosen before, the first only if enough
    /// do. Fewer when there aren't enough.
    /// </summary>
    internal List<ObjectId> ChooseSharing(PlayerId player, IReadOnlyList<ObjectId> candidates, int count, string aspect, string verb = "Discard")
    {
        List<ObjectId> picked = [];
        bool Alike(ObjectId a, ObjectId b) => State.Object(a) is { } one && State.Object(b) is { } two && Filters.SharesAspect(State, one, two, aspect);
        for (var k = 0; k < count; k++)
        {
            var open = candidates.Where(id => !picked.Contains(id) && picked.All(p => Alike(p, id))
                && (k > 0 || candidates.Count(other => other == id || Alike(id, other)) >= count)).Select(TargetRef.Of).ToImmutableList();
            if (open.Count == 0)
                break;
            var answer = Decide(new ChooseTargets(player, verb, open, 1, 1)).Targets;
            picked.Add((answer?.Where(open.Contains).Select(x => x.Object).FirstOrDefault() ?? open[0].Object).Value);
        }
        return picked;
    }

    /// <summary>A sacrifice cost whose filter names X ("a creature you control with mana value X", Sidisi): X is announced.</summary>
    static bool XInFilter(Sacrifice sacrifice) => XInFilter((sacrifice.Objects as ObjectSelector)?.Filter);

    /// <summary>"Discard a card with mana value X" (Kozilek, the Great Distortion): likewise.</summary>
    static bool XInFilter(Discard discard) => discard.Count is not Variable && XInFilter(discard.Filter);

    static bool XInFilter(ObjectFilter filter) => filter?.With?.OfType<CharacteristicBound>().Any(b => b.Value is Variable { Name: "X" or "x" }) == true;

    static ObjectFilter XUnbound(ObjectFilter filter) =>
        XInFilter(filter) ? filter with { With = filter.With.Where(w => w is not CharacteristicBound { Value: Variable { Name: "X" or "x" } }).ToList() } : filter;

    /// <summary>The Xs that something could be sacrificed or discarded for, where a cost's filter names X; null where none does.</summary>
    List<int> ValuesOfX(IEnumerable<Cost> costs, PlayerId player, ObjectId source)
    {
        var actions = costs.OfType<ActionCost>().Select(x => x.Action).ToList();
        var could = actions.OfType<Sacrifice>().FirstOrDefault(XInFilter) is { } sacrifice ? SacrificeCandidates(XUnbound(sacrifice), player, source)
            : actions.OfType<Discard>().FirstOrDefault(XInFilter) is { } discard ? Discardable(discard, player, source)
            : actions.OfType<Exile>().FirstOrDefault(XInFilter) is { } exile ? ExiledForX(exile, player, source) : null;
        return could?.Select(o => o.ManaValue).Distinct().Order().ToList();
    }

    /// <summary>The cost with its X bound taken out: what could be sacrificed for some X.</summary>
    static Sacrifice XUnbound(Sacrifice sacrifice) =>
        XInFilter(sacrifice) && sacrifice.Objects is ObjectSelector selector ? sacrifice with { Objects = selector with { Filter = XUnbound(selector.Filter) } } : sacrifice;

    IEnumerable<GameObject> SacrificeCandidates(Sacrifice sacrifice, PlayerId player, ObjectId source, int x = 0)
    {
        var ctx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), X: x);
        if (sacrifice.Objects is ObjectSelector selector)
            return State.Battlefield.Where(x => x.Controller == player && HeldBy(source, selector, x) && Filters.Matches(State, selector.Filter, x, player, source, selector.Other ? source : null, ctx: ctx) && !CantSacrificeAsCost(player, x));
        return [];
    }

    /// <summary>Takes a legal action for <paramref name="player"/> outside the priority loop (tools and tests).</summary>
    public void Take(LegalAction action, PlayerId player) => Perform(action, player, new DecisionResponse());

    void Perform(LegalAction action, PlayerId player, DecisionResponse response)
    {
        switch (action)
        {
            // As payment taps a source: the same events, so "whenever this is tapped for mana" and pain riders happen alike.
            case TapForMana tap when ManaPayment.Sources(State, player).FirstOrDefault(x => x.Id == tap.Source) is { } source:
                Emit(new Tapped(source.Id));
                if (source.LifeCost > 0 && !LifePaymentReplaced(player, source.LifeCost))
                    Emit(new LifeChanged(player, -source.LifeCost, "cost"));
                Emit(new TappedForMana(source.Id, player));
                foreach (var made in source.Own(tap.Color).GroupBy(x => x))
                    Emit(new ManaAdded(player, made.Key, made.Count(), source.Id));
                Emit(new ManaAbilityResolved(source.Id, source.Own(tap.Color).Count()));
                if (source.RiderFor(tap.Color) is { } rider)
                    WithTheMana(rider, player, source.Id);
                return;
            case UndoManaTap undo:
                Undo(undo, player);
                return;
            case PlayLand land:
                // A modal card's back-face land is played as that face.
                if (land.Back && State.Object(land.Card) is { Transformed: false, Card.Back: not null })
                    Emit(new Transformed(land.Card));
                var playedFrom = State.Object(land.Card)?.Zone ?? Zone.Hand;
                // "Once during each of your turns, you may play a land or cast a spell from among …": a land played under the permission uses it.
                var landPermission = playedFrom is not (Zone.Hand or Zone.Battlefield or Zone.Stack) ? PermissionFor(land.Card, player) : null;
                var landOnce = landPermission?.Once;
                var landOneOf = landPermission is { OneOf: true, Source: { } landGranter } ? landGranter : (ObjectId?)null;
                // "Each land played this way enters tapped."
                MoveToZone(land.Card, Zone.Battlefield, player, tapped: landPermission?.LandsEnterTapped == true);
                Emit(new LandPlayed(player, land.Card, playedFrom));
                if (landOnce is { } usedBy)
                {
                    Emit(new ChoiceRecorded(usedBy, landPermission.OnceForLands ? LandPermissionUsed : PermissionUsed, State.Turn.ToString()));
                    GainAsPlayed(usedBy, land.Card, player);
                }
                if (landOneOf is { } landRevoking)
                    Emit(new PermissionRevoked(landRevoking, landPermission.Grant, landPermission.Left - 1));
                return;
            case CastSpell { Alternative: SuspendCast } suspend:
                Suspend(suspend.Card, player);
                return;
            case CastSpell { Alternative: PlotExile } plot:
                Plot(plot.Card, player);
                return;
            case CastSpell { Alternative: ForetellExile } foretell:
                Foretell(foretell.Card, player);
                return;
            case CastSpell { Alternative: PreparedCopyCast } prepared:
                CastPreparedCopy(prepared.Card, player, prepared.MaxX);
                return;
            case CastSpell cast:
            {
                // A permission good once each turn is used by the spell cast under it.
                var once = OncePermissionsOf(cast, player).Distinct().ToList();
                // "If that spell would be put into your graveyard, exile it instead": what the permission carries to the spell.
                var spellRider = RiderOf(cast, player);
                // "You may play one of the exiled cards": the others go once one is cast.
                var permitted = State.Object(cast.Card) is { Zone: not (Zone.Hand or Zone.Battlefield or Zone.Stack) } ? PermissionOf(cast, player) : null;
                var oneOf = permitted is { OneOf: true, Source: { } granter } ? granter : (ObjectId?)null;
                // "For each nonland card type, you may cast a spell of that type from among the exiled cards": the type it's cast as.
                var perType = cast.Free && cast.Alternative is -1 or BackFaceCast && FaceOf(cast) is { } typed && PermissionOf(cast, player) is { PerCardType: true, Source: { } typeGranter }
                    ? (Prompt: CastPerType(typeGranter), Types: TypesLeft(State, typeGranter, player, typed))
                    : ByPermission(cast) && FaceOf(cast) is { Zone: Zone.Graveyard } buried && PermissionOf(cast, player) is { PerPermanentTypeOf: { } eachType }
                    ? (Prompt: CastPerType(eachType), Types: TypesLeft(State, eachType, player, buried, permanents: true)) : default;
                _offered = true;
                try { Cast(cast.Card, player, cast.MaxX, cast.Free, cast.Alternative); }
                finally { _offered = false; }
                if (perType.Types is { Count: > 0 } castAs && State.Object(cast.Card) is { Zone: Zone.Stack })
                    Emit(new ChoiceMade(player, perType.Prompt, castAs.Count == 1 ? castAs[0] : castAs[Math.Clamp(Decide(new ChooseOne(player, "Cast it as a spell of which type?", castAs)).Index, 0, castAs.Count - 1)]));
                if (oneOf is { } revoking && State.Object(cast.Card) is { Zone: Zone.Stack })
                    Emit(new PermissionRevoked(revoking, permitted.Grant, permitted.Left - 1));
                if (State.Object(cast.Card) is { Zone: Zone.Stack })
                    foreach (var used in once)
                    {
                        Emit(new ChoiceRecorded(used, PermissionUsed, State.Turn.ToString()));
                        GainAsPlayed(used, cast.Card, player);
                    }
                RideSpell(cast.Card, player, spellRider, null);
                return;
            }
            case TurnFaceUp turn:
                TurnUp(turn.Permanent, pay: true);
                return;
            case UnlockDoor unlock:
                Unlock(unlock.Room, unlock.Back, player);
                return;
            case EndEffect end:
                EndEffectByPaying(end.Permanent, player);
                return;
            case PayBeforehand beforehand:
                Pay(beforehand, player);
                return;
            case TakeCompanion companion:
                Take(companion, player);
                return;
            case IgnoreSearchTax tax when SearchTaxes(player).Any(x => x.Id == tax.Source):
                PaySearchTax(tax.Source, player);
                return;
            case ActivateAbility activate:
                Activate(activate.Source, activate.Index, player);
                return;
        }
    }

    /// <summary>"If you do, it gains '…'": what <paramref name="granter"/> gives a permanent played under its permission (PlayedThisWayGains).</summary>
    void GainAsPlayed(ObjectId granter, ObjectId played, PlayerId player)
    {
        if (State.Object(granter) is not { } giver)
            return;
        foreach (var gains in giver.Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<PlayedThisWayGains>())
            Interpreter.Execute(new GrantAbility(new PinnedTargets([TargetRef.Of(played)]), gains.Ability),
                new EffectContext(this, player, granter, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
    }

    void Activate(ObjectId source, int index, PlayerId player)
    {
        var obj = State.Object(source);
        if (obj is null)
            return;
        var found = Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index);
        if (found is ZoneAbility { Ability: var fromZone } zoneAbility && zoneAbility.Zone == obj.Zone)
            found = fromZone;

        if (found is LoyaltyAbility loyalty)
        {
            var more = LoyaltyCostMore(player);
            var change = ((loyalty.Change as Fixed)?.Value ?? 0) + more;
            // "[−X]: exile each permanent with mana value x or less …" (Ugin): X chosen now, up to the loyalty it has; it was
            // activated for X = 0, removing nothing and exiling nothing.
            var loyaltyX = 0;
            if (loyalty.Change is Negated { Of: Variable })
            {
                var most = Math.Max(0, obj.CountersOf("loyalty") + more);
                loyaltyX = Math.Clamp(Decide(new ChooseNumber(player, "Choose X (loyalty to remove)", 0, most, source)).Number, 0, most);
                change = more - loyaltyX;
            }
            var (loyaltyEffect, loyaltyBindings) = ResolveModes(loyalty.Effect, player, source: source);
            var loyaltySlots = TargetSlots.Of([loyaltyEffect]).ToList();
            var loyaltyTargets = ChooseTargetsFor(loyaltySlots, player, source, loyaltyX, xChosen: loyalty.Change is Negated { Of: Variable }, flagbearers: true, cancelable: _takingAction);
            if (loyaltyTargets is null)
                return;
            var loyaltyCounts = _lastTargetCounts;
            if (ActivationCost(obj, _noMana, loyalty.Effect, player, loyaltyTargets) is { IsFree: false } tax && !Pay(player, tax, purpose: new ManaPayment.Purpose(Activating: obj)))
                return;
            // The loyalty cost is paid as a cost, not put by an effect ("if an effect would put one or more counters …" doesn't see it).
            if (change != 0)
                AsCost(() => { Emit(new CountersChanged(source, "loyalty", change)); return true; });
            var loyaltyItem = new StackItem(State.NextStackId, player, source, StackKind.Activated, [loyaltyEffect], loyaltyTargets, loyaltyX, Description: $"{obj.Card.Name} [{change:+#;-#;0}]", AbilityIndex: index, Bindings: loyaltyBindings, TargetCounts: loyaltyCounts)
                { SourceOncePaid = State.Object(source)?.ZoneChangeCount ?? -1 };
            Emit(new AbilityActivated(WithShares(loyaltyItem)));
            return;
        }

        if (found is not ActivatedAbility ability)
            return;
        // "{3}, {t} or {u}, {t}:": the costs chosen are the ones paid from here on.
        if (ability.Costs.Any(x => x is CostChoice))
        {
            var convokeChoice = Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits cc && cc.Timings.Any(t => t.Kind == "Convoke");
            if (ChooseCostOptions(ability.Costs, obj, player, ability.Effect, convokeChoice) is not { } settled)
                return;
            ability = ability with { Costs = settled };
        }

        var (effect, bindings) = ResolveModes(ability.Effect, player, source: source);
        // "{X}, {T}: this creature deals X damage to target creature": X is chosen as the ability is activated, as
        // much as can be paid for at most (an X the ability defines is no choice: ActivationCost has filled it in).
        var x = 0;
        var xInCost = false;
        var convoke = Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits cl && cl.Timings.Any(t => t.Kind == "Convoke");
        var costsPaid = ActivationTax(obj, ability.Costs, ability.Effect).Concat(CostsAsPaid(ability.Costs, player, obj)).Concat(ActivationExtraCosts(obj, ability.Effect, player)).ToList();
        if (!XReadsTargets(ability.Effect) && costsPaid.OfType<PayMana>().Select(mana => ActivationCost(obj, mana, ability.Effect, player, [])).FirstOrDefault(cost => cost.X > 0) is { } open)
        {
            xInCost = true;
            var minX = Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits xl && xl.Timings.Any(t => t.Kind == "XCantBeZero") ? 1 : 0;
            var most = ManaPayment.MaxX(State, player, open, new ManaPayment.Purpose(Activating: obj, Ability: ability.Effect, TapsItself: ability.Costs.Any(c => c is TapSelf), Held: HeldForSacrifice(costsPaid, player, obj)));
            // "{x}…, exile x creature cards from your graveyard": no more than there are cards to exile.
            most = Math.Min(most, MostXOf(costsPaid, player, obj) ?? most);
            if (most < minX)
                return;
            // "{X}, discard a card with mana value X" (Knollspine Invocation): one of the mana values there are.
            var discarded = ValuesOfX(costsPaid, player, source)?.Where(v => v >= minX && v <= most).ToList();
            if (discarded is { Count: 0 })
                return;
            if (most > 0)
            {
                if (AskForX(new ChooseNumber(player, "Choose X", discarded?[0] ?? minX, discarded?[^1] ?? most, obj.Id)) is not { } wanted)
                    return;
                x = Math.Clamp(wanted, minX, most);
            }
            if (discarded is not null)
                x = discarded.OrderBy(v => Math.Abs(v - x)).First();
        }
        // "Sacrifice a creature you control with mana value X: return target creature card with mana value X plus 1"
        // (Sidisi, Regent of the Mire): X is announced, one of the mana values of what could be sacrificed, before the target.
        else if (ValuesOfX(costsPaid, player, source) is { } possible)
        {
            xInCost = true;
            var xSlots = TargetSlots.Of([effect]).ToList();
            var values = possible.Where(v => xSlots.Count == 0 || TargetsAvailable(xSlots, player, source, v)).ToList();
            if (values.Count == 0)
                return;
            var asked = values.Count == 1 ? values[0] : Decide(new ChooseNumber(player, "Choose X (the mana value of what you'll give up)", values[0], values[^1])).Number;
            x = values.OrderBy(v => Math.Abs(v - asked)).First();
        }
        else if (costsPaid.OfType<ActionCost>().Select(c => c.Action).OfType<Discard>().FirstOrDefault(d => d.Count is Variable) is { } discardX)
        {
            xInCost = true;
            var most = Discardable(discardX, player, source).Count;
            x = most > 0 ? Math.Clamp(Decide(new ChooseNumber(player, "Choose X", 0, most, obj.Id)).Number, 0, most) : 0;
        }
        // "{w}{u}{u}, {t}, pay x {e}: draw x cards", "{t}, tap x untapped artifacts you control: …": no more than there is to pay
        // with, and one there are targets for ("destroy target nonland permanent with mana value x").
        else if (MostXOf(costsPaid, player, obj) is { } mostX)
        {
            xInCost = true;
            var xSlots = TargetSlots.Of([effect]).ToList();
            var leastX = Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits nonzero && nonzero.Timings.Any(t => t.Kind == "XCantBeZero") ? 1 : 0;
            var values = Enumerable.Range(leastX, Math.Max(0, mostX + 1 - leastX)).Where(v => xSlots.Count == 0 || TargetsAvailable(xSlots, player, source, v)).ToList();
            if (values.Count == 0)
                return;
            var asked = values.Count == 1 ? values[0] : Decide(new ChooseNumber(player, "Choose X", values[0], values[^1], obj.Id)).Number;
            x = values.OrderBy(v => Math.Abs(v - asked)).First();
        }
        var slots = TargetSlots.Of([effect]).ToList();
        var targets = ChooseTargetsFor(slots, player, source, x, xChosen: xInCost, flagbearers: true, cancelable: _takingAction);
        if (targets is null)
            return;
        var targetCounts = _lastTargetCounts;

        List<TargetRef> paid = [];
        Dictionary<string, ImmutableList<TargetRef>> costBindings = [];
        ImmutableHashSet<Color> spentColors = null;
        ManaPool spentToActivate = null;
        ImmutableList<ManaOrigin> spentFromToActivate = null;
        var lifePaid = 0;
        var paymentStart = _log.Count;
        var prevCraft = _activatingCraft;
        _activatingCraft = obj.Card.Keywords.Contains("Craft") && ability.Effect is ChangeZone { States: ["Transformed"] };
        try
        {
        foreach (var cost in costsPaid)
            switch (cost)
            {
                case TapSelf:
                    Emit(new Tapped(source));
                    break;
                case UntapSelf:
                    Emit(new Untapped(source));
                    break;
                case PayMana mana:
                    if (EnergyIn(mana) is > 0 and var energy)
                        Emit(new EnergyChanged(player, -energy));
                    if (!Pay(player, ActivationCost(obj, mana, ability.Effect, player, targets ?? []).WithX(x), convoke: convoke, purpose: new ManaPayment.Purpose(Activating: obj, Ability: ability.Effect, TapsItself: ability.Costs.Any(c => c is TapSelf), Held: HeldForSacrifice(costsPaid, player, obj, x))))
                        return;
                    spentColors = (spentColors ?? []).Union(_lastSpent.Colored.Where(c => c.Value > 0).Select(c => c.Key));
                    spentToActivate = spentToActivate is null ? _lastSpent : With(spentToActivate, _lastSpent);
                    spentFromToActivate = (spentFromToActivate ?? []).AddRange(_lastSpentFrom ?? []);
                    lifePaid += LastLifeForMana;
                    break;
                case PayLife life:
                    if (Quantities.Evaluate(life.Amount, EffectContext.Snapshot(State, player, source) with { X = x }) is > 0 and var due)
                    {
                        ChangeLife(player, -due, "cost");
                        lifePaid += due;
                    }
                    break;
                case ActionCost { Action: Sacrifice { Objects: Self } }:
                    Sacrifice(player, source);
                    paid.Add(TargetRef.Of(source));
                    break;
                // A given ability's "sacrifice {this}", "remove a counter from {this}", "tap {this}": the permanent that gives it.
                case ActionCost { Action: Sacrifice { Objects: var named } } when NamedObject(named) is { } giver:
                    Sacrifice(player, giver.Id);
                    paid.Add(TargetRef.Of(giver.Id));
                    break;
                case ActionCost { Action: RemoveCounters { Objects: var named } remove } when NamedObject(named) is { } giver && remove.Counters.Kind is not null:
                {
                    var have = giver.CountersOf(remove.Counters.Kind);
                    var taken = remove.Counters.Count switch
                    {
                        Special { Kind: "All" } => have,
                        Special { Kind: "AnyNumber" } => have == 0 ? 0 : Math.Clamp(Decide(new ChooseNumber(player, $"Remove how many {remove.Counters.Kind} counters", 0, have)).Number, 0, have),
                        _ => (remove.Counters.Count as Fixed)?.Value ?? 1,
                    };
                    if (taken > 0)
                        Emit(new CountersChanged(giver.Id, remove.Counters.Kind, -taken));
                    Emit(new ChoiceRecorded(source, CountersRemoved, taken.ToString()));
                    break;
                }
                case ActionCost { Action: Tap { Objects: var named } } when NamedObject(named) is { } giver:
                    Emit(new Tapped(giver.Id));
                    paid.Add(TargetRef.Of(giver.Id));
                    break;
                case ActionCost { Action: Sacrifice sacrifice } when SacrificesOne(sacrifice):
                {
                    var candidates = SacrificeCandidates(sacrifice, player, source, x).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var chosen = candidates.Count == 1 ? candidates : Decide(new ChooseTargets(player, "Sacrifice", candidates, 1, 1) { Paying = new CostPayment(sacrifice, source, targets) }).Targets?.Where(candidates.Contains).ToImmutableList() ?? [];
                    // A cost is paid in full: an answer naming none of them (an empty pick, a cancel the choice doesn't allow)
                    // still sacrifices one (Siege-Gang Commander's ability went ahead with no goblin sacrificed).
                    if (chosen.Count == 0)
                        chosen = candidates.Take(1).ToImmutableList();
                    if (chosen.FirstOrDefault(x => x.IsObject) is { IsObject: true } pick)
                    {
                        Sacrifice(player, pick.Object.Value);
                        paid.Add(pick);
                        if (sacrifice.Objects is ObjectSelector { Binding: { } sacBinding })
                            costBindings[sacBinding] = [pick];
                    }
                    break;
                }
                case ActionCost { Action: Discard discard }:
                {
                    var discardable = Discardable(discard, player, source, x);
                    // "Discard your hand" (Lion's Eye Diamond): every card, no choice.
                    var count = discard.Count is Special { Kind: "All" } ? discardable.Count : discard.Count is Variable ? x : (discard.Count as Fixed)?.Value ?? 1;
                    var hand = discardable.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var chosen = discard.Count is Special { Kind: "All" } ? hand
                        : discard.AtRandom ? hand.OrderBy(_ => Rng.Next()).Take(count).ToImmutableList()
                        : SharedBy(discard) is { } share ? ChooseSharing(player, discardable.Select(x => x.Id).ToList(), count, share.Aspect).Select(TargetRef.Of).ToImmutableList()
                        : Decide(new ChooseTargets(player, "Discard", hand, count, count)).Targets?.Where(hand.Contains).Distinct().ToImmutableList() ?? hand.Take(count).ToImmutableList();
                    // (Likewise in full: too few named, the rest of the count from what's left.)
                    if (chosen.Count < count)
                        chosen = chosen.AddRange(hand.Except(chosen).Take(count - chosen.Count));
                    foreach (var card in chosen.Where(x => x.IsObject).Take(count).ToList())
                    {
                        Discard(player, card.Object.Value);
                        paid.Add(card);
                    }
                    if (discard.AtRandom && chosen.Count > 0)
                        TakesAChance(player, "discard");
                    break;
                }
                // "Tap any number of untapped creatures you control other than this creature with total power 10 or greater" (Mossbridge Troll).
                case ActionCost { Action: Tap { Objects: ObjectSelector tapping } } when AtLeastInAll(tapping) is not null:
                    foreach (var tapped in ChooseWorth(tapping, new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x), "Tap creatures with total power"))
                    {
                        Emit(new Tapped(tapped));
                        paid.Add(TargetRef.Of(tapped));
                    }
                    break;
                // "Tap an untapped creature you control": chosen among the untapped ones (an effect's "tap a creature" may pick any).
                case ActionCost { Action: Tap { Objects: ObjectSelector { Quantifier: not Quantifier.Target } tapping } }:
                {
                    var tapCtx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x);
                    var count = tapping.Quantifier == Quantifier.Count ? Quantities.Evaluate(tapping.Count, tapCtx) ?? 1 : 1;
                    var untapped = Resolver.Candidates(tapping.Filter, tapCtx)
                        .Where(o => o.Zone == Zone.Battlefield && !o.Tapped && HeldBy(source, tapping, o) && Filters.Matches(State, tapping.Filter, o, player, source, tapping.Other ? source : null, ctx: tapCtx))
                        .Select(o => TargetRef.Of(o.Id)).ToImmutableList();
                    var chosen = tapping.Filter?.With?.OfType<ShareAspect>().FirstOrDefault() is { } alike
                        ? ChooseSharing(player, untapped.Select(x => x.Object.Value).ToList(), count, alike.Aspect, "Tap").Select(TargetRef.Of).ToImmutableList()
                        : untapped.Count <= count ? untapped : Decide(new ChooseTargets(player, "Tap", untapped, count, count)).Targets ?? untapped.Take(count).ToImmutableList();
                    foreach (var tapped in chosen.Where(x => x.IsObject).Take(count).ToList())
                    {
                        Emit(new Tapped(tapped.Object.Value));
                        paid.Add(tapped);
                    }
                    break;
                }
                case ActionCost { Action: RemoveCounters { Objects: null or Self } remove } when remove.Counters.Kind is not null:
                {
                    // "Remove all …" takes every one; "any number of …" as many as the player chooses; "for each counter
                    // removed this way" reads what was taken (Game.CountersRemoved).
                    var have = obj.CountersOf(remove.Counters.Kind);
                    var taken = remove.Counters.Count switch
                    {
                        Special { Kind: "All" } => have,
                        // "Remove one or more dream counters: add that much {c}" (Rasputin, the Oneiromancer; Arcee, Sharpshooter): one was taken, unasked.
                        Special { Kind: "OneOrMore" } => have <= 1 ? have : Math.Clamp(Decide(new ChooseNumber(player, $"Remove how many {remove.Counters.Kind} counters", 1, have)).Number, 1, have),
                        Special { Kind: "AnyNumber" } => have == 0 ? 0 : Math.Clamp(Decide(new ChooseNumber(player, $"Remove how many {remove.Counters.Kind} counters", 0, have)).Number, 0, have),
                        Variable => Math.Min(x, have),
                        _ => (remove.Counters.Count as Fixed)?.Value ?? 1,
                    };
                    if (taken > 0)
                        Emit(new CountersChanged(source, remove.Counters.Kind, -taken));
                    Emit(new ChoiceRecorded(source, CountersRemoved, taken.ToString()));
                    break;
                }
                case ActionCost { Action: Exile { Objects: ObjectSelector { Filter: { Qualifiers: { } pqs } } exileSel } } when pqs.Any(q => q is { Vocabulary: "Payable", Quality: "AndPayManaCost" }):
                {
                    var exileCtx = EffectContext.Snapshot(State, player, source);
                    var payable = Resolver.Objects(exileSel, exileCtx)
                        .Select(State.Object).Where(o => o is { Card.NoManaCost: false } && ManaPayment.CanPay(State, player, o.Card.ManaCost))
                        .Select(o => TargetRef.Of(o.Id)).ToImmutableList();
                    if (payable.Count == 0)
                        return;
                    var picked = payable.Count == 1 ? payable[0]
                        : (Decide(new ChooseTargets(player, "Exile a card and pay its mana cost", payable, 1, 1)).Targets?.FirstOrDefault(payable.Contains) ?? payable[0]);
                    if (!picked.IsObject || State.Object(picked.Object.Value) is not { } chosenCard)
                        return;
                    if (!Pay(player, chosenCard.Card.ManaCost))
                        return;
                    MoveToZone(chosenCard.Id, Zone.Exile);
                    paid.Add(picked);
                    break;
                }
                case ActionCost { Action: var action }:
                {
                    // "Remove a +1/+1 counter or a charge counter from a permanent you control" (Ion Storm): only what can be paid is chosen.
                    if (action is ChoiceOf either && either.Options.Where(o => ActionPayable(o, player, source, x)).ToList() is { Count: > 0 } payableOnes && payableOnes.Count < either.Options.Count)
                        action = payableOnes.Count == 1 ? payableOnes[0] : either with { Options = payableOnes };
                    // "Exile x creature cards from your graveyard": the x chosen as it's activated.
                    var costCtx = AsCost(() => Interpreter.Execute(action, new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x)), new CostPayment(action, source, targets));
                    paid.AddRange(costCtx.Affected ?? costCtx.Last ?? []);
                    // "Untap a tapped land an opponent controls: add one mana of any type that land could produce": the cost's own names carry over.
                    foreach (var (name, bound) in costCtx.Binds)
                        costBindings[name] = bound;
                    // "{6}, roll a d8: monstrosity x, where x is the result": fixed as it's paid, whatever is rolled before it resolves.
                    if (action is RollDice)
                        x = LastDieRoll;
                    break;
                }
                case DiscardThis discarding:
                    _beingCycled = discarding.Cycling ? source : null;
                    Discard(player, source);
                    _beingCycled = null;
                    paid.Add(TargetRef.Of(source));
                    break;
                case TapCreaturesWithPower crew:
                {
                    // The player's choice of which to tap; by default (and to make up what the choice falls short of) those that
                    // can't attack this turn first (summoning sick), then the strongest.
                    var crewing = CrewCandidates(obj, player, crew.Saddle).OrderByDescending(x => x.EnteredThisTurn && !Characteristics.Of(State, x).HasKeyword("Haste"))
                        .ThenByDescending(x => CrewPower(x, crew)).ToList();
                    var picked = new List<GameObject>();
                    if (crewing.Count > 1)
                    {
                        var options = crewing.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                        var named = Decide(new ChooseTargets(player, $"{CrewPrompt}{(crew.Saddle ? "saddle" : "crew")} (total power {crew.Power})", options, 1, options.Count, source)).Targets ?? [];
                        picked.AddRange(crewing.Where(x => named.Contains(TargetRef.Of(x.Id))));
                    }
                    // "Any number of creatures": all those named, though fewer would do.
                    foreach (var other in crewing.Except(picked).Where(x => CrewPower(x, crew) > 0).ToList())
                        if (picked.Sum(x => CrewPower(x, crew)) < crew.Power)
                            picked.Add(other);
                    foreach (var creature in picked)
                    {
                        var assassin = Characteristics.Of(State, State.Object(creature.Id) ?? creature).IsOfNamedType("Assassin");
                        Emit(new Tapped(creature.Id));
                        Emit(new Crewed(creature.Id, obj.Id, crew.Saddle, assassin));
                    }
                    Emit(new BecameCrewed(obj.Id, crew.Saddle));
                    break;
                }
            }
        }
        finally { _activatingCraft = prevCraft; }
        // "The exiled cards used to craft it": each material marked with the crafted card as it will be once returned
        // (exiled now, it comes back with one more zone change), read by Quantities.CraftMaterials.
        if (obj.Card.Keywords.Contains("Craft") && ability.Effect is ChangeZone { States: ["Transformed"] } && State.Object(source) is { } crafting)
            foreach (var material in paid.Where(x => x.IsObject && x.Object.Value != source).Select(x => x.Object.Value).Distinct())
                Emit(new ChoiceRecorded(material, CraftedInto, $"{source.Value}:{crafting.ZoneChangeCount + 1}"));
        // What the costs took, for "the sacrificed creature's power", "the discarded card's mana value".
        bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItems(costBindings).SetItem("#cost", paid.ToImmutableList());

        // "You may discard this card any time you could cast an instant" (Circling Vultures): a cost for nothing is a special action, not an ability, and doesn't use the stack.
        if (effect is Sequence { Steps.Count: 0 } && obj.Zone == Zone.Hand)
            return;

        // A mana ability doesn't use the stack ("add {g} for each elf" is one too, and "add one mana of any color. if there are
        // no mining counters on this land, sacrifice it"); "spend this mana only to …" after it restricts what it made.
        if (Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits { Timings: var onlyOnce } && onlyOnce.Any(t => t.Kind == nameof(TimingKind.Once)))
            Emit(new ChoiceRecorded(source, ActivatedOnceKey(index), "1"));
        if (Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(index + 1) is ActivationLimits used && used.Timings.Any(x => x.Kind is "Exhaust" or "PowerUp"))
        {
            var prevUses = int.TryParse(obj.Chosen($"Exhausted:{index}"), out var parsedPrev) ? parsedPrev : 0;
            Emit(new ChoiceRecorded(source, $"Exhausted:{index}", (prevUses + 1).ToString()));
        }
        // "Remove any number of charge counters: it deals that much damage": what the cost took is "that much".
        int? removedByCost = ability.Costs.Any(x => x is ActionCost { Action: RemoveCounters { Objects: null or Self } }) && int.TryParse(State.Object(source)?.Chosen(CountersRemoved), out var removed) ? removed : null;
        if (IsManaAbility(ability with { Effect = effect }) && targets.Count == 0)
        {
            // "Add {r}. When you do, this creature deals 1 damage to each opponent" (Rubble Rouser): the mana now, the rest a trigger that waits.
            var reflexive = effect is Sequence { Steps: { } written } ? written.OfType<WhenDone>().Where(x => x.If is null).ToList() : [];
            if (reflexive.Count > 0)
                effect = new Sequence([.. ((Sequence)effect).Steps.Except(reflexive)]);
            var hasTap = Flatten(ability.Costs).Any(c => c is TapSelf);
            var manaStart = _log.Count;
            Emit(new ManaAbilityActivated(source, index, hasTap));
            // A permanent tapped for mana: "whenever a land is tapped for mana" sees it, and what it makes is changed by the
            // standing rules about that ("it produces {b} instead of any other type", "twice as much of that mana").
            var tappedFor = ability.Costs.Any(x => x is TapSelf);
            var changes = tappedFor ? ManaPayment.ProductionChanges(State, obj, player) : [];
            if (tappedFor)
                Emit(new TappedForMana(source, player));
            if (changes.Count > 0)
                _produced = [];
            List<ManaAdded> held;
            try
            {
                // (With the X its cost was paid for: "{1}, remove x storage counters from this land: add x mana …" made none.)
                Interpreter.Execute(effect, new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x, bindings.ToDictionary()) { LastAmount = removedByCost ?? 0 });
            }
            finally
            {
                held = _produced;
                _produced = null;
            }
            if (held is not null)
            {
                foreach (var other in held.Where(x => x.Player != player))
                    Emit(other);
                var made = held.Where(x => x.Player == player).SelectMany(x => Enumerable.Repeat(x.Color, x.Amount)).ToList();
                var (options, amount, mixed) = ManaPayment.Changed(changes, made.Distinct().ToList(), made.Count, made.Distinct().Count() > 1 ? made : null);
                // "Mana of a color of your choice": the color is chosen as it's made (and so is which of two changes applies last).
                var one = options.Count > 1 && mixed is null
                    ? options[Math.Clamp(Decide(new ChooseOne(player, "Choose a color", options.Select(x => x?.ToString() ?? "Colorless").ToImmutableList())).Index, 0, options.Count - 1)]
                    : options.FirstOrDefault();
                foreach (var group in (mixed ?? Enumerable.Repeat(one, made.Count == 0 ? 0 : amount)).GroupBy(x => x))
                    Emit(new ManaAdded(player, group.Key, group.Count(), source));
            }
            var abilities = Characteristics.AbilitiesOf(State, State.Object(source) ?? obj);
            if (index + 1 < abilities.Count && abilities[index + 1] is StaticAbility { Effect: ManaRestriction restriction })
                RestrictRecentMana(player, restriction, source);
            Emit(new ManaAbilityResolved(source, _log.Skip(manaStart).OfType<ManaAdded>().Where(x => x.Player == player).Sum(x => x.Amount)));
            foreach (var then in reflexive)
                TriggerReflexively(then.Effect, new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x, bindings.ToDictionary()));
            return;
        }

        var item = new StackItem(State.NextStackId, player, source, StackKind.Activated, [effect], targets, x, Description: $"{obj.Card.Name}: {AbilityWords(ability, effect)}", Costs: ability.Costs.ToImmutableList(), AbilityIndex: index, Bindings: bindings, TargetCounts: targetCounts,
            Amount: removedByCost,
            SpentColors: spentColors, SpentToActivate: spentToActivate, SpentFromToActivate: spentFromToActivate is { Count: > 0 } ? spentFromToActivate : null,
            // (An artifact sacrificed for mana along the way isn't among what the ability's own costs took.)
            LifePaid: lifePaid, SacrificedToActivate: _log.Skip(paymentStart).OfType<Sacrificed>().Select(x => x.Object).Distinct().Count(x => paid.Contains(TargetRef.Of(x))))
            { SourceOncePaid = State.Object(source)?.ZoneChangeCount ?? -1 };
        item = WithShares(item);
        RememberLinked(item, obj);
        // "Whenever you waterbend": an ability whose cost has waterbend {n}.
        if (ability.Costs.Any(c => c is KeywordCost { Keyword.Keyword: "Waterbend" } || c is CompoundCost { Parts: var parts } && parts.Any(p => p is KeywordCost { Keyword.Keyword: "Waterbend" })))
            Emit(new KeywordActionTaken("Waterbend", player, source));
        Emit(new AbilityActivated(item, Flatten(ability.Costs).Any(c => c is TapSelf), InGraveyard: obj.Zone == Zone.Graveyard));
        // "When you spend this mana to cast a spell or activate an ability, copy that spell or ability" (Sunken Palace).
        foreach (var origin in (spentFromToActivate ?? []).Where(x => x.Rider is { Trigger: true } rider && RidesAbilities(rider)).DistinctBy(x => (x.Source, x.Rider)).ToList())
            _forced.Add(new PendingTrigger(State.Object(origin.Source) is { Zone: Zone.Battlefield } there ? there : origin.Made,
                new TriggeredAbility(new PlayerAction(new PlayerSelector(PlayerKind.You), "Activate"), origin.Rider.Effect), TargetRef.Of(player), player) { Activated = TargetRef.OfAbility(item.Id) });
    }

    /// <summary>"Max speed — {ability}" before its controller is at max speed, "solved — {ability}" of a Case not yet solved: not to be activated.</summary>
    bool Withheld(Effect effect, GameObject obj, PlayerId player) =>
        effect is Conditional { If: AtMaxSpeed, Else: null } && State.Player(player).Speed < 4
        || effect is Conditional { If: IsSolved, Else: null } && !Filters.Designated(State, obj, "Solved");

    /// <summary>
    /// Targets for each slot, chosen by <paramref name="player"/>; null when a required slot has no legal target. A
    /// triggered ability's targets are judged with what set it off: <paramref name="about"/> ("target creature that
    /// player controls") and <paramref name="amount"/> ("up to that many target permanents").
    /// </summary>
    /// <param name="xChosen">Whether <paramref name="x"/> is an x that was chosen (0 among them): it sizes "x target creatures".</param>
    /// <param name="judgedBy">Whose spell or ability the targets are for, where another player chooses them ("you may choose new
    /// targets for target spell"): what is legal is judged as that player would choose (rule 115.7).</param>
    /// <param name="allowed">What may be chosen besides being legal: not the spell itself (115.5).</param>
    /// <summary>
    /// Thrown where the player answers a cancelable choice of targets with <see cref="DecisionResponse.Cancel"/>, caught by
    /// <see cref="ChooseTargetsFor"/>, which then answers as though there were no legal targets.
    /// </summary>
    sealed class TargetingCancelled : Exception;

    /// <summary>Set when the last <see cref="ChooseTargetsFor"/> or <see cref="AskForX"/> was backed out of by the player.</summary>
    bool _targetingCancelled;

    /// <summary>
    /// Set while the player with priority takes an action (casts a spell, activates an ability): its targets may be
    /// backed out of. Not as a spell is cast by an effect (cascade, "you may cast"), whose choice isn't the player's to undo.
    /// </summary>
    bool _takingAction;

    /// <summary>The X a player casts a spell or activates an ability for, as answered; null where they backed out, which they may: nothing has happened yet.</summary>
    int? AskForX(ChooseNumber asked)
    {
        var response = Decide(asked with { Cancelable = _takingAction });
        if (!_takingAction || !response.Cancel)
            return response.Number;
        _targetingCancelled = true;
        return null;
    }

    /// <summary>
    /// A spell's or ability's targets, slot by slot; null where there's no legal choice, or where the player backed out of
    /// a <paramref name="cancelable"/> choice (a spell they're casting or an ability they're activating): nothing has
    /// happened yet at that point (601.2c comes before any cost is paid), so the cast or activation just doesn't happen.
    /// </summary>
    ImmutableList<TargetRef> ChooseTargetsFor(List<TargetSlot> slots, PlayerId player, ObjectId? source, int x = 0, TargetRef? about = null, int amount = 0, bool xChosen = false, PlayerId? judgedBy = null, Func<TargetRef, bool> allowed = null, bool flagbearers = false, bool cancelable = false,
        ImmutableDictionary<string, ImmutableList<TargetRef>> bound = null)
    {
        _targetingCancelled = false;
        try
        {
            return ChooseTargetsAsked(slots, player, source, x, about, amount, xChosen, judgedBy, allowed, flagbearers, cancelable, bound);
        }
        catch (TargetingCancelled)
        {
            _targetingCancelled = true;
            _lastTargetCounts = [];
            return null;
        }
    }

    ImmutableList<TargetRef> ChooseTargetsAsked(List<TargetSlot> slots, PlayerId player, ObjectId? source, int x, TargetRef? about, int amount, bool xChosen, PlayerId? judgedBy, Func<TargetRef, bool> allowed, bool flagbearers, bool cancelable, ImmutableDictionary<string, ImmutableList<TargetRef>> bound)
    {
        List<TargetRef> targets = [];
        // Only the player whose spell or ability it is may back out (not an opponent choosing its targets for them).
        DecisionResponse Ask(ChooseTargets asked)
        {
            var mayCancel = cancelable && asked.Player == player;
            var response = Decide(asked with { Cancelable = mayCancel, TriggerAmount = amount, Already = targets.Count > 0 ? [.. targets] : null });
            if (mayCancel && response.Cancel)
                throw new TargetingCancelled();
            return response;
        }
        var judge = judgedBy ?? player;
        List<int> counts = [];
        _lastTargetCounts = [];
        var chosenSoFar = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        // A modal spell's modes each have their own "target": the same object may be chosen for each (115.3, 700.2). Modes past the
        // first name their targets "#mN.…" (Modal.WithDistinctBindings).
        static string ModeOf(TargetSlot slot) => slot.Binding is { } bound && bound.StartsWith("#m", StringComparison.Ordinal) && bound.IndexOf('.') is > 2 and var dot ? bound[..dot] : "";
        var modeOf = new Dictionary<IrNode, string>(ReferenceEqualityComparer.Instance);
        foreach (var slot in slots)
            modeOf.TryAdd(slot.Selector, ModeOf(slot));
        foreach (var each in slots)
        {
            // "Up to that many target permanents": as many as the event's amount.
            var slot = each.Selector is ObjectSelector { Count: Special { Kind: "ThatMany" } } && about is not null ? each with { Count = Math.Max(0, amount), UpTo = each.UpTo || amount <= 0 } : each;
            // "Tap x target creatures", "up to x target creatures, where x is your devotion to black": as many as x is
            // (all there are where there are fewer; none where x is 0). "Where x is the number of cards looked at while scrying
            // this way": the trigger's amount.
            var sizedBy = each.Sized is Variable ? xChosen ? x : (int?)null
                : each.Sized is { } definition ? Quantities.Evaluate(definition, new EffectContext(this, judge, source, chosenSoFar, x, LastAmount: amount)) : null;
            if (sizedBy is { } size)
            {
                if (size <= 0)
                {
                    chosenSoFar[slot.Selector] = [];
                    counts.Add(0);
                    continue;
                }
                slot = slot with { Count = size };
            }
            // The number is of this part and an earlier one together.
            if (slot.Shares is { } earlier && chosenSoFar.TryGetValue(earlier, out var taking) && taking.Count > 0)
            {
                if (taking.Count >= slot.Count)
                {
                    counts.Add(0);
                    continue;
                }
                slot = slot with { Count = slot.Count - taking.Count };
            }
            // The same one may be chosen for each "target" a spell says (601.2c: Magma Opus damages a creature and taps it), but not for "another target", "any other target" (Arc Trail).
            var mode = ModeOf(each);
            var taken = chosenSoFar.Where(c => modeOf.GetValueOrDefault(c.Key, "") == mode).SelectMany(c => c.Value).ToHashSet();
            var candidates = TargetSlots.Candidates(slot, this, judge, source, x, chosenSoFar, about, amount, bound).Where(c => (!TargetSlots.SaysOther(slot.Selector) || !taken.Contains(c)) && (allowed is null || allowed(c))).ToImmutableList();
            // "Each mode must target a different player": not one another mode has, nor the only one a mode after it could have.
            if (slot.Selector is PlayerSelector && mode.StartsWith("#m" + Modal.DifferentPlayersMark, StringComparison.Ordinal))
            {
                var had = targets.Where(t => t.IsPlayer).ToHashSet();
                candidates = candidates.Where(c => !had.Contains(c)).ToImmutableList();
                var later = slots.Skip(slots.IndexOf(each) + 1).Where(s => s.Selector is PlayerSelector && ModeOf(s) != mode)
                    .Select(s => TargetSlots.Candidates(s, this, judge, source, x, chosenSoFar, about, amount, bound).Where(c => c.IsPlayer && !had.Contains(c)).ToList()).ToList();
                if (candidates.Where(c => later.All(l => l.Any(p => !p.Equals(c)))).ToImmutableList() is { Count: > 0 } leaving)
                    candidates = leaving;
            }
            // Flagbearer rule: while an opponent is choosing targets for a spell or ability they control, they must choose at least one Flagbearer if able.
            if (flagbearers && !targets.Any(t => t.IsObject && State.Object(t.Object.Value) is { } chosenFlag && chosenFlag.Controller != judge && Characteristics.Of(State, chosenFlag).Cant("MustBeTargetedByOpponentsIfAble")))
            {
                var flags = candidates.Where(c => c.IsObject && State.Object(c.Object.Value) is { } f && f.Controller != judge && Characteristics.Of(State, f).Cant("MustBeTargetedByOpponentsIfAble")).ToImmutableList();
                if (flags.Count > 0 && slot.Count == 1 && !slot.UpTo)
                    candidates = flags;
            }
            // "Any number of random target creatures", "a random number of random target creatures": no one chooses.
            if (slot.Selector is ObjectSelector { Filter.Qualifiers: { } manners } && manners.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) && candidates.Count > 0)
            {
                var most = manners.Any(q => q.Quality == "RandomNumber") ? Math.Min(x, candidates.Count) is > 0 and var up ? Rng.Next(1, up + 1) : 0 : Math.Min(slot.Count, candidates.Count);
                candidates = candidates.OrderBy(_ => Rng.Next()).Take(most).ToImmutableList();
                slot = slot with { Count = most };
                sizedBy = most;
                if (most > 0)
                    TakesAChance(player, "targets");
            }
            // "Its controller chooses target permanent …": that player picks, among what the ability's controller may target.
            var picker = slot.ChosenBy is { } by && Resolver.Players(by, new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x, TriggerSubject: about, Last: about is { } subject ? [subject] : null)) is [var named, ..] ? named : player;
            var shared = slot.Count > 1 && slot.Selector is ObjectSelector { Filter.With: { } predicates } ? predicates.OfType<SharedController>().FirstOrDefault()?.Which : null;
            // "Another target creature with the same controller": as the object targets chosen before it.
            if (slot.Selector is ObjectSelector { Filter.With: { } after } && after.OfType<SharedController>().Any(s => s.Which == "WithEarlier"))
                candidates = candidates.Where(c => c.IsObject && targets.Where(t => t.IsObject).All(t => State.Object(t.Object.Value)?.Controller == State.Object(c.Object.Value)?.Controller)).ToImmutableList();
            // And the target before it is one that leaves such a target to choose.
            if (slots.Skip(slots.IndexOf(each) + 1).FirstOrDefault(s => s.Selector is ObjectSelector { Filter.With: { } later } && later.OfType<SharedController>().Any(c => c.Which == "WithEarlier")) is { } partner)
            {
                var partners = TargetSlots.Candidates(partner, this, judge, source, x, chosenSoFar, about, amount, bound).Where(c => c.IsObject).ToList();
                candidates = candidates.Where(c => c.IsObject && partners.Any(p => !p.Equals(c) && State.Object(p.Object.Value)?.Controller == State.Object(c.Object.Value)?.Controller)).ToImmutableList();
            }
            // "Two target creatures controlled by the same opponent": none of the chooser's own.
            if (shared == "SameOpponent")
                candidates = candidates.Where(c => c.IsObject && State.Object(c.Object.Value)?.Controller != judge).ToImmutableList();
            // "For each graveyard with an instant or sorcery card in it, exile target …": there is one, so it is chosen.
            if (slot.UpTo && candidates.Count > 0 && slot.Selector is ObjectSelector { Filter.With: { } asked } && asked.Any(p => p is WhereThereIsOne))
                slot = slot with { UpTo = false };
            // "Target permanent you control and target permanent an opponent controls with equal or lesser mana value" (Puca's Mischief): the first is one that leaves a second to choose (601.2c).
            if (slot is { UpTo: false, Count: 1 } && candidates.Count > 1 && slots.Skip(slots.IndexOf(each) + 1).FirstOrDefault(s => !s.UpTo && ModeOf(s) == mode && ReadsEarlierTargets(s)) is { } judged
                && candidates.Where(c => TargetSlots.Candidates(judged, this, judge, source, x, new(chosenSoFar, ReferenceEqualityComparer.Instance) { [slot.Selector] = [c] }, about, amount, bound)
                    .Any(p => !TargetSlots.SaysOther(judged.Selector) || !p.Equals(c))).ToImmutableList() is { Count: > 0 } leaves)
                candidates = leaves;
            var max = Math.Min(slot.Count, candidates.Count);
            // "Two target creatures" is two: with fewer there is no legal choice ("one or two" and "any number" say so themselves).
            var exactly = !slot.UpTo && slot.Selector is ObjectSelector { Quantifier: Quantifier.Target, UpTo: false, Count: Fixed { Value: > 1 } } ? slot.Count : 0;
            var min = slot.UpTo ? 0 : exactly > 0 ? exactly : sizedBy is not null ? max : Math.Min(1, max);
            if (candidates.Count == 0 || candidates.Count < exactly)
            {
                if (slot.UpTo)
                {
                    counts.Add(0);
                    continue;
                }
                return null;
            }
            // "Two target permanents that share a card type": one at a time, each sharing it with those before, from
            // among the ones that share it with another.
            if (slot.Count > 1 && slot.Selector is ObjectSelector { Filter.With: { } sharing } && sharing.OfType<ShareAspect>().FirstOrDefault()?.Aspect is { } aspect)
            {
                bool Alike(TargetRef a, TargetRef b) => a.IsObject && b.IsObject && State.Object(a.Object.Value) is { } one && State.Object(b.Object.Value) is { } two && Filters.SharesAspect(State, one, two, aspect);
                List<TargetRef> alike = [];
                // A single graveyard must supply the whole number (Pestilent Cauldron). "Up to" may stop at any pick.
                var left = aspect == "Owner"
                    ? candidates.Where(c => c.IsObject).GroupBy(c => State.Object(c.Object.Value).Owner).Where(g => g.Count() >= min).SelectMany(g => g).ToImmutableList()
                    // "Any number of target creatures with equal toughness": one alone will do.
                    : slot.UpTo ? candidates.Where(c => c.IsObject).ToImmutableList()
                    : candidates.Where(c => candidates.Any(o => !o.Equals(c) && Alike(c, o))).ToImmutableList();
                while (alike.Count < slot.Count && left.Count > 0)
                {
                    var choice = Ask(new ChooseTargets(picker, "Choose a target", left, slot.UpTo ? 0 : 1, 1, source, slot.Selector));
                    if (slot.UpTo && choice.Targets is not { Count: > 0 })
                        break;
                    alike.Add(choice.FirstOffered(left, left[0]));
                    left = left.Where(c => !alike.Contains(c) && alike.All(a => Alike(a, c))).ToImmutableList();
                }
                if (alike.Count < Math.Max(exactly, slot.UpTo ? 0 : 2))
                    return null;
                targets.AddRange(alike);
                chosenSoFar[slot.Selector] = alike.ToImmutableList();
                counts.Add(alike.Count);
                continue;
            }
            // "Two target creatures controlled by different players": one at a time, each from a player none of the others is from.
            if (shared == "DifferentPlayers")
            {
                List<TargetRef> apart = [];
                var left = candidates.Where(c => c.IsObject).ToImmutableList();
                while (apart.Count < slot.Count && left.Count > 0)
                {
                    var picked = Ask(new ChooseTargets(picker, "Choose a target", left, Math.Min(min, 1), 1, source, slot.Selector)).Targets?.Where(left.Contains).Take(1).ToList() ?? [];
                    if (picked.Count == 0 && min == 0)
                        break;
                    apart.Add(picked.Count > 0 ? picked[0] : left[0]);
                    var controllers = apart.Select(c => State.Object(c.Object.Value)?.Controller).ToHashSet();
                    left = left.Where(c => !controllers.Contains(State.Object(c.Object.Value)?.Controller)).ToImmutableList();
                }
                // Two are asked for and only one player has any: no legal choice of targets.
                if (apart.Count < exactly)
                    return null;
                targets.AddRange(apart);
                if (apart.Count > 0)
                    chosenSoFar[slot.Selector] = apart.ToImmutableList();
                counts.Add(apart.Count);
                continue;
            }
            // "Up to six target creature cards with different names", "any number of target creature cards that each have a different
            // mana value": one at a time, each unlike all those before.
            if (slot.Count > 1 && slot.Selector is ObjectSelector { Filter: { With: { } differing } unlike } && differing.Any(x => x is Distinct))
            {
                List<TargetRef> unalike = [];
                var left = candidates.Where(c => c.IsObject).ToImmutableList();
                while (unalike.Count < slot.Count && left.Count > 0)
                {
                    var picked = Ask(new ChooseTargets(picker, "Choose a target", left, slot.UpTo ? 0 : 1, 1, source, slot.Selector)).Targets?.Where(left.Contains).Take(1).ToList() ?? [];
                    if (picked.Count == 0 && slot.UpTo)
                        break;
                    unalike.Add(picked.Count > 0 ? picked[0] : left[0]);
                    left = left.Where(c => unalike.All(u => Filters.DistinctBy([u, c], unlike, State, t => State.Object(t.Object.Value)).Count() == 2)).ToImmutableList();
                }
                if (unalike.Count < exactly)
                    return null;
                targets.AddRange(unalike);
                if (unalike.Count > 0)
                    chosenSoFar[slot.Selector] = unalike.ToImmutableList();
                counts.Add(unalike.Count);
                continue;
            }
            // "Two target creatures controlled by the same player": the first chosen settles whose the rest must be.
            if (candidates.Count > 1 && shared is "SamePlayer" or "SameOpponent")
            {
                // Only a player with enough of them can be the one, where a number is asked for.
                if (exactly > 0)
                {
                    var enough = candidates.Where(c => c.IsObject).GroupBy(c => State.Object(c.Object.Value)?.Controller).Where(g => g.Count() >= exactly).SelectMany(g => g).ToImmutableList();
                    if (enough.Count == 0)
                        return null;
                    candidates = enough;
                }
                var first = Ask(new ChooseTargets(picker, "Choose a target", candidates, 1, 1, source, slot.Selector)).FirstOffered(candidates, candidates[0]);
                var whose = first.IsObject ? State.Object(first.Object.Value)?.Controller : null;
                candidates = candidates.Where(c => c.Equals(first) || c.IsObject && State.Object(c.Object.Value)?.Controller == whose).ToImmutableList();
                max = Math.Min(slot.Count, candidates.Count);
                min = slot.UpTo ? 0 : exactly > 0 ? exactly : Math.Min(1, max);
            }
            var chosen = Ask(new ChooseTargets(picker, "Choose a target", candidates, min, max, source, slot.Selector)).Targets?.Where(candidates.Contains).Distinct().Take(max).ToList() ?? [];
            if (chosen.Count < min)
                chosen = candidates.Take(min).ToList();
            // "With total mana value 8 or less": no more than that among them.
            // ("With total mana value x or less" (Rampaging Yao Guai): the x chosen, or what "where x is …" says, as the result of a roll (Ancient Brass Dragon).)
            if (slot.Selector is ObjectSelector { Filter: { } totaled } && Filters.WithinTotal(State, totaled, chosen, q => q is Fixed { Value: var v } ? v : q is not Variable { Name: "X" or "x" } ? null
                    : slot.XDefined is { } means ? Quantities.Evaluate(means, new EffectContext(this, judge, source, chosenSoFar, x, TriggerSubject: about, Last: about is { } of ? [of] : null, LastAmount: amount)) ?? x : x) is var within && within.Count >= min)
                chosen = within.ToList();
            targets.AddRange(chosen);
            if (chosen.Count > 0)
                chosenSoFar[slot.Selector] = chosen.ToImmutableList();
            counts.Add(chosen.Count);
        }
        _lastTargetCounts = counts.ToImmutableList();
        return targets.ToImmutableList();
    }

    /// <summary>How many targets each slot took in the last <see cref="ChooseTargetsFor"/>, for the stack item made from it.</summary>
    ImmutableList<int> _lastTargetCounts = [];

    /// <summary>
    /// An activated ability as the stack and log name it: crew and saddle by their keyword ("Esika's Chariot: Crew 4", logged
    /// as "Animate"), any other by what it does.
    /// </summary>
    static string AbilityWords(ActivatedAbility ability, Effect effect) =>
        ability.Costs.OfType<TapCreaturesWithPower>().FirstOrDefault() is { } crew ? $"{(crew.Saddle ? "Saddle" : "Crew")} {crew.Power}" : Interpreter.Describe(effect);

    /// <summary>The life the last payment took for Phyrexian symbols ("if life was paid, this planeswalker enters with two fewer loyalty counters").</summary>
    public int LastLifeForMana { get; private set; }

    /// <summary>
    /// How many Phyrexian symbols of the cost's own the last payment paid life for: not the black ones K'rrik, Son of Yawgmoth has life paid
    /// for, which are taken to be paid so first, Vraska, Betrayal's Sting losing no loyalty for them.
    /// </summary>
    int _lastPhyrexianLife;

    /// <summary>The creatures the last payment tapped for convoke ("each creature that convoked it").</summary>
    readonly List<ObjectId> _lastConvoked = [];
    // The cards the last payment's delve exiled (the spell knows them once it's on the stack: Casting).
    readonly List<ObjectId> _lastDelved = [];

    /// <summary>The option for choosing no mode, where "up to" allows none.</summary>
    public const string NoMode = "Choose no mode";

    /// <summary>How the question which creatures to tap for crew or saddle begins; where none are named, as few as do are tapped.</summary>
    public const string CrewPrompt = "Tap creatures to ";

    /// <summary>The delve prompt: which cards in the graveyard are exiled, the payment's own picks offered first.</summary>
    public const string DelvePrompt = "Delve: exile cards from your graveyard";

    /// <summary>
    /// Delve (702.66): the player chooses which cards in their graveyard to exile, as many as the payment exiles (Temporal
    /// Trespass's were picked for its player). The payment's own picks come first among those offered.
    /// </summary>
    ImmutableList<(ManaPayment.Source Source, Color? Color)> ChooseDelved(PlayerId player, ImmutableList<(ManaPayment.Source Source, Color? Color)> plan, ManaPayment.Purpose purpose)
    {
        var delved = plan.Where(x => x.Source.Delve).Select(x => x.Source.Id).ToList();
        if (delved.Count == 0)
            return plan;
        var pile = State.Player(player).Graveyard.Where(x => x != purpose?.Spell?.Id).ToList();
        if (pile.Count <= delved.Count)
            return plan;
        var offered = delved.Concat(pile.Except(delved)).Select(TargetRef.Of).ToImmutableList();
        var picked = Decide(new ChooseTargets(player, DelvePrompt, offered, delved.Count, delved.Count, purpose?.Spell?.Id)).Targets?
            .Where(offered.Contains).Distinct().Select(x => x.Object.Value).ToList();
        if (picked is null || picked.Count != delved.Count)
            return plan;
        var next = new Queue<ObjectId>(picked);
        return plan.Select(x => x.Source.Delve ? (x.Source with { Id = next.Dequeue() }, x.Color) : x).ToImmutableList();
    }

    bool Pay(PlayerId player, ManaCost cost, bool convoke = false, ManaPayment.Purpose purpose = null)
    {
        _lastConvoked.Clear();
        _lastDelved.Clear();
        LastLifeForMana = _lastPhyrexianLife = 0;
        var own = cost?.Phyrexians.Count ?? 0;
        cost = ManaPayment.AsPayable(State, player, cost);
        var plan = ManaPayment.Plan(State, player, cost, convoke, purpose);
        if (plan is null)
            return false;
        plan = ChooseDelved(player, plan, purpose);
        // "Double the amount of each type of unspent mana you have": the mana in the pool before tapping is kept if the mana tapped pays.
        var kept = ManaPayment.PaysFromSources(purpose) || ManaPayment.CantSpendMana(purpose) ? ManaPayment.Usable(State, player, purpose) : null;

        var at = -1;
        foreach (var (source, color) in plan)
        {
            at++;
            ExpectColors(player, plan, at, cost, purpose);
            // A filter (Skycloud Expanse): its cost from the mana the sources before it made, the kind spent being one
            // that leaves the cost payable.
            if (source.Filter)
            {
                var have = State.Player(player).Pool;
                var outputs = source.Own(color).Aggregate(ManaPool.Empty, (p, m) => m is { } c ? p.Add(c) : p.AddColorless());
                ManaPool Plus(ManaPool a, ManaPool b) => Colors.All.Aggregate(a.AddColorless(b.Colorless), (p, c) => b.Of(c) > 0 ? p.Add(c, b.Of(c)) : p);
                // With more to come: what the sources after it make, and what the filters among them take, counted in (two Heap Gates for
                // {2}{U}{U}{U} from one blue: the first spent the blue).
                var (coming, taking) = (outputs, cost);
                foreach (var (later, made) in plan.Skip(at + 1).Where(p => !p.Source.Delve))
                {
                    coming = later.Own(made).Aggregate(coming, (p, m) => m is { } c ? p.Add(c) : p.AddColorless());
                    if (later.Filter)
                        taking = taking.Plus(later.Input);
                }
                if (ManaPayment.WaysToSpend(have, source.Input).OrderBy(w => Plus(w, coming).Pay(taking) is null ? 1 : 0).FirstOrDefault() is not { } left)
                    return false;
                Emit(new ManaPaid(player, left));
                if (source.Untapped)
                    Emit(new ManaAbilityActivated(source.Id, source.AbilityIndex));
                else
                {
                    Emit(new Tapped(source.Id));
                    Emit(new TappedForMana(source.Id, player));
                }
                // (A filter that sacrifices itself, Chromatic Sphere: the sacrifice with the tap, and what else it does with the mana.)
                if (!source.Spends.IsDefaultOrEmpty)
                    foreach (var extra in source.Spends)
                        Interpreter.Execute(extra, new EffectContext(this, player, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
                foreach (var made in source.Own(color).GroupBy(x => x))
                    Emit(new ManaAdded(player, made.Key, made.Count(), source.Id));
                // "… Spend this mana only to cast legendary spells" (Great Hall of the Citadel): what this payment leaves of it keeps that.
                if (State.Object(source.Id) is { } filter && RestrictionOfMana(filter, source.Own(color).First(), source.AbilityIndex) is { } only)
                    RestrictRecentMana(player, only, source.Id);
                Emit(new ManaAbilityResolved(source.Id, source.Own(color).Count()));
                continue;
            }
            if (source.Convoke)
                _lastConvoked.Add(source.Id);
            if (source.Delve)
            {
                MoveToZone(source.Id, Zone.Exile);
                _lastDelved.Add(source.Id);
                Emit(new ManaAdded(player, color, 1));
                continue;
            }
            if (source.Untapped)
                Emit(new ManaAbilityActivated(source.Id, source.AbilityIndex));
            else
                Emit(new Tapped(source.Id));
            // "{t}, tap an untapped creature you control" (Springleaf Drum): the creature set aside for it.
            if (!source.Tapping.IsDefaultOrEmpty)
                foreach (var alsoTapped in source.Tapping.Where(x => State.Object(x) is { Tapped: false }))
                    Emit(new Tapped(alsoTapped));
            // "{t}, sacrifice this artifact": the rest of the ability's cost, paid with the tap.
            if (source.Costly && !source.Spends.IsDefaultOrEmpty)
                foreach (var extra in source.Spends)
                {
                    // "Discard your hand" (Lion's Eye Diamond) paying for a spell from that hand: the spell is on the stack by
                    // then (rule 601.2a), so it's the rest of the hand that goes.
                    if (extra is Discard { Count: Special { Kind: "All" } } && purpose?.Spell is { } casting && State.Object(casting.Id) is { Zone: Zone.Hand })
                    {
                        foreach (var card in State.Player(player).Hand.Where(x => x != casting.Id).ToList())
                            Discard(player, card);
                        continue;
                    }
                    Interpreter.Execute(extra, new EffectContext(this, player, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
                }
            if (source.LifeCost > 0 && !LifePaymentReplaced(player, source.LifeCost))
                Emit(new LifeChanged(player, -source.LifeCost, "cost"));
            // A creature tapped for convoke isn't tapped for mana.
            if (!source.Convoke && !source.Untapped)
                Emit(new TappedForMana(source.Id, player));
            // "Add {r}{g}": each kind it makes; otherwise as many of the color it was tapped for as it makes.
            foreach (var made in source.Own(color).GroupBy(x => x))
                Emit(new ManaAdded(player, made.Key, made.Count(), source.Id));
            // "Add {c}{c}{c}. Spend this mana only to cast artifact spells" (Mishra's Workshop): what this payment doesn't spend
            // keeps its restriction in the pool.
            if (!source.Convoke && State.Object(source.Id) is { } maker && RestrictionOfMana(maker, color, source.AbilityIndex) is { } restriction)
                RestrictRecentMana(player, restriction, source.Id);
            else if (!source.Convoke && State.Object(source.Id) is { Zone: Zone.Battlefield } others && others.Controller != player)
                RestrictRecentMana(player, _onlySpells, source.Id);
            if (!source.Convoke)
                Emit(new ManaAbilityResolved(source.Id, source.Own(color).Count()));
            // "This land deals 1 damage to you": what else the ability that made this color does.
            if (source.RiderFor(color) is { } rider)
                WithTheMana(rider, player, source.Id);
        }
        _addedColors.Clear();

        var usable = ManaPayment.Usable(State, player, purpose);
        // {B/P}: the way the plan was made for, whose life is paid with the mana.
        var way = ManaPayment.WayPaid(State, player, cost, usable);
        var remaining = way is null ? null
            : kept is not null && Without(usable, kept).Pay(way.SnowAsGeneric) is { } fresh ? With(fresh, kept)
            : ManaPayment.ForCost(State, player, usable, way).Pay(way.SnowAsGeneric) is { } unspent ? With(unspent, Without(usable, ManaPayment.ForCost(State, player, usable, way))) : null;
        if (remaining is null)
            return false;
        LastLifeForMana = way.Life;
        _lastPhyrexianLife = Math.Max(0, way.Life / 2 - (cost.Phyrexians.Count - own));
        if (way.Life > 0 && !LifePaymentReplaced(player, way.Life))
            Emit(new LifeChanged(player, -way.Life, "cost"));
        // What was spent, by color, comes out of the restricted mana that may pay for this first, then the rest of the pool.
        var spent = Colors.All.ToDictionary(c => c, c => usable.Of(c) - remaining.Of(c));
        var spentColorless = usable.Colorless - remaining.Colorless;
        // "The amount of {s} spent to cast this spell": the mana the snow sources tapped for it made, as far as it was spent.
        var snowSpent = Math.Min(plan.Where(x => x.Source.Snow && !x.Source.Delve).Sum(x => x.Source.Amount), spent.Values.Sum() + spentColorless);
        var snowColors = plan.Where(x => x.Source.Snow && !x.Source.Delve && x.Color is { } c && spent.GetValueOrDefault(c) > 0).Select(x => x.Color.Value).ToImmutableHashSet();
        _lastSpent = new ManaPool(spent.Where(x => x.Value > 0).ToImmutableDictionary(), spentColorless, snowSpent, snowColors.IsEmpty ? null : snowColors);
        // "Spend only mana produced by basic lands to cast this spell": the mana spent is theirs.
        var onlyFrom = ManaPayment.OnlyFrom(purpose);
        var (spentFrom, originsLeft) = SpendOrigins(State.Player(player).OriginList, spent, spentColorless,
            onlyFrom is null ? null : x => ManaPayment.ProducedBy(State, onlyFrom, x.Made, player, purpose));
        _lastSpentFrom = spentFrom;
        var restricted = ImmutableList.CreateBuilder<RestrictedMana>();
        foreach (var mana in State.Player(player).RestrictedList)
        {
            var left = mana.Amount;
            if (ManaPayment.Allows(mana.Restriction, purpose, State, mana.Controller, mana.Source)
                && (onlyFrom is null || ManaPayment.ProducedBy(State, onlyFrom, State.Object(mana.Source) ?? State.LastKnownOf(mana.Source), player, purpose)))
            {
                var due = mana.Color is { } c ? spent[c] : spentColorless;
                var take = Math.Min(due, left);
                left -= take;
                if (mana.Color is { } color)
                    spent[color] -= take;
                else
                    spentColorless -= take;
            }
            if (left > 0)
                restricted.Add(mana with { Amount = left });
        }
        var pool = State.Player(player).Pool;
        var after = new ManaPool(Colors.All.ToImmutableDictionary(c => c, c => Math.Max(0, pool.Of(c) - spent[c])), Math.Max(0, pool.Colorless - spentColorless));
        Emit(new ManaPaid(player, after, restricted.ToImmutable(), originsLeft));
        return true;
    }

    /// <summary>
    /// The origins of the mana a payment spent (<paramref name="spent"/> of each color, <paramref name="colorless"/>
    /// colorless), oldest first, and the origins of the mana left; mana no source is known for comes from none of them.
    /// With <paramref name="first"/>, the origins it picks out are spent before the others.
    /// </summary>
    static (ImmutableList<ManaOrigin> Spent, ImmutableList<ManaOrigin> Left) SpendOrigins(ImmutableList<ManaOrigin> origins, IReadOnlyDictionary<Color, int> spent, int colorless, Func<ManaOrigin, bool> first = null)
    {
        if (origins.Count == 0)
            return ([], origins);
        var due = spent.ToDictionary(x => x.Key, x => x.Value);
        var taken = ImmutableList.CreateBuilder<ManaOrigin>();
        var left = ImmutableList.CreateBuilder<ManaOrigin>();
        foreach (var origin in first is null ? origins : origins.Where(first).Concat(origins.Where(x => !first(x))))
        {
            var take = Math.Min(origin.Amount, origin.Color is { } color ? due.GetValueOrDefault(color) : colorless);
            if (take > 0)
            {
                if (origin.Color is { } paid)
                    due[paid] -= take;
                else
                    colorless -= take;
                taken.Add(origin with { Amount = take });
            }
            if (origin.Amount > take)
                left.Add(origin with { Amount = origin.Amount - take });
        }
        return (taken.ToImmutable(), left.ToImmutable());
    }

    /// <summary>The mana in <paramref name="pool"/> beyond what <paramref name="less"/> has, type by type.</summary>
    static ManaPool Without(ManaPool pool, ManaPool less) =>
        new(Colors.All.Where(c => pool.Of(c) > less.Of(c)).ToImmutableDictionary(c => c, c => pool.Of(c) - less.Of(c)), Math.Max(0, pool.Colorless - less.Colorless));

    /// <summary>The mana of both pools together.</summary>
    static ManaPool With(ManaPool pool, ManaPool more) =>
        new(Colors.All.Where(c => pool.Of(c) + more.Of(c) > 0).ToImmutableDictionary(c => c, c => pool.Of(c) + more.Of(c)), pool.Colorless + more.Colorless);

    /// <summary>The restriction on the mana <paramref name="obj"/>'s ability makes <paramref name="color"/> with, if it has one.</summary>
    ManaRestriction RestrictionOfMana(GameObject obj, Color? color, int abilityIndex)
    {
        // Which ability made the mana, when the payment doesn't say: restricted only if every ability that could have made it
        // is (Eldrazi Temple's plain {c} took the Eldrazi-only restriction of its {c}{c}, and Mishra's Factory's animation went
        // unpaid).
        var abilities = Characteristics.AbilitiesOf(State, obj);
        ManaRestriction found = null;
        for (var i = 0; i < abilities.Count; i++)
        {
            if (abilityIndex >= 0 && i != abilityIndex || abilities[i] is not ActivatedAbility { Effect: var effect })
                continue;
            var add = effect as AddMana ?? (effect as Sequence)?.Steps.FirstOrDefault() as AddMana;
            if (add is null || !add.Options.Any(o => o is ManaChoice || o is ManaAmount { Symbols: var symbols } && symbols.Any(x => SymbolColor(x) == color)))
                continue;
            var restriction = effect is Sequence { Steps: [AddMana, ManaRestriction within] } ? within
                : i + 1 < abilities.Count && abilities[i + 1] is StaticAbility { Effect: ManaRestriction following } ? following
                : null;
            if (restriction is null)
                return null;
            found ??= restriction;
        }
        return found;

        static Color? SymbolColor(string symbol) => symbol.ToLowerInvariant() switch
        {
            "{w}" => Color.White, "{u}" => Color.Blue, "{b}" => Color.Black, "{r}" => Color.Red, "{g}" => Color.Green, _ => null,
        };
    }

    /// <summary>
    /// Restricts the mana <paramref name="player"/> was just given ("add {r}{r}{r}. spend this mana only to cast artifact
    /// spells"): the mana added since the last event that wasn't mana being added.
    /// </summary>
    public void RestrictRecentMana(PlayerId player, ManaRestriction restriction, ObjectId source)
    {
        // (Past a rider attached to the mana: Cavern of Souls' "that spell can't be countered" follows its mana, and the
        // restriction was lost, so Search paid for Leyline Binding with it.)
        var recent = _log.AsEnumerable().Reverse().TakeWhile(x => x is ManaAdded or EffectSkipped or ManaRiderAttached).OfType<ManaAdded>()
            // (Not what the land itself made just before, with Snowfall's mana added to it.)
            .Where(x => x.Player == player && (x.Source is null || x.Source == source)).ToList();
        foreach (var added in recent)
            Emit(new ManaRestricted(player, new RestrictedMana(added.Color, added.Amount, restriction, source, player)));
    }

    /// <summary>The mana the last payment spent, for "if {u} was spent to cast it".</summary>
    ManaPool _lastSpent = ManaPool.Empty;

    /// <summary>The mana the last payment spent, by color ("for each {b} or {r} spent this way").</summary>
    public ManaPool LastSpent => _lastSpent;

    /// <summary>Where the mana the last payment spent came from, as far as a source made it.</summary>
    ImmutableList<ManaOrigin> _lastSpentFrom = [];

    /// <summary>Resolves the stack to empty, checking state-based actions and triggers between items (for tools that set a game up by hand); false if it didn't empty within <paramref name="limit"/> items.</summary>
    public bool ResolveStack(int limit = 50)
    {
        for (var i = 0; i < limit; i++)
        {
            CheckStateAndTriggers();
            if (State.Stack.Count == 0)
                return true;
            ResolveTop();
        }
        return State.Stack.Count == 0;
    }

    /// <summary>The stack item being resolved, whose spell leaves the stack as part of resolving; -1 between resolutions.</summary>
    /// <summary>Under which note a permanent keeps when an ability of it was last done, and by which triggering ("do this only once each turn").</summary>
    static string DoneOnceNote(int ability) => $"DoneOnce:{ability}";

    internal static bool DoneThisTurn(GameState state, GameObject source, int ability) =>
        source.Chosen(DoneOnceNote(ability))?.StartsWith($"{state.Turn}:", StringComparison.Ordinal) == true;

    /// <summary>The source and place of the ability now resolving, where that is one to be done only once each turn.</summary>
    (GameObject Source, int Ability)? OnceBeingDone =>
        State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { Kind: StackKind.Triggered, DelayedId: null, AbilityIndex: >= 0 and var index, Source: { } from, SourceZoneChanges: var zoneChanges }
        && State.Object(from) is { } source && source.ZoneChangeCount == zoneChanges
        && Characteristics.AbilitiesOf(State, source).ElementAtOrDefault(index + 1) is ActivationLimits { Timings: [{ Kind: nameof(TimingKind.DoneOnceEachTurn) }] } ? (source, index) : null;

    /// <summary>"Do this only once each turn": whether another triggering of the ability now resolving was taken up this turn.</summary>
    internal bool AlreadyDoneThisTurn => OnceBeingDone is { } once && DoneThisTurn(State, once.Source, once.Ability) && once.Source.Chosen(DoneOnceNote(once.Ability)) != $"{State.Turn}:{_resolvingItem}";

    internal void NoteDoneThisTurn()
    {
        if (OnceBeingDone is { } once && !DoneThisTurn(State, once.Source, once.Ability))
            Emit(new ChoiceRecorded(once.Source.Id, DoneOnceNote(once.Ability), $"{State.Turn}:{_resolvingItem}"));
    }

    int _resolvingItem = -1;
    internal int ResolvingItem => _resolvingItem;

    /// <summary>What a choice is recorded under when a spell or ability had someone guess, or group cards into piles: which one it was.</summary>
    public const string GuessedOrPiled = "GuessedOrPiled";

    internal void NoteGuessOrPile(PlayerId player) => Emit(new ChoiceMade(player, GuessedOrPiled, _resolvingItem.ToString()));

    /// <summary>A permission for the turn: "you may tap lands you don't control for mana. Spend this mana only to cast spells".</summary>
    public const string TapsOthersLandsRule = "TapsOthersLands";

    static readonly ManaRestriction _onlySpells = new("OnlyFor", [new Playable("Cast", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))])))]);

    void ResolveTop()
    {
        var outer = _resolvingItem;
        var searchers = SearchersThisWay;
        _resolvingItem = State.Stack[^1].Id;
        SearchersThisWay = [];
        var owed = TakeOwedShuffles();
        try
        {
            ResolveTopItem();
            MakeOwedShuffles();
        }
        finally
        {
            _owedShuffles = owed;
            _resolvingItem = outer;
            SearchersThisWay = searchers;
        }
    }

    void ResolveTopItem()
    {
        // "If the chosen card is cast as a spell, you control the player while that spell is resolving."
        if (State.Stack[^1].Spell is { } commanded && State.Object(commanded) is { } spell && int.TryParse(spell.Chosen(CommandedBy), out var commander))
        {
            var player = spell.Controller;
            Emit(new PlayerControlGained(player, new PlayerId(commander), WhileResolving));
            try { ResolveItem(); }
            finally { Emit(new PlayerControlEnded(player, WhileResolving)); }
            return;
        }
        ResolveItem();
    }

    void ResolveItem()
    {
        var item = State.Stack[^1];
        Emit(new ResolutionBegan(item.Id));
        RecallCountersRemoved(item);

        // A bestowed aura whose creature is gone resolves as a creature instead.
        var bestowed = item.Spell is { } bestowId && State.Object(bestowId)?.WasCastWith("Bestowed") == true;
        // A mutating creature spell whose target is gone resolves as a creature instead.
        var mutating = item.Spell is { } mutateId && State.Object(mutateId)?.WasCastWith("Mutated") == true;
        // Rule 608.2b: each target is checked again (TargetLegality.cs); with none left legal, it doesn't resolve.
        var legal = TargetsLegalNow(item);
        bool TargetStillLegal(TargetRef target) => item.Targets.Select((t, i) => (t, i)).Any(x => x.t.Equals(target) && legal[x.i]);
        // "This ability still resolves if its target becomes illegal" (Gilded Drake).
        var regardless = item.Effects.Any(e => e is Sequence { Steps: { } said } && said.Any(x => x is ResolvesRegardless));
        if (item.Targets.Count > 0 && legal.All(x => !x) && !bestowed && !mutating && !regardless)
        {
            Emit(new Fizzled(item.Id));
            if (item.Spell is { } fizzledSpell)
                MoveToZone(fizzledSpell, Zone.Graveyard);
            return;
        }

        if (item.Spell is { } spellId && State.Object(spellId) is { } spell && spell.Card.IsPermanentCard)
        {
            // A mutating creature spell merges with the creature it targets rather than entering.
            if (mutating && item.Targets.FirstOrDefault(x => x.IsObject && TargetStillLegal(x)) is { IsObject: true } mutateTarget && State.Object(mutateTarget.Object.Value) is { Zone: Zone.Battlefield } mutateHost)
            {
                Mutate(spell, mutateHost);
                EndUsedAsTheyEnter();
                Emit(new Resolved(item.Id));
                return;
            }
            // An aura enters attached to its target: a permanent, or for a curse a player.
            var host = spell.Card.IsAura || bestowed ? item.Targets.FirstOrDefault(x => (x.IsObject || x.IsPlayer) && TargetStillLegal(x)) : default;
            // "Noncreature artifacts you control can't be enchanted" (Guardian Beast): attached to nothing, it goes to the graveyard.
            if (host.Object is { } barred && State.Object(barred) is { } unenchantable && Characteristics.Of(State, unenchantable).Cant("BeEnchanted"))
                host = default;
            MoveToZone(spellId, Zone.Battlefield, item.Controller, attachTo: host.Object, attachToPlayer: host.Player);
            EndUsedAsTheyEnter();
            Emit(new Resolved(item.Id));
            return;
        }

        // Ascend on an instant or sorcery: the blessing as it resolves, if its controller has ten or more permanents.
        if (item.Spell is { } ascending && State.Object(ascending) is { } ascender && ascender.Card.Keywords.Contains("Ascend")
            && !State.Player(ascender.Controller).CitysBlessing && State.Battlefield.Count(x => x.Controller == ascender.Controller) >= 10)
            Emit(new DesignationGained(ascender.Controller, "CitysBlessing"));
        // A promised gift is given before the spell's other effects.
        if (item.Spell is { } giftSpell && State.Object(giftSpell) is { } promised && promised.WasCastWith("GiftPromised"))
            GiveGift(promised);
        // Illegal targets aren't affected: what named them reads as nothing.
        var slots = ResolutionSlots(item);
        var resolving = WithoutIllegalTargets(item, legal, slots?.Count ?? 0);
        var start = EffectContext.For(this, resolving, item.Subject);
        // (So does what named a target nobody chose: "any number of target permanents …. Draw a card for each" with none drew one,
        // for the permanent whose ability it was: Coveted Falcon.)
        foreach (var slot in slots ?? [])
            if (slot.Binding is { } named && !start.TargetsBySelector.ContainsKey(slot.Selector) && (!ReferenceEquals(resolving, item) || !start.Binds.ContainsKey(named)))
                start.Binds[named] = [];
        var ctx = Interpreter.ExecuteSteps(item.Effects, start);
        if (item.Spell is { } epicId && State.Object(epicId) is { } epic && epic.Card.Keywords.Contains("Epic"))
            BecomeEpic(item, epic.Card.Name);
        if (item.Kind == StackKind.Triggered && item.DelayedId is { } delayedId && State.DelayedTriggers.FirstOrDefault(x => x.Id == delayedId) is not { Repeats: true })
            Emit(new DelayedTriggerRemoved(delayedId));

        if (item.Spell is { } cardId && State.Object(cardId) is { Zone: Zone.Stack } resolved)
        {
            // An adventure goes on its adventure in exile, an omen is shuffled into its owner's library, a rebound spell
            // is exiled to be cast again; anything else goes to the graveyard, or to the hand with buyback.
            if (!FinishSpellHalf(resolved) && !ReboundOnResolve(resolved, item.Controller) && !ParadigmOnResolve(resolved, item.Controller) && !Encode(resolved, item.Controller))
            {
                MoveToZone(cardId, resolved.WasCastWith("Buyback") ? Zone.Hand : Zone.Graveyard);
                // Haunt: "when this spell card is put into a graveyard after resolving, exile it haunting target creature."
                if (resolved.Card.Keywords.Contains("Haunt") && State.Object(cardId) is { Zone: Zone.Graveyard })
                    Emit(new KeywordActionTaken("Haunt", item.Controller, cardId));
            }
        }

        EndUsedAsTheyEnter();
        Emit(new Resolved(item.Id));
    }

    /// <summary>
    /// Cipher: as the spell resolves, its controller may exile it encoded on a creature they control; whenever that creature deals
    /// combat damage to a player, its controller may cast a copy of the encoded card without paying its mana cost (Triggers.For,
    /// KeywordActions "Cipher"). True when it was encoded.
    /// </summary>
    bool Encode(GameObject spell, PlayerId controller)
    {
        // A copy cast from an encoded card isn't a card, so it can't be exiled encoded (rule 702.99; Hidden Strings' copy asked).
        if (!spell.Card.Keywords.Contains("Cipher") || spell.IsToken || spell.Chosen(CardCopyOf) is not null)
            return false;
        var creatures = State.Battlefield.Where(x => x.Controller == controller && Characteristics.Of(State, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (creatures.Count == 0 || !Decide(new YesNo(controller, $"Cipher: exile {spell.Card.Name} encoded on a creature you control?")).Yes)
            return false;
        var host = Decide(new ChooseTargets(controller, "Cipher: choose the creature to encode it on", creatures, 1, 1)).FirstOffered(creatures, creatures[0]);
        MoveToZone(spell.Id, Zone.Exile);
        if (State.Object(spell.Id) is { Zone: Zone.Exile })
            Emit(new ChoiceRecorded(spell.Id, "EncodedOn", host.Object.Value.Value.ToString()));
        return true;
    }

    /// <summary>The choice a copy of a card (rule 707.12) carries: the card it copies.</summary>
    public const string CardCopyOf = "CopyOfCard";

    /// <summary>Whether <paramref name="obj"/> is a copy of a card made to be cast (<see cref="CopyCard"/>), not yet cast.</summary>
    public static bool IsCardCopy(GameObject obj) => obj.IsToken && obj.Chosen(CardCopyOf) is not null;

    /// <summary>
    /// "Copy that card. You may cast the copy", cipher's and paradigm's copies: a copy of a card, made in the zone the card is
    /// in (rule 707.12) under <paramref name="controller"/>, to be cast while the effect resolves. It is a token, so a copy left
    /// uncast ceases to exist (rule 704.5e, the state-based actions remove a token anywhere but the battlefield or the stack),
    /// and a copy of a permanent spell resolves into a token (rule 707.10f).
    /// </summary>
    public ObjectId CopyCard(GameObject card, PlayerId controller)
    {
        var id = new ObjectId(State.NextObjectId);
        var zone = card.Zone is Zone.Battlefield or Zone.Stack or Zone.Command ? Zone.Exile : card.Zone;
        Emit(new ObjectCreated(new GameObject(id, card.Card with { IsToken = true }, controller, controller, zone,
            Choices: ImmutableDictionary<string, string>.Empty.Add(CardCopyOf, card.Id.Value.ToString()))));
        return id;
    }

    /// <summary>
    /// Epic: for the rest of the game the spell's controller can't cast spells, and at the beginning of each of their upkeeps
    /// what the spell did happens again — an ability of an emblem here, where the rules make a copy of the spell.
    /// </summary>
    void BecomeEpic(StackItem item, string name)
    {
        Emit(new PlayRestricted(new PlayRestriction(item.Controller, "Cast", null, null, item.Controller, null)));
        var again = item.Effects.Count == 1 ? item.Effects[0] : new Sequence(item.Effects.ToList());
        var id = new ObjectId(State.NextObjectId);
        var card = new CardDefinition($"{name} emblem", ManaCost.Free, [], ["Emblem"], [], null, null, null,
            [new TriggeredAbility(new PhaseEvent(new PhaseRef("Upkeep", "Beginning", new PlayerSelector(PlayerKind.You))), again)], [], [], IsToken: false);
        var text = ImmutableDictionary<string, string>.Empty.Add(Interpreter.EmblemTextKey, "You can't cast spells. At the beginning of each of your upkeeps, copy this spell except for its epic ability.");
        Emit(new ObjectCreated(new GameObject(id, card, item.Controller, item.Controller, Zone.Command, Choices: text)));
    }

    /// <summary>Rebound: cast from the hand, the spell is exiled as it resolves, and may be cast free at its owner's next upkeep. False for any other spell.</summary>
    bool ReboundOnResolve(GameObject resolved, PlayerId controller)
    {
        if (resolved.IsToken || !resolved.WasCastWith("FromHand") || // ("That spell gains rebound", "it gains rebound": given to the spell itself.)
            !SpellHas(State, resolved, "Rebound", controller) && !Characteristics.Of(State, resolved).Keywords.Contains("Rebound"))
            return false;
        MoveToZone(resolved.Id, Zone.Exile);
        var you = new PlayerSelector(PlayerKind.You);
        Emit(new DelayedTriggerCreated(new DelayedTrigger(State.NextDelayedId, new PhaseEvent(new PhaseRef("Upkeep", Whose: you, Next: true)),
            new PlayCard(you, new Self(), Free: true), controller, resolved.Id, null, null)));
        return true;
    }

    /// <summary>What a paradigm emblem records the exiled card under.</summary>
    public const string ParadigmCard = "Paradigm";

    /// <summary>What a trigger on an ability being activated binds that ability as, for "copy that ability".</summary>
    public const string ActivatedAbilityBinding = "that ability";

    /// <summary>
    /// Paradigm: "then exile this spell. After you first resolve a spell with this name, you may cast a copy of it from
    /// exile without paying its mana cost at the beginning of each of your first main phases." The spell is exiled as
    /// it resolves (a copy ceases to exist there); the first time, its controller gets an emblem whose ability casts
    /// the copy (KeywordActions "Paradigm"). False for any other spell.
    /// </summary>
    bool ParadigmOnResolve(GameObject resolved, PlayerId controller)
    {
        if (!resolved.Card.Keywords.Contains("Paradigm"))
            return false;
        MoveToZone(resolved.Id, Zone.Exile);
        var name = resolved.Card.Name;
        if (resolved.IsToken || State.Object(resolved.Id) is not { Zone: Zone.Exile }
            || State.All.Any(x => x.Zone == Zone.Command && x.Controller == controller && x.Card.Name == name && x.Chosen(ParadigmCard) is not null))
            return true;
        var you = new PlayerSelector(PlayerKind.You);
        var id = new ObjectId(State.NextObjectId);
        var card = new CardDefinition(name, ManaCost.Free, [], ["Emblem"], [], null, null, null,
            [new TriggeredAbility(new PhaseEvent(new PhaseRef("FirstMainPhase", "Beginning", you)), CastsACopy("Paradigm"))], [], [], IsToken: false);
        Emit(new ObjectCreated(new GameObject(id, card, controller, controller, Zone.Command)));
        Emit(new ChoiceRecorded(id, ParadigmCard, resolved.Id.Value.ToString()));
        return true;
    }

    public void CounterSpell(ObjectId spell, Zone? to = null, int position = -1, PlayerId? controller = null, PlayerId? by = null, ObjectId? counterer = null)
    {
        var item = State.Stack.FirstOrDefault(x => x.Spell == spell);
        if (item is null)
            return;
        if (State.Object(spell) is { } obj && (CantBeCountered(obj, counterer is { } countering ? State.Object(countering) : null) ||Characteristics.Of(State, obj).Cant("BeCountered")))
        {
            Emit(new Note($"{obj.Card.Name} can't be countered"));
            return;
        }
        // "If a spell or ability you control would counter a spell, instead exile that spell and you may play that card without paying its mana cost" (Guile).
        if (by is { } countererPlayer && ReplaceCounter(spell, countererPlayer))
            return;
        Emit(new Countered(item.Id, by, item));
        // "Put it on top of its owner's library instead of into that player's graveyard": where the countering says.
        if (to is { } elsewhere && State.Object(spell) is { } put && (elsewhere != Zone.Battlefield || put.Card.IsPermanentCard))
        {
            MoveToZone(spell, elsewhere, elsewhere == Zone.Battlefield ? controller ?? item.Controller : null, position: position);
            return;
        }
        // (What would happen to it as it resolves doesn't.)
        _countering = spell;
        // (What only its being countered turns aside; what turns aside whatever goes to a graveyard, the move itself sees to, with the shuffle that goes with it.)
        try { MoveToZone(spell, State.Object(spell) is { } countered && Redirect(countered, Zone.Graveyard, countered: false) == Zone.Graveyard ? Redirect(countered, Zone.Graveyard, countered: true) : Zone.Graveyard); }
        finally { _countering = null; }
    }

    /// <summary>The spell being put into its owner's graveyard by being countered.</summary>
    ObjectId? _countering;

    // ---- State-based actions and triggers -----------------------------------------------------------------------

    public void CheckStateAndTriggers()
    {
        for (var round = 0; round < 50; round++)
        {
            var (before, heard) = (State, _pending.Count);
            StateBasedActions();
            _beforeActions = ReferenceEquals(State, before) ? null : (before, heard);
            if (State.Over)
                return;
            if (Madness())
                continue;
            LookAtWhatIsExiledWith();
            if (!PutTriggersOnStack())
                return;
        }
    }

    /// <summary>Cards discarded into exile by madness since the last check: their owners' choice to cast them waits for it.</summary>
    readonly List<(ObjectId Card, PlayerId Player, int ZoneChanges, Cost Cost)> _madness = [];

    /// <summary>
    /// Madness (702.35): each card discarded into exile is offered for its madness cost now, after what discarded it has
    /// finished; one not cast (or that can't be) goes to its owner's graveyard. False when none was waiting.
    /// </summary>
    bool Madness()
    {
        if (_madness.Count == 0)
            return false;
        var waiting = _madness.ToList();
        _madness.Clear();
        var stacked = false;
        foreach (var (id, player, changes, madness) in waiting)
        {
            if (State.Object(id) is not { Zone: Zone.Exile } exiled || exiled.ZoneChangeCount != changes)
                continue;
            // 702.35a: madness puts a triggered ability onto the stack; the choice to cast or move to the graveyard happens as it resolves.
            var item = new StackItem(State.NextStackId, player, id, StackKind.Triggered,
                [new MadnessTrigger(id, player, changes, madness)], [], 0,
                Description: $"{exiled.Card.Name} madness", SourceZoneChanges: changes);
            Emit(new Triggered(item));
            stacked = true;
        }
        return stacked;
    }

    internal void ResolveMadness(ObjectId id, PlayerId player, int changes, Cost madness)
    {
        if (State.Object(id) is not { Zone: Zone.Exile } exiled || exiled.ZoneChangeCount != changes)
            return;
        // The madness cost it had as it was discarded (one given in the hand stays its cost in exile).
        if (KeywordCastPayable(madness, exiled, player) && TargetsAvailable(SpellSlots(exiled.Card), player, id)
            && Decide(new YesNo(player, $"Cast {exiled.Card.Name} for its madness cost?")).Yes)
            Cast(id, player, 0, alternative: MadnessCast);
        if (State.Object(id) is { Zone: Zone.Exile } stayed && stayed.ZoneChangeCount == changes)
            MoveToZone(id, Zone.Graveyard);
    }

    readonly HashSet<(ObjectId, int)> _soulbondAsked = [];

    /// <summary>The permanents that entered the battlefield since soulbond last looked (Emit): a creature that only changed hands or became a creature isn't among them.</summary>
    readonly HashSet<ObjectId> _enteredSinceCheck = [];

    /// <summary>
    /// Soulbond: as a creature enters, its controller may pair it with another unpaired creature they control when either has
    /// soulbond (asked once per entry); a pair ends when either creature leaves, changes hands or stops being a creature.
    /// </summary>
    bool PairSoulbond()
    {
        var entered = _enteredSinceCheck.ToHashSet();
        _enteredSinceCheck.Clear();
        var changed = false;
        foreach (var obj in State.Battlefield.Where(x => x.PairedWith is not null).ToList())
            if (State.Object(obj.PairedWith.Value) is not { Zone: Zone.Battlefield } partner || partner.PairedWith != obj.Id || partner.Controller != obj.Controller
                || !Characteristics.Of(State, obj).IsCreature || !Characteristics.Of(State, partner).IsCreature)
            {
                Emit(new Unpaired(obj.Id));
                changed = true;
            }
        foreach (var entering in State.Battlefield.Where(x => entered.Contains(x.Id) && x.EnteredThisTurn && x.PairedWith is null && Characteristics.Of(State, x).IsCreature).ToList())
        {
            if (!_soulbondAsked.Add((entering.Id, entering.ZoneChangeCount)))
                continue;
            var soulbond = entering.Card.Keywords.Contains("Soulbond");
            var candidates = State.Battlefield
                .Where(x => x.Id != entering.Id && x.Controller == entering.Controller && x.PairedWith is null && Characteristics.Of(State, x).IsCreature && (soulbond || x.Card.Keywords.Contains("Soulbond")))
                .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            if (candidates.Count == 0 || !Decide(new YesNo(entering.Controller, $"Soulbond: pair {entering.Card.Name} with another creature?")).Yes)
                continue;
            var partner = Decide(new ChooseTargets(entering.Controller, "Soulbond: choose the creature to pair with", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
            Emit(new Paired(entering.Id, partner.Object.Value));
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// Mutate: the spell's card merges with the creature it targets, over it (the merged creature takes the spell's name, cost,
    /// types and size) or under it (the host keeps its own), with the abilities of both; the card itself is exiled with the merge
    /// noted, and the merged creature "mutates" for the triggers that say so.
    /// </summary>
    /// <summary>The choice a mutating card exiled under a merged permanent records: the permanent's id and zone-change count.</summary>
    public const string MergedWith = "MergedWith";

    void Mutate(GameObject spell, GameObject host)
    {
        var onTop = Decide(new YesNo(spell.Controller, $"Mutate: put {spell.Card.Name} on top of {host.Card.Name}?")).Yes;
        var top = onTop ? spell.Card : host.Card;
        var under = onTop ? host.Card : spell.Card;
        var merged = top with { Abilities = top.Abilities.AddRange(under.Abilities), Keywords = top.Keywords.Union(under.Keywords) };
        Emit(new BecameCopy(host.Id, merged, null));
        MoveToZone(spell.Id, Zone.Exile);
        Emit(new ChoiceRecorded(spell.Id, MergedWith, $"{host.Id.Value}:{State.Object(host.Id)?.ZoneChangeCount ?? host.ZoneChangeCount}"));
        Emit(new Mutated(host.Id, spell.Id));
    }

    /// <summary>
    /// "Enter as a copy of any creature, except … it has '…'": the copy as it enters followed only by abilities it is given,
    /// and "… when you do, exile that card" (what the copy was made of).
    /// </summary>
    public static bool EntersAsCopyThenGains(Effect effect) =>
        effect is Sequence { Steps: [BecomeCopy { Verb: "EntersAs" } or Optional { Effect: BecomeCopy { Verb: "EntersAs" } }, _, ..] } copying && copying.Steps.Skip(1).All(x => x is GrantAbility or WhenDone);

    /// <summary>
    /// "You may have this creature enter as a copy of any creature on the battlefield, except it's an illusion … and it has
    /// '…'": the abilities given after the copy are among what it differs in (707.9b), so it has them only as a copy, and
    /// a copy of it has them too.
    /// </summary>
    static Effect GainsAsExceptions(Effect effect)
    {
        if (effect is not Sequence { Steps: [var first, ..] } sequence || !EntersAsCopyThenGains(effect))
            return effect;
        var gains = sequence.Steps.Skip(1).OfType<GrantAbility>().ToList();
        if (gains.Count == 0)
            return effect;
        BecomeCopy With(BecomeCopy copy) => copy with { Exceptions = [.. copy.Exceptions ?? [], .. gains] };
        var copying = first switch
        {
            Optional { Effect: BecomeCopy copy } optional => optional with { Effect = With(copy) },
            BecomeCopy copy => With(copy),
            _ => first,
        };
        var after = sequence.Steps.Skip(1).Where(x => x is not GrantAbility).ToList();
        return after.Count == 0 ? copying : new Sequence([copying, .. after]);
    }

    /// <summary>Ascend on a permanent: its controller gets the city's blessing for the rest of the game once they control ten or more permanents.</summary>
    bool Ascend()
    {
        var changed = false;
        foreach (var player in State.PlayersInGame.Where(p => !State.Player(p).CitysBlessing).ToList())
        {
            var mine = State.Battlefield.Where(x => x.Controller == player).ToList();
            if (mine.Count >= 10 && mine.Any(x => !x.FaceDown && x.Card.Keywords.Contains("Ascend")))
            {
                Emit(new DesignationGained(player, "CitysBlessing"));
                changed = true;
            }
        }
        return changed;
    }

    void StateBasedActions()
    {
        if (_enteredSinceCheck.Count == 0 && ReferenceEquals(_settled, State.Answers))
#if VERIFY_QUIET
        {
            var same = State;
            CheckStateBasedActions();
            if (!ReferenceEquals(State, same))
                throw new InvalidOperationException($"VERIFY_QUIET: a state-based action was left: {_log[^1]}");
            return;
        }
#else
            return;
#endif
        // (Counters on their way to a trigger keep a saga or a battle: that check has to come again.)
        var (before, passing) = (State, _pending.Any(x => x.Event is CountersChanged));
        CheckStateBasedActions();
        _settled = !passing && ReferenceEquals(State, before) ? State.Answers : null;
    }

    /// <summary>
    /// What a state was found to have no state-based action, or no ability, left for (its answers, which it shares with one where only
    /// the priority is another's): the same question isn't gone through again as each player gets priority.
    /// </summary>
    StateAnswers _settled, _nothingTriggered;

    void CheckStateBasedActions()
    {
        for (var round = 0; round < 50; round++)
        {
            var changed = PhaseInWhenSourcesLeave();
            UpdateControl();
            if (EndLapsedCopies())
                changed = true;
            EndLapsedEffects();
            if (ApplyStandingTextChanges())
                changed = true;
            RevealStandingCards();
            AssignSectors();
            StartEngines();
            if (Ascend())
                changed = true;
            if (Storied())
                changed = true;
            if (LegendRule())
                changed = true;
            if (WorldRule())
                changed = true;
            if (RoleRule())
                changed = true;
            if (PairSoulbond())
                changed = true;

            // The game ended as an effect had a player win or lose it (104.1): what would have the other lose too comes too late
            // ("draw seven cards. Then if your library has no cards in it, you win the game").
            if (State.PlayersInGame.Count() == 1)
            {
                if (!State.Over)
                    Emit(new GameEnded(State.PlayersInGame.Single(), "last player standing"));
                return;
            }

            foreach (var player in State.Players.Where(x => !x.Lost))
            {
                // (704.5b asks about draws since the last check: one that didn't lost the game, a Lich's Mirror or a Platinum Angel there, is past.)
                if (player.DrewFromEmptyLibrary)
                    Emit(new EmptyLibraryDrawChecked(player.Id));
                if (player.Life <= 0 && !OutcomeBarred(player.Id, "Lose", forLife: true) || (player.DrewFromEmptyLibrary || player.Poison >= 10) && !OutcomeBarred(player.Id, "Lose"))
                {
                    if (ReplaceLoss(player.Id))
                    {
                        changed = true;
                        continue;
                    }
                    // (The loss that applies: at -34 life under Phyrexian Unlife, a draw from the empty library lost it, not life.)
                    var forLife = player.Life <= 0 && !OutcomeBarred(player.Id, "Lose", forLife: true);
                    Emit(new PlayerLost(player.Id, forLife ? "life" : player.Poison >= 10 ? "poison" : "empty library"));
                    changed = true;
                }
            }

            var inGame = State.PlayersInGame.ToList();
            if (inGame.Count <= 1)
            {
                // Once: a later check of a game already over doesn't end it again.
                if (!State.Over)
                    Emit(new GameEnded(inGame.Count == 1 ? inGame[0] : null, "last player standing"));
                return;
            }

            // A battle with no defense counters, a Siege without a protector (Battles).
            if (BattleRules())
                changed = true;

            // The creatures dying together (704.3): a replacement one of them has still applies to the others ("if a creature
            // dealt damage this turn by a source you controlled would die, exile it instead": Etching of Kumano traded with an
            // Old-Growth Troll, which died and came back).
            _diesTogether = State.Battlefield.Where(x => Characteristics.Of(State, x) is { IsCreature: true } t
                && (t.Toughness <= 0 || x.Damage > 0 && x.Damage >= LethalThreshold(t) || x.CounterMap.ContainsKey("deathtouch-damage"))).ToList();
            foreach (var obj in State.Battlefield.ToList())
            {
                if (State.Object(obj.Id)?.Zone != Zone.Battlefield)
                    continue;
                var traits = Characteristics.Of(State, obj);
                // 506.4: an attacker or blocker that stops being a creature is removed from combat (a creature that Swift Reconfiguration makes a vehicle).
                if (!traits.IsCreature && (obj.Attacking || obj.Blocking is not null))
                    Emit(new RemovedFromCombat(obj.Id));
                // 708.2: a face-down permanent is a nameless 2/2 with no subtypes or text: not an aura, equipment, saga or planeswalker, whatever card is under it.
                var card = CopiableCard(obj);
                if (traits.IsCreature)
                {
                    if (traits.Toughness <= 0)
                    {
                        MoveToZone(obj.Id, Zone.Graveyard);
                        changed = true;
                        continue;
                    }
                    // 704.5g: damage marked on it, at least its toughness (its power, under "lethal damage … is determined by their power",
                    // where a 0-power creature with no damage on it isn't dealt lethal damage).
                    var lethalByDamage = traits.Cant("LethalDamageFromMultipleSources")
                        ? (obj.DamageBySource?.Values.Any(d => d > 0 && d >= LethalThreshold(traits)) == true)
                        : obj.Damage > 0 && obj.Damage >= LethalThreshold(traits);
                    if ((lethalByDamage || obj.CounterMap.ContainsKey("deathtouch-damage")) && Destroy(obj.Id))
                    {
                        changed = true;
                        continue;
                    }
                }
                // A saga is sacrificed once its last chapter has triggered and left the stack: not while that chapter is on the stack, nor before its lore counters have been read for triggers.
                // (Only a saga with chapter abilities now: one that lost them, "all lands lose all abilities except mana abilities", stays, 714.4.)
                if (card.IsSaga && card.FinalChapter is { } final && obj.CountersOf("lore") >= final && !State.Stack.Any(x => x.Source == obj.Id && x.Kind == StackKind.Triggered)
                    && Characteristics.AbilitiesOf(State, obj).Any(x => x is ChapterAbility)
                    && !_pending.Any(x => x.Event is CountersChanged { Kind: "lore", Delta: > 0 } lore && lore.Object == obj.Id))
                {
                    Sacrifice(obj.Controller, obj.Id);
                    changed = true;
                    continue;
                }
                if (card.IsPlaneswalker && obj.CountersOf("loyalty") <= 0 && !ExemptFromZeroLoyalty(obj))
                {
                    MoveToZone(obj.Id, Zone.Graveyard);
                    changed = true;
                    continue;
                }
                if (card.IsAura && obj.AttachedToPlayer is { } cursed && State.Player(cursed).Lost)
                {
                    MoveToZone(obj.Id, Zone.Graveyard);
                    changed = true;
                    continue;
                }
                // (An aura that enchants a card in a graveyard, Animate Dead, stays while that card is there.) One that became an aura
                // (a licid: "becomes an aura enchantment with enchant creature") likewise, once what it enchanted is gone.
                // (And without its abilities it has no enchant ability: it can enchant nothing (Immovable Rod).)
                // (One made a forest land and nothing else, Song of the Dryads, is no aura or equipment any more.)
                var attaches = traits.Subtypes.Overlaps(["Aura", "Equipment", "Fortification"]) || (card.IsAura || card.IsEquipment || card.IsFortification) && (card.IsLand || !traits.Types.Contains("Land"));
                if (traits.Subtypes.Contains("Aura") && traits.LostAbilities
                    || attaches && (card.IsAura || traits.Subtypes.Contains("Aura")) && obj.AttachedToPlayer is null && (obj.AttachedTo is null || State.Object(obj.AttachedTo.Value) is not { } enchanted
                    || enchanted.Zone != Zone.Battlefield && !CouldEnchant(obj, enchanted)
                    || enchanted.Zone == Zone.Battlefield && Keywords.ProtectedFrom(State, enchanted, Characteristics.Of(State, enchanted), obj) && !ProtectionExempt(obj)))
                {
                    MoveToZone(obj.Id, Zone.Graveyard);
                    changed = true;
                }
                // 704.5p: a permanent that's attached and is no longer an aura, equipment or fortification (a rock once Bludgeon Brawl
                // has gone, a treasure once Gemcutter Buccaneer has) becomes unattached.
                if (obj.AttachedTo is not null && !attaches)
                {
                    Emit(new Attached(obj.Id, null));
                    changed = true;
                }
                else if ((card.IsEquipment || card.IsFortification) && obj.AttachedTo is { } host && State.Object(host)?.Zone != Zone.Battlefield)
                {
                    Emit(new Attached(obj.Id, null));
                    changed = true;
                }
                // "This equipment can be attached only to a creature with toughness 4 or greater": it falls off anything else. And
                // 704.5n: an equipment on what is no longer a creature (an animated artifact back to itself), a fortification on what
                // is no longer a land, becomes unattached.
                // (And 301.5c: an equipment that's become a creature, without reconfigure, equips nothing.)
                else if ((card.IsEquipment || card.IsFortification) && obj.AttachedTo is { } wearer && State.Object(wearer) is { } worn
                    && (!MayBeAttachedTo(obj, worn) || !Characteristics.Of(State, worn).Types.Contains(card.IsEquipment ? "Creature" : "Land")
                        || card.IsEquipment && Characteristics.Of(State, obj) is { } self && self.Types.Contains("Creature") && !self.HasKeyword("Reconfigure")))
                {
                    Emit(new Attached(obj.Id, null));
                    changed = true;
                }
                // "Can't be enchanted", and 704.5m: an aura on something it couldn't enchant ("enchant creature" on what stopped
                // being a creature, "enchant creature with another aura attached to it" once the other aura has gone) is put
                // into its owner's graveyard.
                else if (card.IsAura && obj.AttachedTo is { } enchantedId && State.Object(obj.Id)?.Zone == Zone.Battlefield
                    && State.Object(enchantedId) is { Zone: Zone.Battlefield } unenchantable && !CouldEnchant(obj, unenchantable))
                {
                    MoveToZone(obj.Id, Zone.Graveyard);
                    changed = true;
                }
            }
            _diesTogether = null;

            // At the same time as the deaths above (704.3): what died had its counters of both kinds (Vastwood Hydra, undying).
            if (AnnihilateCounters())
                changed = true;

            foreach (var token in State.All.Where(x => x.IsToken && x.Zone != Zone.Battlefield && x.Zone != Zone.Stack).ToList())
            {
                Emit(new ObjectCeased(token.Id));
                changed = true;
            }

            if (!changed)
                return;
        }
    }

    /// <summary>Puts the abilities triggered by the events since the last check on the stack, active player's first; true when any were.</summary>
    /// <summary>
    /// Panharmonicon and its kin: "if an artifact or creature entering (a creature dying, a creature attacking) causes a triggered
    /// ability of a permanent you control to trigger, that ability triggers an additional time": the triggers an event caused, again.
    /// </summary>
    /// <remarks>What leaves the battlefield does so with what left it together (<paramref name="leaving"/>, each with the state it left): "a creature dying at the same time as
    /// Drivnod (including Drivnod itself dying) …".</remarks>
    IEnumerable<PendingTrigger> AdditionalTriggersFor(GameEvent evt, List<PendingTrigger> fromEvent, GameState after, IEnumerable<(GameObject Object, GameState Before)> leaving)
    {
        if (fromEvent.Count == 0)
            yield break;
        foreach (var (holder, there) in after.Battlefield.Select(x => (x, after)).Concat(leaving).ToList())
            foreach (var ability in Characteristics.AbilitiesOf(there, holder).OfType<StaticAbility>())
            {
                if (ability.Effect is not AdditionalTriggers more)
                    continue;
                var ctx = new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (ability.While is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                // "If a triggered ability of a legendary creature you control triggers, that ability triggers an additional time": whatever set it off.
                if (more.Event is null && more.Cause is null)
                {
                    foreach (var trigger in fromEvent)
                        // ("… of a colorless spell you control or …": one still on the stack, where the text names spells.)
                        if (trigger.Delayed is null && (trigger.Source.Zone == Zone.Battlefield || trigger.Source.Zone == Zone.Stack && NamesSpells(more.Source)) && TriggersAgainFor(more.Source, trigger.Source, holder, after, ctx))
                            yield return trigger;
                    continue;
                }
                // "If a player drawing a card causes …" (Krang), "if you gaining life causes …" (Dr. Beverly Crusher): the player whose event it is.
                if (more.Cause is PlayerSelector who)
                {
                    PlayerId? actor = (more.Event, evt) switch
                    {
                        ("Drawing", Drew drew) => drew.Player,
                        ("GainingLife", LifeChanged { Delta: > 0 } gained) => gained.Player,
                        _ => null,
                    };
                    if (actor is { } acting && Triggers.PlayerIs(who, acting, holder))
                        foreach (var trigger in fromEvent)
                            if (trigger.Delayed is null && trigger.Source.Zone == Zone.Battlefield && TriggersAgainFor(more.Source, trigger.Source, holder, after, ctx))
                                yield return trigger;
                    continue;
                }
                // The objects whose entering, dying or attacking this event is.
                ImmutableList<ObjectId> causes = (more.Event, evt) switch
                {
                    ("Entering" or "EnteringOrLeaving", ZoneMoved { To: Zone.Battlefield } entered) => [entered.Object],
                    ("Dying", ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } died) => [died.Object],
                    // "A legendary permanent or an artifact entering or leaving the battlefield" (Gandalf the White).
                    ("EnteringOrLeaving", ZoneMoved { From: Zone.Battlefield } left) => [left.Object],
                    ("Attacking", AttackersDeclared attacked) => attacked.Attackers,
                    // "A creature you control dealing combat damage to a player" (Felix Five-Boots): the source of that damage.
                    ("DealingCombatDamageToAPlayer", DamageDealt { Combat: true, Target.IsPlayer: true, Source: { } dealer }) => [dealer],
                    // "A creature you control being dealt damage" (Wayta, Trainer Prodigy): what was dealt it.
                    ("BeingDealtDamage", DamageDealt { Target.IsObject: true, Amount: > 0 } dealt) => [dealt.Target.Object.Value],
                    // "Turning a face-down permanent face up" (Panoptic Projektor).
                    ("TurningFaceUp", TurnedFace { FaceDown: false } turned) => [turned.Object],
                    // "You casting or copying an instant or sorcery spell" (Veyran, Voice of Duality): the spell.
                    ("CastingOrCopying", SpellCast { Item.Spell: { } cast }) => [cast],
                    ("CastingOrCopying", SpellCopied { Item.Spell: { } copy }) => [copy],
                    _ => [],
                };
                // "A legendary permanent or an artifact entering …" (Gandalf the White): either kind of cause.
                bool CauseIs(Selector wanted, GameObject cause) => wanted switch
                {
                    ObjectSelector { Filter: var filter } => Filters.Matches(after, filter with { Zone = null }, cause with { Zone = Zone.Battlefield }, holder.Controller, holder.Id, ctx: ctx),
                    Union { Conjunction: Connective.Or } either => either.Members.Any(x => CauseIs(x, cause)),
                    _ => true,
                };
                bool Caused(ObjectId id) =>
                    (after.Object(id) ?? after.LastKnownOf(id)) is { } cause && CauseIs(more.Cause, cause);
                var caused = causes.Where(Caused).ToList();
                if (caused.Count == 0)
                    continue;
                foreach (var trigger in fromEvent)
                {
                    // The ability must be one of the permanents the holder names ("a permanent you control"), and about a cause that qualifies.
                    if (more.Source is ObjectSelector { Filter: var ofWhich } && !Filters.Matches(after, ofWhich with { Zone = null }, trigger.Source with { Zone = Zone.Battlefield }, holder.Controller, holder.Id, ctx: ctx))
                        continue;
                    // "A triggered ability of this creature or an emblem you own": the holder itself, or what else the union names.
                    if (more.Source is Self or Union && !TriggersAgainFor(more.Source, trigger.Source, holder, after, ctx))
                        continue;
                    if (trigger.Subject is { IsObject: true } about && causes.Contains(about.Object.Value) && !caused.Contains(about.Object.Value))
                        continue;
                    yield return trigger;
                }
            }
    }

    /// <summary>Whether <paramref name="source"/> is a permanent whose triggered abilities <paramref name="holder"/> makes trigger again: "another creature you control of the chosen type", "equipped creature".</summary>
    static bool NamesSpells(Selector source) =>
        source is Union { Members: { } members } ? members.Any(NamesSpells) : source is ObjectSelector { Filter.Kinds: { } kinds } && kinds.Any(x => x.Value == nameof(ObjectKind.Spell));

    static bool TriggersAgainFor(Selector whose, GameObject source, GameObject holder, GameState state, EffectContext ctx) =>
        whose switch
        {
            null => source.Controller == holder.Controller,
            Self => source.Id == holder.Id,
            ObjectSelector { Quantifier: Quantifier.Attached } => holder.AttachedTo == source.Id,
            ObjectSelector selector => (!selector.Other || source.Id != holder.Id) && Filters.Matches(state, selector.Filter with { Zone = null }, source, holder.Controller, holder.Id, ctx: ctx),
            Union union => union.Members.Any(m => TriggersAgainFor(m, source, holder, state, ctx)),
            _ => false,
        };

    /// <summary>Triggers to put on the stack whatever happened (see <see cref="ForceTrigger"/>).</summary>
    readonly List<PendingTrigger> _forced = [];

    /// <summary>
    /// Has a triggered ability of <paramref name="source"/> trigger as though its event had just happened, about
    /// <paramref name="subject"/> and with <paramref name="amount"/> as the event's amount; it goes on the stack the
    /// next time triggers do. For tools that exercise abilities one at a time.
    /// </summary>
    public void ForceTrigger(ObjectId source, TriggeredAbility ability, int index, TargetRef? subject = null, int? amount = null)
    {
        if (State.Object(source) is { } holder)
            _forced.Add(new PendingTrigger(holder, ability, subject, holder.Controller, AbilityIndex: index, Amount: amount));
    }

    readonly List<(GameEvent Event, ObjectId Object, PlayerId Player, GameState Before, GameState After)> _tappedForMana = [];

    // The events whose triggered mana abilities resolved at once, so they don't trigger again on the stack.
    readonly HashSet<GameEvent> _manaTriggered = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The triggered mana abilities (605.1b) that permanents just tapped for mana set off, resolved at once (605.4a): "whenever a land is
    /// tapped for mana, its controller adds an additional {g}". The mana is the tapping player's ("that player adds", "its controller adds").
    /// </summary>
    void ResolveManaTriggers()
    {
        var tapped = _tappedForMana.ToList();
        _tappedForMana.Clear();
        // Once for all the mana one ability makes ("add {r}{r}" sets off "whenever … adds mana of the chosen color" once).
        HashSet<(ObjectId, TriggeredAbility, ObjectId)> fired = [];
        foreach (var (evt, made, player, before, after) in tapped)
        {
            _manaTriggered.Add(evt);
            foreach (var trigger in Triggers.For(evt, after, before).Where(x => ManaPayment.IsManaTrigger(x.Ability)).ToList())
            {
                if (!fired.Add((trigger.Source.Id, trigger.Ability, made)))
                    continue;
                var bindings = new Dictionary<string, ImmutableList<TargetRef>>();
                if (trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } binding } })
                    bindings[binding] = [TargetRef.Of(made)];
                var ctx = new EffectContext(this, player, trigger.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
                    Bindings: bindings, TriggerSubject: trigger.Subject, Last: [TargetRef.Of(made)]);
                if (trigger.Ability.If is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                Interpreter.Execute(trigger.Ability.Effect, ctx);
            }
        }
    }

    /// <summary>
    /// 603.3b: each player puts the triggered abilities they control on the stack in any order they choose (the active
    /// player's first, then the other's, as <see cref="PutTriggersOnStack"/> goes). A player with two or more that
    /// differ is asked which resolves first, then which next, and so on; they go on the stack in the reverse of that
    /// order. Copies of one ability of the same card (two Gremlin Tamers' Eerie) aren't asked about: any order is the same.
    /// </summary>
    List<PendingTrigger> InChosenOrder(List<PendingTrigger> triggered)
    {
        var ordered = new List<PendingTrigger>(triggered.Count);
        foreach (var controller in State.TurnOrderFrom(State.ActivePlayer))
        {
            var mine = triggered.Where(x => x.Controller == controller).ToList();
            var resolvingFirst = new List<PendingTrigger>();
            while (mine.Count > 1 && mine.Select(x => (x.Source.Card.Name, x.AbilityIndex, x.Delayed?.Id)).Distinct().Count() > 1)
            {
                var options = mine.Select(x => DescribeTrigger(x, mine)).ToImmutableList();
                var pick = Math.Clamp(Decide(new ChooseOne(controller, TriggerOrderPrompt, options) { TriggerEffects = mine.Select(x => x.Ability.Effect).ToImmutableList(), TriggerSources = mine.Select(x => x.Source.Id).ToImmutableList() }).Index, 0, mine.Count - 1);
                resolvingFirst.Add(mine[pick]);
                mine.RemoveAt(pick);
            }
            resolvingFirst.AddRange(mine);
            // The first to resolve goes on the stack last.
            resolvingFirst.Reverse();
            ordered.AddRange(resolvingFirst);
        }
        return ordered;
    }

    /// <summary>A pending triggered ability as its controller is offered it: its source, and which of its abilities where the source has several among them.</summary>
    public string DescribeTrigger(PendingTrigger trigger, IReadOnlyList<PendingTrigger> among)
    {
        var name = trigger.Source.FaceDown ? "Face-down creature" : trigger.Source.Card.Name;
        var what = trigger.Delayed is not null ? " (delayed trigger)" : trigger.Done?.Text is { } whenYouDo ? $" ({whenYouDo})" : "";
        // One of the card's triggers among its others: by its trigger as printed ("Aethersnipe: When this creature enters"),
        // else by its keyword or what it does.
        if (trigger.Done?.Text is null && among.Count(x => x.Source.Card.Name == trigger.Source.Card.Name && x.AbilityIndex != trigger.AbilityIndex) > 0)
            what += trigger.Ability.Effect is { } effect && Interpreter.TriggerText.TryGetValue(effect, out var printed) ? $" ({printed})" : $" ({TriggerNames.Does(trigger.Ability) ?? "another of its abilities"})";
        // (A delayed trigger's object is named only on the battlefield: Portent's "draw a card at the beginning of the next
        // turn's upkeep" remembers a card it moved, by then in a hand, which isn't what the trigger is for.)
        if (trigger.Subject is { } about && (about.Object is { } o ? (trigger.Delayed is null || State.Object(o)?.Zone == Zone.Battlefield ? State.Object(o)?.Card.Name : null) : about.Player is { } p ? State.Player(p).Name : null) is { } subject && subject != trigger.Source.Card.Name)
            what += $", for {subject}";
        return name + what;
    }

    bool PutTriggersOnStack()
    {
        if (ReferenceEquals(_nothingTriggered, State.Answers) && _tappedForMana.Count == 0 && _manaTriggered.Count == 0 && _forced.Count == 0 && _pending.All(x => Triggers.Unheard(x.Event)))
        {
#if VERIFY_QUIET
            var same = State;
            if (PutPendingTriggers() || !ReferenceEquals(State, same))
                throw new InvalidOperationException("VERIFY_QUIET: an ability was left to trigger");
#endif
            _pending.Clear();
            return false;
        }
        var before = State;
        var any = PutPendingTriggers();
        _nothingTriggered = !any && ReferenceEquals(State, before) ? State.Answers : null;
        return any;
    }

    bool PutPendingTriggers()
    {
        // A permanent tapped for mana with no mana ability resolving after (an effect that taps it "for mana"): its triggered mana abilities now.
        if (_tappedForMana.Count > 0)
            ResolveManaTriggers();
        var pending = CopiesAsAimed(_pending);
        var heard = (_beforeActions?.Heard ?? 0) - (_pending.Count - pending.Count);
        var beforeActions = _beforeActions?.State;
        _beforeActions = null;
        _pending.Clear();
        var manaTriggered = _manaTriggered.ToHashSet(ReferenceEqualityComparer.Instance);
        _manaTriggered.Clear();

        // ("If a triggered ability of another creature you control … triggers, it triggers an additional time" (Roaming Throne): a "when you do" too.)
        List<PendingTrigger> triggered = [.. StateTriggers(), .. _forced, .. _forced.Where(x => x.Done is not null).ToList() is { Count: > 0 } done ? AdditionalTriggersFor(null, done, State, []) : []];
        _forced.Clear();
        if (pending.Count == 0 && triggered.Count == 0)
            return false;
        HashSet<PendingTrigger> fromEntering = new(ReferenceEqualityComparer.Instance);
        // "Whenever a creature you control attacking causes a triggered ability of that creature to trigger": the attackers' own triggers.
        HashSet<PendingTrigger> fromAttacking = new(ReferenceEqualityComparer.Instance);
        Dictionary<PendingTrigger, DamageDealt> ofDamage = new(ReferenceEqualityComparer.Instance);
        DamageDealt hurt = null;
        // 603.10a: permanents that left the battlefield earlier in the same event (one resolution, or one check of the state-based
        // actions), as each was just before it left.
        List<(GameObject Object, GameState Before)> leftTogether = [];
        // Those of them sacrificed together: "whenever a player sacrifices another permanent" (Mazirek) of one sees the others given with it.
        List<(GameObject Object, GameState Before)> sacrificedTogether = [];
        // And those destroyed by one effect: "whenever a spell or ability an opponent controls destroys a noncreature permanent you control" (Karmic Justice).
        List<(GameObject Object, GameState Before)> destroyedTogether = [];
        // "You may have this creature enter as a copy of any creature on the battlefield": the copy is how it enters (614.1c),
        // though it's recorded just after; what triggers on its entering sees it as the copy (Clone of Kitchen Finks gains 2 life).
        Dictionary<int, GameState> enteredAsCopy = [];
        for (var i = 0; i < pending.Count; i++)
            if (pending[i].Event is ZoneMoved { To: Zone.Battlefield } entering)
                for (var j = i + 1; j < pending.Count && pending[j].Event is not (Resolved or Triggered or ResolutionBegan or SpellCast or AbilityActivated or PriorityGiven or StepBegan); j++)
                {
                    if (pending[j].Event is BecameCopy { UntilTurn: null } copied && copied.Object == entering.Object)
                    {
                        enteredAsCopy[i] = pending[j].After;
                        break;
                    }
                    // "Return it to the battlefield. It's an aura enchantment with enchant forest you control …" (Old-Growth Troll):
                    // what it is as it returns, for good, is what it entered as (Kiora drew for the Troll as a creature).
                    if (pending[j].Event is TemporaryEffectAdded { Effect: { UntilEndOfTurn: null, TypeChange: not null } becomes } && becomes.Target == entering.Object)
                    {
                        var last = j;
                        for (var k = j + 1; k < pending.Count && pending[k].Event is TemporaryEffectAdded { Effect: { UntilEndOfTurn: null } more } && more.Target == entering.Object; k++)
                            last = k;
                        enteredAsCopy[i] = pending[last].After;
                        break;
                    }
                }
        // 603.6a: permanents entering together (Genesis Wave's five Allies) each see the others enter: an "another Ally enters"
        // ability of one of them triggers for the ones after it in the run too, judged after the last of them is on the
        // battlefield (each Kalastria Healer saw only itself and the Allies put after it).
        Dictionary<int, GameState> enteredTogether = [];
        for (var i = 0; i < pending.Count; i++)
        {
            if (pending[i].Event is not ZoneMoved { To: Zone.Battlefield })
                continue;
            var last = i;
            for (var j = i + 1; j < pending.Count && RunsOn(pending[j].Event); j++)
                if (pending[j].Event is ZoneMoved { To: Zone.Battlefield })
                    last = j;
            if (last > i)
                for (var k = i; k < last; k++)
                    if (pending[k].Event is ZoneMoved { To: Zone.Battlefield } && !enteredAsCopy.ContainsKey(k))
                        enteredTogether[k] = pending[last].After;
            i = last;
        }
        for (var at = 0; at < pending.Count; at++)
        {
            var (evt, before, after) = pending[at];
            if (enteredAsCopy.TryGetValue(at, out var asCopy))
                after = asCopy;
            else if (enteredTogether.TryGetValue(at, out var together))
                after = together;
            if (evt is ResolutionBegan or Resolved or Triggered or SpellCast or AbilityActivated or PriorityGiven or StepBegan or TurnBegan or CombatEnded)
            {
                leftTogether.Clear();
                destroyedTogether.Clear();
            }
            if (!SacrificesRunOn(evt))
                sacrificedTogether.Clear();
            var lookBack = evt is ZoneMoved { From: Zone.Battlefield } ? leftTogether.ToList() : evt is Sacrificed && sacrificedTogether.Count > 0 ? sacrificedTogether.ToList()
                : evt is Destroyed && destroyedTogether.Count > 0 ? destroyedTogether.ToList() : null;
            if (evt is ZoneMoved { From: Zone.Battlefield } gone && before.Object(gone.Object) is { } was)
            {
                leftTogether.Add((was, before));
                if (at > 0 && pending[at - 1].Event is Sacrificed given && given.Object == gone.Object)
                    sacrificedTogether.Add((was, before));
                if (at > 0 && pending[at - 1].Event is Destroyed wrecked && wrecked.Object == gone.Object)
                    destroyedTogether.Add((was, before));
            }
            // "Creatures entering don't cause abilities to trigger."
            // "… don't cause abilities of permanents your opponents control to trigger": only those permanents' abilities.
            var silencers = TriggerSilencers(evt, before, after, lookBack);
            var fromEvent = silencers.Any(x => x.Rule.Holders is null) ? [] : Triggers.For(evt, after, before, lookBack).Where(x => silencers.Count == 0 || !Silenced(x, silencers, after))
                .Where(x => !KeywordSilenced(x, after) && !LeftWithIt(x, pending, at)).Where(x => !manaTriggered.Contains(evt) || !ManaPayment.IsManaTrigger(x.Ability))
                // (Sacrificed or destroyed, it is about to go to its graveyard: "put that card onto the battlefield" is the card there,
                // It That Betrays and Tergrid, who left everything where it was.)
                .Select(x => evt is not (Sacrificed or Destroyed) && x.Subject is { IsObject: true } about && after.Object(about.Object.Value) is { Zone: Zone.Battlefield } subject ? x with { SubjectZoneChanges = subject.ZoneChangeCount } : x)
                .Where(x => at >= heard || HeldAsItTriggered(x, beforeActions)).ToList();
            var extra = AdditionalTriggersFor(evt, fromEvent, after, lookBack is null ? [] : before.Object((evt as ZoneMoved)?.Object ?? default) is { } itself ? lookBack.Append((itself, before)) : lookBack);
            triggered.AddRange(fromEvent);
            triggered.AddRange(extra);
            triggered.AddRange(Triggers.OfThoseBuriedWith(pending, at));
            // (What a player loses and gets by damage follows it at once: the life, the poison counters.)
            if (evt is DamageDealt { Target.IsPlayer: true } hurting)
                hurt = hurting;
            if ((evt as DamageDealt ?? (evt is LifeChanged { Delta: < 0, Reason: "damage", Player: var loser } && hurt?.Target.Player == loser || evt is PoisonChanged { Delta: > 0, Player: var poisoned } && hurt?.Target.Player == poisoned ? hurt : null)) is { } damage)
                foreach (var t in fromEvent)
                    ofDamage[t] = damage;
            if (evt is ZoneMoved { To: Zone.Battlefield })
            {
                foreach (var t in fromEvent) fromEntering.Add(t);
                foreach (var t in extra) fromEntering.Add(t);
            }
            if (evt is AttackersDeclared declared)
                foreach (var t in fromEvent.Concat(extra).Where(x => declared.Attackers.Contains(x.Source.Id)))
                    fromAttacking.Add(t);
            // "Until a player casts a creature spell", "until this card is cast from exile": a lasting effect ends on its event.
            foreach (var lasting in State.Temporary.Where(x => x.Until is not null).ToList())
                if ((lasting.WhileSource is { } holder ? after.Object(holder) ?? after.LastKnownOf(holder) : null) is { } source && Triggers.Match(lasting.Until, evt, source, after, before) is { Fires: true })
                    Emit(new TemporaryEffectEnded(lasting));
            // A lasting trigger "for as long as this creature remains tapped" ends as its source untaps or leaves.
            foreach (var ending in State.DelayedTriggers.Where(x => x.Until is not null).ToList())
                if ((ending.Source is { } holder ? after.Object(holder) ?? after.LastKnownOf(holder) : null) is { } source && Triggers.Match(ending.Until, evt, source, after, before) is { Fires: true })
                    Emit(new DelayedTriggerRemoved(ending.Id));
        }
        // "Whenever one or more creatures die" triggers once for all that happened together, and "that many" is how many
        // did (or, of events with an amount of their own, their total).
        var once = new Dictionary<(ObjectId, TriggeredAbility), int>();
        for (var i = 0; i < triggered.Count; i++)
        {
            // "Whenever one or more other permanents phase out" (The War Doctor): not when it phases out with them.
            var ofPhasing = triggered[i].Ability.Trigger is EffectEvent { Effect: Phasing { Objects: ObjectSelector { Count: Special { Kind: "OneOrMore" } } } };
            if (ofPhasing && State.Object(triggered[i].Source.Id) is { PhasedOut: true })
            {
                triggered.RemoveAt(i--);
                continue;
            }
            if (!ofPhasing && !Triggers.OfOneOrMore(triggered[i].Ability.Trigger, triggered[i].Source.Id, triggered[i].Subject)
                && triggered[i].Ability.Trigger is not ObjectEvent { Events: ["DealsDamageToOneOrMoreCreatures" or "DealsCombatDamageToOneOrMoreBlockingCreatures"] })
                continue;
            var key = (triggered[i].Source.Id, triggered[i].Ability);
            if (once.TryGetValue(key, out var first))
            {
                TargetRef[] Of(PendingTrigger x) => x.Group?.ToArray() ?? (x.Subject is { } about ? [about] : []);
                triggered[first] = triggered[first] with { Amount = (triggered[first].Amount ?? 1) + (triggered[i].Amount ?? 1), Group = [.. Of(triggered[first]), .. Of(triggered[i])] };
                triggered.RemoveAt(i--);
            }
            else
            {
                once[key] = i;
                triggered[i] = triggered[i] with { Amount = triggered[i].Amount ?? 1 };
            }
        }
        // "Whenever you discard one or more cards", "whenever you sacrifice one or more Foods", "when you discard one or more cards this
        // way": once for all that were discarded or sacrificed together, about all of them ("that many" is how many). "Whenever a player
        // discards one or more cards" is once for each player who did.
        var lostTogether = new Dictionary<(ObjectId, TriggeredAbility, PlayerId?), int>();
        for (var i = 0; i < triggered.Count; i++)
        {
            if (triggered[i].Ability.Trigger is not (PlayerEvent { Event: "DiscardsOneOrMoreCards" }
                // "Whenever you put one or more +1/+1 counters on one or more other heroes": once for all that got them together.
                or EffectEvent { Effect: PutCounters { Objects: ObjectSelector { Count: Special { Kind: "OneOrMore" } } } }
                or EffectEvent { Effect: Discard { Count: Special { Kind: "OneOrMore" } } or Sacrifice { Objects: ObjectSelector { Count: Special { Kind: "OneOrMore" } } } }
                or PlayerAction { Action: "Discard", FromHand: false, What: ObjectSelector { Count: Special { Kind: "OneOrMore" } } }))
                continue;
            var key = (triggered[i].Source.Id, triggered[i].Ability, triggered[i].Subject is { IsPlayer: true } by ? by.Player : null);
            var about = triggered[i].Bound is { } lost ? TargetRef.Of(lost) : triggered[i].Subject;
            if (lostTogether.TryGetValue(key, out var first))
            {
                triggered[first] = triggered[first] with { Amount = triggered[first].Amount + 1, Group = about is { } one ? triggered[first].Group.Add(one) : triggered[first].Group };
                triggered.RemoveAt(i--);
            }
            else
            {
                lostTogether[key] = i;
                triggered[i] = triggered[i] with { Amount = 1, Group = about is { } one ? [one] : [] };
            }
        }
        CountersTogether.Join(triggered);
        // "Whenever this creature deals combat damage", "whenever this creature is dealt damage": damage dealt at one time is one event.
        if (ofDamage.Count > 1)
            PutDamageTogether(triggered, ofDamage);
        // "Whenever a land's ability causes you to add one or more mana of the chosen color": the mana one ability makes
        // ("add {r}{r}", each mana of "two mana in any combination of colors") triggers it once.
        HashSet<(ObjectId, TriggeredAbility, ObjectId?)> adding = [];
        for (var i = 0; i < triggered.Count; i++)
            if (triggered[i].Ability.Trigger is ObjectEvent { Events: [Triggers.AddsManaOfTheChosenColor or Triggers.IsTappedForColorlessMana] }
                && !adding.Add((triggered[i].Source.Id, triggered[i].Ability, triggered[i].Bound)))
                triggered.RemoveAt(i--);
        // "For the first time each turn" (Emberheart Challenger's valiant, targeted by two Manifold Mouse triggers put on the
        // stack together): the later events found the count still 0, the first trigger not yet on the stack; it triggers once.
        HashSet<(ObjectId, int)> firstTimes = [];
        for (var i = 0; i < triggered.Count; i++)
            if (triggered[i] is { AbilityIndex: >= 0, Delayed: null } firstTime
                && firstTime.Ability.Trigger is ObjectEvent { Only: "FirstTimeEachTurn" } or PlayerEvent { Timing: "FirstTimeEachTurn" or "FirstTimeDuringEachOfYourTurns" }
                && !firstTimes.Add((firstTime.Source.Id, firstTime.AbilityIndex)))
                triggered.RemoveAt(i--);

        // An intervening "if" that doesn't hold: it doesn't trigger (rule 603.4), so it isn't offered to be ordered either
        // (Stormchaser's Talent's level 3 trigger was listed at level 1).
        var heldBefore = triggered.Where(IsForTheFirstTime).ToList();
        triggered.RemoveAll(trigger => trigger.Ability.If is { } condition
            && Conditions.Evaluate(condition, new EffectContext(this, trigger.Controller, trigger.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), X: TriggerX(trigger), Bindings: BoundIn(trigger), TriggerSubject: trigger.Subject, Last: trigger.Subject is { } s ? [s] : null, LastAmount: trigger.Amount ?? 0)) != true);

        // "Whenever a creature deals combat damage to an opponent, if that creature …": what the subject's binding names, as the effect will read it.
        static Dictionary<string, ImmutableList<TargetRef>> BoundIn(PendingTrigger trigger) =>
            trigger.Bound is { } dealer && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } named } } ? new() { [named] = [TargetRef.Of(dealer)] } : [];

        // "Whenever this vehicle becomes crewed for the first time each turn, if it was crewed by exactly two creatures" (Mighty Servant of
        // Leuk-o): crewed by one it was for the first time all the same, and the next is the second.
        foreach (var unmet in heldBefore.Except(triggered))
            Emit(new TriggerSpent(unmet.Source.Id, unmet.AbilityIndex));

        // "This ability triggers only once each turn": likewise, two cards discarded before either trigger is on the stack.
        HashSet<(ObjectId, int)> limited = [];
        for (var i = 0; i < triggered.Count; i++)
            if (triggered[i] is { AbilityIndex: >= 0, Delayed: null } onceOnly
                && Characteristics.AbilitiesOf(State, onceOnly.Source).ElementAtOrDefault(onceOnly.AbilityIndex + 1) is ActivationLimits only
                && only.Timings.Any(t => t.Kind is nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.Once))
                && !limited.Add((onceOnly.Source.Id, onceOnly.AbilityIndex)))
                triggered.RemoveAt(i--);

        var any = ChooseAsItHappens(triggered);
        // 702.179d: Start your engines! speed increase is an inherent triggered ability that uses the stack.
        if (_speedTriggerPending is { } racerId)
        {
            _speedTriggerPending = null;
            var speedItem = new StackItem(State.NextStackId, racerId, null, StackKind.Triggered,
                [new KeywordAction([new KeywordInstance("IncreaseSpeed")])], ImmutableList<TargetRef>.Empty,
                Description: "Start your engines! (increase speed)");
            Emit(new Triggered(speedItem));
            any = true;
        }
        if (triggered.Count == 0)
            return any;

        triggered = InChosenOrder(triggered);

        foreach (var controller in State.TurnOrderFrom(State.ActivePlayer))
            foreach (var trigger in triggered.Where(x => x.Controller == controller))
            {
                if (trigger.Done is not null)
                {
                    if (ReflexiveItem(trigger) is { } reflexive)
                    {
                        Emit(new Triggered(reflexive));
                        any = true;
                    }
                    continue;
                }
                if (trigger.Ability.If is { } condition)
                {
                    var check = new EffectContext(this, controller, trigger.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), X: TriggerX(trigger), Bindings: BoundIn(trigger), TriggerSubject: trigger.Subject, Last: trigger.Subject is { } s ? [s] : null, LastAmount: trigger.Amount ?? 0);
                    if (Conditions.Evaluate(condition, check) != true)
                        continue;
                }

                // The modes are chosen as it goes on the stack, then the chosen modes' targets.
                var (effect, bindings) = ResolveModes(trigger.Ability.Effect, controller, source: trigger.Source.Id, subject: trigger.Subject);
                effect = WithLifeGainedCounted(effect, controller);
                // "When this creature exploits a creature, … the exploited creature's toughness", under whatever name the text has for it.
                if (trigger.Bound is { } eaten && trigger.Ability.Trigger is ObjectEvent { Events: ["ExploitsACreature"] })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(Resolver.Exploited, [TargetRef.Of(eaten)]);
                // "Whenever a player taps a land for mana, … that land": the land is what the subject's binding names.
                // "Whenever an aura you control becomes attached to a nonland permanent …, … that aura … that permanent": the aura is what
                // the subject's binding names, what it's attached to the other's.
                if (trigger.Bound is { } attachedHost && trigger.Subject is { IsObject: true } attachedAura && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } auraBinding }, Events: ["BecomesAttached"], Other: ObjectSelector { Binding: { } attachedHostBinding } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(auraBinding, [attachedAura]).SetItem(attachedHostBinding, [TargetRef.Of(attachedHost)]);
                else if (trigger.Bound is { } bound && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } subjectBinding } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(subjectBinding, [TargetRef.Of(bound)]);
                // "Whenever that creature is dealt damage this turn, it deals that much damage to each other creature" (Arcbond): that creature, and not what dealt the damage.
                else if (trigger.Bound is { } thatOne && trigger.Ability.Trigger is ObjectEvent { Subject: Reference { Binding: { } thatBinding } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(thatBinding, [TargetRef.Of(thatOne)]);
                // "Whenever this creature or equipped creature deals combat damage to a player, you may sacrifice it" (Ogre-Head Helm): whichever of them did.
                else if (trigger.Bound is { } either && trigger.Ability.Trigger is ObjectEvent { Subject: Union { Conjunction: Connective.Or, Members: var eachOf } } && eachOf.OfType<ObjectSelector>().FirstOrDefault(x => x.Binding is not null) is { } saidOfEither)
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(saidOfEither.Binding, [TargetRef.Of(either)]);
                // "Whenever {this} or another Spirit you control becomes the target of a spell, it phases out" (King of the Oathbreakers): the
                // text names it, and what triggers gives it no name: whichever of them it was, and not the spell the trigger is about.
                else if (trigger.Bound is { } whichOfThem && trigger.Ability.Trigger is ObjectEvent { Subject: Union { Conjunction: Connective.Or }, Events: ["BecomesTarget"] }
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(trigger.Ability.Effect).ToList() is var said
                    && said.OfType<Reference>().FirstOrDefault(x => x.Binding is not null && !said.OfType<ObjectSelector>().Any(y => y.Binding == x.Binding)) is { } unnamed)
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(unnamed.Binding, [TargetRef.Of(whichOfThem)]);
                // "Whenever this equipment becomes attached to a creature, … that creature": the creature is what the other binding names.
                else if (trigger.Bound is { } host && trigger.Ability.Trigger is ObjectEvent { Subject: Self, Events: ["BecomesAttached" or "BecomesUnattached"], Other: ObjectSelector { Binding: { } hostBinding } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(hostBinding, [TargetRef.Of(host)]);
                // "Whenever a creature blocks a black or red creature, the blocking creature gets +1/+1": each of the two
                // is what its binding names.
                else if (trigger.Bound is { } dealer && trigger.Ability.Trigger is EffectEvent { Effect: DealDamage { Source: ObjectSelector { Binding: { } dealerBinding } } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(dealerBinding, [TargetRef.Of(dealer)]);
                else if (trigger.Bound is { } encountering && trigger.Ability.Trigger is CombatEncounterEvent met)
                {
                    bindings ??= ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty;
                    if (met.Subject is ObjectSelector { Binding: { } metSubject })
                        bindings = bindings.SetItem(metSubject, [TargetRef.Of(encountering)]);
                    if (met.Other is ObjectSelector { Binding: { } metOther } && trigger.Subject is { } theOther)
                        bindings = bindings.SetItem(metOther, trigger.Group is { Count: > 0 } allMet ? allMet : [theOther]);
                    // "… by one or more creatures, you may exile one of those creatures" (Godsend): of all of them.
                    if (trigger.Group is { Count: > 0 } those)
                        bindings = bindings.SetItem(EffectContext.EventObjects, those);
                }
                // "At the beginning of each player's upkeep, that player chooses target player …. The first player may …": the
                // player whose step it is stays who the step's binding names, whatever the steps between act on.
                else if (trigger.Subject is { IsPlayer: true } stepPlayer && trigger.Ability.Trigger is PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.EachPlayer, Binding: { } stepBinding } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(stepBinding, [stepPlayer]);
                // "Whenever you discard a card, exile that card from your graveyard": the card, which the player's event was about.
                // "Whenever you discard one or more cards, exile them from your graveyard" (Toluz, Clever Conductor): all of them.
                else if (trigger.Group is { Count: > 0 } discardedTogether && trigger.Ability.Trigger is PlayerEvent { Event: "DiscardsOneOrMoreCards" } or EffectEvent or PlayerAction)
                {
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.EventObjects, trigger.Group ?? []);
                    // "Whenever you attack with one or more insects, put a +1/+1 counter on each of them": the insects.
                    if (trigger.Ability.Trigger is PlayerAction { Action: "AttackedWith", What: ObjectSelector { Binding: { } attackedWith } })
                        bindings = bindings.SetItem(attackedWith, trigger.Group);
                }
                else if (trigger.Bound is { } discardedCard && trigger.Ability.Trigger is PlayerEvent { Event: "DiscardsACard" or "CyclesOrDiscardsACard" })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.EventObjects, [TargetRef.Of(discardedCard)]);
                else if (trigger.Bound is { } stateHolder && trigger.Ability.Trigger is ConditionEvent { Condition: HasCountersCondition { Holder: ObjectSelector { Binding: { } holderBinding } } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(holderBinding, [TargetRef.Of(stateHolder)]);
                // "Whenever you activate an ability of an artifact, … copy that ability": the ability is what the trigger's
                // binding names, and "that ability" where nothing names it.
                if (trigger.Activated is { } activatedAbility)
                {
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(ActivatedAbilityBinding, [activatedAbility]);
                    if (trigger.Ability.Trigger is PlayerAction { What: ObjectSelector { Binding: { } activatedBinding } })
                        bindings = bindings.SetItem(activatedBinding, [activatedAbility]);
                }
                // "Whenever one or more creatures you control attack, they gain indestructible": "they" is all of them.
                else if (trigger.Group is { Count: > 0 } group && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } groupBinding } })
                {
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(groupBinding, group);
                    // "Until your next turn, whenever one or more creatures attack one of your opponents, those creatures get +2/+2"
                    // (Garruk, Curse Breaker): in a trigger an effect sets up, "those creatures" may name no binding.
                    if (trigger.Delayed is not null)
                        bindings = bindings.SetItem(EffectContext.EventObjects, group);
                }
                // "… creatures you control and/or creature cards in your graveyard are put into exile, you may choose a creature card from among them" (Kaya, Spirits' Justice): of both halves.
                else if (trigger.Group is { Count: > 0 } ofEither && trigger.Ability.Trigger is EitherEvent { Events: var halves })
                    foreach (var half in halves.OfType<ObjectEvent>().Select(x => x.Subject).OfType<ObjectSelector>().Where(x => x is { Binding: not null, Count: Special { Kind: "OneOrMore" } }))
                        bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(half.Binding, ofEither);
                // "Whenever one or more land cards are put into your graveyard from your library, put them onto the battlefield" (Hedge
                // Shredder), where nothing names them: all that were, not only the last.
                else if (trigger.Group is { Count: > 1 } together && together.All(x => x.IsObject) && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: null, Count: Special { Kind: "OneOrMore" } } })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.EventObjects, together);
                if (trigger.Subject is { IsObject: true, Object: { } gone } && trigger.Ability.Trigger is ObjectEvent { Subject: ObjectSelector { Filter.Controller: { Relation: "Control", Negated: false } } }
                    && State.Object(gone) is not { Zone: Zone.Battlefield or Zone.Stack } and var nowAt && State.LastKnownOf(gone) is { } left && (nowAt is null || left.ZoneChangeCount == nowAt.ZoneChangeCount - 1))
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.SubjectController, [TargetRef.Of(left.Controller)]);
                if (trigger.Subject is { IsObject: true, Object: { } spellCast } && trigger.Ability.Trigger is SpellCastEvent && spellCast != trigger.Source.Id
                    && State.Object(spellCast)?.CastWith?.Count(x => x.StartsWith("Kicked", StringComparison.Ordinal)) is > 0 and var timesKicked)
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.Kicks, [.. Enumerable.Repeat(trigger.Subject.Value, timesKicked)]);
                if (trigger.Group is { Count: > 0 } aimedAt && trigger.Ability.Trigger is SpellCastEvent)
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(Resolver.SpellsTargets, aimedAt);
                // A delayed trigger set up for chosen or several objects ("return those cards at the beginning of the next end step", Oracle en-Vec) carries all of them (even 0 or 1).
                if (trigger.Delayed is { Subjects: { } several })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(EffectContext.DelayedSubjects, several);
                // "Choose target opponent. … When it regenerates this way, that player may draw a card": what the ability that set it up bound.
                if (trigger.Delayed is { Bindings: { Count: > 0 } carried })
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItems(carried);
                // "At the beginning of your end step, if you gained life this turn, …": an intervening "if" (the ability's whole effect
                // is the condition's, with nothing otherwise) is checked as the ability triggers too; false, it doesn't (603.4). A
                // condition that can't be judged yet is left to the resolution. "…, if a creature died this turn, you may pay {1}. If you
                // do, …": the rest hangs on what the first step did, so the first step's condition is the whole ability's.
                if (InterveningIf(effect) is { } intervening)
                {
                    var asTriggered = new EffectContext(this, controller, trigger.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
                        Bindings: bindings?.ToDictionary(x => x.Key, x => x.Value), TriggerSubject: trigger.Subject, Last: trigger.Subject is { } triggeredAbout ? [triggeredAbout] : null, LastAmount: trigger.Amount ?? 0);
                    if (Conditions.Evaluate(intervening, asTriggered) == false)
                    {
                        if (IsForTheFirstTime(trigger))
                            Emit(new TriggerSpent(trigger.Source.Id, trigger.AbilityIndex));
                        continue;
                    }
                }
                var slots = TargetSlots.Of([effect]).ToList();
                // "When this creature enters, draw x cards", "tap x target creatures", "when you cast this spell, …": the x it was cast with.
                var paidX = TriggerX(trigger);
                var targets = ChooseTargetsFor(slots, controller, trigger.Source.Id, paidX, about: trigger.Subject, amount: trigger.Amount ?? 0, xChosen: true, bound: bindings);
                if (targets is null)
                {
                    // With nothing to target it has triggered all the same, and is taken off the stack (603.3d): "for the first time each turn",
                    // "triggers only once each turn" (Mindlink Mech, crewed first by a legendary creature alone).
                    if (trigger.Delayed is null && (IsForTheFirstTime(trigger) || trigger.AbilityIndex >= 0 && Characteristics.AbilitiesOf(State, trigger.Source).ElementAtOrDefault(trigger.AbilityIndex + 1) is ActivationLimits { Timings: var spent }
                        && spent.Any(t => t.Kind is nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.TimesEachTurn))))
                        Emit(new TriggerSpent(trigger.Source.Id, trigger.AbilityIndex));
                    continue;
                }
                var targetCounts = _lastTargetCounts;
                // 603.4: the intervening "if" is checked again as it resolves (one Ichorid's trigger exiled the other from the
                // graveyard, and the other's "if this card is in your graveyard" still returned it from exile).
                if (trigger.Ability.If is IsInZone { Object: Self } inZone)
                    effect = new Conditional(inZone, effect);
                // (What stands in for the source of a trigger set up by something the game doesn't know is none; an emblem is one, 113.7.)
                var item = new StackItem(State.NextStackId, controller, trigger.Source.Id.Value < 0 ? null : trigger.Source.Id, StackKind.Triggered, [effect], targets, paidX,
                    Description: $"{trigger.Source.Card.Name} trigger", Subject: trigger.Subject, Bindings: bindings, DelayedId: trigger.Delayed?.Id, AbilityIndex: trigger.AbilityIndex, TargetCounts: targetCounts, Amount: trigger.Amount,
                    // (As it was on the battlefield when the event happened, if it has left since: Kaldra Compleat's victim, dead by now.)
                    SubjectZoneChanges: trigger.Subject is { IsObject: true } about && State.Object(about.Object.Value) is { } subject
                        ? trigger.SubjectZoneChanges >= 0 && subject.Zone != Zone.Battlefield ? trigger.SubjectZoneChanges : subject.ZoneChangeCount : -1,
                    // (A trigger set up by what was on the battlefield is no business of the new object it is once it has left and come back: 400.7, Stangg.)
                    // (Nor does "return this artifact to its owner's hand at the beginning of the next end step" find it elsewhere: Rakalite.)
                    SourceZoneChanges: trigger.Delayed is { SourceZoneChanges: >= 0 and var setUp } later && (trigger.Source.Zone == Zone.Battlefield || later is { When: PhaseEvent, Effect: ChangeZone { Objects: Self } }) ? setUp : trigger.Source.ZoneChangeCount, FinalChapter: trigger.Ability.Trigger is NamedEvent { Kind: "FinalChapter" });
                item = WithShares(item);
                RememberLinked(item, trigger.Source);
                if (trigger.Delayed is { Repeats: false } fired)
                    Emit(new DelayedTriggerRemoved(fired.Id));
                Emit(new Triggered(item));
                any = true;
                // "This ability triggers only once": noted on the permanent, which forgets it as it changes zones (Triggers.For).
                if (trigger is { Delayed: null, AbilityIndex: >= 0 and var onceAt } && State.Object(trigger.Source.Id) is { } onceHolder && onceHolder.ZoneChangeCount == trigger.Source.ZoneChangeCount
                    && Characteristics.AbilitiesOf(State, onceHolder).ElementAtOrDefault(onceAt + 1) is ActivationLimits onceOnly && onceOnly.Timings.Any(t => t.Kind == nameof(TimingKind.Once)))
                    Emit(new ChoiceRecorded(onceHolder.Id, TriggeredOnceKey(onceAt), "1"));
                // "Whenever a permanent entering causes a triggered ability to trigger, counter that ability unless its controller pays {2}."
                if (fromEntering.Contains(trigger) || fromAttacking.Contains(trigger))
                    foreach (var watcher in State.Battlefield.ToList())
                    {
                        var watcherTraits = Characteristics.Of(State, watcher);
                        if (watcherTraits.LostAbilities) continue;
                        foreach (var watcherAbility in watcherTraits.Abilities.OfType<TriggeredAbility>())
                            if (watcherAbility.Trigger is ObjectEvent { Events: ["TriggeredByPermanentEntering"] } && fromEntering.Contains(trigger)
                                // "Whenever a creature entering under an opponent's control causes a triggered ability of that creature to trigger" (Aboleth Spawn).
                                || watcherAbility.Trigger is ObjectEvent { Events: ["EnteringCausesItsTrigger"], Subject: ObjectSelector { Filter: var enteredAs } } && fromEntering.Contains(trigger)
                                    && trigger.Subject is { IsObject: true } itself && itself.Object == trigger.Source.Id
                                    && Filters.Matches(State, enteredAs, State.Object(trigger.Source.Id) ?? trigger.Source, watcher.Controller, watcher.Id)
                                // "Whenever a creature you control attacking causes a triggered ability of that creature to trigger" (Firebender Ascension).
                                || watcherAbility.Trigger is ObjectEvent { Events: ["AttackingCausesItsTrigger"] } && fromAttacking.Contains(trigger) && trigger.Source.Controller == watcher.Controller)
                            {
                                var targetRef = TargetRef.OfAbility(item.Id);
                                var watcherItem = new StackItem(State.NextStackId, watcher.Controller, watcher.Id, StackKind.Triggered, [watcherAbility.Effect],
                                    ImmutableList<TargetRef>.Empty, 0,
                                    Description: $"{watcher.Card.Name} trigger", Subject: targetRef,
                                    Bindings: ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty.Add(ActivatedAbilityBinding, [targetRef]));
                                Emit(new Triggered(watcherItem));
                            }
                    }
            }

        // Putting triggers on the stack emits events of its own; those don't trigger anything, so drop them, except a triggered
        // ability's targets: those become the target of an ability ("whenever a creature you control becomes the target of a backup ability", ward),
        // and a saga's final chapter triggering ("whenever the final chapter ability of a saga you control triggers").
        // and modes chosen for one ("whenever you face a dilemma", Seven of Nine).
        _pending.RemoveAll(x => x.Event is not (Triggered { Item.Targets.Count: > 0 } or Triggered { Item.FinalChapter: true } or ModesChosen { Modes.Count: > 0 }));
        return any;
    }

    /// <summary>"Whenever … for the first time each turn": its event is counted, whatever comes of it.</summary>
    static bool IsForTheFirstTime(PendingTrigger trigger) =>
        trigger is { AbilityIndex: >= 0, Delayed: null }
        && trigger.Ability.Trigger is ObjectEvent { Only: "FirstTimeEachTurn" } or PlayerEvent { Timing: "FirstTimeEachTurn" or "FirstTimeDuringEachOfYourTurns" } or EffectEvent { Timing: "FirstTimeEachTurn" };

    /// <summary>
    /// State triggers whose condition holds now ("when this enchantment has no counters on it, sacrifice it"): each
    /// triggers once, and again only after that instance has left the stack.
    /// </summary>
    /// <summary>The state a state trigger watches for: "when you control no Islands", "when this creature has flying".</summary>
    public static Condition StateCondition(Event trigger) =>
        trigger switch
        {
            ConditionEvent { Condition: var condition } => condition,
            EffectEvent { Effect: Pump { Objects: Self, Keywords: { Count: > 0 } keywords, Power: null, Toughness: null, Remove: false } } => new HasKeywordsCondition(new Self(), keywords.Select(x => x.Keyword).ToList()),
            _ => null,
        };

    IEnumerable<PendingTrigger> StateTriggers()
    {
        foreach (var source in State.Battlefield.ToList())
        {
            var index = -1;
            foreach (var ability in Characteristics.AbilitiesOf(State, source))
            {
                index++;
                if (ability is not TriggeredAbility trigger || StateCondition(trigger.Trigger) is not { } condition)
                    continue;
                if (State.Stack.Any(x => x.Kind == StackKind.Triggered && x.Source == source.Id && x.AbilityIndex == index))
                    continue;
                var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (condition is HasCountersCondition { Holder: ObjectSelector holder, Counters: var counters, Negated: false })
                {
                    var match = Resolver.Objects(holder, ctx).FirstOrDefault(id => State.Object(id) is { } obj
                        && Filters.Matches(State, new ObjectFilter(With: [new WithCounters(counters)]), obj, source.Controller, source.Id, ctx: ctx));
                    if (match != default)
                        yield return new PendingTrigger(source, trigger, TargetRef.Of(match), source.Controller, AbilityIndex: index, Bound: match);
                }
                else if (Conditions.Evaluate(condition, ctx) == true)
                    yield return new PendingTrigger(source, trigger, null, source.Controller, AbilityIndex: index);
            }
        }
    }

    // ---- Primitive actions ----------------------------------------------------------------------------------------

    /// <summary>
    /// Turns a two-faced object to its other face: a transforming card to its back face or back to its front, a flip card
    /// to its flipped half. Nothing happens to a one-faced object, or to a transformed object asked for its back face.
    /// </summary>
    public bool Transform(ObjectId id, bool? toBack = null)
    {
        var obj = State.Object(id);
        if (obj is null || obj.Zone is not (Zone.Battlefield or Zone.Stack) && toBack != true)
            return false;
        if (toBack == obj.Transformed || !obj.Transformed && obj.Card.Back is null)
            return false;
        if (obj.Zone == Zone.Battlefield && CantTransform(obj))
            return false;
        // A single-faced card that is a copy of one with two faces has no other face to turn to (Clone of an Enduring Angel).
        if (!obj.IsToken && obj.OriginalCard is { Back: null })
            return false;
        // A split card, an adventure or a room has two faces but never transforms. A modal card does, since Marvel's Spider-Man, if its other face
        // is a permanent's (the rulings of Gwen Stacy).
        if ((obj.FrontFace ?? obj.Card) is var front && front.Layout is not (CardLayout.Transform or CardLayout.Single)
            && !(front.Layout == CardLayout.Modal && (obj.Transformed ? front : front.Back)?.IsPermanentCard == true))
            return false;
        Emit(new Transformed(id));
        // "As this permanent transforms into Curse of Leeches, attach it to a player": its controller chooses which.
        if (State.Object(id) is { Zone: Zone.Battlefield } turned
            && Characteristics.AbilitiesOf(State, turned).Any(x => x is EffectLine { Effect: AttachToPlayerAsTransforms }))
        {
            var players = State.Players.Where(x => !x.Lost).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            var chosen = Decide(new ChooseTargets(turned.Controller, $"Attach {turned.Card.Name} to a player", players, 1, 1)).Targets?.FirstOrDefault(players.Contains);
            if ((chosen ?? players.FirstOrDefault()) is { IsPlayer: true } player)
                Emit(new Attached(id, null, player.Player.Value));
        }
        // "As this creature transforms into Olag, it becomes a copy of a creature card exiled with it, …": done as it turns.
        else if (State.Object(id) is { Zone: Zone.Battlefield } changing
            && Characteristics.AbilitiesOf(State, changing).Select(x => x is EffectLine { Effect: AsThisTransforms { Effect: var asTurns } } ? asTurns : null).FirstOrDefault(x => x is not null) is { } asItTurns)
            Interpreter.Execute(asItTurns, new EffectContext(this, changing.Controller, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, new Dictionary<string, ImmutableList<TargetRef>>()));
        // A curse turned into a creature (Leeching Lurker) is attached to no one.
        else if (State.Object(id) is { AttachedToPlayer: not null } loosed && !Characteristics.Of(State, loosed).Subtypes.Contains("Aura"))
            Emit(new Attached(id, null));
        return true;
    }

    /// <summary>
    /// It becomes day or night: each daybound permanent transforms as night falls, each nightbound one as day breaks.
    /// </summary>
    public void SetDayNight(string state)
    {
        if (State.DayNight == state)
            return;
        Emit(new DayNightChanged(state));
        foreach (var obj in State.Battlefield.ToList())
        {
            var traits = Characteristics.Of(State, obj);
            if (state == "Night" && traits.HasKeyword("Daybound"))
                Transform(obj.Id, toBack: true);
            else if (state == "Day" && traits.HasKeyword("Nightbound"))
                Transform(obj.Id, toBack: false);
        }
    }

    /// <summary>
    /// As a turn begins once it's day or night: night falls if the last turn's active player cast no spells, day
    /// breaks if they cast two or more.
    /// </summary>
    void DayNightAtTurnStart(int spellsCastLastTurn)
    {
        if (State.DayNight == "Day" && spellsCastLastTurn == 0)
            SetDayNight("Night");
        else if (State.DayNight == "Night" && spellsCastLastTurn >= 2)
            SetDayNight("Day");
    }

    /// <summary>A card being manifested or cloaked: it enters face down from any zone (an exiled one included).</summary>
    ObjectId? _enteringFaceDown;

    /// <summary>The choice key noting that a permanent's ability at an index, one that "triggers only once", has triggered.</summary>
    internal static string TriggeredOnceKey(int index) => $"TriggeredOnce:{index}";

    /// <summary>The choice key noting that a permanent's ability at an index, one to "activate only once", has been activated.</summary>
    static string ActivatedOnceKey(int index) => $"ActivatedOnce:{index}";

    /// <summary>"Activate only once" (Possessed Goat): once for as long as the object is that object, not once each turn (a new object after a zone change starts afresh, 400.7).</summary>
    static bool UsedOnlyOnce(GameObject obj, int index, IReadOnlyList<Timing> limits) =>
        limits.Any(t => t.Kind == nameof(TimingKind.Once)) && obj.Chosen(ActivatedOnceKey(index)) is not null;

    public void MoveToZone(ObjectId id, Zone zone, PlayerId? controller = null, bool tapped = false, int position = -1, ObjectId? attachTo = null, PlayerId? attachToPlayer = null)
    {
        var obj = State.Object(id);
        if (obj is null)
            return;
        // 702.26b: a phased-out permanent is treated as though it doesn't exist; nothing moves it (it phases in first).
        if (obj is { Zone: Zone.Battlefield, PhasedOut: true } && zone != Zone.Battlefield)
            return;
        if (zone == Zone.Exile && SparedFromTriggers(obj))
            return;
        // 111.8: a token that has left the battlefield can't move to another zone or come back onto the battlefield ("exile
        // target creature you control, then return that card to the battlefield" of a token: it stays in exile and ceases to
        // exist). (A copy of a card made in exile or a graveyard hasn't moved yet, and may be cast from there.)
        if (obj.IsToken && obj.ZoneChangeCount > 0 && obj.Zone is not (Zone.Battlefield or Zone.Stack) && zone != obj.Zone)
            return;
        // "If this land would enter, sacrifice a forest instead. If you do, put this land onto the battlefield. If you don't, put it into its owner's graveyard."
        if (zone == Zone.Battlefield && obj.Zone != Zone.Battlefield && !PaysEntryPrice(obj, controller ?? obj.Controller))
        {
            MoveToZone(id, Zone.Graveyard);
            return;
        }
        // "Creature cards in graveyards and libraries can't enter the battlefield": it stays where it is.
        if (zone == Zone.Battlefield && obj.Zone != Zone.Battlefield && CantEnter(obj))
            return;
        var redirect = RedirectWith(obj, zone, countered: false);
        // "You may exile that spell instead of putting it into its owner's graveyard as it resolves" (ExileAsItResolves).
        if (redirect.Zone == Zone.Graveyard && obj.Zone == Zone.Stack && obj.Chosen(ExiledAsItResolves) is { } withThis && State.Stack.Any(x => x.Spell == id && x.Id == _resolvingItem))
            redirect = redirect with { Zone = Zone.Exile, Holder = State.Battlefield.FirstOrDefault(x => x.Id.ToString() == withThis) };
        zone = redirect.Zone;
        if (redirect.Position >= 0 && position < 0)
            position = redirect.Position;
        // "If a permanent with a finality counter on it would be put into a graveyard from the battlefield, exile it instead."
        if (zone == Zone.Graveyard && obj.Zone == Zone.Battlefield && obj.CountersOf(FinalityCounter) > 0)
            zone = Zone.Exile;
        var to = controller ?? (zone == Zone.Battlefield ? obj.Controller : obj.Owner);
        // Land Equilibrium: "If an opponent who controls at least as many lands as you do would put a land onto the battlefield,
        // that player instead puts that land onto the battlefield then sacrifices a land of their choice."
        var landEquilibriumSacrifice = zone == Zone.Battlefield && obj.Zone != Zone.Battlefield && obj.Card.IsLand
            && Characteristics.ActiveStatics(State).Any(s =>
                s.Effect is PlayerCant { Action: "PutLandWithoutSacrificingIfAtLeastAsManyLands" }
                && s.Source.Controller != to
                && State.Battlefield.Count(x => x.Controller == to && Characteristics.Of(State, x).Types.Contains("Land"))
                    >= State.Battlefield.Count(x => x.Controller == s.Source.Controller && Characteristics.Of(State, x).Types.Contains("Land")));
        // "This enchantment enters under the control of an opponent of your choice": chosen by whoever it would enter under.
        if (zone == Zone.Battlefield && obj.Zone != Zone.Battlefield && EntersUnderAnOpponent(obj.Card) && State.OpponentsOf(to).ToImmutableList() is { Count: > 0 } opponents)
            to = opponents.Count == 1 ? opponents[0]
                : opponents[Math.Clamp(Decide(new ChooseOne(to, $"Choose the opponent {obj.Card.Name} enters under the control of", opponents.Select(x => State.Player(x).Name).ToImmutableList())).Index, 0, opponents.Count - 1)];
        // "If a creature would enter the battlefield under an opponent's control this turn, it enters under your control instead" (Gather Specimens).
        if (zone == Zone.Battlefield && obj.Zone != Zone.Battlefield)
            to = EnterControllerInstead(obj, to);

        List<Effect> onEntry = [];
        if (zone == Zone.Battlefield)
            tapped = EntryReplacements(obj, to, onEntry, tapped);

        // Choices made "as this enters" (Phyrexian Revoker's card name, Utopia Sprawl's color, Cavern of Souls's creature type)
        // happen before the permanent enters the battlefield (614.1c, 614.12).
        ImmutableDictionary<string, string>.Builder entryChoices = null;
        // (Every such choice: an opponent, a basic land type, odd or even, a card type, a number, a color and a creature type
        // together, Multiversal Passage's land type, an opponent.)
        // A choice of an object ("choose a creature": Metamorphic Alteration) is recorded on the permanent once it's there.
        foreach (var naming in onEntry.Where(c => c is ChooseOption || c is ChooseEffect ce && (ce.From is null || !ce.From.Any(x => x is ObjectSelector))).ToList())
        {
            var since = _log.Count;
            Interpreter.Execute(naming, new EffectContext(this, to, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
            foreach (var choice in _log.Skip(since).OfType<ChoiceRecorded>().Where(c => c.Object == id))
                (entryChoices ??= ImmutableDictionary.CreateBuilder<string, string>())[choice.Kind] = choice.Value;
            onEntry.Remove(naming);
        }
        CountBeforeEntering(obj, to, onEntry);

        // 702.145e: a daybound permanent entering while it's night enters with its back face up (without transforming).
        var entersTransformed = zone == Zone.Battlefield && obj.Zone != Zone.Battlefield
            && obj.Card.Keywords.Contains("Daybound") && State.DayNight == "Night" && !obj.Transformed && obj.Card.Back is not null;

        Emit(new ZoneMoved(id, obj.Zone, zone, to, tapped, position, attachTo is not null || attachToPlayer is not null, attachTo, obj.Zone == Zone.Battlefield ? obj.Controller : null, attachToPlayer, WhileCrafting: _activatingCraft, FaceDown: zone == Zone.Battlefield && (_enteringFaceDown == id || obj is { FaceDown: true, Zone: Zone.Stack or Zone.Library }), EntryChoices: entryChoices?.ToImmutable(), Transformed: entersTransformed,
            KeepsCounters: zone is not (Zone.Hand or Zone.Library) && obj.Counters is { Count: > 0 }
                && (obj.Zone == Zone.Battlefield ? Characteristics.AbilitiesOf(State, obj) : obj.Card.Abilities).Any(x => x is StaticAbility { Effect: KeepsCounters }),
            EffectOf: _resolvingItem >= 0 && !_playingLand ? State.Stack.LastOrDefault(x => x.Id == _resolvingItem)?.Controller : null));
        // A spell an effect takes off the stack ("exile target spell", "return target spell to its owner's hand") is gone
        // from it: it doesn't resolve.
        if (obj.Zone == Zone.Stack && zone != Zone.Stack && State.Stack.FirstOrDefault(x => x.Spell == id) is { } taken && taken.Id != _resolvingItem)
            Emit(new Fizzled(taken.Id, Removed: true));

        // What a zone replacement adds: "shuffle it into its owner's library", "reveal it", "create a 2/2 zombie", "you gain 2 life".
        if (redirect.Shuffle)
            Shuffle(obj.Owner);
        // "Exile it instead of putting it into a graveyard": exiled with the permanent that says so (Rod of Absorption, River Song's Diary).
        if (redirect is { Zone: Zone.Exile, Holder: { Zone: Zone.Battlefield } exiler } && State.Object(id) is { Zone: Zone.Exile } sentAway)
            Emit(new ExiledWith(new ExileLink(exiler.Id, exiler.ZoneChangeCount, id, sentAway.ZoneChangeCount)));
        if (redirect.Then is { } then && redirect.Holder is { } holder)
        {
            // ("Exile it instead. When you do, create a 2/2 green Wolf creature token" (Head of the Hunt): a trigger of its own, and it was done.)
            var wasTaken = _lastOptionalTaken;
            var takers = LastOptionalTakers;
            if (MTGRulesIR.Lowering.NodeWalker.Nodes(then).Any(x => x is WhenDone))
                LastOptionalTaken = true;
            Interpreter.Execute(then, new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [TargetRef.Of(id)]));
            (_lastOptionalTaken, LastOptionalTakers) = (wasTaken, takers);
        }

        // "If this enchantment leaves the battlefield, this effect continues until end of turn": its standing rules, held in the
        // command zone by a stand-in that goes when the turn's effects end (TemporaryEffectsExpired).
        if (obj.Zone == Zone.Battlefield && zone != Zone.Battlefield && !obj.FaceDown && obj.Card.Abilities.Any(x => x is EffectLine { Effect: LingersUntilEndOfTurn }))
        {
            var lingering = new ObjectId(State.NextObjectId);
            var held = obj.Card with { Types = ["Emblem"], Supertypes = [], Subtypes = [], Abilities = obj.Card.Abilities.Where(x => x is StaticAbility).ToImmutableList(), IsToken = false };
            Emit(new ObjectCreated(new GameObject(lingering, held, obj.Controller, obj.Controller, Zone.Command)));
            Emit(new ChoiceRecorded(lingering, LingersUntilTurn, State.Turn.ToString()));
        }

        // What this permanent exiled "until it leaves the battlefield" comes back.
        if (obj.Zone == Zone.Battlefield && zone != Zone.Battlefield)
            foreach (var link in State.LinkedExileList.Where(x => x.Source == id && x.MonarchNot is null && x.SourceZoneChanges == obj.ZoneChangeCount).ToList())
            {
                Emit(new LinkedExileEnded(id));
                ReturnLinked(link);
            }

        // A merged permanent's other cards go where it goes (Cubwarden mutated onto Stormwild Capridor dies: both are put into
        // the graveyard). Exiled, they're exiled already.
        if (obj.Zone == Zone.Battlefield && zone is not (Zone.Battlefield or Zone.Exile) && $"{id.Value}:{obj.ZoneChangeCount}" is var mergedKey)
            foreach (var merged in State.PlayerIds.SelectMany(p => State.Player(p).Exile).Select(State.Object)
                .Where(x => x is not null && x.Chosen(MergedWith) == mergedKey).ToList())
                MoveToZone(merged.Id, zone, merged.Owner);

        if (zone == Zone.Battlefield)
        {
            // Compleated: "for each {G/P} paid with life, this planeswalker enters with two fewer loyalty counters." Printed loyalty X is the X paid.
            // 708.2: a permanent entering face down (manifested, cloaked) is a 2/2 with no loyalty or chapters: no counters for the card under it.
            var enteredFaceDown = State.Object(id) is { FaceDown: true };
            if (!enteredFaceDown && obj.Card.IsPlaneswalker && (obj.Card.Loyalty ?? (obj.Card.ManaCost.X > 0 ? obj.XPaid : null)) is { } loyalty)
                Emit(new CountersChanged(id, "loyalty", obj.Card.Keywords.Contains("Compleated")
                    ? Math.Max(0, loyalty - 2 * (obj.CastWith?.Select(x => x.StartsWith(PhyrexianLifePaid + ":", StringComparison.Ordinal) ? int.Parse(x[(PhyrexianLifePaid.Length + 1)..]) : 0).Sum() ?? 0))
                    : loyalty));
            // A battle's defense counters, and a Siege's protector (Battles).
            BattleEnters(id, to);
            if (landEquilibriumSacrifice)
            {
                var lands = State.Battlefield.Where(x => x.Controller == to && Characteristics.Of(State, x).Types.Contains("Land") && !Characteristics.Of(State, x).Cant("BeSacrificed"))
                    .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                if (lands.Count > 0)
                {
                    var pick = lands.Count == 1 ? lands[0]
                        : (Decide(new ChooseTargets(to, "Sacrifice a land", lands, 1, 1)).Targets?.FirstOrDefault(lands.Contains) ?? lands[0]);
                    if (pick.IsObject)
                        Sacrifice(to, pick.Object.Value);
                }
            }
            SagaEnters(id);
            // Impending N: cast for its impending cost, it enters with N time counters (and isn't a creature while it has any: Characteristics).
            if (obj.WasCastWith("Impending") && KeywordAmount(obj.Card, "Impending") is { } impending && impending > 0)
                Emit(new CountersChanged(id, "time", impending));
            // A daybound permanent entering starts the day if it's neither day nor night (entering at night already put it back face up).
            if (obj.Card.Keywords.Contains("Daybound") && State.DayNight is null)
                SetDayNight("Day");
            // "This creature enters with x +1/+1 counters on it": the x the spell was cast with, and any cost bindings ("discarded card's mana value").
            var entryBindings = obj.Zone == Zone.Stack && State.Stack.FirstOrDefault(x => x.Id == _resolvingItem && x.Spell == id)?.Bindings is { Count: > 0 } stackBindings
                ? new Dictionary<string, ImmutableList<TargetRef>>(stackBindings) : null;
            Entered(id, to, onEntry, obj.Zone == Zone.Stack ? obj.XPaid : 0, entryBindings);
            // A room's cast half has its door unlocked as it enters.
            if (obj.Zone == Zone.Stack)
                UnlockEnteringDoor(id);
            SeenAsEntered(id);
        }
    }

    /// <summary>
    /// 614.1c, 603.6a: "this creature enters with two -1/-1 counters on it" applies as it enters, so what triggers on its
    /// entering ("whenever another creature you control with power 2 or less enters") sees it with those counters, its
    /// loyalty, its unlocked door: the entering event's state is given the permanent as it now is.
    /// </summary>
    void SeenAsEntered(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } now)
            return;
        for (var at = _pending.Count - 1; at >= 0; at--)
            if (_pending[at] is { Event: ZoneMoved { To: Zone.Battlefield } moved } entering && moved.Object == id)
            {
                if (entering.After.Object(id) is { Zone: Zone.Battlefield } entered && entered.ZoneChangeCount == now.ZoneChangeCount)
                    _pending[at] = (entering.Event, entering.Before, entering.After.WithObject(now));
                return;
            }
    }

    /// <summary>The state of "enters under the control of an opponent of your choice".</summary>
    public const string UnderAnOpponentsControl = "UnderAnOpponentsControl";

    static bool EntersUnderAnOpponent(CardDefinition card) =>
        card.Abilities.Any(x => x is ReplacementAbility { Effect: EntersBattlefield { Objects: null or Self, If: null, States: { } states } } && states.Contains(UnderAnOpponentsControl));

    /// <summary>What happens as a permanent enters under the replacements <see cref="EntryReplacements"/> found: counters, choices, what it devours.</summary>
    void Entered(ObjectId id, PlayerId controller, List<Effect> onEntry, int xPaid = 0, Dictionary<string, ImmutableList<TargetRef>> bindings = null)
    {
        if (onEntry.Count == 0)
            return;
        var ctx = new EffectContext(this, controller, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), xPaid, bindings, Last: [TargetRef.Of(id)]);
        // "Sacrifice any number of creatures. It enters with that many counters": each step reads what the one before did.
        foreach (var effect in onEntry)
        {
            // "As this creature enters, sacrifice any number of creatures" (Dracoplasm, Shimatsu the Bloodcloaked): it isn't on the battlefield yet, and not one of them.
            ctx = Interpreter.Execute(effect is Sacrifice { Objects: ObjectSelector { Other: false } those } eaten ? eaten with { Objects = those with { Other = true } } : effect, ctx);
            // "For each creature it devoured": how many it was.
            if (effect is Sacrifice)
            {
                Emit(new ChoiceRecorded(id, "Devoured", ctx.LastAmount.ToString()));
                // "The number of goblins it devoured": which they were, judged as they last were.
                Emit(new ChoiceRecorded(id, "DevouredIds", string.Join(',', (ctx.Affected ?? []).Where(x => x.IsObject).Select(x => x.Object.Value.Value))));
            }
        }
    }

    /// <summary>
    /// How <paramref name="obj"/> enters the battlefield under its own and others' replacement abilities: whether it
    /// enters tapped, and the effects that happen as it enters (counters, choices). "Enters tapped unless …" applies
    /// when its condition can't be judged.
    /// </summary>
    /// <summary>
    /// "If you don't, this land enters tapped" after an "as this land enters, you may reveal …": the rest of the condition
    /// besides not revealing (none, or "and you don't control a dragon"); null when the card has no such line.
    /// </summary>
    /// <summary>"… If you do, it enters tapped": the land enters tapped when what it offers as it enters is done.</summary>
    public static bool TappedIfDone(CardDefinition card) =>
        card.Abilities.OfType<EffectLine>().Any(line => line.Effect is Conditional { Then: EntersBattlefield { Objects: null or Self, States: { } states }, Else: null, If: OutcomeCondition { Result: "Did" } } && states.Contains("Tapped"));

    public static IReadOnlyList<Condition> RevealOrTapped(CardDefinition card)
    {
        foreach (var line in card.Abilities.OfType<EffectLine>())
            if (line.Effect is Conditional { Then: EntersBattlefield { Objects: null or Self, States: { } states }, Else: null } conditional && states.Contains("Tapped"))
                switch (conditional.If)
                {
                    case OutcomeCondition { Result: "DidNot" }:
                        return [];
                    case And { Conditions: var all } when all.Count(x => x is OutcomeCondition { Result: "DidNot" }) == 1:
                        return all.Where(x => x is not OutcomeCondition).ToList();
                }
        return null;
    }

    /// <summary>
    /// A creature that has just entered as a copy ("you may have this creature enter as a copy of any creature") enters with
    /// what the copied card's own replacements say (614.1c): "this creature enters tapped", "as this creature enters, choose a
    /// color", "… enters with three +1/+1 counters on it". Others' replacements have already applied to it as it entered.
    /// </summary>
    internal void EnteredAsCopy(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } obj)
            return;
        List<Effect> onEntry = [];
        var tapped = EntryReplacements(obj, obj.Controller, onEntry, ownOnly: true);
        onEntry.RemoveAll(x => x is BecomeCopy { Verb: "EntersAs" or "EntersTappedAs" } or Optional { Effect: BecomeCopy } or Conditional { Then: Optional { Effect: BecomeCopy } }
            || EntersAsCopyThenGains(x));
        if (tapped && !obj.Tapped)
            Tap(id);
        Entered(id, obj.Controller, onEntry);
    }

    /// <summary>Counters another permanent's replacement puts on what enters, their number counted as that permanent sees it.</summary>
    /// <summary>Whether a land is being played while a spell or ability resolves (Word of Command): no effect put it there.</summary>
    bool _playingLand;

    Effect CountedBy(Effect effect, GameObject source, GameObject entering = null)
    {
        // ("… equal to this creature's power" (Master Biomancer): the holder's own, not the power of the one entering.)
        if (effect is PutCounters { Counters.Count: CountOf or CharacteristicOf { Of: Self } } put && put.Counters.Count is var count
            && Quantities.Evaluate(count, new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) is { } counted)
            return put with { Counters = put.Counters with { Count = new Fixed(counted) } };
        // "Each other angel you control enters with an additional +1/+1 counter on it for each angel you already control" (Giada,
        // Font of Hope): counted before it enters, so neither it nor what enters together with it (Kayla's Reconstruction's
        // angels) is one already controlled.
        if (entering is not null && effect is PutCounters { Counters.Count: Arithmetic { Left: CountOf { Of: ObjectSelector selector } already, Operator: "Minus", Right: Fixed { Value: var less } } } alreadyPut
            && Quantities.Evaluate(already, new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) is { } before)
        {
            var itself = Filters.Matches(State, selector.Filter, entering, source.Controller, source.Id) ? 1 : 0;
            var together = EnteringTogether().Count(x => State.Object(x) is { } other && Filters.Matches(State, selector.Filter, other, source.Controller, source.Id));
            return alreadyPut with { Counters = alreadyPut.Counters with { Count = new Fixed(Math.Max(0, before + itself - less - together)) } };
        }
        return effect;
    }

    /// <summary>The permanents put onto the battlefield just before this one, in the same run of moves (rule 603.6a's together).</summary>
    List<ObjectId> EnteringTogether()
    {
        List<ObjectId> together = [];
        for (var i = _log.Count - 1; i >= _apart; i--)
        {
            if (_log[i] is ZoneMoved { To: Zone.Battlefield } moved)
                together.Add(moved.Object);
            else if (_log[i] is not TemporaryEffectAdded && !RunsOn(_log[i]))
                break;
        }
        return together;
    }

    /// <summary>What lies between the sacrifices of permanents that are sacrificed together: nothing else the players or the effect do.</summary>
    static bool SacrificesRunOn(GameEvent evt) => evt is Sacrificed or ZoneMoved { From: Zone.Battlefield } or Attached;

    /// <summary>What lies between the moves of permanents that enter together. Tokens made together are each created, and note what made them, before the next (Securitron Squadron's squad).</summary>
    static bool RunsOn(GameEvent evt) =>
        evt is ZoneMoved { To: Zone.Battlefield } or CountersChanged or BecameCopy or ObjectCreated { Object.IsToken: true } or ChoiceRecorded { Kind: "CreatedWith" };

    /// <summary>
    /// What was exiled until something happened comes back, those still where they were put. An instant or sorcery card
    /// (exiled as a face-down creature) stays in exile (400.4a), an aura enchants what its owner chooses, and stays too where
    /// there's nothing it could (303.4f).
    /// </summary>
    void ReturnLinked(LinkedExile link)
    {
        foreach (var (card, changes) in link.Exiled)
        {
            if (State.Object(card) is not { Zone: Zone.Exile } exiled || exiled.ZoneChangeCount != changes)
                continue;
            if (link.FromHand?.Contains(card) == true)
                MoveToZone(card, Zone.Hand, exiled.Owner);
            else if (link.FromGraveyard?.Contains(card) == true)
                MoveToZone(card, Zone.Graveyard, exiled.Owner);
            else if (!exiled.Card.IsPermanentCard)
                continue;
            else if (!exiled.Card.IsAura)
                MoveToZone(card, Zone.Battlefield, exiled.Owner);
            else if (ChooseEnteringHost(exiled, exiled.Owner) is var (host, player) && (host is not null || player is not null))
                MoveToZone(card, Zone.Battlefield, exiled.Owner, attachTo: host, attachToPlayer: player);
        }
    }

    /// <summary>"The next time one or more creatures enter this turn": what has applied to one of them and goes once the others have entered too, as what put them there finishes resolving.</summary>
    readonly List<TemporaryEffect> _usedAsTheyEnter = [];

    void EndUsedAsTheyEnter()
    {
        foreach (var held in _usedAsTheyEnter)
            Emit(new TemporaryEffectEnded(held));
        _usedAsTheyEnter.Clear();
    }

    bool EntryReplacements(GameObject obj, PlayerId controller, List<Effect> onEntry, bool tapped = false, bool ownOnly = false)
    {
        // 708.2: what enters face down (manifested, cloaked, a face-down spell resolving) has no text of its own: "this land enters
        // tapped", "enters with two -1/-1 counters" of the card under it don't apply. (Others' replacements still see a 2/2 creature.)
        if (_enteringFaceDown == obj.Id || obj is { FaceDown: true, Zone: Zone.Stack })
            obj = obj with { Card = FaceDownCard(obj.Card) };
        // 614.12: what a permanent's own abilities say of its entering is asked of it as it would be on the battlefield. One that has none
        // there ("all creatures lose all abilities", Humility; "nonbasic lands are mountains", Blood Moon) says nothing.
        // Nor does it say what it would have lost alone: "all lands lose all abilities except mana abilities" (Blood Sun).
        if (obj.Card.Abilities.Count > 0 && Characteristics.Of(State, obj with { Zone = Zone.Battlefield, Controller = controller }) is var there
            && (there.LostAbilities || LosesAsItEnters(obj.Card, there)))
            obj = obj with { Card = obj.Card with { Abilities = there.LostAbilities ? [] : [.. obj.Card.Abilities.Where(there.Abilities.Contains)] } };
        // "If that mana is spent on a creature spell, it gains haste", "… that creature enters with an additional +1/+1 counter":
        // what the mana spent on it does, once for each ability that made some of it.
        if (!ownOnly)
        foreach (var rider in (obj.SpentFrom ?? []).Where(x => x.Rider is { Trigger: false } kept && !AboutTheSpell(kept)).Select(x => (x.Source, x.Rider)).Distinct().Select(x => x.Rider))
            if (rider.Effect is EntersBattlefield { With: { } with })
                onEntry.AddRange(with);
            else if (rider.Effect is Pump { Keywords: [{ Keyword: "Riot" }] })
                onEntry.Add(KeywordAbilities.RiotChoice());
            else
                onEntry.Add(rider.Effect);
        // "When you cast a bolas planeswalker spell, … that planeswalker enters with an additional loyalty counter on it."
        if (!ownOnly)
        foreach (var rider in State.EntryRiderList.Where(x => x.Spell == obj.Id && x.SpellZoneChanges == obj.ZoneChangeCount))
        {
            onEntry.AddRange(rider.With);
            tapped |= rider.Tapped;
        }
        // "The next creature spell you cast this turn …. That creature enters with an additional +1/+1 counter on it."
        if (!ownOnly)
            foreach (var promise in PromisedTo(obj, NextSpellEnters))
                onEntry.AddRange(promise.With);
        // "It gains sunburst", of the spell (Lux Artillery, Solar Array): each time it was given works on its own (rule 702.44d).
        if (!ownOnly && obj.Zone == Zone.Stack)
            foreach (var _ in State.Temporary.Where(x => x.Target == obj.Id && x.ActiveIn(State) && x.Keywords?.Contains("Sunburst") == true))
                onEntry.Add(new PutCounters(new Self(), new CounterSpec("sunburst", new ColorsSpentToCast())));
        // "It gains bloodthirst 3", of the spell (Bloodlord of Vaasgoth): what the keyword says of its entering.
        var givenAsSpell = ownOnly || obj.Zone != Zone.Stack ? [] : State.Temporary.Where(x => x.Target == obj.Id && x.ActiveIn(State) && x.Keywords?.Contains("Bloodthirst") == true)
            .SelectMany(x => x.Abilities ?? []).OfType<ReplacementAbility>().ToList();
        // "Lands you control enter untapped": whatever else would have them enter tapped, their controller has this apply last.
        var untapped = false;
        var entering = obj with { Zone = Zone.Battlefield, Controller = controller };

        // "If x is 5 or more, it enters with …": the x paid for the spell that is becoming this permanent.
        // (A token is no object yet: "if its mana value is 4 or less. Otherwise, …" (Thunderous Velocipede) is asked of what it will be.)
        EffectContext AsItEnters() => EffectContext.Snapshot(State.Object(obj.Id) is null ? State.WithObject(obj) : State, controller, obj.Id) with { X = obj.Zone == Zone.Stack ? obj.XPaid : 0 };
        void Consider(ReplacementAbility replacement, GameObject source)
        {
            switch (replacement.Effect)
            {
                case EntersBattlefield enters:
                {
                    var self = enters.Objects is null or Self;
                    if (self ? source.Id != obj.Id : !Applies(enters.Objects, source, entering))
                        return;
                    // 614.12: what a permanent says of a class it belongs to itself isn't said of its own entering: "nontoken creatures
                    // you control enter with …" (Gorma, the Gullet), "artifacts, creatures, and lands enter tapped" (Root Maze's like).
                    if (enters.Objects is ObjectSelector && source.Id == obj.Id)
                        return;
                    // 614.12: another permanent's "each other warrior you control enters with an additional +1/+1 counter" applies
                    // only if that permanent is on the battlefield already, not entering with this one (Bramblewood Paragon and
                    // Ezuri put in together by Genesis Wave, one at a time).
                    if (!self && source.Id != obj.Id && EnteringTogether().Contains(source.Id))
                        return;
                    // "As this creature enters, you may reveal a dragon card from your hand. If you do or if you control a dragon, this
                    // creature enters with a +1/+1 counter on it" (Dragon's Disciple): asked once the card was revealed or not.
                    if (self && enters is { If: Or { Conditions: var either } asked, With.Count: > 0, States: null or { Count: 0 } } && either.Any(x => x is OutcomeCondition { Result: "Did" or "DidNot" }))
                    {
                        onEntry.Add(new Conditional(asked, new Sequence(enters.With)));
                        return;
                    }
                    // "This creature enters with two -1/-1 counters on it if you cast it from your hand": "it" is what's entering.
                    if (enters.If is { } condition && Conditions.Evaluate(condition, AsItEnters() with { TriggerSubject = TargetRef.Of(obj.Id) }) == false)
                        return;
                    // "It escapes with …": only when it was cast with escape.
                    if (enters.States?.Contains("Escapes") == true && !obj.WasCastWith("Escaped"))
                        return;
                    // "… It escapes with twelve +1/+1 counters on it instead": an escaped card enters only the escape's way.
                    if (self && enters.States?.Contains("Escapes") != true && obj.WasCastWith("Escaped")
                        && obj.Card.Abilities.Any(x => x is ReplacementAbility { Effect: EntersBattlefield { Objects: null or Self, States: { } escaping } } && escaping.Contains("Escapes")))
                        return;
                    if (enters.States?.Contains("Tapped") == true)
                        tapped = true;
                    if (enters.States?.Contains("Untapped") == true)
                        untapped = true;
                    // "Enters tapped and attacking": tapped, and attacking in the combat under way (Interpreter EnterAttacking).
                    if (enters.States?.Contains("TappedAndAttacking") == true)
                    {
                        tapped = true;
                        onEntry.Add(new EnterAttacking());
                    }
                    // "Enters prepared": the designation is recorded once it's on the battlefield.
                    if (enters.States?.Contains("Prepared") == true)
                        onEntry.Add(new BecomesAspect(new Self(), [new Term("Prepared", "PermanentDesignation")], Verb: "Becomes"));
                    // "Each other creature you control enters with an additional x +1/+1 counters on it, where x is the number of +1/+1
                    // counters on this creature": "this creature" is the replacement's holder, counted as the other one enters.
                    onEntry.AddRange((enters.With ?? []).SelectMany(with =>
                        // "For each kind of counter on {this}, each other dinosaur you control enters with a counter of that kind on it."
                        with is AddCounterOfEachKind { Among: Self } ? source.CounterMap.Where(x => x.Value > 0 && !IsMarkerCounter(x.Key)).Select(x => (Effect)new PutCounters(new Self(), new CounterSpec(x.Key, new Fixed(1))))
                            : [self ? with : CountedBy(with, source, entering)]));
                    return;
                }
                // "As this land enters, you may reveal an elf card from your hand. If you don't, this land enters tapped": the
                // reveal is offered now, before the land is on the battlefield, as whether it enters tapped turns on it ("… and
                // you don't control a dragon": the rest of the condition too).
                // "As this land enters, you may pay 2 life. If you don't, it enters tapped": likewise, the life paid or not.
                // "As this land enters, you may get two rad counters. If you do, it enters tapped": tapped when it's done instead.
                case AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["Enters" or "EntersTheBattlefield"] }, Effect: Optional offered }
                    when source.Id == obj.Id && (RevealOrTapped(obj.Card) is not null || TappedIfDone(obj.Card)):
                {
                    var rest = RevealOrTapped(obj.Card);
                    var before = _log.Count;
                    var asking = new EffectContext(this, controller, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                    // "You may behold a jace": only if there's one to behold.
                    var beholdable = offered.Effect is not KeywordAction { Actions: [{ Keyword: "Behold" }], Objects: ObjectSelector beheld } || KeywordActions.Beholdable(beheld, asking).Count > 0;
                    Interpreter.Execute(offered, asking);
                    var done = offered.Effect is Reveal ? _log.Skip(before).Any(x => x is Revealed { Objects.Count: > 0 }) : LastOptionalTaken && beholdable;
                    if (rest is null ? done : !done && rest.All(x => Conditions.Evaluate(x, EffectContext.Snapshot(State, controller, obj.Id)) == true))
                        tapped = true;
                    return;
                }
                // "As this creature enters or is turned face up": as it enters face up here, as it's turned up in Game.TurnFaceUp.
                case AsEventHappens { When: ObjectEvent { Subject: Self or null } when } happens when when.Events.Any(x => x is "EntersTheBattlefield" or "EntersOrTransforms" or "Enters" || x == "EntersOrIsTurnedFaceUp" && !obj.FaceDown) && source.Id == obj.Id:
                    onEntry.Add(ChosenBeforeItEnters(happens.Effect));
                    return;
            }
        }

        foreach (var replacement in obj.Card.Abilities.OfType<ReplacementAbility>().Concat(givenAsSpell))
            Consider(replacement, entering);
        // "As this land enters, choose a basic land type. Then you may pay 2 life. If you don't, it enters tapped": the payment
        // stated as a line of its own, offered as the land enters.
        if (obj.Card.Abilities.OfType<EffectLine>().FirstOrDefault(x => x.Effect is Optional { Effect: PayCost }) is { Effect: Optional payOrTapped } && RevealOrTapped(obj.Card) is { } unless)
        {
            Interpreter.Execute(payOrTapped, new EffectContext(this, controller, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
            if (!LastOptionalTaken && unless.All(x => Conditions.Evaluate(x, EffectContext.Snapshot(State, controller, obj.Id)) == true))
                tapped = true;
        }
        // Sneak: a creature cast for its sneak cost enters tapped and attacking.
        if (!ownOnly && obj.WasCastWith("Sneak") && obj.Card.IsCreature)
        {
            tapped = true;
            onEntry.Add(new EnterAttacking());
        }
        // "You may have this creature enter as a copy of any creature on the battlefield."
        foreach (var line in obj.Card.Abilities.OfType<EffectLine>())
            // ("Creatures you control enter as a copy of this creature" is said of others, as they enter later: EntersAsCopy.cs.)
            if (line.Effect is BecomeCopy { Verb: "EntersAs", Objects: not ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } } or Optional { Effect: BecomeCopy { Verb: "EntersAs" } }
                or Conditional { Then: Optional { Effect: BecomeCopy { Verb: "EntersAs" } } } || EntersAsCopyThenGains(line.Effect))
                onEntry.Add(GainsAsExceptions(line.Effect));
            // "As this creature enters, you may reveal any number of other artifact cards from your hand" (Arsenal Thresher):
            // runs before the "enters with a +1/+1 counter for each card revealed this way" step so it sees what was revealed.
            else if (line.Effect is Optional { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["EntersTheBattlefield" or "Enters"] }, Effect: var asEnters } } opt)
                onEntry.Insert(0, Interpreter.SaidAs(opt, opt with { Effect = asEnters }));
            // "You may have this land enter tapped as a copy of any land on the battlefield": asked as it enters, and tapped if so.
            else if (line.Effect is Optional { Effect: BecomeCopy { Verb: "EntersTappedAs" } tappedCopy }
                && Decide(new YesNo(controller, $"Have {obj.Card.Name} enter tapped as a copy?")).Yes)
            {
                tapped = true;
                onEntry.Add(tappedCopy with { Verb = "EntersAs" });
            }
        // "If it's neither day nor night, it becomes day as this creature enters."
        foreach (var line in obj.Card.Abilities.OfType<EffectLine>())
            if (line.Effect is Conditional { If: MTGRulesIR.Model.DayNight, Then: MTGRulesIR.Model.SetDayNight, Else: null })
                onEntry.Add(line.Effect);
        // "This creature enters with x +1/+1 counters on it, where x is …": the counters, with x known.
        foreach (var line in obj.Card.Abilities.OfType<EffectLine>())
            if (line.Effect is LetVariable { Effect: EntersBattlefield { Objects: null or Self, If: null, With: { Count: > 0 } counters } } let)
                onEntry.Add(let with { Effect = new Sequence(counters) });
        // "If this creature was kicked, it enters with …": an entry replacement stated as an effect line under a condition.
        foreach (var line in obj.Card.Abilities.OfType<EffectLine>())
            // "As this creature enters, you may exile a card from your graveyard. If you do, it enters with two +1/+1 counters"
            // (Rescuer Sphinx, Devouring Hellion): whether it was done is known once it was asked, as it enters.
            if (line.Effect is Conditional { If: OutcomeCondition { Result: "Did" or "DidNot" } asked, Then: EntersBattlefield { Objects: null or Self, If: null, States: null or { Count: 0 }, With: { Count: > 0 } askedWith }, Else: null })
                onEntry.Add(new Conditional(asked, new Sequence(askedWith)));
            else if (line.Effect is Conditional { Then: EntersBattlefield { Objects: null or Self } enters, Else: null } conditional
                && Conditions.Evaluate(conditional.If, AsItEnters()) == true)
                Consider(new ReplacementAbility(enters), entering);
            else if (line.Effect is Conditional { Then: LetVariable { Effect: EntersBattlefield { Objects: null or Self, If: null, With: { Count: > 0 } with } } letWith, Else: null } conditionalLet
                && Conditions.Evaluate(conditionalLet.If, AsItEnters()) == true)
                onEntry.Add(letWith with { Effect = new Sequence(with) });
        if (ownOnly)
            return tapped && !untapped;
        // "Creatures you control enter as a copy of this creature": what its own card says of its entering is the copied card's then.
        if (CopiedAsItEnters(obj, entering) is { } copiedAs)
        {
            onEntry.Clear();
            tapped = false;
            onEntry.Add(copiedAs);
        }
        // "Permanents enter tapped this turn" from a spell: the replacement its card holds for the turn, judged from its caster's side.
        foreach (var held in State.Temporary.Where(x => x.Standing && x.Abilities is { Count: > 0 } && x.ActiveIn(State)).ToList())
            if ((State.Object(held.Target) ?? State.LastKnownOf(held.Target)) is { } holder)
                foreach (var replacement in held.Abilities.OfType<ReplacementAbility>().Where(x => x.Effect is EntersBattlefield))
                {
                    var (before, wasTapped) = (onEntry.Count, tapped);
                    Consider(replacement, holder with { Controller = held.WhileController ?? holder.Controller });
                    // "The next time one or more … enter this turn": used up once it has applied to what entered together.
                    if (replacement.Effect is EntersBattlefield { NextTime: true } && (onEntry.Count > before || tapped != wasTapped))
                    {
                        if (_resolvingItem > 0)
                            _usedAsTheyEnter.Add(held);
                        else
                            Emit(new TemporaryEffectEnded(held));
                    }
                }
        foreach (var other in State.Battlefield.Where(x => x.Id != obj.Id))
        {
            foreach (var replacement in PrintedAbilities(other).OfType<ReplacementAbility>()
                .Concat(State.Temporary.Where(x => x.Target == other.Id && x.ActiveIn(State)).SelectMany(x => x.Abilities ?? []).OfType<ReplacementAbility>()))
                Consider(replacement, other);
            // "Each other creature you control enters with an additional +1/+1 counter on it": a standing rule on another permanent.
            // (Or one it was given until end of turn: "until end of turn, … that creature enters with a finality counter on it".)
            foreach (var standing in PrintedAbilities(other).OfType<StaticAbility>()
                .Concat(State.Temporary.Where(x => x.Target == other.Id && x.ActiveIn(State)).SelectMany(x => x.Abilities ?? []).OfType<StaticAbility>())
                .Where(x => x.Effect is EntersBattlefield { Objects: ObjectSelector or Union }))
                if (standing.While is null || Conditions.Evaluate(standing.While, EffectContext.Snapshot(State, other.Controller, other.Id)) == true)
                    Consider(new ReplacementAbility(standing.Effect), other);
        }
        // "Nontoken creatures you control have riot", "other artifact creatures you control have modular 1" (rule 614.12: it is asked
        // as the permanent would be on the battlefield): what a keyword others give it says of its entering.
        foreach (var (given, objects, source) in Characteristics.StaticEffects(State).Where(x => x.Effect is Pump { Keywords.Count: > 0 } && x.Objects is ObjectSelector or Union && x.Source.Id != obj.Id).ToList())
        {
            var enteringWith = ((Pump)given).Keywords.Where(x => CardDefinition.Normalize(x.Keyword) is "Riot" or "Modular" or "Unleash" or "Bloodthirst").ToList();
            if (enteringWith.Count > 0 && Applies(objects, source, entering) && !EnteringTogether().Contains(source.Id))
                foreach (var replacement in KeywordAbilities.Expand([new KeywordLine(enteringWith)], false).OfType<ReplacementAbility>())
                    Consider(replacement, entering);
        }
        // "As long as this card is in your graveyard, each human creature you control enters with an additional +1/+1 counter on it" (Dearly Departed).
        foreach (var (standing, card) in Characteristics.FromGraveyards(State).Where(x => x.Ability.Effect is EntersBattlefield { Objects: ObjectSelector or Union }).ToList())
            Consider(new ReplacementAbility(standing.Effect), card);

        return tapped && !untapped;
    }

    bool Applies(Selector objects, GameObject source, GameObject obj) =>
        objects switch
        {
            // "Creatures played by your opponents enter tapped" (Uphill Battle): asked of what enters by how it was cast.
            ObjectSelector { Filter: { With: { } with } played } cast when with.OfType<CastBy>().FirstOrDefault(x => x is { Relation: "Cast", From: null, During: null }) is { } by =>
                obj.WasCastWith("Cast") && Resolver.Players(State, by.Player, source.Controller, source.Id).Contains(obj.Controller)
                    && Applies(cast with { Filter = played with { With = with.Where(x => !ReferenceEquals(x, by)).ToList() } }, source, obj),
            ObjectSelector selector => Filters.Matches(State, selector.Filter, obj, source.Controller, source.Id, selector.Other ? source.Id : null),
            Union union => union.Members.Any(x => Applies(x, source, obj)),
            _ => false,
        };

    /// <summary>
    /// Whether a permanent's "activated abilities of sources with the chosen name can't be activated" names <paramref name="obj"/>,
    /// for an ability that works from the hand or graveyard: never a mana ability, so Pithing Needle's "unless they're mana
    /// abilities" bars it too (cycling Spara's Headquarters was offered under a Needle naming it).
    /// </summary>
    bool BannedByName(GameObject obj) =>
        State.Battlefield.Any(holder => Characteristics.AbilitiesOf(State, holder).Any(x => x is StaticAbility
        {
            Effect: CantBeActivated { TapCostOnly: false, Abilities: ObjectSelector { Filter.With: { } with } }
        } && with.Any(w => w is Related { To: ObjectSelector { Filter.With: { } named } } && named.Any(n => n is OfChosen { Characteristic: "Name", Negated: false })))
            && Choices.Matches("Name", Choices.Holder(State, holder.Id), obj, Characteristics.Of(State, obj)) == true);

    public void Draw(PlayerId player, int count)
    {
        if (_dealing)
        {
            for (var i = 0; i < count; i++)
                Emit(new Drew(player, State.Player(player).Library is { Count: > 0 } deck ? deck[0] : null));
            return;
        }
        // "If you would draw one or more cards, you draw that many cards plus one instead": the whole draw, replaced once.
        if (count > 0 && !CantDraw(player)
            && StandingDrawReplacements(player).FirstOrDefault(x => DrawsOneMore(x.Effect.Instead) && !_drawReplacing.Contains((x.Holder.Id, x.Effect))) is { Holder: not null } plusOne)
        {
            _drawReplacing.Add((plusOne.Holder.Id, plusOne.Effect));
            try
            {
                Draw(player, count + 1);
            }
            finally
            {
                _drawReplacing.Remove((plusOne.Holder.Id, plusOne.Effect));
            }
            return;
        }
        // "If an opponent would draw two or more cards, instead you and that player each draw a card": the whole draw, replaced once.
        if (count > 1 && !CantDraw(player)
            && StandingDrawReplacements(player).FirstOrDefault(x => IsWholeDraw(x.Effect) && !_drawReplacing.Contains((x.Holder.Id, x.Effect))) is { Holder: not null } whole)
        {
            _drawReplacing.Add((whole.Holder.Id, whole.Effect));
            var drawStep = _drawStepDraw;
            _drawStepDraw = false;
            try
            {
                Interpreter.Execute(whole.Effect.Instead, new EffectContext(this, whole.Holder.Controller, whole.Holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
                    Last: [TargetRef.Of(player)], TriggerSubject: TargetRef.Of(player)));
            }
            finally
            {
                _drawReplacing.Remove((whole.Holder.Id, whole.Effect));
                _drawStepDraw = drawStep;
            }
            return;
        }
        for (var i = 0; i < count; i++)
        {
            // "Players can't draw cards", "each opponent can't draw more than one card each turn".
            if (CantDraw(player))
                continue;
            if (ReplaceDraw(player))
                continue;
            if (Dredged(player))
                continue;
            var library = State.Player(player).Library;
            var drawn = library.Count > 0 ? library[DrawsFromBottom(player) ? ^1 : 0] : (ObjectId?)null;
            Emit(new Drew(player, drawn, _drawStepDraw));
            // Only the first card is the draw step's own; any more it draws ("that many cards plus one") aren't.
            _drawStepDraw = false;
            if (drawn is { } card)
            {
                RevealFirstDraw(card, player);
                Miracle(card, player);
            }
        }
    }

    public void Shuffle(PlayerId player)
    {
        // (A token shuffled in, as by Lich's Mirror or Chaos Warp, is no card and ceases to exist: it's neither drawn nor the top card before then.)
        var order = State.Player(player).Library.Where(x => State.Object(x)?.IsToken != true).OrderBy(_ => Rng.Next()).ToImmutableList();
        Emit(new LibraryShuffled(player, order, _resolvingItem >= 0 ? State.Stack.LastOrDefault(x => x.Id == _resolvingItem)?.Controller ?? OwedBy(player) : null));
        NoShuffleOwed(player);
    }

    /// <summary>Whether <paramref name="player"/> can't gain life: "players can't gain life" on a permanent, or a one-shot ban that hasn't run out.</summary>
    public bool CantGainLife(PlayerId player)
    {
        if (State.LifeGainBanList.Any(x => x.Action is null && x.Players.Contains(player)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is CantGainLife { Duration: null, RestOfGame: false } ban && Resolver.Players(State, ban.Player, source.Controller, source.Id).Contains(player))
                return true;
        return false;
    }

    /// <summary>Whether <paramref name="player"/>'s life total may be exchanged for <paramref name="life"/>: not where they can't gain, or can't lose, the difference (119.7-8).</summary>
    internal bool CanBecome(PlayerId player, int life) =>
        State.Player(player).Life is var now && (life == now || !Barred(player, "ChangeLifeTotal") && (life > now ? !CantGainLife(player) : !Barred(player, LosingLife)));

    public void ChangeLife(PlayerId player, int delta, string reason, ObjectId? source = null)
    {
        if (reason == "cost" && delta < 0 && LifePaymentReplaced(player, -delta))
            return;
        if (delta == 0 || State.Player(player).Lost || Barred(player, "ChangeLifeTotal") || delta < 0 && Barred(player, LosingLife))
            return;
        if (delta > 0 && CantGainLife(player))
            return;
        // "If you would gain life, you gain twice that much life instead", "draw that many cards instead".
        if (delta > 0 && (delta = LifeGainInstead(player, delta, reason)) <= 0)
            return;
        // "If an opponent would lose life during your turn, they lose twice that much life instead."
        if (delta < 0 && (delta = -LifeLossInstead(player, -delta)) >= 0)
            return;
        if (delta < 0 && SavedByTransforming(player, delta) is var saved && saved != delta)
            (delta, reason) = (saved, "set");
        if (delta == 0)
            return;
        Emit(new LifeChanged(player, delta, reason, source));
    }

    /// <summary>
    /// "If your life total would be reduced to 0 or less, instead transform this creature and your life total becomes 3": the change
    /// to <paramref name="player"/>'s life once a permanent of theirs under <see cref="TransformsInsteadOfDying"/> transforms (the
    /// one that still can is chosen; with none that can, "then if this creature didn't transform this way, you lose the game").
    /// </summary>
    /// <summary>
    /// "During your turn, as long as you haven't activated an exhaust ability this turn, you may activate exhaust abilities as though
    /// they haven't been activated" (<see cref="ExhaustAgain"/>).
    /// </summary>
    bool ExhaustsAgain(PlayerId player) =>
        State.ActivePlayer == player
        && Characteristics.ActiveStatics(State).Any(x => x.Effect is ExhaustAgain again
            && Resolver.Players(State, again.Player ?? new PlayerSelector(PlayerKind.You), x.Source.Controller, x.Source.Id).Contains(player))
        && !State.ThisTurnEventList.OfType<AbilityActivated>().Any(a => a.Item.Controller == player && a.Item.Source is { } from
            && (State.Object(from) ?? State.LastKnownOf(from)) is { } activator
            && Characteristics.AbilitiesOf(State, activator).ElementAtOrDefault(a.Item.AbilityIndex + 1) is ActivationLimits used && used.Timings.Any(t => t.Kind == "Exhaust"));

    /// <summary>
    /// "If you would pay life while your library has at least that many cards in it, exile that many cards from the top of your library
    /// instead": true when <paramref name="player"/>'s payment of <paramref name="amount"/> life was replaced so.
    /// </summary>
    bool LifePaymentReplaced(PlayerId player, int amount)
    {
        var library = State.Player(player).Library;
        if (amount <= 0 || library.Count < amount)
            return false;
        if (!Characteristics.ActiveStatics(State).Any(x => x.Effect is ExilesInsteadOfPayingLife paying
                && Resolver.Players(State, paying.Player ?? new PlayerSelector(PlayerKind.You), x.Source.Controller, x.Source.Id).Contains(player)))
            return false;
        foreach (var card in library.Take(amount).ToList())
            MoveToZone(card, Zone.Exile);
        return true;
    }

    int SavedByTransforming(PlayerId player, int delta)
    {
        var life = State.Player(player).Life;
        if (life + delta > 0)
            return delta;
        TransformsInsteadOfDying failed = null;
        foreach (var (effect, holder) in Characteristics.ActiveStatics(State).ToList())
            if (effect is TransformsInsteadOfDying saving && holder.Controller == player && holder is { Zone: Zone.Battlefield, Transformed: false })
            {
                if (holder.Card.Back is not null && Transform(holder.Id, toBack: true))
                    return saving.LifeBecomes - life;
                failed ??= saving;
            }
        if (failed is null)
            return delta;
        // "Then if this creature didn't transform this way, you lose the game."
        if (!OutcomeBarred(player, "Lose") && !ReplaceLoss(player))
            Emit(new PlayerLost(player, "effect"));
        return failed.LifeBecomes - State.Player(player).Life;
    }

    public void DealDamage(ObjectId? source, TargetRef target, int amount, bool combat)
    {
        if (amount <= 0)
            return;
        // The replacement and prevention effects that apply, in the order the affected player chooses (Prevention.cs).
        amount = Prevent(source, target, amount, combat);
        if (amount <= 0)
            return;
        var together = _damageEventDepth > 0 ? _damageEventNumber : 0;
        var dealer = source is { } s ? State.Object(s) : null;
        // A spell deals damage with what it was given ("that spell gains deathtouch and lifelink") …
        var (traits, dealtBy) = Dealer(source);
        // … and with what permanents give spells like it ("instant and sorcery spells you control have lifelink").
        var given = dealer is { Zone: Zone.Stack } ? GrantedKeywords(State, dealer, dealer.Controller).Select(x => CardDefinition.Normalize(x.Keyword)).ToList() : [];
        var lifelink = traits?.HasKeyword("Lifelink") == true || given.Contains("Lifelink");
        var deathtouch = DealsWithDeathtouch(source);
        var infect = traits?.HasKeyword("Infect") == true || DealtAsThough("Infect", target);
        var wither = infect || traits?.HasKeyword("Wither") == true || DealtAsThough("Wither", target);
        var toxic = traits?.Keywords.Where(x => x.StartsWith("Toxic:", StringComparison.Ordinal)).Sum(x => int.TryParse(x[6..], out var n) ? n : 0) ?? 0;
        // (120.3b, 120.3d, 702.164c: the source's controller is who gives those counters, "if you would put one or more counters on a permanent or player".)
        void Put(GameEvent counters)
        {
            var placing = CounterPlacer;
            CounterPlacer = dealtBy ?? placing;
            Emit(counters is CountersChanged { By: null } put ? put with { By = dealtBy } : counters);
            CounterPlacer = placing;
        }

        if (target.IsPlayer)
        {
            if (State.Player(target.Player.Value).Lost)
                return;
            Emit(new DamageDealt(source, target, amount, combat, lifelink, deathtouch, Together: together));
            if (infect)
                Put(new PoisonChanged(target.Player.Value, amount));
            // "Damage that would reduce your life total to less than 1 reduces it to 1 instead": the damage is dealt all the same.
            else if (LifeLossInstead(target.Player.Value, LifeLostToDamage(target.Player.Value, amount)) is > 0 and var lost
                && SavedByTransforming(target.Player.Value, -lost) is var change && change != 0)
                Emit(new LifeChanged(target.Player.Value, change, change == -lost ? "damage" : "set"));
            if (combat && toxic > 0)
                Put(new PoisonChanged(target.Player.Value, toxic));
        }
        else
        {
            if (!target.IsObject)
                return;
            var victim = State.Object(target.Object.Value);
            if (victim is null || victim.Zone != Zone.Battlefield)
                return;
            var victimTraits = Characteristics.Of(State, victim);
            var isCreature = victimTraits.IsCreature;
            var asCounters = wither && isCreature;
            // "If damage would be dealt to Wolverine, instead that damage is dealt, but all other damage already dealt to him is healed."
            // Combat damage is one simultaneous event: what other creatures dealt it in the same step stays (Combat._combatDamaged).
            if (isCreature && !asCounters && victim.Damage > 0 && victimTraits.Has("HealedByNewDamage") && !(combat && _combatDamaged.Contains(victim.Id)))
                Emit(new DamageRemovedFrom(victim.Id));
            if (combat)
                _combatDamaged.Add(victim.Id);
            var singleCreatureSpell = dealer is { Zone: Zone.Stack } && (dealer.Card.Types.Contains("Instant") || dealer.Card.Types.Contains("Sorcery"))
                && isCreature && State.Stack.LastOrDefault(x => x.Id == _resolvingItem) is { } stackSpell
                && stackSpell.Targets.Count == 1 && stackSpell.Targets[0] == target;
            Emit(new DamageDealt(source, target, amount, combat, lifelink, deathtouch, asCounters, ExcessDamage(State, victim, amount, deathtouch), singleCreatureSpell, together));
            // "If damage dealt to it would result in all loyalty counters on it being removed, instead all but one of those counters are removed."
            // (By what it is now: one that is a creature and no planeswalker for a while loses none, Kaito, Bane of Nightmares.)
            if (victimTraits.Types.Contains("Planeswalker"))
                Emit(new CountersChanged(victim.Id, "loyalty", victimTraits.Has("KeepsOneLoyalty") && victim.CountersOf("loyalty") is var held and > 0 && amount >= held ? -(held - 1) : -amount));
            // Damage dealt to a battle removes that many defense counters from it (310.6).
            if (victim.CountersOf("defense") > 0 && Characteristics.Of(State, victim).Types.Contains("Battle"))
                Emit(new CountersChanged(victim.Id, "defense", -Math.Min(amount, victim.CountersOf("defense"))));
            if (asCounters)
                Put(new CountersChanged(victim.Id, "-1/-1", amount));
        }

        if (lifelink && dealtBy is { } gaining)
            ChangeLife(gaining, amount, "lifelink", source);
        // Squirrellink: the damage also makes that many squirrels, no trigger between them (Earl of Squirrel).
        if (traits?.HasKeyword("Squirrellink") == true && dealer is not null)
            Interpreter.Execute(new CreateTokens(_squirrel, new Fixed(amount)), new EffectContext(this, dealer.Controller, dealer.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
    }

    static readonly TokenSpec _squirrel = new(Types: ["Creature"], Subtypes: ["Squirrel"], Colors: ["Green"], Power: new Fixed(1), Toughness: new Fixed(1));

    /// <summary>
    /// What a damage source deals damage with, and who controls it: as it is now on the battlefield or the stack, or, for a permanent that
    /// has since left the battlefield, as it last existed there (608.2h): Archangel of Wrath killed in response to its
    /// kicker triggers still deals their damage with lifelink, and so does a dead creature that "deals damage equal to its power"
    /// (Stalking Vengeance), a token too. That is so only for an effect that speaks of the permanent: a card that deals damage with no ability
    /// resolving, or that an ability found in a graveyard (Selfless Exorcist), is a new object and has no such past (400.7).
    /// </summary>
    (Characteristics Traits, PlayerId? By) Dealer(ObjectId? source)
    {
        if (source is not { } id)
            return default;
        var dealer = State.Object(id);
        if (dealer is { Zone: Zone.Battlefield or Zone.Stack })
            return (Characteristics.Of(State, dealer), dealer.Controller);
        if (State.Stack.LastOrDefault(x => x.Id == _resolvingItem) is not { } item)
            return (null, dealer?.Controller);
        // What the trigger is about ("whenever another creature you control dies, it deals …"), wherever its card has gone since; a token has ceased to exist.
        if (dealer is null || item.Source != id && item.Subject?.Object == id)
            return (State.LastKnownTraitsOf(id), (State.LastKnownOf(id) ?? dealer)?.Controller);
        // "{R}, {T}, sacrifice this creature: it deals 1 damage to any target": an activated ability notes no count of its source's; it
        // is the permanent that has left the battlefield just once since.
        // So is another than the ability's source ("enchanted creature deals damage equal to its power …", Pain for All).
        var was = item.Source != id || item is { Kind: StackKind.Activated, SourceZoneChanges: < 0 } ? dealer.ZoneChangeCount - 1 : item.SourceZoneChanges;
        return was >= 0 && dealer.ZoneChangeCount != was && State.LastKnownOf(id) is { } last && last.ZoneChangeCount == was
            ? (State.LastKnownTraitsOf(id), last.Controller)
            : (null, dealer.Controller);
    }

    /// <summary>While damage is dealt whose "excess damage is dealt to that creature's controller instead" (Interpreter.DealWithExcessInstead).</summary>
    internal bool ExcessToController { get; set; }

    /// <summary>Whether damage <paramref name="source"/> deals is dealt with deathtouch: its own, or given to spells like it ("instant and sorcery spells you control have deathtouch").</summary>
    public bool DealsWithDeathtouch(ObjectId? source)
    {
        if (source is not { } s)
            return false;
        if (State.Object(s) is not { Zone: Zone.Battlefield or Zone.Stack } dealer)
            return Dealer(s).Traits?.HasKeyword("Deathtouch") == true;
        return Characteristics.Of(State, dealer).HasKeyword("Deathtouch")
            || dealer.Zone == Zone.Stack && GrantedKeywords(State, dealer, dealer.Controller).Any(x => CardDefinition.Normalize(x.Keyword) == "Deathtouch");
    }

    /// <summary>
    /// The damage that would destroy <paramref name="hit"/> (rule 120.4a): for a creature, its toughness less the damage
    /// already marked on it, but 1 from a source with deathtouch and none once deathtouch damage is marked on it; for a
    /// planeswalker, its loyalty; for a battle, its defense; the greatest of them for one that's several. Null for anything else.
    /// </summary>
    /// <summary>The stat that determines lethal damage for a creature: normally toughness, or power under "lethal damage dealt to creatures you control is determined by their power rather than their toughness".</summary>
    public static int LethalThreshold(Characteristics traits) => traits.Cant("LethalDamageByPower") ? traits.Power : traits.Toughness;

    public static int? LethalDamage(GameState state, GameObject hit, bool deathtouch)
    {
        var traits = Characteristics.Of(state, hit);
        int? lethal = null;
        if (traits.IsCreature)
            lethal = hit.CounterMap.ContainsKey("deathtouch-damage") ? 0 : Math.Max(0, deathtouch ? Math.Min(1, LethalThreshold(traits) - hit.Damage) : LethalThreshold(traits) - hit.Damage);
        if (traits.Types.Contains("Planeswalker"))
            lethal = Math.Max(lethal ?? 0, hit.CountersOf("loyalty"));
        // "Deals 5 damage to target creature, planeswalker, or battle … the excess damage dealt this way": beyond its defense.
        if (traits.Types.Contains("Battle"))
            lethal = Math.Max(lethal ?? 0, hit.CountersOf("defense"));
        return lethal;
    }

    /// <summary>"Excess damage": of <paramref name="amount"/> dealt to <paramref name="hit"/>, how much is beyond lethal (rule 120.4a).</summary>
    public static int ExcessDamage(GameState state, GameObject hit, int amount, bool deathtouch) =>
        LethalDamage(state, hit, deathtouch) is { } lethal ? Math.Max(0, amount - lethal) : 0;

    /// <summary>The event a "when it regenerates this way" trigger waits for: the shield its ability made being used.</summary>
    public const string RegeneratesThisWay = "RegeneratesThisWay";

    /// <summary>What an "if it regenerates this way" rider waits for: the same shield used, its effect done then as part of the regeneration.</summary>
    public const string RegeneratedThisWay = "RegeneratedThisWay";

    /// <summary>
    /// Which regeneration shield on <paramref name="obj"/> is used: one an ability made along with "when it regenerates
    /// this way, …" (the trigger's id), or a plain one (null). Where there are both, the permanent's controller chooses,
    /// as they choose among replacement effects.
    /// </summary>
    int? ShieldUsed(GameObject obj)
    {
        var riders = State.DelayedTriggers.Where(x => x.When is NamedEvent { Kind: RegeneratesThisWay or RegeneratedThisWay } && x.Subject is { IsObject: true } on && on.Object == obj.Id).ToList();
        if (riders.Count == 0)
            return null;
        var rider = riders[0];
        if (obj.CountersOf("regeneration-shield") > riders.Count
            && !Decide(new YesNo(obj.Controller, $"Regenerate {obj.Card.Name} with the shield that also does: {Interpreter.Describe(rider.Effect)}?")).Yes)
            return null;
        return rider.Id;
    }

    /// <summary>A shield of "the next time it would be destroyed this turn, remove all damage marked on it instead", gone with the turn.</summary>
    public const string DamageRemovalShield = "damage-removal-shield";

    /// <summary>
    /// Destroys these at once: a replacement one of them has still applies to the others as they die together (Kalitas,
    /// Traitor of Ghet destroyed by Damnation with the opponent's creatures exiles them). The ones destroyed.
    /// </summary>
    public List<ObjectId> DestroyTogether(IReadOnlyList<ObjectId> ids, bool cantBeRegenerated = false)
    {
        var outer = _diesTogether;
        if (ids.Count > 1)
            _diesTogether = [.. outer ?? [], .. ids.Select(State.Object).Where(x => x is { Zone: Zone.Battlefield })];
        try
        {
            // (One that regenerated, or that totem armor saved, was not destroyed: it isn't counted among those "destroyed this way".)
            return ids.Where(id => State.Object(id) is var before && Destroy(id, cantBeRegenerated) && !(State.Object(id) is { Zone: Zone.Battlefield } still && still.ZoneChangeCount == before.ZoneChangeCount)).ToList();
        }
        finally
        {
            _diesTogether = outer;
        }
    }

    public bool Destroy(ObjectId id, bool cantBeRegenerated = false)
    {
        var obj = State.Object(id);
        if (obj is null || obj.Zone != Zone.Battlefield)
            return false;
        var traits = Characteristics.Of(State, obj);
        if (traits.HasKeyword("Indestructible"))
            return false;
        // "If a permanent with a shield counter on it would be destroyed, remove a shield counter from it instead."
        if (obj.CountersOf(ShieldCounter) > 0)
        {
            Emit(new CountersChanged(id, ShieldCounter, -1));
            return false;
        }
        // "The next time target land would be destroyed this turn, remove all damage marked on it instead."
        if (obj.CountersOf(DamageRemovalShield) > 0)
        {
            Emit(new CountersChanged(id, DamageRemovalShield, -1));
            Emit(new DamageRemovedFrom(id));
            return false;
        }
        if (TotemArmorSaves(id))
            return true;
        // "If this creature would be destroyed, regenerate it", "if enchanted land would be destroyed, instead sacrifice this
        // aura and that land gains indestructible until end of turn": a permanent's standing rule about itself or what it's on.
        foreach (var (replacement, would, holder) in Standing<Destroy>().ToList())
        {
            if (!(would.Subject is null or Self ? holder.Id == id : would.Subject is ObjectSelector { Quantifier: Quantifier.Attached } && holder.AttachedTo == id))
                continue;
            var instead = Unwrapped(replacement.Instead);
            if (instead is Regenerate)
            {
                if (cantBeRegenerated || traits.Cant("BeRegenerated"))
                    continue;
                Emit(new Regenerated(id));
                Emit(new Tapped(id));
                Emit(new RemovedFromCombat(id));
                Emit(new DamageRemovedFrom(id));
                return true;
            }
            ImmutableList<TargetRef> saved = [TargetRef.Of(id)];
            var named = would.Subject is ObjectSelector { Binding: { } binding } ? new Dictionary<string, ImmutableList<TargetRef>> { [binding] = saved } : null;
            Interpreter.Execute(instead, new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Bindings: named, Last: saved));
            return false;
        }
        if (!cantBeRegenerated && !traits.Cant("BeRegenerated") && obj.CountersOf("regeneration-shield") > 0)
        {
            var shield = ShieldUsed(obj);
            Emit(new CountersChanged(id, "regeneration-shield", -1));
            Emit(new Tapped(id));
            Emit(new RemovedFromCombat(id));
            Emit(new DamageRemovedFrom(id));
            Emit(new Regenerated(id, shield));
            // "You gain control of that creature if it regenerates this way": done now, as part of the regeneration.
            var inline = shield is { } done && State.DelayedTriggers.FirstOrDefault(x => x.Id == done) is { When: NamedEvent { Kind: RegeneratedThisWay } } rider ? rider : null;
            // That shield's trigger has fired; it waits for no other.
            if (shield is { } used)
                Emit(new DelayedTriggerRemoved(used));
            if (inline is not null)
                Interpreter.Execute(inline.Effect, new EffectContext(this, inline.Controller, inline.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Bindings: inline.Bindings?.ToDictionary() ?? [], Last: [TargetRef.Of(id)], TriggerSubject: TargetRef.Of(id)));
            return true;
        }
        Emit(new Destroyed(id, State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { } destroyer ? destroyer.Controller : null));
        MoveToZone(id, Zone.Graveyard);
        return true;
    }

    bool _activatingCraft;

    /// <summary>Recorded on a card exiled to craft another: that card, as "id:zone changes" once it's back transformed.</summary>
    public const string CraftedInto = "CraftedInto";

    /// <summary>Whether <paramref name="player"/> automatically wins their first coin flip(s) each turn (e.g. Edgar, King of Figaro).</summary>
    public bool FirstCoinFlipWins(PlayerId player)
    {
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is CombatRestriction { Cant: ["WinFirstCoinFlipEachTurn"] } rule
                && Resolver.Players(State, rule.Objects ?? new PlayerSelector(PlayerKind.You), source.Controller, source.Id).Contains(player))
                return true;
        return false;
    }

    /// <summary>
    /// "Triggered abilities you control can't cause you to sacrifice or exile creature tokens you control" (The Master,
    /// Multiplied): whether a triggered ability of <paramref name="obj"/>'s controller is resolving that such a rule keeps from it.
    /// </summary>
    bool SparedFromTriggers(GameObject obj) =>
        obj.Zone == Zone.Battlefield && _resolvingItem >= 0 && State.Stack.LastOrDefault(x => x.Id == _resolvingItem) is { Kind: StackKind.Triggered } trigger && trigger.Controller == obj.Controller
        && Characteristics.ActiveStatics(State).Any(x => x.Effect is TriggersCantRemove spared && x.Source.Controller == obj.Controller && Filters.Matches(State, spared.Filter, obj, obj.Controller, x.Source.Id));

    public bool Sacrifice(PlayerId player, ObjectId id, string cause = null)
    {
        var obj = State.Object(id);
        // (A phased-out permanent is treated as though it doesn't exist, 702.26b: Phyrexian Dreadnought phased out with its
        // "sacrifice it unless …" on the stack isn't sacrificed.)
        if (obj is null || obj.Zone != Zone.Battlefield || obj.PhasedOut || obj.Controller != player || Characteristics.Of(State, obj).Cant("BeSacrificed") || SparedFromTriggers(obj))
            return false;
        Emit(new Sacrificed(player, id, cause));
        MoveToZone(id, Zone.Graveyard);
        return true;
    }

    /// <summary>
    /// "If a spell or ability an opponent controls causes you to discard this card, put it onto the battlefield … instead
    /// of putting it into your graveyard": where the card goes, or null for any other ability.
    /// </summary>
    public static ChangeZone DiscardedOnto(Ability ability) =>
        ability is EffectLine
        {
            Effect: Conditional
            {
                If: Happened { Event: ObjectEvent { Subject: null or Self, Events: ["Discarded"], ByController.Player: PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents } } },
                Then: Instead { Effect: ChangeZone { Objects: null or Self or Reference, To.Zone: "Battlefield" } onto },
                Else: null,
            },
        } ? onto : null;

    /// <summary>
    /// "If a spell or ability an opponent controls causes you to discard a card, you may reveal that card and put it on top of
    /// your library instead of putting it anywhere else": a permanent's standing replacement for its controller's discards (Discard).
    /// </summary>
    public static bool DiscardedToLibrary(Ability ability) =>
        ability is EffectLine
        {
            Effect: Conditional
            {
                If: Happened { Event: ObjectEvent { Subject: ObjectSelector { Filter.Kinds: [{ Value: "Card" }] }, Events: ["Discarded"], ByController.Player: PlayerSelector { Kind: PlayerKind.AnyOpponent } } },
                Then: Optional { Chooser: null or PlayerSelector { Kind: PlayerKind.You }, Effect: Instead { Effect: Sequence { Steps: [Reveal { What: Reference }, ChangeZone { Objects: Reference, To: { Zone: "Library", Position: "Top" } }] } } },
                Else: null,
            },
        };

    /// <summary>
    /// "If an effect causes you to discard a card, discard it, but you may put it on top of your library instead of into your
    /// graveyard": the same for any effect's discard of its controller's, the card still discarded (Discard).
    /// </summary>
    public static bool DiscardedToLibraryByAnEffect(Ability ability) =>
        ability is EffectLine
        {
            Effect: Conditional
            {
                If: Happened { Event: ObjectEvent { Subject: ObjectSelector { Filter.Kinds: [{ Value: "Card" }] }, Events: ["Discarded"], By: "Effect", ByController: null } },
                Then: Optional { Chooser: null or PlayerSelector { Kind: PlayerKind.You }, Effect: Instead { Effect: ChangeZone { Objects: Reference, To: { Zone: "Library", Position: "Top" } } } },
                Else: null,
            },
        };

    /// <summary>Whether an equipment that "can be attached only to a creature with toughness 4 or greater" may be on <paramref name="host"/>; true for any other attachment.</summary>
    public bool MayBeAttachedTo(GameObject attachment, GameObject host) =>
        // "Can't be enchanted … this effect doesn't remove auras already attached" (Guardian Beast).
        !(attachment.Card.IsAura && attachment.AttachedTo != host.Id && Characteristics.Of(State, host).Cant("BeEnchanted")) &&
        // 702.16d: a creature with protection from artifacts can't be equipped (an aura is judged in CouldEnchant).
        !(!attachment.Card.IsAura && Characteristics.Of(State, host) is { } guarded && guarded.HasKeyword("Protection") && Keywords.ProtectedFrom(State, host, guarded, attachment) && !ProtectionExempt(attachment)) &&
        attachment.Card.Abilities.All(ability => (ability is StaticAbility { Effect: AttachableOnlyTo only } ? only : ability is EffectLine { Effect: AttachableOnlyTo stated } ? stated : null) is not { Host: ObjectSelector wanted }
            || Filters.Matches(State, wanted.Filter, host, attachment.Controller, attachment.Id))
        // "Can't be equipped", "can't be enchanted by other auras": a standing rule about the host.
        && !Characteristics.ActiveStatics(State).Any(x => x.Effect is CantBeAttached cant
            && (cant.By == "Equipment" ? attachment.Card.IsEquipment : attachment.Card.IsAura)
            && (!cant.OtherOnly || x.Source.Id != attachment.Id)
            && Characteristics.Covers(State, cant.Objects ?? new Self(), x.Source, host));

    /// <summary>
    /// Whether a rule keeps <paramref name="player"/> from activating this ability now: "can't activate abilities that
    /// aren't mana abilities", "… abilities of artifacts, creatures, or enchantments", "… of cards in graveyards".
    /// </summary>
    bool AbilityBarred(PlayerId player, ActivateAbility activate, IReadOnlyList<PlayRestriction> restrictions)
    {
        if (restrictions.Count == 0 || State.Object(activate.Source) is not { } source)
            return false;
        var ability = (source.Zone == Zone.Battlefield ? Characteristics.AbilitiesOf(State, source) : source.Card.Abilities).ElementAtOrDefault(activate.Index);
        foreach (var restriction in restrictions)
        {
            if (restriction.Abilities is not AbilitiesOf barred)
                continue;
            if (barred.NonMana && IsManaAbility(activate) || barred.NonLoyalty && ability is LoyaltyAbility)
                continue;
            if (barred.Sources is null)
                return true;
            if (barred.Sources is ObjectSelector { Filter: var filter })
            {
                if (filter?.Zone is { } where ? source.Zone.ToString() == where.Zone
                    : source.Zone == Zone.Battlefield && Filters.Matches(State, filter, source, restriction.Controller, restriction.Source))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether a standing rule keeps <paramref name="player"/> from casting spells (or, with <paramref name="abilities"/>,
    /// from activating abilities) now: "only during their own turns", "only any time they could cast a sorcery".
    /// </summary>
    bool OutOfTime(PlayerId player, bool abilities, bool sorcerySpeed) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is PlayOnlyWhen only && (!abilities || only.Abilities)
            && (only.When == "OwnTurn" ? State.ActivePlayer != player : !sorcerySpeed)
            && Resolver.Players(State, only.Player, x.Source.Controller, x.Source.Id).Contains(player));

    /// <summary>Whether the engine reads a "can cast spells only …" rule: every spell, in a player's own turn or at sorcery speed.</summary>
    public static bool PlayTimeRead(PlayOnlyWhen only) =>
        only is { Verb: "Cast", When: "OwnTurn" or "SorcerySpeed", Player: PlayerSelector, What: null or ObjectSelector { Filter: { Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Controller: null } } };

    public void Discard(PlayerId player, ObjectId id, PlayerId? causedBy = null)
    {
        if (State.Object(id)?.Zone != Zone.Hand)
            return;
        // "Spells and abilities your opponents control can't cause you to discard cards."
        if (causedBy is { } other && other != player && Barred(player, BeMadeToDiscard))
            return;
        Emit(new Discarded(player, id, causedBy));
        // "If a spell or ability an opponent controls causes you to discard a card, you may reveal that card and put it on top
        // of your library instead of putting it anywhere else": asked before the card's own replacements, which apply if declined.
        // "If an effect causes you to discard a card, discard it, but you may put it on top of your library instead of into
        // your graveyard": any effect's discard (not a cost's, nor the cleanup step's), and nothing revealed.
        bool Holds(Func<Ability, bool> rule) => State.Battlefield.Any(x => x.Controller == player && Characteristics.Of(State, x).Abilities.Any(a => rule(CardDefinition.Unwrap(a))));
        var anyEffect = causedBy is not null && Holds(DiscardedToLibraryByAnEffect);
        if (State.Object(id) is { } kept && (anyEffect || causedBy is { } opposing && opposing != player && Holds(DiscardedToLibrary))
            && Decide(new YesNo(player, anyEffect ? $"Put {kept.Card.Name} on top of your library instead of into your graveyard?" : $"Reveal {kept.Card.Name} and put it on top of your library instead?")).Yes)
        {
            if (!anyEffect)
                Emit(new Revealed([id]));
            MoveToZone(id, Zone.Library, position: 0);
            return;
        }
        // "If a spell or ability an opponent controls causes you to discard this card, put it onto the battlefield instead of
        // putting it into your graveyard."
        if (causedBy is { } causer && causer != player && State.Object(id) is { IsToken: false } thrown && thrown.Card.Abilities.Select(DiscardedOnto).FirstOrDefault(x => x is not null) is { } onto)
        {
            MoveToZone(id, Zone.Battlefield, player);
            if (State.Object(id) is { Zone: Zone.Battlefield })
                foreach (var counters in onto.With?.OfType<PutCounters>() ?? [])
                    if (counters.Counters is { Kind: { } kind } spec && Quantities.Evaluate(spec.Count, EffectContext.Snapshot(State, player, id)) is { } count and > 0)
                        Emit(new CountersChanged(id, kind, count));
            return;
        }
        // Madness: the card is discarded into exile, and its owner may cast it for its madness cost; if not, it goes to the graveyard.
        // Madness given to the card in the hand ("each vampire creature card you own that isn't on the battlefield has madness. the
        // madness cost is equal to its mana cost") is the cost it's cast for from exile, as it was when it was discarded.
        if (State.Object(id) is { IsToken: false } discarded && KeywordCost(WithGranted(discarded), "Madness") is { } madness)
        {
            MoveToZone(id, Zone.Exile);
            if (KeywordCost(discarded.Card, "Madness") is null && madness is PayMana { Symbols: var given } && State.Object(id) is { Zone: Zone.Exile })
                Emit(new ChoiceRecorded(id, MadnessCostChoice, string.Concat(given)));
            // 702.35a: the madness trigger goes on the stack the next time a player would receive priority, so the choice
            // waits for what discarded it to finish (Frantic Search untaps its lands first).
            if (State.Object(id) is { Zone: Zone.Exile })
                _madness.Add((id, player, State.Object(id).ZoneChangeCount, madness));
            return;
        }
        MoveToZone(id, Zone.Graveyard);
    }

    /// <summary>Taps a permanent; <paramref name="by"/> is the player whose effect taps it ("whenever you tap an untapped creature an opponent controls").</summary>
    public void Tap(ObjectId id, PlayerId? by = null)
    {
        if (State.Object(id) is { Zone: Zone.Battlefield, Tapped: false })
            Emit(new Tapped(id, by));
    }

    /// <summary>
    /// Untaps a tapped permanent. A permanent with a stun counter doesn't untap: one of its stun counters is removed
    /// instead (in its untap step and for an effect alike).
    /// </summary>
    public void Untap(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield, Tapped: true } obj || DoesntUntap(obj, never: true))
            return;
        if (obj.CountersOf(StunCounter) > 0)
            Emit(new CountersChanged(id, StunCounter, -1));
        else
            Emit(new Untapped(id));
    }

    /// <summary>The counters that are rules of their own: a stunned permanent doesn't untap, a shield takes a destruction or damage, finality exiles what would die.</summary>
    public const string StunCounter = "stun", ShieldCounter = "shield", FinalityCounter = "finality";

    /// <summary>A token copy of a card, for populate and the like.</summary>
    public ObjectId CreateCopyToken(CardDefinition original, PlayerId controller, ImmutableHashSet<string> castWith = null) => CreateCopyToken(original, controller, replacing: null, castWith: castWith);

    /// <summary>
    /// A token copy of a card; <paramref name="replacing"/> is the token it's made in place of, where the replacements on
    /// creating it have already applied ("you may instead create that many tokens that are copies of enchanted permanent").
    /// </summary>
    ObjectId CreateCopyToken(CardDefinition original, PlayerId controller, CardDefinition replacing, ImmutableHashSet<string> castWith = null)
    {
        BeginTokenBatch();
        try
        {
            if (replacing is null)
            {
                if (!_multiplyingTokens)
                    ExtraTokens = [];
                controller = TokenControllerInstead(controller);
                switch (TokenSubstitute(controller, original))
                {
                    case TokenSpec instead:
                        return CreateToken(instead, controller, original);
                    case CardDefinition copied:
                        return CreateCopyToken(copied, controller, original, castWith);
                }
            }
            var wouldBe = replacing ?? original;
            var id = new ObjectId(State.NextObjectId);
            var preview = new GameObject(id, original with { IsToken = true }, controller, controller, Zone.Command, CastWith: castWith);
            controller = EnterControllerInstead(preview, controller);
            preview = preview with { Controller = controller };
            if (RedirectWith(preview, Zone.Battlefield, countered: false).Zone is var elsewhere and not Zone.Battlefield)
            {
                Emit(new ObjectCreated(preview with { Zone = elsewhere }));
                return id;
            }
            // A copy token enters under replacements as any permanent does: its own ("enter as a copy", Vizier of Many Faces),
            // and others' ("creatures your opponents control enter tapped").
            List<Effect> onEntry = [];
            var tapped = EntryReplacements(preview, controller, onEntry);
            // A copy of an aura enters attached to something its creator chooses (303.4f), as an aura card put onto the battlefield does.
            var (host, cursed) = preview.Card.IsAura ? ChooseEnteringHost(preview, controller) : (null, null);
            // With nothing it could enchant it isn't created (303.4g): it never enters, and nothing was made. (Its number is used up, and it is gone
            // from exile as any token elsewhere is.)
            if (preview.Card.IsAura && host is null && cursed is null)
            {
                Emit(new ObjectCreated(preview with { Zone = Zone.Exile }));
                return id;
            }
            Emit(new ObjectCreated(preview with { Zone = Zone.Battlefield, Tapped = tapped, EnteredThisTurn = true }));
            Emit(new ZoneMoved(id, Zone.Command, Zone.Battlefield, controller, tapped, Attached: host is not null || cursed is not null, AttachTo: host, AttachToPlayer: cursed));
            // A token that's a copy of a planeswalker enters with its loyalty, as the card does (306.5b).
            if (original.IsPlaneswalker && original.Loyalty is { } loyalty)
                Emit(new CountersChanged(id, "loyalty", loyalty));
            SagaEnters(id);
            Entered(id, controller, onEntry);
            CreateExtraTokens(id, controller, wouldBe, () => CreateCopyToken(original, controller, wouldBe, castWith));
            TokenCreated(id, wouldBe);
            return id;
        }
        finally
        {
            EndTokenBatch();
        }
    }

    /// <summary>Pays a mana cost from the pool and untapped sources; false (and nothing paid) when it can't be.</summary>
    public bool PayMana(PlayerId player, ManaCost cost, ManaPayment.Purpose purpose = null) => Pay(player, cost, purpose: purpose);

    /// <summary>
    /// 605.3a: a player paying a mana cost as a spell or ability resolves may activate mana abilities first. Where automatic
    /// payment can't make <paramref name="cost"/>, the player is offered their mana abilities (Heritage Druid's "tap three
    /// untapped elves", which payment never spends, for Summoner's Pact's upkeep payment) until it can, or they pass.
    /// </summary>
    public void ManaAbilitiesToPay(PlayerId payer, ManaCost cost, ManaPayment.Purpose purpose = null)
    {
        for (var round = 0; round < 12 && !ManaPayment.CanPay(State, payer, cost, purpose: purpose); round++)
        {
            var mana = LegalActions(payer).Where(x => x is ActivateAbility a && State.Object(a.Source) is { } source
                && Characteristics.AbilitiesOf(State, source).ElementAtOrDefault(a.Index) is ActivatedAbility ability && IsManaAbility(ability)).ToList();
            if (mana.Count == 0)
                return;
            ImmutableList<LegalAction> actions = [new PassPriority(), .. mana];
            var response = Decide(new ChooseAction(payer, actions) { Paying = cost.ToString() });
            var action = actions[Math.Clamp(response.Index, 0, actions.Count - 1)];
            if (action is PassPriority)
                return;
            Take(action, payer);
        }
    }

    public ObjectId CreateToken(TokenSpec spec, PlayerId controller) => CreateToken(spec, controller, replacing: null);

    /// <summary>A token; <paramref name="replacing"/> is the token it's made in place of, where the replacements on creating it have already applied.</summary>
    ObjectId CreateToken(TokenSpec spec, PlayerId controller, CardDefinition replacing)
    {
        BeginTokenBatch();
        try
        {
            if (replacing is null)
            {
                if (!_multiplyingTokens)
                    ExtraTokens = [];
                // "Each token that would be created under an opponent's control this turn is created under your control instead."
                controller = TokenControllerInstead(controller);
                var asked = CardDefinition.FromToken(spec);
                switch (TokenSubstitute(controller, asked))
                {
                    // "That many 4/4 white angel creature tokens … are created instead": as tapped and attacking as those would have been.
                    case TokenSpec instead:
                        return CreateToken(instead with { Tapped = spec.Tapped, Attacking = spec.Attacking }, controller, asked);
                    // "That many tokens that are copies of enchanted permanent".
                    case CardDefinition copied:
                    {
                        var copy = CreateCopyToken(copied, controller, asked);
                        foreach (var made in ExtraTokens.Prepend(copy).ToList())
                        {
                            if (spec.Tapped)
                                Tap(made);
                            if (spec.Attacking && State.Object(made) is { Zone: Zone.Battlefield })
                                EnterAttacking(made);
                        }
                        return copy;
                    }
                }
            }
            return CreateTokenAs(spec, controller, replacing);
        }
        finally
        {
            EndTokenBatch();
        }
    }

    ObjectId CreateTokenAs(TokenSpec spec, PlayerId controller, CardDefinition replacing)
    {
        var id = new ObjectId(State.NextObjectId);
        var definition = CardDefinition.FromToken(spec);
        var wouldBe = replacing ?? definition;
        var tokenPreview = new GameObject(id, definition, controller, controller, Zone.Command);
        controller = EnterControllerInstead(tokenPreview, controller);
        // "If a creature would enter and it wasn't cast, exile it instead": the token is created in exile, and is gone.
        if (RedirectWith(new GameObject(id, definition, controller, controller, Zone.Command), Zone.Battlefield, countered: false).Zone is var elsewhere and not Zone.Battlefield)
        {
            Emit(new ObjectCreated(new GameObject(id, definition, controller, controller, elsewhere)));
            return id;
        }
        // A token enters under replacements as any permanent does: its own ("devour 2"), and others' ("creatures your opponents control enter tapped").
        List<Effect> onEntry = [];
        var tapped = EntryReplacements(new GameObject(id, definition, controller, controller, Zone.Command), controller, onEntry, spec.Tapped);
        Emit(new ObjectCreated(new GameObject(id, definition, controller, controller, Zone.Battlefield, Tapped: tapped, EnteredThisTurn: true, Attacking: spec.Attacking)));
        Emit(new ZoneMoved(id, Zone.Command, Zone.Battlefield, controller, tapped));
        // "Create a tapped and attacking 1/1 red Warrior token": it enters the combat already under way.
        if (spec.Attacking)
            EnterAttacking(id);
        Entered(id, controller, onEntry);
        CreateExtraTokens(id, controller, wouldBe, () => CreateToken(spec, controller, wouldBe));
        TokenCreated(id, wouldBe);
        return id;
    }

    public void AddManaSymbol(PlayerId player, string symbol, ObjectId? source = null)
    {
        var inner = symbol.Trim('{', '}');
        if (Colors.OfSymbol(inner) is { } color)
            Emit(new ManaAdded(player, color, 1, source));
        else if (inner.Equals("C", StringComparison.OrdinalIgnoreCase))
            Emit(new ManaAdded(player, null, 1, source));
        else if (int.TryParse(inner, out var amount))
            Emit(new ManaAdded(player, null, amount, source));
        else if (inner.Contains('/') && inner.Split('/').Select(Colors.OfSymbol).FirstOrDefault(x => x is not null) is { } first)
            Emit(new ManaAdded(player, first, 1, source));
    }

    /// <summary>"You draw cards from the bottom of your library rather than the top" (River Song).</summary>
    bool DrawsFromBottom(PlayerId player) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is DrawsFromBottom bottom
            && Resolver.Players(State, bottom.Player ?? new PlayerSelector(PlayerKind.You), x.Source.Controller, x.Source.Id).Contains(player));

    public void Win(PlayerId player)
    {
        if (OutcomeBarred(player, "Win"))
            return;
        foreach (var other in State.PlayersInGame.Where(x => x != player).ToList())
            Emit(new PlayerLost(other, "opponent won"));
    }

    /// <summary>"You can't lose the game and your opponents can't win the game": a standing rule barring that outcome for the player.</summary>
    /// <remarks>"You don't lose the game for having 0 or less life" bars only that loss (<paramref name="forLife"/>).</remarks>
    /// <summary>What a player is held under while a spell's "can't lose the game this turn" or "can't win the game this turn" lasts, before the result barred.</summary>
    public const string OutcomeBar = "Cant";

    internal bool OutcomeBarred(PlayerId player, string result, bool forLife = false) => OutcomeBarred(State, player, result, forLife);

    /// <summary>Whether <paramref name="player"/> can't win or lose the game (<paramref name="result"/>) now, for having 0 or less life with <paramref name="forLife"/>.</summary>
    public static bool OutcomeBarred(GameState state, PlayerId player, string result, bool forLife = false)
    {
        // Said by a spell for the turn.
        if (state.LifeGainBanList.Any(x => x.Action == OutcomeBar + result && x.Players.Contains(player)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            foreach (var step in effect is Sequence sequence ? sequence.Steps : [effect])
                if (step is GameOutcome { Cant: true } barred && barred.Result == result && (forLife || !barred.ForZeroLife)
                    && Resolver.Players(barred.Player, EffectContext.Snapshot(state, source.Controller, source.Id)).Contains(player))
                    return true;
        return false;
    }
}
