#!/bin/bash
# Tester on map 46 a few cells from the spot of go-to quest 3238 (172,60), story script 17 on its q_complete step 880.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -qAt -c "$1"; }
Q "delete from \"CharacterQuest\" where \"CharacterId\"=1"
Q "insert into \"CharacterQuest\"(\"Id\",\"CharacterId\",\"QuestId\") values ('7d000000-0000-0000-0000-000000003238',1,3238)"
Q "update \"Character\" set \"Level\"=90,\"MapId\"=46,\"MapX\"=166,\"MapY\"=60,\"CurrentScriptId\"=(select \"Id\" from \"Script\" where \"ScriptId\"=17 and \"ScriptStepId\"=880),\"Hp\"=99999,\"Mp\"=99999 where \"CharacterId\"=1"
