#!/bin/bash
# Tester on Chicken Farm Path (20,33) with one pet (Baby Dander 24, level 20) in the team.
export PGPASSWORD=password
Q() { psql -h 127.0.0.1 -U postgres -d noscore -qAt -c "$1"; }
Q "delete from \"Mate\" where \"CharacterId\"=1"
Q "insert into \"Mate\" (\"Attack\",\"CanPickUp\",\"CharacterId\",\"Defence\",\"Direction\",\"Experience\",\"Hp\",\"IsSummonable\",\"IsTeamMember\",\"Level\",\"Loyalty\",\"MapX\",\"MapY\",\"MateType\",\"Mp\",\"Name\",\"VNum\",\"Skin\",\"StarRating\") values (0,false,1,0,2,0,5000,false,true,20,3000,5,8,1,200,null,24,0,0)"
Q "update \"Character\" set \"MapId\"=2550,\"MapX\"=20,\"MapY\"=33,\"CurrentScriptId\"=null where \"CharacterId\"=1"
