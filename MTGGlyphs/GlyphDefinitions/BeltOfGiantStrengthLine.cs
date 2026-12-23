namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Belt of Giant Strength, held whole with what it means.</summary>
/// <exampledoc>Belt of Giant Strength</exampledoc>
[WholeLine]
public class BeltOfGiantStrengthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equip {10}. this ability costs {x} less to activate, where x is the power of the creature it targets"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.KeywordLine([new("Equip", Cost: new Ir.PayMana(["{10}"]))]),
            new Ir.StaticAbility(
                new Ir.CostModification(
                    new Ir.SelfAbility(),
                    new(["{1}"]),
                    "Less",
                    "Activate",
                    new Ir.CharacteristicOf(new Ir.Reference(null, "that creature"), "Power")))]);
}
