using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Each creature you control with a mana ability gets +2/+2" and "whenever a creature you control with a mana ability attacks, untap it" (Raggadragga, Goreguts Boss).</summary>
public sealed class StaticManaAbilityFilterTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Fact]
    public void Raggadragga_pumps_only_creatures_that_make_mana()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Raggadragga, Goreguts Boss"));
        var elves = Put(game, Cards.Named("Llanowar Elves"));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));

        var elf = Characteristics.Of(game.State, game.State.Object(elves));
        var plain = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((3, 3), (elf.Power, elf.Toughness));
        Assert.Equal((2, 2), (plain.Power, plain.Toughness));
    }
}
