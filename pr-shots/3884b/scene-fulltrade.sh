#!/bin/bash
# Tester (20,33) holds 10 Seeds of Power (1012) in Main slot 0; Buddy (22,33) on the same map has a Main pocket
# of 48 full stacks (999) of them, so the trade cannot fit.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -qAt -c "$1"; }
Q "delete from \"BazaarItem\"; delete from \"InventoryItemInstance\" where \"CharacterId\" in (1,2); delete from \"ItemInstance\" where \"CharacterId\" in (1,2)"
Q "delete from \"CharacterRelation\" where \"CharacterId\" in (1,2)"
Q "update \"Character\" set \"MapId\"=2550,\"MapX\"=20,\"MapY\"=33,\"CurrentScriptId\"=null,\"Gold\"=1000000 where \"CharacterId\"=1"
Q "update \"Character\" set \"MapId\"=2550,\"MapX\"=23,\"MapY\"=33,\"CurrentScriptId\"=null,\"Hp\"=2000,\"Mp\"=2000 where \"CharacterId\"=2"
Q "insert into \"ItemInstance\" (\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\") values ('7c000000-0000-0000-0000-000000000100',10,1,0,0,1012,0,0,'ItemInstance')"
Q "insert into \"InventoryItemInstance\"(\"Id\",\"CharacterId\",\"ItemInstanceId\",\"Slot\",\"Type\") values ('7c000000-0000-0000-0000-000000000100',1,'7c000000-0000-0000-0000-000000000100',0,1)"
for i in $(seq 0 47); do id=$(printf '7c000000-0000-0000-0000-%012d' $i)
Q "insert into \"ItemInstance\" (\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\") values ('$id',999,2,0,0,1012,0,0,'ItemInstance')"
Q "insert into \"InventoryItemInstance\"(\"Id\",\"CharacterId\",\"ItemInstanceId\",\"Slot\",\"Type\") values ('$id',2,'$id',$i,1)"
done
