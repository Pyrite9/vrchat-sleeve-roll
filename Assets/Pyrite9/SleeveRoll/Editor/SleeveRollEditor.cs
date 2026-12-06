// Pyrite9 Sleeve Roll — SleeveRoll inspector (UI Toolkit, design 'Assay' — _common/inspector-assay.md), on the Kit's KitInspector
//   (Editor/Kit — header, about + features, LAST BUILD, CHANGELOG, the shared controls, the poll and the menu tree are the Kit's).
//   about + features (fold) · 01 basics (menu language, the garment and its candidates, sleeves) · 02 menu (toggle, its name,
//   install to + the avatar menu as a tree to click — Kit MenuInstall, one row — saved, synced bit) · 03 roll (preview, roll to,
//   shrink) · 04 fit (gap, looseness, folds, start) · 05 advanced (fold — wrist proxy, skin meshes) · 06 last build (SrBuildRecord)
//   · 07 changelog (fold — this version's line, read from the README). Fold state in EditorPrefs (Pyrite9SR.). Text follows the
//   menu language. Tooltips start with the English name the README uses.
//   Style: the Kit's KitInspector.uss + KitMenuInstall.uss, then SleeveRollInspector.uss next to this script (the garment picker and
//   Sleeve Roll's two differences) — without them everything still works (Unity's default look).
//   Refreshing (Kit): rebuilds when the menu language, the build record or KeyExtra (the avatar, where this one is among its Sleeve
//   Rolls, which one owns the menu, how many skinned meshes) changes; everything else refreshes in place every 300 ms (Live).
//   Avatar lookups are cached until the hierarchy changes (.Scene). Fit values are stored in metres and shown in mm.
//   Scene view: a ring on each forearm where the cuff ends up, and a faint one where the sleeve starts to move (.Scene, every 50 ms).
//   Files: this one (lifecycle, key) · .Header (glyph, intro, features) · .Settings (the setting sections) · .Scene (the avatar,
//   candidates, scene view) · .Record (last build facts, warning hints) · .Controls (Sleeve Roll's gauge on the Kit's)
//   · .MenuTree (empty — the tree is the Kit's)
using System.Collections.Generic;
using Pyrite9.Sleeve.Kit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pyrite9.Sleeve
{
    [CustomEditor(typeof(SleeveRoll))]
    public partial class SleeveRollEditor : KitInspector
    {
        SleeveRoll Cfg => (SleeveRoll)target;

        protected override int Lang => (int)Cfg.menuLanguage;

        protected override string StyleSheetName => "SleeveRollInspector.uss";

        public override VisualElement CreateInspectorGUI()
        {
            var r = base.CreateInspectorGUI();
            r.schedule.Execute(RepaintRingsIfChanged).Every(50);   // the rings follow a gauge drag at once, not on the 300 ms poll
            return r;
        }

        // what else changes the layout: which avatar (and its name — the build record goes by it), where this one is among its Sleeve
        // Rolls, which one owns the menu, how many skinned meshes (a garment added or removed changes the candidates). Picking a
        // garment does not rebuild — the garment block refreshes itself
        protected override string KeyExtra()
        {
            var d = Desc;
            if (d == null) return "-";
            return $"{unchecked(d.GetInstanceID() * 31 + d.gameObject.name.GetHashCode())}|{System.Array.IndexOf(cSibs, Cfg)}|{System.Array.IndexOf(cSibs, MenuOwnerRoll())}|{cSmrs.Length}";
        }

        // the avatar: the cached descriptor lookup (.Scene) instead of the Kit's own walk
        protected override GameObject AvatarObject() => Desc != null ? Desc.gameObject : null;

        protected override IEnumerable<VisualElement> Sections()
        {
            ReadRecord();   // the rings' copy of the last build, once per rebuild
            yield return BasicSection();
            yield return MenuSection();
            yield return RollSection();
            yield return FitSection();
            yield return AdvancedSection();
        }
    }
}
