namespace MTGEngine.Tests;

/// <summary>What is asked of the step before or of how things stand, and what is set up for later, read by the rules and not from overrides.</summary>
public sealed class WhenAndIfTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public bool Agrees { get; set; } = true;
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseNumber => new DecisionResponse(Number: 3),
            YesNo => new DecisionResponse(Yes: Agrees),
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
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == source), P0);
        Settle(game);
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static void Attack(Game game, PlayerId player, ObjectId attacker, PlayerId attacked)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(attacked))));
        Settle(game);
    }

    static void Upkeep(Game game, int player, int turn = 2)
    {
        game.Emit(new TurnBegan(turn, new(player)));
        game.Emit(new StepBegan(Step.Upkeep, new(player)));
        Settle(game);
    }

    static int Count(Game game, string name, Zone zone) => game.State.Objects.Values.Count(x => x.Zone == zone && x.Card.Name == name);

    /// <summary>"Sacrifice a creature other than this creature, then each opponent loses life equal to the sacrificed creature's power. If you can't sacrifice a creature, tap this creature and you lose 7 life".</summary>
    [Theory]
    [InlineData(true, 20, 18, false)]
    [InlineData(false, 13, 20, true)]
    public void If_you_cant_sacrifice(bool another, int mine, int theirs, bool tapped)
    {
        var game = Start();
        var demon = Put(game, Cards.Named("Xathrid Demon"), 0);
        if (another)
            Put(game, Creature("Bear", "{G}"), 0);
        Upkeep(game, 0);
        Assert.Equal((mine, theirs, tapped), (Life(game, P0), Life(game, P1), game.State.Object(demon).Tapped));
        Assert.Equal(another ? 1 : 0, Count(game, "Bear", Zone.Graveyard));
    }

    /// <summary>"Remove all flood counters. If no counters were removed this way, put a flood counter on this and draw a card. Otherwise, add {c}{g}{u}".</summary>
    [Fact]
    public void If_no_counters_were_removed()
    {
        var game = Start();
        var bounty = Put(game, Cards.Named("Bounty of the Luxa"), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        Assert.Equal((1, 1), (game.State.Object(bounty).CountersOf("flood"), game.State.Player(P0).Hand.Count));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        Assert.Equal((0, 1), (game.State.Object(bounty).CountersOf("flood"), game.State.Player(P0).Hand.Count));
    }

    /// <summary>"If you have the city's blessing, instead only creatures your opponents control get -2/-2".</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 1)]
    public void Instead_only_theirs(int lands, int mine)
    {
        var game = Start();
        for (var n = 0; n < lands; n++)
            Put(game, Cards.Basic("Forest"), 0);
        Put(game, Creature("Mine", "{G}"), 0);
        Put(game, Creature("Theirs", "{G}"), 1);
        Cast(game, "Golden Demise");
        Assert.Equal((mine, 0), (Count(game, "Mine", Zone.Battlefield), Count(game, "Theirs", Zone.Battlefield)));
    }

    /// <summary>"Exile each other nonland permanent with mana value less than or equal to the number of counters removed this way".</summary>
    [Fact]
    public void As_much_as_the_counters_removed()
    {
        var game = Start();
        var sarulf = Put(game, Cards.Named("Sarulf, Realm Eater"), 0);
        game.Emit(new CountersChanged(sarulf, "+1/+1", 2));
        Put(game, Creature("Small", "{1}{G}"), 1);
        Put(game, Creature("Large", "{2}{G}"), 1);
        Upkeep(game, 0);
        Assert.Equal((1, 1, 0), (Count(game, "Small", Zone.Exile), Count(game, "Large", Zone.Battlefield), game.State.Object(sarulf).CountersOf("+1/+1")));
    }

    /// <summary>"Whenever you attack this turn, create two 1/1 red warrior creature tokens that are tapped and attacking. Sacrifice them at the beginning of the next end step", from an ability of a land.</summary>
    [Fact]
    public void Whenever_you_attack_this_turn()
    {
        var game = Start();
        var camp = Put(game, Cards.Named("Dalkovan Encampment"), 0);
        game.Emit(new Untapped(camp));
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        Activate(game, camp);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Attack(game, P0, bear, P1);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Tapped));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Contains(bear, game.State.Battlefield.Select(x => x.Id));
    }

    /// <summary>"When this creature becomes untapped or you lose control of this creature, exile that creature": the one put onto the battlefield, and only once this untaps.</summary>
    [Fact]
    public void Until_it_untaps()
    {
        var game = Start();
        var queen = Put(game, Cards.Named("Coffin Queen"), 0);
        var bear = Put(game, Creature("Bear", "{G}"), 1, Zone.Graveyard);
        _mine.Wanted.Add(TargetRef.Of(bear));
        Activate(game, queen);
        Assert.Equal(P0, Assert.Single(game.State.Battlefield, x => x.Card.Name == "Bear").Controller);
        game.Emit(new Untapped(queen));
        Settle(game);
        Assert.Equal((0, 1), (Count(game, "Bear", Zone.Battlefield), Count(game, "Bear", Zone.Exile)));
    }

    /// <summary>"Until your next turn, spells with the chosen name can't be cast and lands with the chosen name can't be played": "draw a card" is not part of it.</summary>
    [Fact]
    public void Draws_beside_the_ban()
    {
        var game = Start();
        Cast(game, "Conjurer's Ban");
        Assert.Single(game.State.Player(P0).Hand);
    }

    /// <summary>"Whenever you attack with one or more faeries, draw a card, then discard a card. When you discard a card this way, put a +1/+1 counter on target faerie": once, and at no other discard.</summary>
    [Fact]
    public void When_you_discard_this_way()
    {
        var game = Start();
        var messenger = Put(game, Cards.Named("Talion's Messenger"), 0);
        game.Discard(P0, Put(game, Creature("Bear", "{G}"), 0, Zone.Hand));
        Settle(game);
        Assert.Equal(0, game.State.Object(messenger).CountersOf("+1/+1"));
        Attack(game, P0, messenger, P1);
        Assert.Equal(1, game.State.Object(messenger).CountersOf("+1/+1"));
    }

    /// <summary>"Untap all creatures you control that attacked this turn. If it's your main phase, there is an additional combat phase after this phase".</summary>
    [Fact]
    public void Untaps_what_attacked()
    {
        var game = Start();
        var attacker = Put(game, Creature("Attacker", "{G}"), 0);
        var idler = Put(game, Creature("Idler", "{G}"), 0);
        Attack(game, P0, attacker, P1);
        game.Emit(new Tapped(attacker));
        game.Emit(new Tapped(idler));
        game.Emit(new StepBegan(Step.Main2, P0));
        Cast(game, "Overpowering Attack");
        Assert.Equal((false, true), (game.State.Object(attacker).Tapped, game.State.Object(idler).Tapped));
    }

    /// <summary>"Exile up to one target creature card from a graveyard. If you exiled a card this way, create a token that's a copy of that card, except it's a 5/5 black demon": whoever's card it was.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void If_you_exiled_a_card_this_way(int owner)
    {
        var game = Start();
        Put(game, Cards.Named("Ardyn, the Usurper"), 0);
        _mine.Wanted.Add(TargetRef.Of(Put(game, Creature("Bear", "{G}"), owner, Zone.Graveyard)));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var demon = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(("Bear", 5), (demon.Card.Name, Characteristics.Of(game.State, demon).Power));
    }

    /// <summary>"You may put a land card from among them into your hand. If you put a town card into your hand this way, you gain 2 life".</summary>
    [Theory]
    [InlineData("Town", 22)]
    [InlineData("Cave", 20)]
    public void If_you_put_a_town_card_into_your_hand(string subtype, int life)
    {
        var game = Start();
        var forest = Cards.Basic("Forest");
        Put(game, forest with { Name = "Place", Subtypes = [subtype] }, 0, Zone.Library);
        for (var n = 0; n < 3; n++)
            Put(game, Creature("Bear", "{G}"), 0, Zone.Library);
        Cast(game, "Town Greeter");
        Assert.Equal((1, life), (Count(game, "Place", Zone.Hand), Life(game, P0)));
    }

    /// <summary>"{2}: This creature fights … When this creature dies this turn, return it to the battlefield transformed": not when it dies without that.</summary>
    [Fact]
    public void Dying_with_nothing_set_up()
    {
        var game = Start();
        var guardian = Put(game, Cards.Named("Golden Guardian // Gold-Forge Garrison"), 0);
        game.MoveToZone(guardian, Zone.Graveyard);
        Settle(game);
        Assert.Single(game.State.Player(P0).Graveyard);
    }

    /// <summary>"Any number of target players each mill two cards. If you're the monarch, each of those players mills ten cards instead".</summary>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 10)]
    public void Each_of_those_players(bool monarch, int milled)
    {
        var game = Start();
        Put(game, Cards.Named("Court of Cunning"), 0);
        // (It makes you the monarch as it enters.)
        Settle(game);
        if (!monarch)
            game.Emit(new BecameMonarch(P1));
        Upkeep(game, 0);
        Assert.Equal((milled, milled), (game.State.Player(P0).Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }

    /// <summary>"Activate only if you have exactly zero or seven cards in hand".</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(7, true)]
    public void Zero_or_seven_cards_in_hand(int cards, bool allowed)
    {
        var game = Start();
        var library = Put(game, Cards.Named("The Biblioplex"), 0);
        for (var n = 0; n < cards; n++)
            Put(game, Creature("Bear", "{G}"), 0, Zone.Hand);
        Ready(game, P0, Color.Blue);
        Assert.Equal(allowed ? 1 : 0, game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == library));
    }

    /// <summary>"Exile target card from a graveyard. If it was a land card, add {r} or {g}. Otherwise, you gain 2 life and … 2 damage to each opponent".</summary>
    [Theory]
    [InlineData(true, 20, 20)]
    [InlineData(false, 22, 18)]
    public void If_it_was_a_land_card(bool land, int mine, int theirs)
    {
        var game = Start();
        Put(game, Cards.Named("Klothys, God of Destiny"), 0);
        var card = Put(game, land ? Cards.Basic("Forest") : Creature("Bear", "{G}"), 1, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        // (The first main phase alone.)
        Put(game, Creature("Another", "{G}"), 1, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);
        Assert.Equal((Zone.Exile, mine, theirs), (game.State.Object(card).Zone, Life(game, P0), Life(game, P1)));
    }

    /// <summary>"Exile all opponents' graveyards. Choose a nonland card exiled this way. You may cast that card for as long as it remains exiled": the one chosen alone.</summary>
    [Fact]
    public void Choose_a_card_exiled_this_way()
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Put(game, Creature("Bear", "{G}"), 1, Zone.Graveyard);
        Put(game, Creature("Boar", "{G}"), 1, Zone.Graveyard);
        Put(game, Cards.Named("Author of Shadows"), 0);
        Settle(game);
        Ready(game, P0, Color.Black);
        Assert.Single(game.LegalActions(P0).OfType<CastSpell>());
    }

    /// <summary>"Return up to one other target creature you control to its owner's hand. If it was a soldier, put a +1/+1 counter on this creature": the one returned.</summary>
    [Theory]
    [InlineData("Soldier", 1)]
    [InlineData("Bear", 0)]
    public void If_it_was_a_soldier(string type, int counters)
    {
        var game = Start();
        var other = Put(game, Creature("Other", "{G}", type), 0);
        _mine.Wanted.Add(TargetRef.Of(other));
        var sentinel = Put(game, Cards.Named("Zephyr Sentinel"), 0);
        Settle(game);
        Assert.Equal((Zone.Hand, counters), (game.State.Object(other).Zone, game.State.Object(sentinel).CountersOf("+1/+1")));
    }

    /// <summary>"It gains "you can't lose the game and your opponents can't win the game"": both halves are the angel's, and end with it.</summary>
    [Fact]
    public void What_a_quoted_ability_joins()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var angel = Put(game, Creature("Seraph", "{G}", "Angel"), 0);
        var book = Put(game, Cards.Named("The Book of Exalted Deeds"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == book), P0);
        Settle(game);
        Assert.DoesNotContain(game.Log, x => x is EffectSkipped);
        game.Emit(new LifeChanged(P0, -25, "test"));
        Settle(game);
        Assert.DoesNotContain(game.Log, x => x is PlayerLost);
        game.MoveToZone(angel, Zone.Graveyard);
        Settle(game);
        Assert.Contains(game.Log, x => x is PlayerLost { Player: var lost } && lost == P0);
    }

    /// <summary>"You may pay {r}. If you do, create a token that's a copy of that creature. That token gains haste. Exile it at the beginning of the next end step": none of it unpaid.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_was_paid_for_gains_haste(bool pays)
    {
        var game = Start();
        _mine.Agrees = pays;
        Put(game, Cards.Named("Flameshadow Conjuring"), 0);
        Ready(game, P0, Color.Red);
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        Settle(game);
        var token = game.State.Objects.Values.SingleOrDefault(x => x.Zone == Zone.Battlefield && x.Card.Name == "Bear" && x.Id != bear);
        Assert.Equal(pays, token is not null);
        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Haste"));
        if (token is not null)
            Assert.True(Characteristics.Of(game.State, token).HasKeyword("Haste"));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(bear, Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Battlefield && x.Card.Name == "Bear").Id);
    }

    /// <summary>"You may discard a card. When you do, put a +1/+1 counter on target attacking creature. It gains trample until end of turn": the one chosen, and only then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_was_chosen_when_you_did_gains_trample(bool discards)
    {
        var game = Start();
        _mine.Agrees = discards;
        Put(game, Cards.Named("Inti, Seneschal of the Sun"), 0);
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        Put(game, Creature("Ox", "{G}"), 0, Zone.Hand);
        _mine.Wanted.Add(TargetRef.Of(bear));
        Attack(game, P0, bear, P1);
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((discards ? 3 : 2, discards), (traits.Power, traits.HasKeyword("Trample")));
    }
}
