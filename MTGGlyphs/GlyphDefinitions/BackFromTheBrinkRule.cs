namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Back from the Brink, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Back from the Brink</exampledoc>
[Fallback]
public class BackFromTheBrinkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile a creature card from your graveyard and pay its mana cost: create a token that's a copy of that card"];

    // Exile a creature card from your graveyard and pay its mana cost: create a token copy of that card. Activate only as a sorcery.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], [new("AndPayManaCost", Vocabulary: "Payable")], Zone: new("Graveyard", You)))))],
        new Ir.CreateTokens(
            new Ir.TokenCopy(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], [ThisWayAction.Exiled]))),
            1));
}
