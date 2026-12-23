namespace MTGEngine.Tests;

/// <summary>Conditions on what has happened and how things stand, read by the rules and not from overrides.</summary>
public sealed class ConditionWordingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseNumber => new DecisionResponse(Number: 3),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    readonly Eager _mine = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, new Eager(), 0);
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

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static bool CastableWith(Game game, ObjectId spell, Color color, int amount)
    {
        game.Emit(new ManaAdded(P0, color, amount));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);
    }

    /// <summary>"If there are ten or more creature cards total in all graveyards, this spell costs {6} less to cast": both players' together.</summary>
    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void Cards_in_all_graveyards(int buried, bool castable)
    {
        var game = Start();
        for (var n = 0; n < buried; n++)
            Put(game, Creature("Buried", "{G}"), n % 2, Zone.Graveyard);
        Assert.Equal(castable, CastableWith(game, Put(game, Cards.Named("Avatar of Woe"), 0, Zone.Hand), Color.Black, 2));
    }

    /// <summary>"If an opponent controls at least four more creatures than you, this spell costs {6} less to cast".</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void At_least_four_more_than_you(int theirs, bool castable)
    {
        var game = Start();
        Put(game, Creature("Mine", "{G}"), 0);
        for (var n = 0; n < theirs; n++)
            Put(game, Creature("Theirs", "{G}"), 1);
        Assert.Equal(castable, CastableWith(game, Put(game, Cards.Named("Avatar of Might"), 0, Zone.Hand), Color.Green, 2));
    }

    /// <summary>"If it was the second spell you cast this turn".</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void The_second_spell_cast(int before, int counters)
    {
        var game = Start();
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        _mine.Wanted.Add(TargetRef.Of(bear));
        for (var n = 0; n < before; n++)
            Cast(game, "Llanowar Elves");
        Cast(game, "Codespell Cleric");
        Assert.Equal(counters, game.State.Object(bear).Counters?.GetValueOrDefault("+1/+1") ?? 0);
    }

    /// <summary>"If you gained and lost life this turn": both, and not either.</summary>
    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Gained_and_lost_life(bool gained, bool lost, int bats)
    {
        var game = Start();
        Put(game, Cards.Named("Lunar Convocation"), 0);
        if (gained)
            game.Emit(new LifeChanged(P0, 2, "test"));
        if (lost)
            game.Emit(new LifeChanged(P0, -1, "test"));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(bats, game.State.Battlefield.Count(x => x.IsToken));
    }

    /// <summary>"If one or more of them entered from exile or was cast from exile".</summary>
    [Theory]
    [InlineData(Zone.Exile, 1)]
    [InlineData(Zone.Graveyard, 0)]
    [InlineData(Zone.Hand, 0)]
    public void Entered_from_exile(Zone from, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Extraordinary Journey"), 0);
        Settle(game);
        var bear = Put(game, Creature("Bear", "{G}"), 0, from);
        Settle(game);
        var before = game.State.Player(P0).Library.Count;
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(before - drawn, game.State.Player(P0).Library.Count);
    }

    /// <summary>"If a permanent you controlled or a token was destroyed this way, draw a card".</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void One_you_controlled_or_a_token(int owner, int drawn)
    {
        var game = Start();
        var enchantment = Put(game, Cards.Named("Glorious Anthem"), owner);
        _mine.Wanted.Add(TargetRef.Of(enchantment));
        var before = game.State.Player(P0).Library.Count;
        Cast(game, "Break the Spell");
        Assert.Equal(Zone.Graveyard, game.State.Object(enchantment).Zone);
        Assert.Equal(before - drawn, game.State.Player(P0).Library.Count);
    }

    /// <summary>"If target opponent controls more lands than you".</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void Target_opponent_controls_more(int theirs, int found)
    {
        var game = Start();
        for (var n = 0; n < theirs; n++)
            Put(game, Cards.Basic("Island"), 1);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Plains"), 0, Zone.Library);
        Cast(game, "Tithe");
        Assert.Equal(found, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"If you do or if you control another dinosaur, you gain 3 life": without a card to reveal, by the one you control.</summary>
    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 20)]
    public void If_you_do_or_if(bool another, int life)
    {
        var game = Start();
        if (another)
            Put(game, Creature("Rex", "{G}", "Dinosaur"), 0);
        Put(game, Cards.Named("Armored Kincaller"), 0);
        Settle(game);
        Assert.Equal(life, Life(game, P0));
    }

    /// <summary>"If you control each creature on the battlefield with the greatest power": one of the opponent's tied for it is enough to fail.</summary>
    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(3, 3, false)]
    public void Each_creature_with_the_greatest_power(int mine, int theirs, bool taken)
    {
        var game = Start();
        Put(game, Cards.Named("Might Makes Right"), 0);
        Put(game, Cards.Vanilla("Mine", "{G}", mine, 3, "Bear"), 0);
        var bear = Put(game, Cards.Vanilla("Theirs", "{G}", theirs, 3, "Bear"), 1);
        _mine.Wanted.Add(TargetRef.Of(bear));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(taken ? P0 : P1, game.State.Object(bear).Controller);
    }

    /// <summary>"If there is an instant card and a sorcery card in your graveyard": one of each.</summary>
    [Theory]
    [InlineData("Lightning Bolt", 1)]
    [InlineData("Divination", 2)]
    public void An_instant_card_and_a_sorcery_card(string second, int kept)
    {
        var game = Start();
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Cards.Named(second), 0, Zone.Graveyard);
        Cast(game, "Flow State");
        Assert.Equal(kept, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"If you return four or more nontoken permanents you control this way".</summary>
    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Four_or_more_returned(int mine, int put)
    {
        var game = Start();
        for (var n = 0; n < mine; n++)
            Put(game, Creature("Mine", "{G}"), 0);
        Put(game, Creature("Theirs", "{G}"), 1);
        Cast(game, "Flood of Tears");
        Assert.Equal(put, game.State.Battlefield.Count());
    }

    /// <summary>"As long as there are four or more card types among cards exiled with this creature, it gets +4/+4 and has trample".</summary>
    [Fact]
    public void Card_types_among_cards_exiled_with_it()
    {
        var game = Start();
        var curator = Put(game, Cards.Named("Keen-Eyed Curator"), 0);
        var power = Characteristics.Of(game.State, game.State.Object(curator)).Power;
        foreach (var name in new[] { "Shock", "Divination", "Glorious Anthem", "Llanowar Elves" })
        {
            Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(curator)).Power);
            _mine.Wanted.Clear();
            _mine.Wanted.Add(TargetRef.Of(Put(game, Cards.Named(name), 1, Zone.Graveyard)));
            Activate(game, curator);
        }
        var traits = Characteristics.Of(game.State, game.State.Object(curator));
        Assert.Equal((power + 4, true), (traits.Power, traits.HasKeyword("Trample")));
    }

    /// <summary>"If you control ten or more snow permanents, sacrifice {this}. If you do, create …": what was done without a choice.</summary>
    [Theory]
    [InlineData(9, 1)]
    [InlineData(8, 0)]
    public void Done_under_the_condition(int snow, int avatars)
    {
        var game = Start();
        Put(game, Cards.Named("Marit Lage's Slumber"), 0);
        for (var n = 0; n < snow; n++)
            Put(game, Cards.Named("Snow-Covered Forest"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(avatars, game.State.Battlefield.Count(x => x.IsToken));
    }

    /// <summary>"As long as you've put one or more +1/+1 counters on beast this turn, he has flying".</summary>
    [Fact]
    public void Counters_put_on_it_this_turn()
    {
        var game = Start();
        var beast = Put(game, Cards.Named("Beast, Erudite Aerialist"), 0);
        bool Flies() => Characteristics.Of(game.State, game.State.Object(beast)).HasKeyword("Flying");
        Assert.False(Flies());
        game.Emit(new CountersChanged(beast, "+1/+1", 1));
        Assert.True(Flies());
        game.Emit(new TurnBegan(2, P1));
        Assert.False(Flies());
    }
}
