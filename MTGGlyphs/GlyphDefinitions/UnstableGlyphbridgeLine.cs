namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Unstable Glyphbridge, held whole with what it means.</summary>
/// <exampledoc>Unstable Glyphbridge // Sandswirl Wanderglyph</exampledoc>
[WholeLine]
public class UnstableGlyphbridgeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this artifact enters, if you cast it, for each player, choose a creature with power 2 or less that player controls. then destroy all creatures except creatures chosen this way"];

    // Cast: you keep one small creature of each player's; the rest are destroyed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.WasCast(ThisCard, You),
            Steps(
                new Ir.ChooseCards(
                    You,
                    1,
                    new(
                        [CardType.Creature],
                        Controller: YouControl,
                        With: [new Ir.CharacteristicBound(["Power"], 2, Ir.Comparison.LessOrEqual)]),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [new Ir.CharacteristicBound(["Power"], 2, Ir.Comparison.LessOrEqual)]))),
                new Ir.ChooseCards(
                    You,
                    1,
                    new(
                        [CardType.Creature],
                        Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                        With: [new Ir.CharacteristicBound(["Power"], 2, Ir.Comparison.LessOrEqual)]),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                            With: [new Ir.CharacteristicBound(["Power"], 2, Ir.Comparison.LessOrEqual)]))),
                new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(Ir.Provenance.Chosen)]))))));
}
