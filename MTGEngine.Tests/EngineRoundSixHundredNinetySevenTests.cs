using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-seven (override batch 584): craft with "four or more nonlands with activated abilities" (The Enigma
/// Jewel: at least four, Special FourOrMore) and with "a dinosaur, a merfolk, a pirate, and a vampire" (Throne of the Grim Captain: one of
/// each together); Locus of Enlightenment has the materials' activated abilities, each once each turn; The Grim Captain puts a material
/// creature card onto the battlefield attacking.
/// </summary>
public sealed class EngineRoundSixHundredNinetySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static Game Jewel(int sorcerers)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 9; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("The Enigma Jewel // Locus of Enlightenment"), 0);
        for (var i = 0; i < sorcerers; i++)
            Put(game, Cards.Named("Prodigal Sorcerer"), 0, i % 2 == 0 ? Zone.Battlefield : Zone.Graveyard);
        Settle(game);
        return game;
    }

    static ActivateAbility CraftOf(Game game, string name) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => game.State.Object(x.Source).Card.Name.StartsWith(name)
            && Characteristics.AbilitiesOf(game.State, game.State.Object(x.Source))[x.Index] is MTGRulesIR.Model.ActivatedAbility { Effect: MTGRulesIR.Model.ChangeZone });

    [Fact]
    public void FourSorcerersCraftTheLocusWithTheirPings()
    {
        var game = Jewel(4);

        game.Take(CraftOf(game, "The Enigma Jewel"), P0);
        Settle(game);

        var locus = game.State.Battlefield.Single(x => x.Transformed);
        Assert.True(locus.Transformed);
        Assert.Equal(4, game.State.Objects.Values.Count(x => x.Card.Name == "Prodigal Sorcerer" && x.Zone == Zone.Exile));
        var abilities = Characteristics.AbilitiesOf(game.State, locus);
        Assert.Equal(4, abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Count(x => x.Effect is MTGRulesIR.Model.DealDamage));
        Assert.Equal(4, abilities.OfType<MTGRulesIR.Model.ActivationLimits>().Count(x => x.Timings.Any(t => t.Kind == "OnceEachTurn")));
    }

    [Fact]
    public void ThreeAreNotEnough()
    {
        var game = Jewel(3);

        Assert.Null(CraftOf(game, "The Enigma Jewel"));
    }

    static (Game Game, List<ObjectId> Crew) Throne(bool vampire)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("Throne of the Grim Captain // The Grim Captain"), 0);
        List<ObjectId> crew = [
            Put(game, Creature("Raptor", "{1}{G}", 2, 2, "Dinosaur"), 0),
            Put(game, Creature("Fishfolk", "{1}{U}", 1, 1, "Merfolk"), 0, Zone.Graveyard),
            Put(game, Creature("Buccaneer", "{1}{B}", 2, 1, "Pirate"), 0),
        ];
        if (vampire)
            crew.Add(Put(game, Creature("Nosferatu", "{1}{B}", 2, 2, "Vampire"), 0, Zone.Graveyard));
        Settle(game);
        return (game, crew);
    }

    [Fact]
    public void OneOfEachCraftsTheCaptainWhoBringsOneBackAttacking()
    {
        var (game, crew) = Throne(vampire: true);
        var rock = Put(game, Cards.Basic("Plains"), 1);
        var pet = Put(game, Creature("Pet", "{W}", 1, 1, "Cat"), 1);

        game.Take(CraftOf(game, "Throne of the Grim Captain"), P0);
        Settle(game);
        var captain = game.State.Battlefield.Single(x => x.Transformed);
        Assert.True(captain.Transformed);
        Assert.All(crew, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));

        game.Emit(new AttackersDeclared(P0, [captain.Id]));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(pet).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(rock).Zone);
        var back = crew.Select(game.State.Object).Single(x => x.Zone == Zone.Battlefield);
        Assert.True(back.Tapped);
    }

    [Fact]
    public void WithoutAVampireNoCraft()
    {
        var (game, _) = Throne(vampire: false);

        Assert.Null(CraftOf(game, "Throne of the Grim Captain"));
    }
}
