using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-three: correctness fixes in cards already counted executable. "If that spell would
/// be put into your graveyard, exile it instead" follows the card through the cast its play allows (a new object on the
/// stack, rule 400.7); "until your next turn" lasts until that turn begins, whatever turns come between; a played card's
/// filter that compares it with other cards ("with the same name as one of the exiled cards") is judged in a context; and
/// the bot names a split card by a face.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    /// <summary>A card in a player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        var caster = new PlayerId(player);
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == spell), caster);
        return spell;
    }

    static ObjectId Cast(Game game, CardDefinition card, int player = 0)
    {
        var spell = OnTheStack(game, card, player);
        Settle(game);
        return spell;
    }

    /// <summary>Casts a card from wherever it is (a graveyard, exile) under the permission it has, and resolves it.</summary>
    static void CastFromWhereItIs(Game game, ObjectId card, PlayerId caster = default)
    {
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == card), caster);
        Settle(game);
    }

    /// <summary>Whether a permanent's ability at <paramref name="index"/> lets a card be played (one with the rider folded in).</summary>
    static bool Plays(Game game, ObjectId source, int index) =>
        Characteristics.AbilitiesOf(game.State, game.State.Object(source)).ElementAtOrDefault(index) is { } ability && MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(x => x is RiddenPlay);

    static bool Castable(Game game, ObjectId card, PlayerId caster = default) => game.LegalActions(caster).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    /// <summary>A planeswalker's loyalty ability with the given change, activated.</summary>
    static void Loyalty(Game game, ObjectId walker, int change)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == walker
            && Characteristics.AbilitiesOf(game.State, game.State.Object(walker)).ElementAtOrDefault(x.Index) is LoyaltyAbility { Change: Fixed { Value: var by } } && by == change), P0);
        Settle(game);
    }

    // ---- "If that spell would be put into your graveyard, exile it instead": the spell cast under the play ----------

    [Theory]
    [InlineData("Torrential Gearhulk")]
    [InlineData("Goblin Dark-Dwellers")]
    public void AFreeCastFromTheGraveyardIsExiledAsItResolves(string creature)
    {
        // "When this creature enters, you may cast target instant card from your graveyard without paying its mana cost.
        // If that spell would be put into your graveyard, exile it instead." The spell had gone back to the graveyard, to
        // be cast again; the replacement was a rule of the creature about no object.
        var game = Started();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Cards.Named(creature), 0);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.DoesNotContain(game.Log, x => x is ZoneMoved { To: Zone.Graveyard, From: Zone.Stack } moved && moved.Object == shock);

        // Another Shock cast from the hand goes to the graveyard as usual.
        Lands(game, "Mountain", 1);
        var another = Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Graveyard, Where(game, another));
    }

    [Fact]
    public void ChandrasPermissionCarriesTheExileToTheSpellCastLater()
    {
        // "−2: You may cast target instant or sorcery card with mana value 3 or less from your graveyard. If that spell
        // would be put into your graveyard, exile it instead." Not free: a permission used later this turn, and the spell
        // cast under it is exiled as it resolves.
        var game = Started();
        var chandra = Put(game, Cards.Named("Chandra, Acolyte of Flame"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        Loyalty(game, chandra, -2);
        Assert.Equal(Zone.Graveyard, Where(game, shock));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void VoharsSpellIsExiledWhenCountered()
    {
        // "{2}, sacrifice Vohar: You may cast target instant or sorcery card from your graveyard this turn. If that spell
        // would be put into your graveyard, exile it instead." Countered, the spell is put into the graveyard from the
        // stack all the same, so it's exiled.
        var game = Started();
        var vohar = Put(game, Cards.Named("Vohar, Vodalian Desecrator"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Island", 2);
        Lands(game, "Mountain", 2);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vohar && Plays(game, vohar, x.Index)), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Assert.Equal(Zone.Stack, Where(game, shock));
        game.CounterSpell(shock);
        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void SinsOfThePastExilesTheSpellItLetsBeCast()
    {
        // "Until end of turn, you may cast target instant or sorcery card from your graveyard without paying its mana cost.
        // If that spell would be put into your graveyard, exile it instead. Exile Sins of the Past."
        var game = Started();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Swamp", 6);
        var sins = Cast(game, Cards.Named("Sins of the Past"));
        Assert.Equal(Zone.Exile, Where(game, sins));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void MissionBriefingExilesTheSpellItLetsBeCast()
    {
        // "Surveil 2, then choose an instant or sorcery card in your graveyard. You may cast it this turn. If that spell
        // would be put into your graveyard, exile it instead."
        var game = Started();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Island", 2);
        Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Mission Briefing"));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void RadiantScrollwieldersSpellCastThisWayIsExiled()
    {
        // "At the beginning of your upkeep, exile an instant or sorcery card at random from your graveyard. You may cast it
        // this turn. If a spell cast this way would be put into your graveyard, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Radiant Scrollwielder"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, shock));
        game.Emit(new StepBegan(Step.Main1, P0));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.DoesNotContain(game.Log, x => x is ZoneMoved { To: Zone.Graveyard } moved && moved.Object == shock && moved.From == Zone.Stack);
    }

    [Fact]
    public void ToshiroUmezawasSpellIsExiled()
    {
        // "Whenever a creature an opponent controls dies, you may cast target instant card from your graveyard. If that
        // spell would be put into a graveyard, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Toshiro Umezawa"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 1);
        Lands(game, "Mountain", 1);
        game.Destroy(bear);
        Settle(game);
        CastFromWhereItIs(game, shock);
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void DireFleetDaredevilExilesTheOpponentsSpellRatherThanReturningIt()
    {
        // "When this creature enters, exile target instant or sorcery card from an opponent's graveyard. You may cast it this
        // turn, and mana of any type can be spent to cast that spell. If that spell would be put into a graveyard, exile it
        // instead." It had gone to its owner's graveyard.
        var game = Started();
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        Lands(game, "Forest", 1);
        Put(game, Cards.Named("Dire Fleet Daredevil"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, shock));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void NitaLetsTheExiledCardBeCastNotTheCreatureSacrificed()
    {
        // "{2}, Sacrifice another creature: Exile target instant or sorcery card from an opponent's graveyard. You may cast
        // it this turn, and mana of any type can be spent to cast that spell. If that spell would be put into a graveyard,
        // exile it instead. Activate only as a sorcery." "It" had been bound to the creature sacrificed.
        var game = Started();
        var nita = Put(game, Cards.Named("Nita, Forum Conciliator"), 0);
        var bear = Put(game, Bear(), 0);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        Lands(game, "Forest", 5);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == nita), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.False(Castable(game, bear));
        Assert.Equal(Zone.Exile, Where(game, shock));
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, shock));
    }

    [Fact]
    public void QuintoriusPutsTheSpellOnTheBottomOfItsOwnersLibrary()
    {
        // "{1}{r}{w}, {t}, sacrifice a spirit: Choose target card exiled with Quintorius. You may cast that card this turn
        // without paying its mana cost. If that spell would be put into a graveyard, put it on the bottom of its owner's
        // library instead." Said as a step after the play, the replacement had been set up for the card in exile.
        var game = Started();
        var quintorius = Put(game, Cards.Named("Quintorius, Loremaster"), 0);
        Put(game, Cards.Vanilla("Spirit", "{1}{W}", 3, 2, "Spirit"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(quintorius, game.State.Object(quintorius).ZoneChangeCount, shock, game.State.Object(shock).ZoneChangeCount)));
        Lands(game, "Mountain", 2);
        Lands(game, "Plains", 1);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == quintorius), P0);
        Settle(game);
        CastFromWhereItIs(game, shock);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Library, Where(game, shock));
        Assert.Equal(shock, game.State.Player(P0).Library[^1]);
    }

    [Theory]
    [InlineData(false, Zone.Exile)]
    [InlineData(true, Zone.Graveyard)]
    public void BilboExilesOnlyTheInstantOrSorcerySpellCastThisWay(bool artifact, Zone countered)
    {
        // "Whenever Bilbo attacks, you may cast an artifact, instant, or sorcery spell from your graveyard. If an instant or
        // sorcery spell cast this way would be put into your graveyard, exile it instead." The replacement had been any
        // instant or sorcery card of yours put into a graveyard this turn, from anywhere. Countered, the instant cast this
        // way is exiled; the artifact goes to the graveyard.
        var bilbo = Cards.Named("Bilbo, Thief in the Night");
        var attack = bilbo.Abilities.OfType<TriggeredAbility>().Single();
        Assert.Contains(MTGRulesIR.Lowering.NodeWalker.Nodes(attack), x => x is RiddenPlay { Rider: { To: Zone.Exile, Spells: not null } });
        Assert.DoesNotContain(MTGRulesIR.Lowering.NodeWalker.Nodes(attack), x => x is Replacement);

        var game = Started();
        var holder = Put(game, bilbo, 0);
        var card = Put(game, artifact ? Cards.Vanilla("Trinket", "{1}", 1, 1) with { Types = ["Artifact", "Creature"] } : Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 2);
        Interpreter.Execute(attack.Effect, new EffectContext(game, P0, holder, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // An instant discarded is no spell cast this way.
        var discarded = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Discard(P0, discarded);
        Assert.Equal(Zone.Graveyard, Where(game, discarded));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        game.CounterSpell(card);
        Assert.Equal(countered, Where(game, card));
    }

    [Fact]
    public void JayaBallardsEmblemLetsSpellsBeCastFromTheGraveyardAndExilesThem()
    {
        // "[−8]: You get an emblem with 'You may cast instant and sorcery spells from your graveyard. If a spell cast this
        // way would be put into your graveyard, exile it instead.'" The emblem's permission had been a one-time play it never
        // made, and the rider a rule of the planeswalker about no object: the emblem did nothing.
        var game = Started();
        var jaya = Put(game, Cards.Named("Jaya Ballard"), 0);
        game.Emit(new CountersChanged(jaya, "loyalty", 8));
        Loyalty(game, jaya, -8);
        Assert.Contains(game.State.Emblems, x => x.Controller == P0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        Lands(game, "Mountain", 2);
        Assert.False(Castable(game, bear));
        CastFromWhereItIs(game, bolt);
        CastFromWhereItIs(game, shock);
        Assert.Equal(15, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(Zone.Exile, Where(game, shock));
        // An instant put into the graveyard otherwise stays there.
        var discarded = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        game.Discard(P0, discarded);
        Assert.Equal(Zone.Graveyard, Where(game, discarded));
    }

    // ---- "Until your next turn": until that turn begins ----------------------------------------------------------------

    /// <summary>As <see cref="EagerAgent"/>, noting what <paramref name="probe"/> reads each time it's given priority, by turn.</summary>
    sealed class Watching(Func<GameState, int> probe, bool yes = true) : IDecisionMaker
    {
        readonly EagerAgent _eager = new(yes);

        public List<(int Turn, int Seen)> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction)
                Seen.Add((state.Turn, probe(state)));
            return _eager.Decide(state, decision);
        }

        public IEnumerable<int> On(int turn) => Seen.Where(x => x.Turn == turn).Select(x => x.Seen).Distinct();
    }

    static int PowerOf(GameState state, string name) => Characteristics.Of(state, state.Battlefield.First(x => x.Card.Name == name)).Power;

    [Fact]
    public void LilianasShrinkingLastsThroughTheOpponentsExtraTurn()
    {
        // "+1: Up to one target creature gets -2/-1 until your next turn." With the opponent taking two turns in a row, it
        // lasts through both; it had ended with the first, held for the turn after this one.
        var watching = new Watching(state => PowerOf(state, "Giant"));
        var game = Started(watching, watching);
        var liliana = Put(game, Cards.Named("Liliana, the Last Hope"), 0);
        Put(game, Cards.Vanilla("Giant", "{3}{G}", 4, 4), 1);
        Loyalty(game, liliana, 1);
        Assert.Equal(2, PowerOf(game.State, "Giant"));
        var turn = game.State.Turn;

        game.PlayTurn(P1);
        game.PlayTurn(P1, extra: true);
        game.PlayTurn(P0);

        Assert.Equal([2], watching.On(turn + 1));
        Assert.Equal([2], watching.On(turn + 2));
        Assert.Equal([4], watching.On(turn + 3));
    }

    [Fact]
    public void LilianasShrinkingEndsAsHerControllersExtraTurnBegins()
    {
        // With her controller taking the next turn, an extra one, "until your next turn" ends as it begins; it had lasted
        // through it.
        var watching = new Watching(state => PowerOf(state, "Giant"));
        var game = Started(watching, watching);
        var liliana = Put(game, Cards.Named("Liliana, the Last Hope"), 0);
        Put(game, Cards.Vanilla("Giant", "{3}{G}", 4, 4), 1);
        Loyalty(game, liliana, 1);
        var turn = game.State.Turn;

        game.PlayTurn(P0, extra: true);

        Assert.Equal([4], watching.On(turn + 1));
    }

    [Fact]
    public void EdificeOfAuthorityUsedOnTheOpponentsTurnEndsAsYourTurnBegins()
    {
        // "{1}, {t}: Until your next turn, target creature can't attack or block and its activated abilities can't be
        // activated." Used during the opponent's turn, it ends as yours begins, so the creature can block on your turn;
        // it had lasted through your turn as well.
        var watching = new Watching(state => state.Temporary.Count(x => state.Object(x.Target)?.Card.Name == "Giant"));
        var game = Started(watching, watching);
        var edifice = Put(game, Cards.Named("Edifice of Authority"), 0);
        game.Emit(new CountersChanged(edifice, "brick", 3));
        Put(game, Cards.Vanilla("Giant", "{3}{G}", 4, 4), 1);
        Lands(game, "Forest", 1);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var turn = game.State.Turn;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == edifice
            && Characteristics.AbilitiesOf(game.State, game.State.Object(edifice)).ElementAtOrDefault(x.Index) is ActivatedAbility { Effect: not Sequence }), P0);
        Settle(game);
        Assert.Contains(game.State.Temporary, x => game.State.Object(x.Target)?.Card.Name == "Giant");

        game.PlayTurn(P0);

        Assert.Equal([0], watching.On(turn + 1));
    }

    // ---- A played card judged in a context: "with the same name as one of the exiled cards" ---------------------------

    [Fact]
    public void CircleOfConfinementGainsLifeForAVampireOfTheExiledName()
    {
        // "Whenever an opponent casts a vampire spell with the same name as a card exiled with this enchantment, you gain 2
        // life." The cards exiled with it had been read in no context, so none were found and it never triggered.
        var game = Started();
        var vampire = Cards.Vanilla("Night Stalker", "{1}{B}", 2, 1, "Vampire") with { Keywords = ["Flash"] };
        var exiled = Put(game, vampire, 1);
        Lands(game, "Plains", 2);
        Cast(game, Cards.Named("Circle of Confinement"));
        Assert.Equal(Zone.Exile, Where(game, exiled));
        Lands(game, "Swamp", 4, 1);
        Cast(game, vampire, 1);
        Assert.Equal(22, Life(game, P0));
        // Another vampire's name isn't one exiled.
        Cast(game, Cards.Vanilla("Blood Stalker", "{1}{B}", 2, 1, "Vampire") with { Keywords = ["Flash"] }, 1);
        Assert.Equal(22, Life(game, P0));
    }

    /// <summary>Search the City on the battlefield, having exiled <paramref name="exiled"/> from the top of the library.</summary>
    static (ObjectId City, List<ObjectId> Exiled) SearchTheCity(Game game, params CardDefinition[] exiled)
    {
        var cards = exiled.Reverse().Select(x => Put(game, x, 0, Zone.Library)).Reverse().ToList();
        Lands(game, "Island", 5);
        var city = Cast(game, Cards.Named("Search the City"));
        Assert.All(cards, x => Assert.Equal(Zone.Exile, Where(game, x)));
        return (city, cards);
    }

    [Fact]
    public void SearchTheCityReturnsTheExiledCardOfTheNamePlayed()
    {
        // "Whenever you play a card with the same name as one of the exiled cards, you may put one of those cards with that
        // name into its owner's hand." A land played and a spell cast both count; a name not exiled doesn't.
        var game = Started();
        var (city, exiled) = SearchTheCity(game, Cards.Basic("Island"), Cards.Named("Shock"), Cards.Named("Divination"), Bear(), Cards.Named("Counterspell"));
        var island = Put(game, Cards.Basic("Island"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == island), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, Where(game, exiled[0]));

        Lands(game, "Mountain", 2);
        Cast(game, Cards.Named("Lightning Bolt"));
        Assert.Equal(4, exiled.Count(x => Where(game, x) == Zone.Exile));
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Hand, Where(game, exiled[1]));
        Assert.Equal(Zone.Battlefield, Where(game, city));
        Assert.Empty(game.ExtraTurns);
    }

    [Fact]
    public void SearchTheCityTakesAnExtraTurnWhenTheLastCardIsReturned()
    {
        // "Then if there are no cards exiled with this enchantment, sacrifice it. If you do, take an extra turn after this one."
        var game = Started();
        var (city, exiled) = SearchTheCity(game, Cards.Named("Shock"), Cards.Named("Divination"), Bear(), Cards.Named("Counterspell"), Cards.Named("Lightning Bolt"));
        foreach (var other in exiled.Skip(1))
            game.MoveToZone(other, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Hand, Where(game, exiled[0]));
        Assert.Equal(Zone.Graveyard, Where(game, city));
        Assert.Equal([P0], game.ExtraTurns);
    }

    // ---- The bot names a split card by a face -------------------------------------------------------------------------

    [Fact]
    public void TheHeuristicBotNamesASplitCardByAFace()
    {
        // "Choose a card name": the names offered are each face's ("Fire", "Ice"), so a split card the bot has seen is
        // named by a face; looked up by its whole name, it had found none and named one at random.
        var game = Started();
        Put(game, Cards.Named("Fire // Ice"), 1, Zone.Graveyard);
        ImmutableList<string> options = ["Shock", "Lightning Bolt", "Divination", "Counterspell", "Fire", "Ice", .. Enumerable.Range(0, 30).Select(i => $"Filler {i}")];
        foreach (var seed in Enumerable.Range(0, 10))
        {
            var named = options[new HeuristicAgent(seed).Decide(game.State, new ChooseOne(P0, Choices.Prompt("CardName"), options)).Index];
            Assert.Contains(named, new[] { "Fire", "Ice" });
        }
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Torrential Gearhulk", "Goblin Dark-Dwellers", "Chandra, Acolyte of Flame", "Dire Fleet Daredevil", "Nita, Forum Conciliator", "Vohar, Vodalian Desecrator",
                     "Quintorius, Loremaster", "Bilbo, Thief in the Night", "Sins of the Past", "Radiant Scrollwielder", "Mission Briefing", "Toshiro Umezawa", "Jaya Ballard",
                     "Liliana, the Last Hope", "Edifice of Authority", "Search the City", "Circle of Confinement",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
