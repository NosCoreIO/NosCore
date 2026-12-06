//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Data.Enumerations.Character;
using NosCore.Packets.ServerPackets.Specialists;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class MateSlotExtensions
    {
        public const int PetSlotsPerPage = 10;
        public const int MaxPetSlots = 200;

        public static int PetSlots(this PlayerComponentBundle owner) =>
            owner.CharacterDto.MaxMateCount;

        public static bool HasFreePetSlot(this PlayerComponentBundle owner) =>
            owner.Mates.Values.Count(s => s.MateType == MateType.Pet) < owner.PetSlots();

        // The pet window shows one page of ten pets for each tenth; the first page is implied.
        public static ScPStcPacket GenerateScPStc(this PlayerComponentBundle owner) => new()
        {
            MaxMateCountTenths = Math.Max(owner.PetSlots() / PetSlotsPerPage - 1, 0)
        };
    }
}
