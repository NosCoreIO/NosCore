#!/bin/sh
# Tester level 90, champion level ${HERO:-30}, beside a Land of Life entrance NPC (dialog 552, MapNpc 990601) on Chicken Farm Path.
# The entrance's trip to the Land of Life (n_run 151, map 2750) has no row in the parsed data, so one is added by hand.
export PGPASSWORD=password
Q="psql -h 127.0.0.1 -U postgres -d noscore -q -c"
$Q "update \"Character\" set \"Level\"=90,\"HeroLevel\"=${HERO:-30},\"Hp\"=20000,\"MapId\"=2550,\"MapX\"=20,\"MapY\"=33 where \"CharacterId\"=1"
$Q "delete from \"Teleporter\" where \"TeleporterId\"=32001; delete from \"MapNpc\" where \"MapNpcId\"=990601"
$Q "insert into \"MapNpc\" (\"MapNpcId\",\"Dialog\",\"Effect\",\"EffectDelay\",\"IsDisabled\",\"IsMoving\",\"IsSitting\",\"MapId\",\"MapX\",\"MapY\",\"VNum\",\"Direction\") values (990601,552,0,0,false,false,false,2550,17,33,${NPCV:-305},2)"
$Q "insert into \"Teleporter\" (\"TeleporterId\",\"Index\",\"Type\",\"MapId\",\"MapNpcId\",\"MapX\",\"MapY\",\"Runner\",\"Fare\",\"MinimumHeroLevel\") values (32001,0,0,2750,990601,121,122,151,0,30)"
