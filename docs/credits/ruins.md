# Credits: ruins

Models `RuinChapel`, `RuinHouse`, `RuinWall`, `RuinArch`, `RadioTower`, `CampOld`, `Rowboat`, `Oar`, `Signpost`, `Well`,
`BridgeSmall`, `StoneCircle`, the leaf picture `RuinsLeaves.png` and the plans `PlanRuinChapel.json`, `PlanRuinHouse.json`,
`PlanRadioTower.json`, `PlanBridgeSmall.json`.

All made by our own scripts in `tools/models/ruins/`. No outside file, picture or measurement was used.
`geo.py`, `walk.py` and the export in `build.py` come from our own `tools/models/cabin/`; `leaves.py` from our own
`tools/models/trees/leaves.py`.

## For the game code
- `hole` in `PlanRuinHouse.json` (cellar) and `PlanBridgeSmall.json` (stream) is where the ground must be cut out, as for caves.
- Nobody can fall: the walking check treats a drop of more than 0.7 m as closed. The radio tower has rails in its plan.
