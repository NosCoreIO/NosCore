#!/bin/bash
# Tester (level 90, 6 396 152 gold) on map 2586 next to NPC 328 (14,27) with story quest 3280 (hand 100 000 gold to 328) open.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -qAt -c "$1"; }
Q "delete from \"CharacterQuest\" where \"CharacterId\"=1"
Q "insert into \"CharacterQuest\"(\"Id\",\"CharacterId\",\"QuestId\") values ('7d000000-0000-0000-0000-000000003280',1,3280)"
Q "update \"Character\" set \"Level\"=90,\"Gold\"=6396152,\"MapId\"=2586,\"MapX\"=14,\"MapY\"=29,\"CurrentScriptId\"=null,\"Hp\"=99999,\"Mp\"=99999 where \"CharacterId\"=1"
