# Expand World Size

Allows configuring the world size and altitude settings.

Always back up your world before making any changes!

Install on all clients and on the server (modding [guide](https://youtu.be/L9ljm2eKLrk)).

## Configuration

Settings are automatically reloaded (consider using [Configuration manager](https://valheim.hexium.gg/mods/Azumatt/Official_BepInEx_ConfigurationManager)). This can lead to weird behavior so it's recommended to make a fresh world after you are done configuring.

Note: Pay extra attention when loading old worlds. Certain configurations can modify the terrain significantly and destroy your buildings.

Note: Minimap is generated as a background task. This is indicated by a small `Loading` text on the upper right corner. This can be disabled in the config and manually done with the command `ew_map`.

Note: Old configuration from Expand World is automatically migrated to this mod.

## World size

The size can be increased by changing the `World radius` and `World edge size` settings. The total size is sum of these (default is 10000 + 500 = 10500 meters). Usually there is no need to change the edge size.

The world can be stretched with `Stretch world` setting. This can be used to keep the same world but islands and oceans are just bigger. This will also make biomes bigger which can be further tweaked with `Stretch biomes` setting (for example using 0.5 biome stretch with 2 world stretch).

The amount of locations (like boss altars) can be changed with `Locations` setting. This can significantly increase the initial world generation time (especially when the game fails to place most locations). If changing this on existing worlds, use `genloc` command to distribute unplaced locations.

Note: 2x world radius means 4x world area. So for 20000 radius you would need 4x locations and for 40000 radius you would need 16x locations.

Note: If the game fails to place the spawn altar (for example if no Meadows), then it is forcefully placed at the middle of the map. With bad luck, this can be underwater.

### Per-world settings and save system

The settings are saved to the world file. When a world is loaded, its settings are applied to the config, so loading different worlds always uses the matching settings. New worlds use whatever is in the config. Worlds without saved settings (created before this feature) keep using the current config, and the settings are saved to the world on the next save. Only non-default values are stored.

Valheim saves the world in chunks of 8x8 zones (512x512 zones in total), which only covers a radius of 16384 meters. Everything beyond is saved to a single chunk which causes massive lag. The save grid is automatically made bigger when needed (up to 2048x2048 zones which is 65536 meters radius). A warning is logged when the world size is past 65536 meters.

The save is automatically converted when the world is loaded and the world size doesn't match the save (both directions). Old chunk files are removed on the next load. Always back up your world first.

Note: Don't load or save a world bigger than 16384 meters without this mod. Objects can end up duplicated.

## World map

The map granularity (meters per pixel) automatically scales to match the world size. This can be manually changed by setting the `Minimap pixel size` to a non-zero value (1 is the default granularity), but is not recommended.

The map size itself can be changed with `Minimap size` setting to improve the granularity. However this significantly increases how long it takes to generate the world map.

Example generation times:

- Default: 15 seconds.
- 2 size: 1 minute.
- 4 size: 4 minutes.
- 8 size: 16 minutes.
- 16 size: 1 hour.

Note: Changing `Minimap size` also resets explored areas.

## Altitude

For the altitude, there are two settings: `Altitude delta` and `Altitude multiplier`. The multiplier multiplies the distance to the water level (by default at 30 meters). So increasing the multiplier will make water more deeper and other terrain higher. The delta directly affects the altitude. For example positive values will make the underwater terrain more shallow.

The formula is: `water level + (altitude - water level) * multiplier + delta`.

Note: Altitude affects biome distribution. For example increasing the altitude will cause more mountains.

Note: Altitude based snow is hard coded and can't be changed.

The final water depth can be multiplied with `Water depth multiplier`.

Amount of forest can be changed with `Forest multiplier`.

## Ashlands & Deep North

Ashlands and Deep North have special terrain features that can be modified in the config.

Terrain is lowered before Ashland and Deep North to make Ocean appear. This can be disabled with settings "Ashlands gap" and "Deep North gap".

Ashlands terrain is limited by the position. This can be fully disabled with setting "Restrict Ashlands position" or modified with settings "Ashlands length restriction" and "Ashlands width restriction".

Note: These settings are ignored by Expand World Size when Expand World Data is installed. Configure them in Expand World Data instead.

## Ashlands water color

Ashlands has a different water color than other biomes. Normally this is hardcoded which doesn't work when expanding the world size.

Setting "Fix water color" is enabled by default. This makes the color automatically update based on the current biome. This setting should be disabled if some other mod like Expand World Data is also changing the water color.

Setting "Remove Ashlands water" removes the red water completely. However the red Ashlands water still causes the water have a red tint on it. This setting should be more compatible with other mods and have a slightly better performance.

## Seeds

The layout of the world is [pre-determined](https://www.reddit.com/r/valheim/comments/qere7a/the_world_map/), and each world is just a snapshot of it.

The world can be manually moved in this layout with `Offset X` (to west) and `Offset Y` (to south) settings.

For example x = 0 and y = 0 would move the world center to the center of the big map. Similarly x = -20000 and y = 0 would move it to the edge of the big map.

Command `ew_seeds` prints the default offset and other seeds of the world.

Each biome adds some height variation on top of the base altitude. This can be controlled with `Height variation seed` setting.

The whole seed can be replaced with `Seed` setting. This gets permanently saved to the save file.
