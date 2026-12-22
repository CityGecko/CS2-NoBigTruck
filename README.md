## Note on AI assistance
Parts of this mod were developed with the help of AI (Claude by Anthropic). All changes are reviewed and tested in the game by the author.

# No Big Truck evo (Cities: Skylines II)

Big trucks and semi-trailers stay away from buildings that cannot handle them - same idea as
No Big Truck / No Big Truck Revisited for Cities: Skylines, rebuilt from scratch for the CS2 entity system.

The spiritual successor of No Big Truck for Cities: Skylines. Many thanks to MacSergey, the original author, whose mod's legacy this one carries on in Cities: Skylines II.

Download: [Paradox Mods](https://mods.paradoxplaza.com/mods/173481/Windows) · Support: [Paradox Forum](https://forum.paradoxplaza.com/forum/threads/no-big-truck-evo-support.1956397/)

## Options
- **General**: main switch, reset of all options
- **How it works**: short help
- **Buildings**: which building kinds get trucks without trailer only, optional with a size limit
- **Support**: log files and test tools

The test tools are off by default and change nothing in the game. They write to
`%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\ModsData\NoBigTruck`:

- `trucks_*.tsv` - every delivery truck prefab: size class, capacity, goods, tractor/trailer
- `combos_*.tsv` - the truck combinations the game chooses from (truck + trailers)
- `goods_*.txt` - per good: is there a combination without large vehicles and trailers?
- `census_*.tsv` - counted new delivery trucks by source, target, target zone, lot size and size
  (button "Write truck count now")
- `stock_*.tsv` - stock of the companies, every 5 minutes while trucks are counted

## Build
Requires the Cities: Skylines II modding toolchain (installed from the game's options).

    .\build.ps1

The build deploys to `...\Cities Skylines II\Mods\NoBigTruck`.

## License
GNU General Public License v3 or later, see LICENSE. No code of the Cities: Skylines mods is used.

## Translations
Texts are in `NoBigTruck/Translations` (English source `en-EN.csv`, one file per language). They are maintained on
Crowdin in the project of No Big Truck Revisited (Cities: Skylines), see `crowdin.yml`. Texts with the same meaning
use the same English wording as No Big Truck Revisited, so existing translations are reused. Those translations
come from No Big Truck by MacSergey (MIT) and the Crowdin contributors of No Big Truck Revisited.

## Features to come
- Switch "no semi-trailers" on a single building (building info panel). Kept when the building levels up,
  because CS2 keeps the building and its lot and only exchanges the asset. Needs its own panel UI and must be
  stored in the save game - to be checked how a save behaves when the mod is removed afterwards.

## Changelog
See [CHANGELOG.md](CHANGELOG.md).

## Wiki
The wiki pages are kept in `docs/wiki` until the GitHub wiki exists:
[Which truck goes where?](docs/wiki/Building-Size.md)
