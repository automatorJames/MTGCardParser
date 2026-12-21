namespace MTGEngine.Tests;

/// <summary>
/// Cast triggers that read the spell cast: "crystal deals x damage to each opponent, where x is the number of colors that
/// spell is" (Crystal, Inhuman Princess; Mana Cannons to any target), "if that spell was all colors" (Jenson Carthalion),
/// "if that spell has mana value 5 or greater" (Herald of Ilharg), and Mizzix of the Izmagnus's "with mana value greater
/// than the number of experience counters you have".
/// </summary>
public sealed class ReactiveSpellColorsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class AtOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: false),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new AtOpponent(), new AtOpponent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest", "Island", "Forest", "Forest" })
            Put(game, Cards.Basic(land), P0, Zone.Battlefield);
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static void Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData("Growth Spiral", 18)] // green and blue
    [InlineData("Divination", 19)]
    public void Crystal_deals_damage_by_the_spells_colors(string spell, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Crystal, Inhuman Princess"), P0, Zone.Battlefield);
        Cast(game, Cards.Named(spell));
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData("Growth Spiral", 18)]
    [InlineData("Divination", 20)] // not multicolored
    public void Mana_cannons_aims_the_spells_colors_at_any_target(string spell, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Mana Cannons"), P0, Zone.Battlefield);
        Cast(game, Cards.Named(spell));
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData("Coalition Victory", 1)]
    [InlineData("Growth Spiral", 0)]
    public void Jenson_makes_an_angel_only_for_a_spell_of_all_colors(string spell, int angels)
    {
        var game = Started();
        Put(game, Cards.Named("Jenson Carthalion, Druid Exile"), P0, Zone.Battlefield);
        Cast(game, Cards.Named(spell));
        Assert.Equal(angels, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Angel")));
    }

    [Theory]
    [InlineData("{4}{G}", 18)]
    [InlineData("{1}{G}", 20)]
    public void Herald_deals_its_counters_for_a_big_creature_spell(string cost, int life)
    {
        var game = Started();
        var herald = Put(game, Cards.Named("Herald of Ilharg"), P0, Zone.Battlefield);
        Cast(game, Cards.Vanilla("Beast", cost, 3, 3));
        Assert.Equal(2, game.State.Object(herald).CountersOf("+1/+1"));
        Assert.Equal(life, game.P1().Life);
    }

    [Fact]
    public void Mizzix_gets_experience_only_for_a_spell_bigger_than_its_experience()
    {
        var game = Started();
        Put(game, Cards.Named("Mizzix of the Izmagnus"), P0, Zone.Battlefield);
        Cast(game, Cards.Named("Divination"));
        Assert.Equal(1, game.P0().CountersOf("experience"));
        Cast(game, Cards.Named("Opt"));
        Assert.Equal(1, game.P0().CountersOf("experience"));
    }
}
