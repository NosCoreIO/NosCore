//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace NosCore.GameObject.Ecs.Components;

public record struct PlayerSocialComponent(
    ConcurrentDictionary<long, GroupInvitation> GroupRequestCharacterIds,
    Guid GroupMembershipId,
    Instant? LastGroupRequest,
    Family? Family,
    ConcurrentDictionary<long, long> FamilyRequestCharacterIds,
    ConcurrentDictionary<long, long> MinilandInviteCharacterIds,
    ConcurrentDictionary<long, Guid> TimeSpaceInviteRooms,
    ConcurrentDictionary<long, Instant> ExchangeRequestCharacterIds,
    Instant? LastExchangeRequest,
    Dictionary<(InviteType Type, long TargetId), Instant> LastInvites,
    ConcurrentDictionary<long, long> MarriageProposalCharacterIds,
    ConcurrentDictionary<long, long> ReturnPointShareCharacterIds,
    ConcurrentDictionary<long, bool> ListedMailIds,
    ExchangeData? Exchange = null,
    IReadOnlyList<CharacterRelationStatus>? Blacklist = null,
    long? SpouseId = null,
    Instant? FamilyLeaveAskedAt = null);
