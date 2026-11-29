using PoE.dlls.InteropServices;

namespace PoE.dlls.Settings.Mods
{
    public sealed class GambleMapBulkSettings
    {
        public bool BulkInventory { get; set; }

        public bool CorruptOnSuccess { get; set; }

        /// <summary>After Vaal corrupt, require at least 8 affix mods before keeping the map.</summary>
        public bool CorruptRequireEightMods { get; set; }

        /// <summary>When rules fail on a corrupted/broken map: stash into inventory or highlight on screen.</summary>
        public BulkMapBrokenDisposition BrokenMapDisposition { get; set; } = BulkMapBrokenDisposition.Stash;

        public string HighlightBroken { get; set; } = "Red";

        public string HighlightSafe { get; set; } = "Amber";

        public string HighlightSix { get; set; } = "Green";

        public string HighlightHighTier { get; set; } = "Cyan";

        /// <summary>Screen center of the top-left inventory cell.</summary>
        public Coordinates CellAnchor { get; set; } = new(0, 0);

        /// <summary>Screen center of the bottom-right inventory cell.</summary>
        public Coordinates CellEnd { get; set; } = new(0, 0);

        /// <summary>Map-only wait after slams/orb drops before copying tooltip (ms). Separate from Settings → Delay.</summary>
        public int RefreshDelayMs { get; set; } = 80;

        /// <summary>Skip slots whose center pixel matches preregistered empty signatures before clipboard precheck.</summary>
        public bool FastEmptyColorCheck { get; set; }

        /// <summary>Per-cell empty reference captured on a fully empty inventory grid.</summary>
        public List<BulkEmptySlotSignature> EmptySlotSignatures { get; set; } = [];

        public bool HasInventoryCorners =>
            CellAnchor.X > 0 && CellAnchor.Y > 0
            && CellEnd.X > CellAnchor.X
            && CellEnd.Y > CellAnchor.Y;

        public bool IsConfigured => HasInventoryCorners;
    }
}
