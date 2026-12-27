//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.EngagementService
{
    // What a player can be busy with. When several stand in the way, the first one here gives the answer.
    public enum Engagement : byte
    {
        InInstance,
        InMiniland,
        InArena,
        Fallen,
        InRaidTeam,
        KeepingShop,
        Trading,
        FightingArenaMatch,
        WaitingForArenaMatch,
        SignedUpForMiniGame,
        SignedUpForBattle,
        InParty,
    }
}
