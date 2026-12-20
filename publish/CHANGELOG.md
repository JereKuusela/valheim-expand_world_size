- v1.49
  - Fixes compatibility issue with Riverheim mod (trees were missing outside the default world size).

- v1.48
  - Adds new setting to scale pole wobble with world size (defaults to false).
  - Fixes boiling water not matching Ashlands biome boundaries.

- v1.47
  - Adds shader fix for Deep North snow. Thanks Wubarrk, Radamanto, Pacifist and JPValheim!

- v1.46
  - Changes Ashlands related settings to be ignored when Expand World Data mod is active.

- v1.45
  - Adds delay to minimap generation until world settings have been received.
  - Adds safe guard for minimap size changing during generation.
  - Reworks the world refresh system to be shared with Expand World Data mod (no double refresh).

- v1.44
  - Settings are now saved to the world file. Config is overwritten on load.
  - Adds support for automatically extending the save system up to 65536 meters radius.
  - Adds a warning when the world is bigger than the save system supports.
  - Removes `Regenerate map` setting (map is always regenerated).

- v1.43
  - Adds compatibility with Valheim Performance Optimizations (VPO) for water scaling.
