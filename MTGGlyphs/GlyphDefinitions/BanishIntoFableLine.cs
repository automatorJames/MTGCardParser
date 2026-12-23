namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Banish into Fable, held whole with what it means.</summary>
/// <exampledoc>Banish into Fable</exampledoc>
[WholeLine]
public class BanishIntoFableLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell from your hand, copy it if you control an artifact, then copy it if you control an enchantment. you may choose new targets for the copies"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, ThisCard),
        Steps(
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact]), 1)),
                new Ir.CopySpell(ThisCard, NewTargets: true)),
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Enchantment]), 1)),
                new Ir.CopySpell(ThisCard, NewTargets: true))),
        new Ir.WasCast(ThisCard, null, new("Hand", You)));
}
