#!/bin/bash
# Tester: level 30 Swordsman on Chicken Farm Path (20,33) wearing the Warrior card (901) at SP level 20 and a Short Sword.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -q -c "$1"; }
Q "delete from \"InventoryItemInstance\" where \"CharacterId\"=1; delete from \"ItemInstance\" where \"CharacterId\"=1"
SP=66000000-0000-0000-0000-000000000901; SW=66000000-0000-0000-0000-000000000021
Q "insert into \"ItemInstance\"(\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\",\"SpLevel\",\"Xp\",\"BoundCharacterId\") values ('$SP',1,1,0,0,901,0,0,'SpecialistInstance',20,0,1)"
Q "insert into \"ItemInstance\"(\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\") values ('$SW',1,1,0,0,21,5,3,'WearableInstance')"
Q "insert into \"InventoryItemInstance\"(\"Id\",\"CharacterId\",\"ItemInstanceId\",\"Slot\",\"Type\") values ('$SP',1,'$SP',12,8),('$SW',1,'$SW',0,8)"
Q "update \"Character\" set \"Class\"=1,\"Level\"=30,\"JobLevel\"=20,\"Reput\"=50000,\"SpPoint\"=10000,\"SpAdditionPoint\"=0,\"Hp\"=2000,\"Mp\"=2000,\"MapId\"=2550,\"MapX\"=20,\"MapY\"=33,\"CurrentScriptId\"=null where \"CharacterId\"=1"
