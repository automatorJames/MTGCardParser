namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Addle, held whole with what it means.</summary>
/// <exampledoc>Addle</exampledoc>
[WholeLine]
public class AddleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a color. target player reveals their hand and you choose a card of that color from it. that player discards that card"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(new Ir.ChooseEffect(You, ["Color"])),
            new Ir.SpellAbility(
                Steps(
                    new Ir.Reveal(
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))),
                    new Ir.ChooseCards(
                        You,
                        1,
                        new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("OfTheChosenColor")]),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))))),
            new Ir.SpellAbility(
                new Ir.Discard(
                    new Ir.Reference("#1", "that player"),
                    null,
                    new(
                        With: [
                            new Ir.Related(
                                Ir.Relation.Is,
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])))])))]);
}
