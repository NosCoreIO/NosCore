//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.GameObject.Infrastructure;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.ActProgressService
{
    // A character stands in the first chapter whose closing time-space it has not cleared. The chapter counts the
    // other time-spaces cleared, in any order; a chapter whose time-spaces are not known never closes.
    public sealed class ActProgressService(List<ActPartDto> actParts) : IActProgressService, ISingletonService
    {
        private readonly List<ActPartDto> _chapters = [.. actParts.OrderBy(p => p.ActId).ThenBy(p => p.ActPartNumber)];

        public RsfiPacket GenerateRsfi(IReadOnlySet<short>? completedTimeSpaces)
        {
            var chapter = _chapters.FirstOrDefault(c => !IsClosed(c, completedTimeSpaces)) ?? _chapters.LastOrDefault();
            if (chapter == null)
            {
                return new RsfiPacket { Act = 1, ActPart = 1 };
            }

            var toClose = (byte)Math.Max(0, (chapter.TimeSpaceCount ?? chapter.MaxTs) - 1);
            var cleared = chapter.FirstTimeSpaceId is { } first
                ? (byte)Enumerable.Range(first, toClose).Count(id => completedTimeSpaces?.Contains((short)id) == true)
                : (byte)0;
            return new RsfiPacket
            {
                Act = chapter.ActId,
                ActPart = chapter.ActPartNumber,
                Unknown1 = cleared,
                Unknown2 = toClose,
                Ts = cleared,
                TsMax = toClose
            };
        }

        private static bool IsClosed(ActPartDto chapter, IReadOnlySet<short>? completedTimeSpaces) =>
            chapter is { FirstTimeSpaceId: { } first, TimeSpaceCount: { } count }
            && completedTimeSpaces?.Contains((short)(first + count - 1)) == true;
    }
}
