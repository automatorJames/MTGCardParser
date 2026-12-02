using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>The heuristic agent aims effects where they belong: what a targeted effect does is read from the card, and harm goes to the opponent's best target, help to its own.</summary>
public sealed class HeuristicTests
{
    static readonly PlayerId Me = new(0), Them = new(1);

    /// <summary>Notes each target prompt and the agent's answer.</summary>
    sealed class Watching(IDecisionMaker inner) : IDecisionMaker
    {
        public readonly List<(ChooseTargets Decision, DecisionResponse Response, GameState State)> Targets = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var response = inner.Decide(state, decision);
            if (decision is ChooseTargets targets && targets.Prompt == "Choose a target")
                Targets.Add((targets, response, state));
            return response;
        }
    }

    /// <summary>The spell in my hand, mana for it, and creatures on each side; my turn one is played by the heuristic agent.</summary>
    static (Game Game, Watching Me) Cast(string spell, string land, string[] mine, string[] theirs, int theirLife = 20)
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var basic = Cards.Basic(land);
        // Cast on the main phase whatever the role (a trick would otherwise wait for combat): these tests are about aim, not timing.
        var watching = new Watching(new HeuristicAgent(1, instantChance: 0, abilityChance: 0, castByRole: false));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named(spell), 1), (bear, 3), (giant, 3), (basic, 13)),
            Cards.DeckOf("B", (bear, 3), (giant, 3), (basic, 14)), watching, new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.Select(game.State.Object).Where(x => x.Card.Name != spell).ToList())
            game.MoveToZone(card.Id, Zone.Library);
        if (game.Find(spell, Zone.Hand) is null)
            game.MoveToZone(game.Find(spell).Id, Zone.Hand);
        void Put(PlayerId player, string name)
        {
            var card = game.State.Player(player).Hand.Concat(game.State.Player(player).Library).Select(game.State.Object).First(x => x.Card.Name == name);
            game.MoveToZone(card.Id, Zone.Battlefield, player);
        }
        for (var i = 0; i < 3; i++)
            Put(Me, land);
        foreach (var name in mine)
            Put(Me, name);
        foreach (var name in theirs)
            Put(Them, name);
        if (theirLife < 20)
            game.Emit(new LifeChanged(Them, theirLife - 20, "test"));
        game.Run(maxTurns: 1);
        return (game, watching);
    }

    static GameObject Target(Game game, Watching watching) =>
        watching.Targets.Single().Response.Targets.Single() is { IsObject: true } target ? game.State.Object(target.Object.Value) : null;

    [Fact]
    public void TheIntentOfATargetIsReadFromTheCard()
    {
        var (_, bolt) = Cast("Lightning Bolt", "Mountain", [], ["Bear"]);
        var (_, growth) = Cast("Giant Growth", "Forest", ["Bear"], ["Bear"]);
        var (_, terror) = Cast("Terror", "Swamp", [], ["Bear"]);
        TargetPurpose Purpose(Watching w) => TargetIntent.Of(w.Targets[0].State, w.Targets[0].Decision);

        Assert.Equal(new TargetPurpose(Intent.Harm, 3), Purpose(bolt));
        Assert.Equal(Intent.Help, Purpose(growth).Intent);
        Assert.Equal(Intent.Harm, Purpose(terror).Intent);
    }

    [Fact]
    public void BurnGoesAtTheBestCreatureItKills()
    {
        var (game, watching) = Cast("Lightning Bolt", "Mountain", [], ["Bear", "Giant"]);
        Assert.Equal("Bear", Target(game, watching).Card.Name);
        Assert.Equal(Them, Target(game, watching).Owner);
        Assert.NotNull(game.State.Player(Them).Graveyard.Select(game.State.Object).FirstOrDefault(x => x.Card.Name == "Bear"));
    }

    [Fact]
    public void BurnGoesAtAPlayerItKills()
    {
        var (game, _) = Cast("Lightning Bolt", "Mountain", [], ["Bear", "Giant"], theirLife: 3);
        Assert.Equal(Me, game.State.Winner);
    }

    [Fact]
    public void RemovalGoesAtTheOpponentsBestCreature()
    {
        var (game, watching) = Cast("Terror", "Swamp", ["Bear"], ["Bear", "Giant"]);
        Assert.Equal("Giant", Target(game, watching).Card.Name);
        Assert.Equal(Them, Target(game, watching).Owner);
    }

    [Fact]
    public void APumpGoesOnItsOwnCreature()
    {
        var (game, watching) = Cast("Giant Growth", "Forest", ["Bear"], ["Giant"]);
        Assert.Equal(Me, Target(game, watching).Controller);
    }

    [Theory]
    [InlineData("Counterspell", Role.Counter)]
    [InlineData("Wrath of God", Role.Sweeper)]
    [InlineData("Pyroclasm", Role.Sweeper)]
    [InlineData("Lightning Bolt", Role.Removal)]
    [InlineData("Terror", Role.Removal)]
    [InlineData("Giant Growth", Role.Trick)]
    [InlineData("Impulse", Role.CardFlow)]
    [InlineData("Divination", Role.CardFlow)]
    public void ASpellsRoleIsReadFromItsRules(string card, Role role) => Assert.Equal(role, CardRoles.Of(Cards.Named(card)));

    [Theory]
    [InlineData("Prodigal Sorcerer", Role.Removal, false)]
    [InlineData("Evolving Wilds", Role.CardFlow, true)]
    [InlineData("Shivan Dragon", Role.Trick, false)]
    public void AnAbilitysRoleIsReadFromItsRules(string card, Role role, bool searches)
    {
        var ability = Cards.Named(card).Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Single(x => !MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is MTGRulesIR.Model.AddMana));
        Assert.Equal(role, CardRoles.OfAbility(ability));
        Assert.Equal(searches, CardRoles.Searches(ability));
    }

    [Fact]
    public void APermanentsRoleIsPermanent() => Assert.Equal(Role.Permanent, CardRoles.Of(Cards.Vanilla("Bear", "{1}{G}", 2, 2)));
}
