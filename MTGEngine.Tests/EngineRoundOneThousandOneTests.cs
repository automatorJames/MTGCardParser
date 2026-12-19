
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandOneTests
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

    // Sweep backlog (r898): "you may pay {x}{r}. If you do, it deals x damage to any target" (Flameblast Dragon, Tilonalli's
    // Summoner, Azor) paid x = 0: an x the effect doesn't define is the payer's to choose.
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Flameblast_Dragon_deals_the_x_paid(bool pay, int damage)
    {
        DecisionResponse Answer(GameState _, Decision d)
        {
            return d switch
            {
                YesNo => new DecisionResponse(Yes: pay),
                ChooseNumber => new DecisionResponse(Number: 2),
                _ => null,
            };
        }
        var game = Start(new ScriptedAgent().Then(Answer).Then(Answer));
        var dragon = Put(game, Cards.Named("Flameblast Dragon"), P0, Zone.Battlefield);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        var life = game.State.Player(P1).Life;
        var trigger = Cards.Named("Flameblast Dragon").Abilities.OfType<TriggeredAbility>().First();
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)
        {
            [MTGRulesIR.Lowering.NodeWalker.Nodes(trigger.Effect).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target)] = [TargetRef.Of(P1)],
        };
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, dragon, targets));
        // Negative case: not paid, no damage.
        Assert.Equal(life - damage, game.State.Player(P1).Life);
    }

    // Sibling: Tilonalli's Summoner, "you may pay {x}{r}. If you do, create x 1/1 red Elemental creature tokens that are tapped
    // and attacking" (a bare "{x}" was already asked as how much, 0 declining: Vigil for the Lost, Decree of Justice).
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Tilonallis_Summoner_makes_the_x_paid(bool pay, int tokens)
    {
        DecisionResponse Answer(GameState _, Decision d) => d switch
        {
            YesNo => new DecisionResponse(Yes: pay),
            ChooseNumber => new DecisionResponse(Number: 2),
            _ => null,
        };
        var game = Start(new ScriptedAgent().Then(Answer).Then(Answer));
        var summoner = Put(game, Cards.Named("Tilonalli's Summoner"), P0, Zone.Battlefield);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        var before = game.State.Objects.Values.Count(x => x.IsToken);
        Interpreter.Execute(Cards.Named("Tilonalli's Summoner").Abilities.OfType<TriggeredAbility>().First().Effect,
            new EffectContext(game, P0, summoner, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: not paid, no tokens.
        Assert.Equal(before + tokens, game.State.Objects.Values.Count(x => x.IsToken));
    }
}
