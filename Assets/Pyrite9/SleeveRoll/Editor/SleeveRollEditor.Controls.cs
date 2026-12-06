// Pyrite9 Sleeve Roll — inspector: the shared Assay pieces are the Kit's (Editor/Kit/Core/KitInspector.Controls.cs). Here only
//   Sleeve Roll's gauge call (its argument order) and its one setting: a typed number may go past a gauge's ends.
using Pyrite9.Sleeve.Kit;
using UnityEngine.UIElements;

namespace Pyrite9.Sleeve
{
    public partial class SleeveRollEditor
    {
        // a typed number may go past the gauge's ends (the gauge only covers the usual range) — SleeveRoll.OnValidate keeps it sane
        protected override bool ClampTypedDefault => false;

        // Sleeve Roll's gauge: two lines (name + value on top, the bar below with what each end means), fills from the left.
        // shown ≠ 1: the value field shows value × shown (metres as mm). flip: stored along the forearm (0 elbow ~ 1 wrist), shown as
        // how far it rolls (0 wrist ~ 1 elbow). warnAt / dangerAt: the yellow and orange stretches, stored values
        VisualElement GaugeRow(string path, string label, string tip, float min, float max, float def, float step, string format, float shown = 1f,
            string lo = null, string hi = null, string unit = null, bool flip = false, float warnAt = float.NaN, float dangerAt = float.NaN)
            => GaugeRow(path, label, tip, min, max, float.NaN, def, step, format,
                new KitGauge { Shown = shown, Lo = lo, Hi = hi, Unit = unit, Flip = flip, WarnAt = warnAt, DangerAt = dangerAt, TwoLine = true });
    }
}
