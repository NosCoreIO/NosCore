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
        public const byte BasePartnerSlots = 3;
        public const int MaxPartnerSlots = 12;

        public static int PetSlots(this PlayerComponentBundle owner) =>
            owner.CharacterDto.MaxMateCount;

        public static int PartnerSlots(this PlayerComponentBundle owner) =>
            Math.Max((int)owner.CharacterDto.MaxPartnerCount, BasePartnerSlots);

        public static bool HasFreePetSlot(this PlayerComponentBundle owner) =>
            owner.Mates.Values.Count(s => s.MateType == MateType.Pet) < owner.PetSlots();

        public static bool HasFreePartnerSlot(this PlayerComponentBundle owner) =>
            owner.Mates.Values.Count(s => s.MateType == MateType.Partner) < owner.PartnerSlots();

        // The pet window shows one page of ten pets for each tenth, and the partner list its three
        // slots plus the extra ones; the first page and the three slots are implied.
        public static ScPStcPacket GenerateScPStc(this PlayerComponentBundle owner) => new()
        {
            ExtraPetPages = Math.Max(owner.PetSlots() / PetSlotsPerPage - 1, 0),
            ExtraPartnerSlots = (byte)(owner.PartnerSlots() - BasePartnerSlots)
        };
    }
}
