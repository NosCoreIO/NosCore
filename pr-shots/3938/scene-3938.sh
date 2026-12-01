#!/bin/sh
# Tester (Swordsman) and Buddy (made an Archer) each hold master points beside Victoria (dialog 9617) on Chicken Farm Path.
# Where the monthly reset column exists, Tester's last reset is put in the previous month and Buddy's now.
export PGPASSWORD=password
Q="psql -h 127.0.0.1 -U postgres -d noscore -q -c"
$Q "update \"Character\" set \"MapId\"=2550,\"MapX\"=20,\"MapY\"=33,\"MasterPoints\"=7,\"MasterTicket\"=2 where \"CharacterId\"=1"
$Q "update \"Character\" set \"MasterPoints\"=4,\"Class\"=2 where \"CharacterId\"=2"
$Q "delete from \"MapNpc\" where \"MapNpcId\"=990602"
$Q "insert into \"MapNpc\" (\"MapNpcId\",\"Dialog\",\"Effect\",\"EffectDelay\",\"IsDisabled\",\"IsMoving\",\"IsSitting\",\"MapId\",\"MapX\",\"MapY\",\"VNum\",\"Direction\") values (990602,9617,0,0,false,false,false,2550,17,33,2109,2)"
$Q "do \$\$ begin if exists (select 1 from information_schema.columns where table_name='Character' and column_name='MasterArenaResetAt') then update \"Character\" set \"MasterArenaResetAt\"='2026-11-15T12:00:00Z' where \"CharacterId\"=1; update \"Character\" set \"MasterArenaResetAt\"=now() where \"CharacterId\"=2; end if; end \$\$"
