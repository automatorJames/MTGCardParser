namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Orvar, the All-Form, held whole with what it means.</summary>
/// <exampledoc>Orvar, the All-Form</exampledoc>
[WholeLine]
public class OrvarTheAllFormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell, if it targets one or more other permanents you control, create a token that's a copy of one of those permanents"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [
                    new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                    new Ir.Targeting(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent], Controller: YouControl), Other: true))]),
                Binding: "#1")),
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Permanent], Controller: YouControl, With: [new Ir.TargetedBy(new Ir.Reference("#1", "it"))]), 1, Other: true)),
            1));
}
