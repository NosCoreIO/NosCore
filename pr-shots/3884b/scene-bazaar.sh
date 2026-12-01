#!/bin/bash
# Tester (1 000 000 gold, empty bags) on Chicken Farm Path (20,33) next to a NosBazaar NPC copy (MapNpc 90305 at 23,34);
# Buddy sells 10 Seeds of Power (1012) at 100 gold each.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -qAt -c "$1"; }
Q "delete from \"InventoryItemInstance\" where \"CharacterId\"=1; delete from \"BazaarItem\"; delete from \"ItemInstance\" where \"CharacterId\" in (1,2) and \"Id\" not in (select \"ItemInstanceId\" from \"InventoryItemInstance\")"
Q "update \"Character\" set \"Gold\"=1000000,\"MapId\"=2550,\"MapX\"=20,\"MapY\"=33,\"CurrentScriptId\"=null where \"CharacterId\"=1"
Q "delete from \"MapNpc\" where \"MapNpcId\"=90305"
Q "insert into \"MapNpc\" select 90305,\"Dialog\",\"Effect\",\"EffectDelay\",\"IsDisabled\",false,\"IsSitting\",2550,23,34,\"VNum\",\"Direction\" from \"MapNpc\" where \"MapNpcId\"=8209"
id=7b000000-0000-0000-0000-000000000001
Q "insert into \"ItemInstance\" (\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\") values ('$id',10,2,0,0,1012,0,0,'ItemInstance')"
Q "insert into \"BazaarItem\" (\"Amount\",\"DateStart\",\"Duration\",\"IsPackage\",\"ItemInstanceId\",\"MedalUsed\",\"Price\",\"SellerId\") values (10, now(), 24, false, '$id', false, 100, 2)"
