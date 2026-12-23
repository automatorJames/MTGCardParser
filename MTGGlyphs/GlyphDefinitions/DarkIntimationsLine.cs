namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dark Intimations, held whole with what it means.</summary>
/// <exampledoc>Dark Intimations</exampledoc>
[WholeLine]
public class DarkIntimationsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast a bolas planeswalker spell, exile this card from your graveyard. that planeswalker enters with an additional loyalty counter on it"];

    // From the graveyard: exiles itself as you cast a Bolas planeswalker, which enters with an extra loyalty counter.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [PlaneswalkerType.Bolas, CardType.Planeswalker]))),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                    1)),
            new Ir.EntersBattlefield(
                new Ir.Reference(null, "that planeswalker"),
                With: [new Ir.PutCounters(null, new("loyalty", 1, true))])));
}
