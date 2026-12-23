namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Decree of Annihilation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Decree of Annihilation</exampledoc>
[Fallback]
public class DecreeOfAnnihilationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all artifacts, creatures, and lands from the battlefield, all cards from all graveyards, and all cards from all hands"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Exile(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact, CardType.Creature, CardType.Land])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer)))),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.EachPlayer))))])));
}
