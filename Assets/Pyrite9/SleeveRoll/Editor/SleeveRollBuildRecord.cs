// Pyrite9 Sleeve Roll — last build per avatar (inspector section 'Last build'): Sleeve Roll's own facts over the Kit's record
//   The file, the read cache and Revision are the Kit's (KitBuildRecord — Library/Pyrite9SleeveRoll/last_builds.json, the same path
//   as before the Kit). Library is per project and outside git, so nothing is left in the user's assets. A failed read counts as
//   'no record'. This class keeps the names the build, the preview and the test harnesses use (Entry, Get, Put, Revision).
using System.Collections.Generic;
using Pyrite9.Sleeve.Kit;

namespace Pyrite9.Sleeve
{
    public static class SrBuildRecord
    {
        public static string Dir => KitBuildRecord.Dir;
        public static string FilePath => KitBuildRecord.FilePath;

        /// <summary>one sleeve of one garment</summary>
        [System.Serializable]
        public class Side
        {
            public bool on;              // the component rolls this side
            public bool ok;              // the shape was built
            public float rolledTo;       // where the cuff ends up (0 elbow ~ 1 wrist)
            public bool stopped;         // stopped at the edge the outfit hides (D8)
            public int moved;            // sleeve vertices moved
            public int rebound;          // vertices moved to the wrist proxy
            public int unhide;           // hidden body vertices brought back while rolled (D10)
            public int physBones;        // PhysBones kept on this sleeve — the cloth follows them through shadow bones, still while rolled (10-38)
            public string message;       // English, why it failed
        }

        [System.Serializable]
        public class Garment
        {
            public string name;
            public string over;          // layered: the garment just inside this one (this one sits over its rolled shape), empty if none
            public Side left = new Side(), right = new Side();
        }

        /// <summary>avatar, time, version, built (humanoid — the plugin ran) and warnings come from KitBuildEntry</summary>
        [System.Serializable]
        public class Entry : KitBuildEntry
        {
            public List<Garment> garments = new List<Garment>();
            public string menu;          // the toggle's name, empty = no menu
            public bool menuFound;       // the toggle is in the built Expression Menu (0.1.1 —)
            public string menuPath;      // where: submenu names joined by '/', empty = the root
            public bool saved;           // Pyrite9/SleeveRoll/Hold is saved in the built Expression Parameters (0.1.1 —)
            public int syncedBits;
            public int fxLayers;
        }

        public static string CleanName(string n) => KitBuildRecord.CleanName(n);

        /// <summary>bumped by Put in this domain</summary>
        public static int Revision => KitBuildRecord.Revision;

        public static Entry Get(string avatar) => KitBuildRecord<Entry>.Get(avatar);

        public static void Put(Entry e) => KitBuildRecord<Entry>.Put(e);
    }
}
