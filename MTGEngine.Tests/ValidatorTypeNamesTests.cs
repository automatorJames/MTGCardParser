using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// What a type named on a card admits: a creature of every creature type is no Equipment, Aura or Forest, and a type matches however its
/// name is written ("Assembly-Worker").
/// </summary>
public sealed class ValidatorTypeNamesTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes.</summary>
    sealed class Eager : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            _ => _rest.Decide(state, decision),
        };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static void Cast(Game game, string card, int green = 5)
    {
        var id = Put(game, Cards.Named(card), Zone.Hand);
        if (green > 1)
            game.Emit(new ManaAdded(P0, Color.White, 5));
        game.Emit(new ManaAdded(P0, Color.Green, green));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void A_changeling_is_no_equipment_to_search_for()
    {
        var game = Start();
        var changeling = Put(game, Cards.Named("Woodland Changeling"), Zone.Library);
        Cast(game, "Steelshaper's Gift");
        Assert.Equal(Zone.Library, game.State.Object(changeling).Zone);

        // An equipment is.
        var blade = Put(game, Cards.Named("Bonesplitter"), Zone.Library);
        Cast(game, "Steelshaper's Gift");
        Assert.Equal((Zone.Library, Zone.Hand), (game.State.Object(changeling).Zone, game.State.Object(blade).Zone));
    }

    [Fact]
    public void Silkguard_covers_auras_equipment_and_modified_creatures()
    {
        var game = Start();
        var plain = Put(game, Cards.Named("Woodland Changeling"));
        var modified = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"));
        game.Emit(new CountersChanged(modified, "+1/+1", 1));
        var blade = Put(game, Cards.Named("Bonesplitter"));
        // X is 0: with a counter on it the changeling would be modified too.
        Cast(game, "Silkguard", 1);
        Assert.Equal((false, true, true), (Now(game, plain).HasKeyword("Hexproof"), Now(game, modified).HasKeyword("Hexproof"), Now(game, blade).HasKeyword("Hexproof")));
    }

    [Theory]
    [InlineData("Self-Assembler", 1)]
    [InlineData("Woodland Changeling", 1)]
    [InlineData("Grizzly Bears", 0)]
    public void Mishras_Factory_grows_an_assembly_worker(string card, int more)
    {
        var game = Start();
        var factory = Put(game, Cards.Named("Mishra's Factory"));
        var worker = Put(game, Cards.Named(card));
        var before = Now(game, worker).Power;
        game.Emit(new PriorityGiven(P0));
        var pump = game.State.Object(factory).Card.Abilities.FindIndex(x => x is MTGRulesIR.Model.ActivatedAbility { Effect: MTGRulesIR.Model.Pump });
        if (game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == factory && x.Index == pump) is { } grow)
            game.Take(grow, P0);
        game.ResolveStack();
        Assert.Equal(before + more, Now(game, worker).Power);
    }
}
