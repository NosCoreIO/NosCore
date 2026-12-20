//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Components;

// A stone raised on an energy field; HiddenStoneVNum is the stone item, 0 on any other NPC.
public record struct HiddenTimeSpaceStoneComponent(short HiddenStoneVNum, long HiddenStoneOwnerId, string? HiddenStoneOwnerName);
