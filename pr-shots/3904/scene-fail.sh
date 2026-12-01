#!/bin/sh
# Tester level 50 on the time-space 1 stone (map 2, 109,92) with 30 Seeds of Power in MAIN.
export PGPASSWORD=password
Q="psql -h 127.0.0.1 -U postgres -d noscore -q -c"
$Q "delete from \"InventoryItemInstance\" where \"CharacterId\"=1 and \"Type\"=1"
a=72000000-0000-0000-0000-000000000001
$Q "delete from \"ItemInstance\" where \"Id\"='$a'"
$Q "insert into \"ItemInstance\" (\"Id\",\"Amount\",\"CharacterId\",\"Design\",\"DurabilityPoint\",\"ItemVNum\",\"Upgrade\",\"Rare\",\"Discriminator\") values ('$a',30,1,0,0,1012,0,0,'ItemInstance')"
$Q "insert into \"InventoryItemInstance\" (\"Id\",\"CharacterId\",\"ItemInstanceId\",\"Slot\",\"Type\") values ('$a',1,'$a',0,1)"
$Q "update \"Character\" set \"Level\"=50,\"Hp\"=20000,\"Mp\"=20000,\"Dignity\"=100,\"MapId\"=2,\"MapX\"=109,\"MapY\"=93 where \"CharacterId\"=1"
