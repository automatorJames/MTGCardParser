namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sorcerer Class, held whole with what it means.</summary>
/// <exampledoc>Sorcerer Class</exampledoc>
[WholeLine]
public class SorcererClassLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures you control have \"{t}: add {u} or {r}. spend this mana only to cast an instant or sorcery spell or to gain a class level"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.AddMana([new Ir.ManaAmount(["{u}"]), new Ir.ManaAmount(["{r}"])]),
                    new Ir.ManaRestriction(
                        "OnlyFor",
                        [
                            new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
                            new("GainClassLevel", null)])))));
}
