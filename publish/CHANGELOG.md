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

- v1.42
  - Reupload.

- v1.41
  - Fixes index out of bounds error on smaller than default world size.
  - Fixes possible memory leak when minimap size is changed.
  - Optimizes minimap memory usage.
