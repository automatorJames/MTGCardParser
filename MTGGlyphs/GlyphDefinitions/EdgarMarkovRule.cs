namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Edgar Markov, held whole with what it means.</summary>
/// <exampledoc>Edgar Markov</exampledoc>
[Fallback]
public class EdgarMarkovRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["eminence — whenever you cast another vampire spell, if edgar is in the command zone or on the battlefield, create a 1/1 black vampire creature token"];

    // Without a commander the command zone holds no card: from the battlefield only.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CreatureType.Vampire]), Other: true)),
        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Vampire"], ["Black"], 1, 1), 1),
        new Ir.IsInZone(ThisCard, new("Battlefield")));
}
