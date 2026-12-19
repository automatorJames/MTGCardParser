
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandEightTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (r1006 re-probe): "tap three untapped elves you control: add {g}{g}{g}" (Heritage Druid), "tap two untapped
    // elves you control: add one mana of any color" (Birchlore Rangers) never counted toward a payment.
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Heritage_Druid_pays_by_tapping_summoning_sick_elves(int elves, bool pays)
    {
        var game = Start();
        var druid = Put(game, Cards.Named("Heritage Druid"), P0, Zone.Battlefield);
        var crew = new List<ObjectId> { druid };
        for (var i = 1; i < elves; i++)
            crew.Add(Put(game, Cards.Named("Elvish Visionary"), P0, Zone.Battlefield));
        // Negative case: two elves aren't enough.
        Assert.Equal(pays, game.PayMana(P0, ManaCost.Parse("{G}{G}{G}")));
        if (pays)
            Assert.All(crew, x => Assert.True(game.State.Object(x).Tapped));
    }

    // Sweep r999: Runeforge Champion's search put the rune into the hand and shuffled, then moved it "hand to hand" and shuffled
    // again (Bribery, Acquire, Tithe and 64 more lowered the same way: the move of "those" after a bare search is its placement).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_search_followed_by_a_move_shuffles_once(bool runeThere)
    {
        var game = Start(new ScriptedAgent().Then((s, d) => d is YesNo ? new DecisionResponse(Yes: true) : null));
        var rune = runeThere ? Put(game, Cards.Vanilla("Runic Bear", "{1}{G}", 2, 2, "Rune"), P0, Zone.Library) : (ObjectId?)null;
        var champion = Put(game, Cards.Named("Runeforge Champion"), P0, Zone.Battlefield);
        var trigger = game.State.Object(champion).Card.Abilities.OfType<TriggeredAbility>().First();
        var before = game.Log.Count;
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, champion, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Single(game.Log.Skip(before).OfType<LibraryShuffled>());
        // Negative case: with no rune, the search still shuffles once and nothing is moved.
        if (rune is { } found)
            Assert.Equal(Zone.Hand, game.State.Object(found).Zone);
    }

    // Sweep b1000: delve exiled cards from the graveyard with no choice of which (Temporal Trespass).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delve_lets_its_player_choose_what_to_exile(bool spare)
    {
        var asked = 0;
        ObjectId keep = default;
        var game = Start(new ScriptedAgent().Then((s, d) =>
        {
            if (d is not ChooseTargets { Prompt: Game.DelvePrompt } delve)
                return null;
            asked++;
            return DecisionResponse.Of(delve.Candidates.Where(x => x.Object != keep).Take(delve.Max).ToList());
        }));
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Island"), P0, Zone.Graveyard);
        if (spare)
            keep = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Graveyard);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var cruise = Put(game, Cards.Named("Treasure Cruise"), P0, Zone.Hand);
        game.Take(new CastSpell(cruise), P0);
        Assert.Equal(Zone.Stack, game.State.Object(cruise).Zone);
        // Negative case: with exactly the cards it needs, there's nothing to choose and nothing is asked.
        Assert.Equal(spare ? 1 : 0, asked);
        if (spare)
            Assert.Equal(Zone.Graveyard, game.State.Object(keep).Zone);
    }

    // Batch 1007: Emrakul, the Aeons Torn was discarded (Nahiri's +2) and its owner's graveyard was never shuffled away.
    [Theory]
    [InlineData(Zone.Hand)]
    // (Negative-side cases: from a library or the battlefield it triggered already.)
    [InlineData(Zone.Library)]
    [InlineData(Zone.Battlefield)]
    public void Emrakul_shuffles_its_owners_graveyard_from_anywhere(Zone from)
    {
        var game = Start();
        var other = Put(game, Cards.Basic("Island"), P0, Zone.Graveyard);
        var emrakul = Put(game, Cards.Named("Emrakul, the Aeons Torn"), P0, from);
        if (from == Zone.Hand)
            game.Discard(P0, emrakul, P1);
        else
            game.MoveToZone(emrakul, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Library, game.State.Object(other).Zone);
    }

    // Batch 1007: Search cast Spatial Contortion ("+3/-3") at its own Eldrazi Scion: power and toughness cancelled out, read as help.
    [Theory]
    [InlineData(3, -3, MTGEngine.Agents.Heuristics.Intent.Harm)]
    [InlineData(-2, 2, MTGEngine.Agents.Heuristics.Intent.Help)]
    public void A_pump_that_lowers_toughness_harms(int power, int toughness, MTGEngine.Agents.Heuristics.Intent intent)
    {
        var slot = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Binding: "#1");
        var effect = new Pump(slot, new Fixed(power), new Fixed(toughness), Duration: new UntilPhase(new PhaseRef("EndOfTurn")));
        var card = new CardDefinition("Contorter", ManaCost.Parse("{1}{B}"), [], ["Instant"], [], null, null, null, [new SpellAbility(effect)], [], [Color.Black]);
        var game = Start();
        var spell = Put(game, card, P0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bear)], 1, 1, spell, slot);
        // Negative case: "-2/+2" still helps.
        Assert.Equal(intent, MTGEngine.Agents.Heuristics.TargetIntent.Of(game.State, asked).Intent);
    }

    // Batch 1007: Marionette Master at -1/1 (two -1/-1 counters) made its target opponent gain 1 life for each Servo that died;
    // a negative amount is 0 (107.1b).
    [Theory]
    [InlineData(3, 17)]
    [InlineData(-1, 20)]
    public void Life_lost_equal_to_a_negative_power_is_none(int power, int life)
    {
        var game = Start();
        var master = Put(game, Cards.Vanilla("Master", "{4}{B}{B}", power, 1, "Human"), P0, Zone.Battlefield);
        var lose = new LoseLife(new PlayerSelector(PlayerKind.EachOpponent), new CharacteristicOf(new Self(), "Power"));
        Interpreter.Execute(lose, new EffectContext(game, P0, master, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: a positive power is lost as before.
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    // Batch 1007: Breach the Multiverse put one creature from its caster's graveyard onto the battlefield, none from the
    // opponent's ("for each player, choose a creature or planeswalker card in that player's graveyard").
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Breach_the_Multiverse_takes_a_creature_from_each_graveyard(bool theirsToo, int taken)
    {
        var game = Start();
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Library.ToList())
                game.MoveToZone(card, Zone.Exile);
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Graveyard);
        var theirs = theirsToo ? Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3, "Ogre"), P1, Zone.Graveyard) : (ObjectId?)null;
        var breach = Put(game, Cards.Named("Breach the Multiverse"), P0, Zone.Battlefield);
        var ctx = new EffectContext(game, P0, breach, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        foreach (var ability in game.State.Object(breach).Card.Abilities.OfType<SpellAbility>())
            ctx = Interpreter.Execute(ability.Effect, ctx);
        // Negative case: with nothing in the opponent's graveyard, only the caster's own.
        Assert.Equal(taken, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name is "Bear" or "Ogre"));
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
    }

    // Batch 1007: Search animated Lair of the Hydra with X paid partly by tapping the Lair itself, a tapped 2/2 that couldn't
    // attack (twice). The bot's X is what it can pay with the Lair left untapped.
    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void A_creature_lands_X_leaves_the_land_untapped(int forests, int x)
    {
        var game = Start();
        var lair = Put(game, Cards.Named("Lair of the Hydra"), P0, Zone.Battlefield);
        for (var i = 0; i < forests; i++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var chosen = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, new ChooseNumber(P0, "Choose X", 1, forests, lair)).Number;
        // Negative case: with one more Forest, X is one more (still without the Lair).
        Assert.Equal(x, chosen);
    }
}
