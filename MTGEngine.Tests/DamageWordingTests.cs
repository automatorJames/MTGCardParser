namespace MTGEngine.Tests;

/// <summary>Damage that is prevented, doubled or dealt otherwise, read by the rules and not from overrides.</summary>
public sealed class DamageWordingTests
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

    /// <summary>What a creature of each color deals to its opponent once the spell has resolved.</summary>
    [Theory]
    [InlineData("Luminesce", "{B}", false, 0)]
    [InlineData("Luminesce", "{R}", true, 0)]
    [InlineData("Luminesce", "{G}", false, 2)]
    [InlineData("Isengard Unleashed", "{G}", false, 2)]
    [InlineData("Blind Fury", "{G}", true, 2)]
    [InlineData("Equal Treatment", "{G}", true, 2)]
    public void A_spell_changes_what_is_dealt_to_a_player(string spell, string cost, bool combat, int dealt)
    {
        var game = Start();
        var raider = Put(game, Creature("Raider", cost), 1);
        Cast(game, spell);
        game.DealDamage(raider, TargetRef.Of(P0), 2, combat: combat);
        Assert.Equal(20 - dealt, Life(game, P0));
    }

    /// <summary>"If a source you control would deal damage this turn to an opponent …, it deals triple that damage instead", and not in the next turn.</summary>
    [Fact]
    public void Tripled_for_the_turn()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        Cast(game, "Isengard Unleashed");
        game.DealDamage(mine, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(14, Life(game, P1));
        game.Emit(new TurnBegan(2, P1));
        game.DealDamage(mine, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(12, Life(game, P1));
    }

    /// <summary>"If a creature would deal combat damage to a creature this turn, it deals double that damage to that creature instead".</summary>
    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Creatures_deal_double_to_creatures(bool combat, Zone ends)
    {
        var game = Start();
        var raider = Put(game, Creature("Raider", "{G}"), 1);
        var wall = Put(game, Cards.Vanilla("Wall", "{G}", 0, 4, "Wall"), 0);
        Cast(game, "Blind Fury");
        game.DealDamage(raider, TargetRef.Of(wall), 2, combat: combat);
        Settle(game);
        Assert.Equal(ends, game.State.Object(wall).Zone);
    }

    /// <summary>"If a source you control would deal damage …": every source that fits, one that came after among them, and not only one picked.</summary>
    [Fact]
    public void Every_source_that_fits()
    {
        var game = Start();
        ObjectId[] mine = [Put(game, Creature("One", "{G}"), 0), Put(game, Creature("Two", "{G}"), 0)];
        Cast(game, "Isengard Unleashed");
        foreach (var dealer in mine.Append(Put(game, Creature("Late", "{G}"), 0)))
            game.DealDamage(dealer, TargetRef.Of(P1), 1, combat: true);
        Assert.Equal(11, Life(game, P1));
    }

    /// <summary>"To a creature", "to any creature", "to a permanent or player": whichever it would be dealt to, and not one picked as the spell resolved.</summary>
    [Fact]
    public void Every_recipient_that_fits()
    {
        var game = Start();
        var raider = Put(game, Creature("Raider", "{G}"), 1);
        ObjectId[] walls = [Put(game, Cards.Vanilla("Wall", "{G}", 0, 9, "Wall"), 0), Put(game, Cards.Vanilla("Fence", "{G}", 0, 9, "Wall"), 0)];
        Cast(game, "Equal Treatment");
        foreach (var wall in walls)
            game.DealDamage(raider, TargetRef.Of(wall), 1, combat: true);
        game.DealDamage(raider, TargetRef.Of(P0), 1, combat: true);
        game.DealDamage(raider, TargetRef.Of(P1), 1, combat: false);
        Assert.Equal((2, 2, 18, 18), (game.State.Object(walls[0]).Damage, game.State.Object(walls[1]).Damage, Life(game, P0), Life(game, P1)));
    }

    /// <summary>"Until end of turn, if damage would be dealt to any creature, you may have that damage dealt to you instead".</summary>
    [Fact]
    public void Damage_to_any_creature_taken_instead()
    {
        var game = Start();
        ObjectId[] walls = [Put(game, Creature("One", "{G}"), 0), Put(game, Creature("Two", "{G}"), 1)];
        Cast(game, "Blood of the Martyr");
        foreach (var wall in walls)
            game.DealDamage(Put(game, Creature("Raider", "{G}"), 1), TargetRef.Of(wall), 1, combat: false);
        Assert.Equal((0, 0, 18), (game.State.Object(walls[0]).Damage, game.State.Object(walls[1]).Damage, Life(game, P0)));
    }

    /// <summary>"… to an opponent or a permanent an opponent controls": one that came after among them, and none of your own.</summary>
    [Fact]
    public void A_permanent_that_came_later()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        Cast(game, "Isengard Unleashed");
        var theirs = Put(game, Cards.Vanilla("Wall", "{G}", 0, 9, "Wall"), 1);
        var own = Put(game, Cards.Vanilla("Fence", "{G}", 0, 9, "Wall"), 0);
        game.DealDamage(mine, TargetRef.Of(theirs), 1, combat: true);
        game.DealDamage(mine, TargetRef.Of(own), 1, combat: true);
        Assert.Equal((3, 1), (game.State.Object(theirs).Damage, game.State.Object(own).Damage));
    }

    /// <summary>"If any source would deal 1 or more damage to a permanent or player this turn, it deals 2 damage … instead".</summary>
    [Fact]
    public void Every_damage_is_two()
    {
        var game = Start();
        var raider = Put(game, Creature("Raider", "{G}"), 1);
        Cast(game, "Equal Treatment");
        game.DealDamage(raider, TargetRef.Of(P0), 5, combat: false);
        Assert.Equal(18, Life(game, P0));
    }

    /// <summary>"{x}, {t}: If a source you control would deal noncombat damage to a permanent or player this turn, it deals that much damage plus x instead".</summary>
    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 15)]
    public void Only_noncombat_damage_is_more(bool combat, int life)
    {
        var game = Start();
        var taii = Put(game, Cards.Named("Taii Wakeen, Perfect Shot"), 0);
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0, Color.Red, Color.Red, Color.Red);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == taii), P0);
        Settle(game);
        game.DealDamage(mine, TargetRef.Of(P1), 2, combat: combat);
        Assert.Equal(life, Life(game, P1));
    }

    /// <summary>"Double all damage that … would deal": what is said, and nothing else.</summary>
    [Theory]
    [InlineData("Raphael, the Muscle", true, 4)]
    [InlineData("Raphael, the Muscle", false, 2)]
    [InlineData("Absorbing Man and Titania", false, 4)]
    public void Doubled_for_as_long_as_it_is_there(string source, bool counter, int dealt)
    {
        var game = Start();
        Put(game, Cards.Named(source), 0);
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        if (counter)
            game.Emit(new CountersChanged(mine, "+1/+1", 1));
        game.DealDamage(mine, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(20 - dealt, Life(game, P1));
        var theirs = Put(game, Creature("Theirs", "{G}"), 1);
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(18, Life(game, P0));
    }

    /// <summary>"If noncombat damage would be dealt to you, prevent that damage. You gain life equal to the damage prevented this way".</summary>
    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 22)]
    public void Noncombat_damage_only(bool combat, int life)
    {
        var game = Start();
        Put(game, Cards.Named("Purity"), 0);
        var raider = Put(game, Creature("Raider", "{G}"), 1);
        game.DealDamage(raider, TargetRef.Of(P0), 2, combat: combat);
        Settle(game);
        Assert.Equal(life, Life(game, P0));
    }

    /// <summary>"Prevent that damage. Put a +1/+1 counter on this creature for each 1 damage prevented this way".</summary>
    [Fact]
    public void A_counter_for_each_damage_prevented()
    {
        var game = Start();
        var capridor = Put(game, Cards.Named("Stormwild Capridor"), 0);
        var raider = Put(game, Creature("Raider", "{G}"), 1);
        game.DealDamage(raider, TargetRef.Of(capridor), 3, combat: false);
        Settle(game);
        Assert.Equal((3, 0), (game.State.Object(capridor).Counters.GetValueOrDefault("+1/+1"), game.State.Object(capridor).Damage));
    }

    /// <summary>"The next time damage would be dealt to target creature this turn, destroy that creature instead": once.</summary>
    [Fact]
    public void The_next_time_it_is_destroyed()
    {
        var game = Start();
        var cultist = Put(game, Cards.Named("Kill-Suit Cultist"), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{G}", 0, 9, "Wall"), 1);
        _mine.Wanted.Add(TargetRef.Of(wall));
        Activate(game, cultist);
        Assert.Equal(Zone.Battlefield, game.State.Object(wall).Zone);
        game.DealDamage(Put(game, Creature("Mine", "{G}"), 0), TargetRef.Of(wall), 1, combat: false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(wall).Zone);
    }

    /// <summary>"Prevent all combat damage blue creatures and black creatures would deal this turn".</summary>
    [Theory]
    [InlineData("{U}", 20)]
    [InlineData("{B}", 20)]
    [InlineData("{R}", 18)]
    public void Creatures_of_two_colors_deal_none(string cost, int life)
    {
        var game = Start();
        var kavu = Put(game, Cards.Named("Radiant Kavu"), 0);
        var raider = Put(game, Creature("Raider", cost), 1);
        Activate(game, kavu);
        game.DealDamage(raider, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(life, Life(game, P0));
    }

    /// <summary>"As long as you control another creature, prevent all damage that would be dealt to this creature by spells that target it": not by creatures.</summary>
    [Fact]
    public void Only_by_spells()
    {
        var game = Start();
        var horse = Put(game, Cards.Named("Bronze Horse"), 0);
        Put(game, Creature("Friend", "{G}"), 0);
        game.DealDamage(Put(game, Creature("Raider", "{R}"), 1), TargetRef.Of(horse), 2, combat: true);
        Assert.Equal(2, game.State.Object(horse).Damage);
    }

    /// <summary>"If a source you control with an odd mana value would deal damage …, it deals double that damage".</summary>
    [Theory]
    [InlineData("{2}{G}", 4)]
    [InlineData("{1}{G}", 2)]
    public void With_an_odd_mana_value(string cost, int dealt)
    {
        var game = Start();
        Put(game, Cards.Named("Obosh, the Preypiercer"), 0);
        game.DealDamage(Put(game, Creature("Mine", cost), 0), TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(20 - dealt, Life(game, P1));
    }
}
