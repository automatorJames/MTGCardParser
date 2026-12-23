namespace MTGEngine.Tests;

/// <summary>What is done, to whom and by whom, read by the rules and not from overrides.</summary>
public sealed class WhatIsDoneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public bool Willing { get; set; } = true;
        public int Option { get; set; }
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseOne => new DecisionResponse(Index: Option),
            ChooseNumber => new DecisionResponse(Number: 3),
            YesNo => new DecisionResponse(Yes: Willing),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    readonly Eager _mine = new();
    readonly Eager _theirs = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, _theirs, 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Ready(Game game, PlayerId player, params Color[] colors)
    {
        foreach (var color in colors)
            game.Emit(new ManaAdded(player, color, 6));
        game.Emit(new PriorityGiven(player));
    }

    static CardDefinition Creature(string name, string cost, string type = "Bear") => Cards.Vanilla(name, cost, 2, 2, type);

    /// <summary>Casts one of player 0's spells with all the mana it could want.</summary>
    static void Cast(Game game, string name)
    {
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Zone In(Game game, ObjectId id) => game.State.Object(id)?.Zone ?? Zone.Graveyard;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static void Enter(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
    }

    /// <summary>"Choose a player. That player adds two mana of any one color they choose": the chosen player's mana.</summary>
    [Fact]
    public void The_chosen_player_adds_mana()
    {
        var game = Start();
        _mine.Option = 1;
        Enter(game, Put(game, Cards.Named("Stadium Vendors"), 0, Zone.Hand));
        Assert.Equal((0, 2), (game.State.Player(P0).Pool.Total, game.State.Player(P1).Pool.Total));
    }

    /// <summary>"Each player adds {b}{r}{g}".</summary>
    [Fact]
    public void Each_player_adds_mana()
    {
        var game = Start();
        Activate(game, Put(game, Cards.Named("Yurlok of Scorch Thrash"), 0));
        Assert.Equal(3, game.State.Player(P1).Pool.Total);
    }

    /// <summary>"Choose another player. That player gains control of target Treasure you control. You draw a card".</summary>
    [Fact]
    public void Another_player_gains_control()
    {
        var game = Start();
        var treasure = Put(game, Creature("Hoard", "{0}", "Treasure"), 0);
        Activate(game, Put(game, Cards.Named("Discerning Financier"), 0));
        Assert.Equal((P1, 1), (game.State.Object(treasure).Controller, Hand(game, P0)));
    }

    /// <summary>"Its controller manifests the top card of their library": it is that player's.</summary>
    [Fact]
    public void Its_controller_manifests()
    {
        var game = Start();
        var theirs = Put(game, Creature("Theirs", "{G}"), 1);
        _mine.Wanted.Add(TargetRef.Of(theirs));
        Cast(game, "Reality Shift");
        Assert.Equal(Zone.Exile, In(game, theirs));
        Assert.Equal(P1, Assert.Single(game.State.Battlefield, x => x.FaceDown).Controller);
    }

    /// <summary>"You may put a planeswalker card from your hand onto the battlefield. Sacrifice it at the beginning of the next end step": with none put there is nothing to sacrifice.</summary>
    [Fact]
    public void Nothing_put_down_and_nothing_sacrificed()
    {
        var game = Start();
        _mine.Willing = false;
        var accomplice = Put(game, Cards.Named("Planebound Accomplice"), 0);
        Put(game, Cards.Named("Chandra, Pyromaster"), 0, Zone.Hand);
        Activate(game, accomplice);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, accomplice));
    }

    /// <summary>"That player puts the cards in their hand on the bottom of their library in any order, then draws that many cards": in each player's draw step the same player does both.</summary>
    [Fact]
    public void The_one_who_did_the_first_goes_on()
    {
        var game = Start();
        Put(game, Cards.Named("Teferi's Puzzle Box"), 0);
        var kept = Put(game, Creature("Kept", "{G}"), 1, Zone.Hand);
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Draw, P1));
        Settle(game);
        Assert.Equal((mine, theirs, Zone.Library), (Hand(game, P0), Hand(game, P1), In(game, kept)));
    }

    /// <summary>"Search that player's library for that many cards. The player puts those cards into their hand, then shuffles".</summary>
    [Fact]
    public void Their_library_is_searched_for_as_many()
    {
        var game = Start();
        var kept = Put(game, Creature("Kept", "{G}"), 1, Zone.Hand);
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));
        Cast(game, "Head Games");
        Assert.Equal((mine, theirs), (Hand(game, P0), Hand(game, P1)));
    }

    /// <summary>"For each player, choose a creature that player controls. Each player sacrifices all creatures they control not chosen this way".</summary>
    [Fact]
    public void One_of_each_player_is_spared()
    {
        var game = Start();
        foreach (var owner in new[] { 0, 1 })
            foreach (var name in new[] { "One", "Two", "Three" })
                Put(game, Creature(name, "{G}"), owner);
        var wanderer = Put(game, Cards.Named("The Eternal Wanderer"), 0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == wanderer), P0);
        Settle(game);
        Assert.Equal((1, 1), (game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsCreature), game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsCreature)));
    }

    /// <summary>"Exile all the cards from your hand, then draw that many cards".</summary>
    [Fact]
    public void As_many_as_were_exiled()
    {
        var game = Start();
        Put(game, Creature("One", "{G}"), 0, Zone.Hand);
        Put(game, Creature("Two", "{G}"), 0, Zone.Hand);
        Cast(game, "Hex Magic");
        Assert.Equal((2, 2), (Hand(game, P0), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Card.IsCreature)));
    }

    /// <summary>"Return this card and up to one other target creature card from your graveyard to the battlefield".</summary>
    [Fact]
    public void This_card_and_another()
    {
        var game = Start();
        var pair = Put(game, Cards.Named("Slimefoot and Squee"), 0, Zone.Graveyard);
        var other = Put(game, Creature("Other", "{G}"), 0, Zone.Graveyard);
        Put(game, Creature("Fungus", "{G}", "Saproling"), 0);
        Activate(game, pair);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, pair), In(game, other)));
    }

    /// <summary>"Choose two target creatures controlled by the same player. That player sacrifices one of them of their choice".</summary>
    [Fact]
    public void That_player_sacrifices_one_of_them()
    {
        var game = Start();
        var chosen = new[] { "One", "Two" }.Select(x => Put(game, Creature(x, "{G}"), 1)).ToList();
        var other = Put(game, Creature("Three", "{G}"), 1);
        _mine.Wanted.AddRange(chosen.Select(TargetRef.Of));
        Cast(game, "Incriminate");
        Assert.Equal((1, Zone.Battlefield), (chosen.Count(x => In(game, x) == Zone.Battlefield), In(game, other)));
    }

    /// <summary>"Remove x time counters from this artifact and exile it: return each nonland permanent card with mana value x".</summary>
    [Fact]
    public void As_many_counters_as_were_removed()
    {
        var game = Start();
        var glass = Put(game, Cards.Named("Hourglass of the Lost"), 0);
        game.Emit(new CountersChanged(glass, "time", 3));
        var (one, two) = (Put(game, Creature("One", "{G}"), 0, Zone.Graveyard), Put(game, Creature("Three", "{2}{G}"), 0, Zone.Graveyard));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == glass), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Battlefield), (In(game, glass), In(game, one), In(game, two)));
    }

    /// <summary>"Its controller amasses goblins x, where x is that creature's power": their army, and goblins.</summary>
    [Fact]
    public void Its_controller_amasses()
    {
        var game = Start();
        _mine.Wanted.Add(TargetRef.Of(Put(game, Creature("Theirs", "{G}"), 1)));
        Enter(game, Put(game, Cards.Named("Azog, Moria's Ruin"), 0, Zone.Hand));
        var army = Assert.Single(game.State.Battlefield, x => Characteristics.Of(game.State, x).Subtypes.Contains("Army"));
        Assert.Equal((P1, true, 2), (army.Controller, Characteristics.Of(game.State, army).Subtypes.Contains("Goblin"), army.CountersOf("+1/+1")));
    }

    /// <summary>"Spend this mana only to … pay a cost that contains {c}".</summary>
    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{C}{G}", true)]
    [InlineData("{1}{G}", false)]
    public void Mana_for_costs_with_colorless(string cost, bool castable)
    {
        var game = Start();
        Put(game, Cards.Named("Cultivator Drone"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        game.Emit(new SummoningSicknessCleared(P0));
        var spell = Put(game, Creature("Wanted", cost), 0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    /// <summary>"Draw a card for each card returned to your hand this way".</summary>
    [Fact]
    public void A_card_for_each_returned()
    {
        var game = Start();
        foreach (var name in new[] { "One", "Two" })
            _mine.Wanted.Add(TargetRef.Of(Put(game, Creature(name, "{G}"), 0)));
        Cast(game, "Paradoxical Outcome");
        Assert.Equal(4, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"Exile all cards from target player's graveyard other than basic land cards. For each card exiled this way, search that player's library for all cards with the same name".</summary>
    [Fact]
    public void Basic_lands_stay_in_the_graveyard()
    {
        var game = Start();
        _mine.Wanted.Add(TargetRef.Of(P1));
        var (land, dead) = (Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard), Put(game, Creature("Fallen", "{G}"), 1, Zone.Graveyard));
        var (same, other) = (Put(game, Creature("Fallen", "{G}"), 1, Zone.Library), Put(game, Creature("Other", "{G}"), 1, Zone.Library));
        _mine.Wanted.Add(TargetRef.Of(same));
        Cast(game, "Haunting Echoes");
        Assert.Equal((Zone.Graveyard, Zone.Exile, Zone.Exile, Zone.Library), (In(game, land), In(game, dead), In(game, same), In(game, other)));
    }

    static bool Pays(Game game, ObjectId source, ManaPayment.Purpose purpose) =>
        ManaPayment.Allows(game.State.Object(source).Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<ManaRestriction>().Single(), purpose, game.State, P0, source);

    /// <summary>"Spend this mana only to cast a spell that's one or more colors without {x} in its mana cost" (Titans' Nest).</summary>
    [Theory]
    [InlineData("{1}{g}", true)]
    [InlineData("{2}", false)]
    [InlineData("{x}{g}", false)]
    public void Colored_and_without_x(string cost, bool pays)
    {
        var game = Start();
        var nest = Put(game, Cards.Named("Titans' Nest"), 0);
        var spell = Put(game, Creature("Spell", cost), 0, Zone.Hand);
        Assert.Equal(pays, Pays(game, nest, new ManaPayment.Purpose(game.State.Object(spell))));
    }

    /// <summary>"… pay a mana cost to turn a manifested creature face up, or pay a morph cost" (Qarsi Deceiver).</summary>
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void Turned_up_when_manifested_or_for_morph(bool manifested, bool morph, bool pays)
    {
        var game = Start();
        var deceiver = Put(game, Cards.Named("Qarsi Deceiver"), 0);
        var hidden = Creature("Hidden", "{G}");
        if (morph)
            hidden = hidden with { Abilities = [new KeywordLine([new KeywordInstance("Morph", Cost: new PayMana(["{2}"]))])] };
        var down = Put(game, hidden, 0);
        game.Emit(new TurnedFace(down, FaceDown: true));
        if (manifested)
            game.Emit(new ChoiceRecorded(down, "Manifested", "true"));
        Assert.Equal(pays, Pays(game, deceiver, new ManaPayment.Purpose(Activating: game.State.Object(down), Special: ManaPayment.TurnFaceUp)));
        Assert.False(Pays(game, deceiver, new ManaPayment.Purpose(game.State.Object(down) with { FaceDown = false })));
    }
}
