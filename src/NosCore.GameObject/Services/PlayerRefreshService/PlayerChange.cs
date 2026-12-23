//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.PlayerRefreshService;

// What changed about a player. PlayerRefreshService knows which windows show it.
[Flags]
public enum PlayerChange
{
    None = 0,
    Experience = 1 << 0,
    Level = 1 << 1,
    JobLevel = 1 << 2,
    ChampionLevel = 1 << 3,
    SpecialistLevel = 1 << 4,
    Class = 1 << 5,
    Gender = 1 << 6,
    Hair = 1 << 7,
    WornGear = 1 << 8,
}
