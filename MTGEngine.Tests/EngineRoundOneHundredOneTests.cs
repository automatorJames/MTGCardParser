using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and one: what abilities cost to activate ("equip abilities you activate cost {3} less"),
/// boast and exhaust limits, haunt, storied, "the same is true for" a list of keywords, and triggered abilities that work
/// from the graveyard.
/// </summary>
public sealed class EngineRoundOneHundredOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(string land = "Mountain", int lands = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static bool Offers(Game game, PlayerId player, ObjectId source) => game.LegalActions(player).Any(x => x is ActivateAbility activate && activate.Source == source);

    static void Activate(Game game, PlayerId player, ObjectId source)
    {
        game.Take(game.LegalActions(player).First(x => x is ActivateAbility activate && activate.Source == source), player);
        game.ResolveStack();
    }

    [Fact]
    public void FerventChampionIsEquippedForThreeLess()
    {
        // "Equip abilities you activate that target this creature cost {3} less to activate." Bonesplitter: equip {1}.
        var game = Started(lands: 1);
        var champion = Put(game, Cards.Named("Fervent Champion"), 0);
        var axe = Put(game, Cards.Named("Bonesplitter"), 0);
        Activate(game, P0, axe);
        Assert.Equal(champion, game.State.Object(axe).AttachedTo);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Tapped);
    }

    [Fact]
    public void FluctuatorMakesCyclingFree()
    {
        // "Cycling abilities you activate cost {2} less to activate." Desert Cerodon: cycling {r}.
        var game = Started();
        var cerodon = Put(game, Cards.Named("Desert Cerodon"), 0, Zone.Hand);
        Assert.False(Offers(game, P0, cerodon));
        Put(game, Cards.Named("Fluctuator"), 0);
        // The reduction takes only generic mana: {r} is still {r}.
        Assert.False(Offers(game, P0, cerodon));
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.True(Offers(game, P0, cerodon));
    }

    [Fact]
    public void ABoastAbilityNeedsAnAttackAndCostsLessForEachDragon()
    {
        // Dragonkin Berserker: "boast — {4}{r}: create a 5/5 red dragon creature token with flying", "boast abilities you activate cost {1} less to activate for each dragon you control."
        var game = Started(lands: 5);
        var berserker = Put(game, Cards.Named("Dragonkin Berserker"), 0);
        Assert.False(Offers(game, P0, berserker));

        game.Emit(new AttackersDeclared(P0, [berserker]));
        Activate(game, P0, berserker);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Dragon"));
        Assert.Equal(5, game.BattlefieldOf(0).Count(x => x.Tapped && x.Card.IsLand));
        // Only once each turn.
        Assert.False(Offers(game, P0, berserker));

        // With a dragon, the next one costs {3}{r}.
        var cheaper = Started(lands: 4);
        var second = Put(cheaper, Cards.Named("Dragonkin Berserker"), 0);
        cheaper.Emit(new AttackersDeclared(P0, [second]));
        Assert.False(Offers(cheaper, P0, second));
        Put(cheaper, Cards.Vanilla("Whelp", "{2}{R}", 2, 2, "Dragon"), 0);
        Assert.True(Offers(cheaper, P0, second));
    }

    [Fact]
    public void TitheTakerTaxesAnOpponentsAbilitiesDuringItsControllersTurn()
    {
        // "During your turn, … abilities your opponents activate cost {1} more to activate unless they're mana abilities."
        var game = Started();
        Put(game, Cards.Basic("Mountain"), 1);
        Put(game, Cards.Basic("Mountain"), 1);
        // Siege-Gang Commander: "{1}{r}, sacrifice a goblin: this creature deals 2 damage to any target."
        var commander = Put(game, Cards.Named("Siege-Gang Commander"), 1);
        Assert.True(Offers(game, P1, commander));
        Put(game, Cards.Named("Tithe Taker"), 0);
        Assert.False(Offers(game, P1, commander));
        Put(game, Cards.Basic("Mountain"), 1);
        Assert.True(Offers(game, P1, commander));
    }

    [Fact]
    public void EidolonOfObstructionMakesLoyaltyAbilitiesCostMana()
    {
        // "Loyalty abilities of planeswalkers your opponents control cost {1} more to activate."
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        Assert.True(Offers(game, P0, jace));
        Put(game, Cards.Named("Eidolon of Obstruction"), 1);
        Assert.False(Offers(game, P0, jace));
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        Activate(game, P0, jace);
        Assert.True(game.State.Object(mountain).Tapped);
    }

    [Fact]
    public void BlindHunterHauntsACreatureAndItsAbilityReturnsWhenThatCreatureDies()
    {
        // "Haunt. When this creature enters or the creature it haunts dies, target player loses 2 life and you gain 2 life."
        var game = Started();
        var hunter = Put(game, Cards.Named("Blind Hunter"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(22, game.P0().Life);

        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        game.MoveToZone(hunter, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(hunter).Zone);
        Assert.Equal(22, game.P0().Life);

        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(24, game.P0().Life);
    }

    [Fact]
    public void CryOfContritionHauntsAsItResolvesAndIsSaidAgainWhenTheCreatureDies()
    {
        // "Target player discards a card. Haunt. When the creature this card haunts dies, target player discards a card."
        var game = Started(land: "Swamp", lands: 1);
        var cry = Put(game, Cards.Named("Cry of Contrition"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == cry), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(cry).Zone);
        var discarded = game.Log.OfType<Discarded>().Count();
        Assert.Equal(1, discarded);

        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.Log.OfType<Discarded>().Count());
    }

    [Fact]
    public void OriHasAnEnduringStoryOnceItsControllerHasThreeArtifactsAndLegends()
    {
        // "Storied. As long as you have an enduring story, ori gets +1/+0 and has vigilance."
        var game = Started();
        var ori = Put(game, Cards.Named("Ori, Keeper of Songs"), 0);
        Put(game, Cards.Named("Bonesplitter"), 0);
        game.CheckStateAndTriggers();
        Assert.False(game.P0().EnduringStory);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(ori)).Power);

        var second = Put(game, Cards.Named("Bonesplitter"), 0);
        game.CheckStateAndTriggers();
        Assert.True(game.P0().EnduringStory);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(ori)).Power);
        Assert.True(Characteristics.Of(game.State, game.State.Object(ori)).HasKeyword("Vigilance"));

        // For the rest of the game.
        game.MoveToZone(second, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.True(game.P0().EnduringStory);
    }

    [Fact]
    public void TheSameIsTrueForEachKeywordNamed()
    {
        // Urborg Scavengers: "this creature has flying as long as a card exiled with it has flying. the same is true for first strike, double strike, deathtouch, haste, hexproof, indestructible, lifelink, menace, reach, trample, and vigilance."
        var scavengers = Cards.Named("Urborg Scavengers");
        // (Hexproof is handed on as what the exiled card has it from, so it is read from that card: eleven and that one.)
        Assert.Equal(11, scavengers.Abilities.Count(x => x is StaticAbility { Effect: Pump { Keywords.Count: 1 }, While: HasKeywordsCondition }));
        Assert.Single(scavengers.Abilities, x => x is StaticAbility { Effect: SharesKeywords { Keywords: ["Hexproof"] } });
        Assert.DoesNotContain(scavengers.Abilities, x => x is StaticAbility { Effect: SameIsTrueFor });

        // Thunderous Orator: "whenever this creature attacks, it gains flying until end of turn if you control a creature with flying. the same is true for first strike, double strike, deathtouch, indestructible, lifelink, menace, and trample."
        var game = Started();
        var orator = Put(game, Cards.Named("Thunderous Orator"), 0);
        // Mulldrifter flies; Fervent Champion has first strike.
        Put(game, Cards.Named("Mulldrifter"), 0);
        Put(game, Cards.Named("Fervent Champion"), 0);
        game.ResolveStack();
        var attack = Cards.Named("Thunderous Orator").Abilities.OfType<TriggeredAbility>().Single().Effect;
        Interpreter.Execute(attack, new EffectContext(game, P0, orator, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var traits = Characteristics.Of(game.State, game.State.Object(orator));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("FirstStrike"));
        Assert.False(traits.HasKeyword("Trample"));
        Assert.False(traits.HasKeyword("Deathtouch"));
    }

    [Fact]
    public void AbilitiesAboutThisCardInYourGraveyardWorkThere()
    {
        // Squee, Goblin Nabob: "at the beginning of your upkeep, you may return this card from your graveyard to your hand."
        var game = Started();
        var squee = Put(game, Cards.Named("Squee, Goblin Nabob"), 0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(squee).Zone);

        // Bloodghast: "landfall — whenever a land you control enters, you may return this card from your graveyard to the battlefield."
        var landfall = Started();
        var ghast = Put(landfall, Cards.Named("Bloodghast"), 0, Zone.Graveyard);
        var onBattlefield = Put(landfall, Cards.Named("Bloodghast"), 0);
        Put(landfall, Cards.Basic("Swamp"), 0);
        landfall.CheckStateAndTriggers();
        // Only the one in the graveyard has anything to do.
        Assert.Single(landfall.State.Stack);
        landfall.ResolveStack();
        Assert.Equal(Zone.Battlefield, landfall.State.Object(ghast).Zone);
        Assert.Equal(Zone.Battlefield, landfall.State.Object(onBattlefield).Zone);

        // Not an opponent's land.
        var theirs = Started();
        var waiting = Put(theirs, Cards.Named("Bloodghast"), 0, Zone.Graveyard);
        Put(theirs, Cards.Basic("Swamp"), 1);
        theirs.CheckStateAndTriggers();
        theirs.ResolveStack();
        Assert.Equal(Zone.Graveyard, theirs.State.Object(waiting).Zone);

        // Chandra's Phoenix: "… return this card from your graveyard to your hand" is not something it does from the battlefield.
        Assert.All(Cards.Named("Chandra's Phoenix").Abilities.OfType<TriggeredAbility>(), x => Assert.True(Triggers.WorksFromGraveyard(x)));
    }

    [Fact]
    public void AnExhaustAbilityIsActivatedOnceAndSetsOffWheneverYouActivateOne()
    {
        // Afterburner Expert: "exhaust — {2}{g}{g}: put two +1/+1 counters on this creature", "whenever you activate an exhaust ability, return this card from your graveyard to the battlefield."
        var game = Started(land: "Forest", lands: 8);
        var expert = Put(game, Cards.Named("Afterburner Expert"), 0);
        var buried = Put(game, Cards.Named("Afterburner Expert"), 0, Zone.Graveyard);
        // Rangers' Refueler: "whenever you activate an exhaust ability, draw a card."
        Put(game, Cards.Named("Rangers' Refueler"), 0);
        var hand = game.P0().Hand.Count;
        Activate(game, P0, expert);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.State.Object(expert).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, game.State.Object(buried).Zone);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        // Only once, though the mana is there; the one that returned has its own.
        Assert.False(Offers(game, P0, expert));
        Assert.True(Offers(game, P0, buried));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Fervent Champion", "Fluctuator", "Dragonkin Berserker", "Silver-Fur Master", "Kopala, Warden of Waves", "Tithe Taker", "Blind Hunter", "Cry of Contrition", "Ori, Keeper of Songs", "Urborg Scavengers", "Thunderous Orator", "Rangers' Refueler", "Afterburner Expert", "Boom Scholar", "Eidolon of Obstruction", "Fighter Class", "Death-Mask Duplicant" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
