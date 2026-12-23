# What a change to a player refreshes

Generated from the code by `PlayerRefreshTests`. Code that changes one of these tells `PlayerRefreshService`
what changed, and the service sends every packet of that row, to the people each column names.

| Change | The player | Everyone on the map | The others on the map | The party | The family |
|---|---|---|---|---|---|
| Experience | lev |  |  |  |  |
| Level | stat, st, sc, lev, pinit, pst |  |  | pinit, pst | FamilyMemberLevelData |
| JobLevel | stat, st, sc, lev |  |  |  |  |
| ChampionLevel | stat, st, sc, lev, pinit, pst |  |  | pinit, pst | FamilyMemberLevelData |
| SpecialistLevel | stat, st, sc, lev |  |  |  |  |
| Class | stat, sc, lev | eq | in |  |  |
| Gender | eq, p_sex |  | in |  |  |
| Hair | eq |  | in |  |  |
| WornGear | equip, sc | eq |  |  |  |
