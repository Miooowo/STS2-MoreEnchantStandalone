发布日期：2026-07-19

## Added
- RitsuLib settings: “Allow only these enchantments” whitelist (match by ID / English / Chinese title) and per-enchantment blacklist toggles for the random pool.
- Scorching enchantment icon (thanks to 贝利亚老登).

## Changed
- Chimera Strike title: in Chinese, if the card name already contains “打击”, append only “击” instead of another “打击”.

## Fixed
- Migrated card play destination overrides to `ModifyCardPlayResultLocation` (`CardLocation`) for the latest game API.
- Missing or corrupted enchantment icons now fall back to a safe texture, and invalid-icon candidates are skipped from the random pool, so starting-deck enchants no longer blank the deck view / card inspect UI.
