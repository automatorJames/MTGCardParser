namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Faerie Slumber Party, held whole with what it means.</summary>
/// <exampledoc>Faerie Slumber Party</exampledoc>
[WholeLine]
public class FaerieSlumberPartyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return all creatures to their owners' hands. for each opponent who controlled a creature returned this way, you create two 1/1 blue faerie creature tokens with flying and \"this token can block only creatures with flying"];

    // Return all creatures to owners' hands; for each opponent who controlled a creature returned this way, create two 1/1 blue Faerie tokens with flying and can block only creatures with flying.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                new("Hand", Player(Ir.PlayerKind.OwnerOf))),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Faerie"],
                    ["Blue"],
                    1,
                    1,
                    Keywords: [new("Flying")],
                    Abilities: [
                        new Ir.StaticAbility(
                            new Ir.CanBlock(
                                ThisCard,
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Keyword.Flying]))))]),
                2,
                new Ir.Special("OpponentsWhoControlledAffected"))));
}
