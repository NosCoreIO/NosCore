//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Audit;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public sealed record PlayerActionLogFilter
    {
        // Matches the rows the character recorded and the rows naming them as the other party.
        public long? CharacterId { get; init; }

        public string? CharacterName { get; init; }

        public Instant? From { get; init; }

        // Exclusive.
        public Instant? To { get; init; }

        public IReadOnlyCollection<PlayerActionType>? Types { get; init; }

        public short? ItemVNum { get; init; }

        public Guid? ItemInstanceId { get; init; }

        public int Skip { get; init; }

        public int Take { get; init; } = PlayerActionLogSearch.DefaultPageSize;
    }
}
