namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kitesail Larcenist, held whole with what it means.</summary>
/// <exampledoc>Kitesail Larcenist</exampledoc>
[WholeLine]
public class KitesailLarcenistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, for each player, choose up to one other target artifact or creature that player controls. for as long as this creature remains on the battlefield, the chosen permanents become treasure artifacts with \"{t}, sacrifice this artifact: add one mana of any color\" and lose all other abilities"];

    // A permanent of each player a Treasure while it remains.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Artifact, CardType.Creature], Controller: YouControl),
                        1,
                        true,
                        true,
                        "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Artifact, CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        1,
                        true,
                        true,
                        "#3")]),
            new Ir.Lasting(
                new Ir.Animate(
                    new Ir.Union(
                        [new Ir.Reference("#2", "the chosen permanents"), new Ir.Reference("#3", "the chosen permanents")]),
                    Subtypes: ["Treasure"],
                    Types: ["Artifact"]),
                new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield")))),
            new Ir.Lasting(
                new Ir.LoseAllAbilities(
                    new Ir.Union(
                        [new Ir.Reference("#2", "the chosen permanents"), new Ir.Reference("#3", "the chosen permanents")])),
                new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield")))),
            new Ir.Lasting(
                new Ir.GrantAbility(
                    new Ir.Union(
                        [new Ir.Reference("#2", "the chosen permanents"), new Ir.Reference("#3", "the chosen permanents")]),
                    new Ir.ActivatedAbility(
                        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                        new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))),
                new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield"))))));
}
