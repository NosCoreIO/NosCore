//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.RaidService
{
    // Who may join a raid team, and on what terms.
    public static class RaidRules
    {
        // Members above the level range may run the raid, but win no box and bring the team no life.
        public static bool IsAboveLevel(PlayerComponentBundle member, ScriptedInstance raid) =>
            member.Level > raid.EffectiveLevelMaximum;

        public static Game18NConstString? WornRefusal(ScriptedInstance raid, PlayerComponentBundle character) =>
            raid.Definition?.RequiredWorn is { } worn
            && character.Inventory.LoadBySlotAndType(EquipmentType.Amulet, NoscorePocketType.Wear)?.ItemInstance.ItemVNum != worn.VNum
                ? worn.Refusal
                : null;

        public static Game18NConstString? JoinRefusal(Group team, Group joinerGroup)
        {
            if (team.RaidRun != null)
            {
                return Game18NConstString.RaidAlreadyStarted;
            }

            if (joinerGroup.Raid != null)
            {
                return Game18NConstString.AlreadyMemberOfAnotherTeam;
            }

            if (joinerGroup.Count > 1)
            {
                return Game18NConstString.PartyMembersNotAllowedToBeTeamMembers;
            }

            var maximum = team.Raid?.Definition?.TeamSizeMaximum is > 0 and var size ? size : (byte)team.Type;
            return team.Count >= maximum ? Game18NConstString.TeamIsFull : null;
        }
    }
}
