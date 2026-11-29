namespace PoE.dlls.Gamble.UI
{
    internal static class GambleBulkHelp
    {
        public static class Short
        {
            public const string BulkInventory =
                "Roll every map in the configured grid instead of a single item coordinate.";

            public const string CorruptOnSuccess =
                "After rules pass, Vaal corrupt each map. Bulk: broken maps are stashed after the orb is released; single: logs Broken map.";

            public const string CorruptRequireEightMods =
                "With corrupt enabled: after Vaal, keep a map only when your rules pass and it has at least 8 affix mods. Maps below 8 affixes are broken (stash, or leave on the grid when Highlight is on).";

            public const string BrokenMapDisposition =
                "Broken maps: Stash sends failed maps to stash (Ctrl+LMB). Highlight draws colored circles on the grid instead.";

            public const string BrokenMapStash =
                "Broken maps are stashed with Ctrl+LMB after the bulk session.";

            public const string BrokenMapHighlight =
                "Broken maps stay on the grid. After the session, circles show orange (rules passed, 8+ affixes), green (rules passed, exactly 6 affixes), and red (rules failed, under 6 affixes, or any other count). Overlay is click-through and hides when PoE is not focused.";

            public const string CorruptedMap =
                "Already-corrupted maps are evaluated only — no orb slams. Failed rules are queued for stash.";

            public const string GridArea =
                "Player inventory is 12 wide by 5 high. Rec the center of the top-left slot and the center of the bottom-right slot.";

            public const string FirstCell =
                "Center of the top-left inventory slot. Rec here, then the Position hotkey.";

            public const string LastCell =
                "Center of the bottom-right inventory slot. Same Rec and Position hotkey as First.";

            public const string RefreshDelay =
                "Map-only wait after slams and orb drops before copying tooltip text. Separate from Settings → Delay. " +
                "Without network lag, ~10 ms here with Delay ~20 ms feels fast; lower if copy stays reliable.";

            public const string FastEmptyColorCheck =
                "Before precheck, compare each cell to preregistered empty pixels and skip clipboard copy when they match.";

            public const string EmptySlotRegistration =
                "With an empty inventory, register once to save each grid cell's empty pixel. Re-register after changing the grid.";

            public const string EmptySlotRegister =
                "Sample every grid cell on the current screen and save as the empty reference for each slot.";
        }

        public static GambleModeHelpSection DetailedBulkInventory() => new(
            "Bulk inventory grid",
            "When enabled, gamble runs on every cell in the map grid instead of the Default item coordinate.\r\n\r\n" +
            "Applies to Map, Map Exalt, and Map T17 only.\r\n\r\n" +
            "Each cycle:\r\n" +
            "1. Copy and evaluate all non-empty slots (refresh assigns the next action per slot).\r\n" +
            "2. Batch Scour+Alchemy where needed (Alchemy orb picked up once: RMB + Shift, then Alt+LMB scour and LMB alch per slot).\r\n" +
            "3. Batch Exalt (Map Exalt) or Chaos (T17): move to each slot, refresh+assign, skip unless that action is still needed, one slam per slot per cycle.\r\n" +
            "4. Optional Vaal corrupt on maps that passed rules (Vaal orb picked up once per batch).\r\n" +
            "5. Stash broken maps: release Shift and all held keys/orbs, then Ctrl+LMB each queued map into stash.\r\n\r\n" +
            "Already-corrupted maps (clipboard ends with a Corrupted line) are never slammed — they are evaluated against rules only; pass = keep, fail = stash queue.\r\n\r\n" +
            "Empty slots (copy fails twice) are skipped for the rest of the session.");

        public static GambleModeHelpSection DetailedCorruptOnSuccess() => new(
            "Corrupt on success (Vaal)",
            "When rules pass, the map is corrupted before finishing.\r\n\r\n" +
            "• Vaal orb is picked up once per batch (RMB + Shift), then LMB on each map.\r\n" +
            "• Clipboard is refreshed and rules are evaluated again after each corrupt.\r\n" +
            "• Bulk: maps that break after Vaal are queued for stash — the stash step runs after the Vaal batch, releases the orb and Shift first, then Ctrl+LMB into stash.\r\n" +
            "• Single map: a broken result logs \"Broken map\" and stops.\r\n\r\n" +
            "Set the Vaal orb on the Orbs tab. If Vaal is not configured, corrupt is skipped.");

        public static GambleModeHelpSection DetailedCorruptedMaps() => new(
            "Already-corrupted maps",
            "If the copied map text ends with a Corrupted line (standard PoE clipboard format), no currency is used on that slot.\r\n\r\n" +
            "• Rules are evaluated normally (stats, exclude, include).\r\n" +
            "• Rules pass → slot is finished (map kept).\r\n" +
            "• Rules fail → queued for the stash batch at the end of the cycle (Ctrl+LMB after keys/orb are released).\r\n\r\n" +
            "Useful when the grid contains maps you already corrupted manually or from a previous session.");

        public static GambleModeHelpSection DetailedGridArea() => new(
            "Player inventory grid",
            "Bulk runs the player inventory: 12 columns by 5 rows (60 slots).\r\n\r\n" +
            "Sample two centers with the same Rec method:\r\n" +
            "1. First — center of the top-left slot.\r\n" +
            "2. Last — center of the bottom-right slot.\r\n\r\n" +
            "Those two points are the corners of the grid. The other 58 centers are spaced evenly between them, 11 gaps across and 4 gaps down. Each slot keeps the same proportion.");

        public static GambleModeHelpSection DetailedFirstCell() => new(
            "First cell",
            "Screen position of the center of the top-left inventory slot.\r\n\r\n" +
            "Click Rec next to First, then press the Position hotkey while the cursor is on that slot's center.");

        public static GambleModeHelpSection DetailedLastCell() => new(
            "Last cell",
            "Screen position of the center of the bottom-right inventory slot.\r\n\r\n" +
            "Click Rec next to Last, then press the Position hotkey while the cursor is on that slot's center. Same capture as First.\r\n\r\n" +
            "Last must sit to the right of and below First. The grid is always 12 by 5 between those two centers.");

        public static GambleModeHelpSection DetailedBrokenMapHighlight() => new(
            "Broken maps — Highlight mode",
            "When Broken is set to Highlight, failed maps are not stashed during the session.\r\n\r\n" +
            "After the bulk run finishes, a small transparent click-through overlay draws colored circles on each non-empty grid cell:\r\n" +
            "• Red — an exclude rule matched\r\n" +
            "• Amber — exclude passed, but the include rules missed or the map has fewer than 6 affixes\r\n" +
            "• Green — include rules passed and the map has exactly 6 affixes\r\n" +
            "• Cyan — include rules passed and the map has more than 6 affixes\r\n\r\n" +
            "The overlay only covers the grid area (not the full screen), passes mouse clicks to the game, and hides when PoE is not the foreground window. Stopping gamble also clears highlights.\r\n\r\n" +
            "With Stash mode instead, broken maps are sent to stash with Ctrl+LMB after the session.");

        public static GambleModeHelpSection DetailedTiming() => new(
            "Delay vs Refresh ms",
            "Two different timings control map gambling speed:\r\n\r\n" +
            "Settings → Gamble → Delay\r\n" +
            "• Pause between every input step: click down/up, key down/up, and mouse move.\r\n" +
            "• Applies to all gamble modes.\r\n\r\n" +
            "Gamble tab → Bulk panel → Refresh ms\r\n" +
            "• Extra wait after currency slams, orb drops, and modifier release before copying the map.\r\n" +
            "• Lets the client refresh tooltip text. Used by Map, Map Exalt, and Map T17 — including single-map runs (not only bulk inventory).\r\n" +
            "• If Refresh ms is 0, the bot uses max(50, Delay) instead.\r\n\r\n" +
            "How they relate: Delay sets the base click/key rhythm; Refresh ms is added on top wherever the bot needs fresh clipboard text or the game to settle after currency. " +
            "Both stack — a low Delay with a high Refresh ms can still feel slow after each slam.\r\n\r\n" +
            "Tuning (no network / input lag):\r\n" +
            "• Start with Delay 20 ms and Refresh ms 10 ms — feels fast and works well for many setups.\r\n" +
            "• You can lower both further if copy and orb placement stay reliable.\r\n" +
            "• Raise Delay if clicks or orbs miss; raise Refresh ms if copied map text is empty or stale.");
    }
}
