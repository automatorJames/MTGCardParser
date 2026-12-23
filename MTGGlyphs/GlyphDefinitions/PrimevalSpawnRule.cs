namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Primeval Spawn, held whole with what it means.</summary>
/// <exampledoc>Primeval Spawn</exampledoc>
[Fallback]
public class PrimevalSpawnRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this creature would enter and it wasn't cast or no mana was spent to cast it, exile it instead"];

    // Containment Priest's enter replacement for itself, with Freestrider Commando's wasn't-cast-or-no-mana condition.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                ThisCard,
                ["EntersTheBattlefield"],
                While: new Ir.Or([new Ir.WasCast(ThisCard, null, Negated: true), new Ir.ManaSpent(0, ThisCard, Exactly: true)])),
            new Ir.Exile(ThisCard)));
}
