//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using NodaTime;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Core.I18N;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Shared.Enumerations;
using FamilyQuestKind = NosCore.Packets.Enumerations.FamilyQuestKind;
using FamilyQuestState = NosCore.Packets.Enumerations.FamilyQuestState;
using FamilyRewardState = NosCore.Packets.Enumerations.FamilyRewardState;
using FamilyRankingType = NosCore.Packets.Enumerations.FamilyRankingType;
using FamilyRankingTypeExtensions = NosCore.Packets.Enumerations.FamilyRankingTypeExtensions;
using Game18NConstString = NosCore.Packets.Enumerations.Game18NConstString;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService;

public static class FamilyPackets
{
    // The one reward whose remaining time the client shows, whichever booster was used.
    private const short ExperienceBoosterReward = 9757;

    public static GidxPacket GenerateGidx(this PlayerComponentBundle player)
    {
        var family = player.Family;
        return new GidxPacket
        {
            VisualType = VisualType.Player,
            VisualId = player.VisualId,
            FamilyId = family?.FamilyId,
            FamilyRank = player.FamilyRank(),
            FamilyName = family?.Name,
            FamilyLevel = family?.FamilyLevel ?? 0,
            // Without the three icon flags the client draws a stray string after the tag.
            // Without a family the client takes the first icon for the family id and keeps the old family in its window.
            FamilyIcons = family == null ? [] : [0, 0, 0]
        };
    }

    // The client draws the rank after the family's name from its own text.
    public static Game18NConstString? FamilyRank(this PlayerComponentBundle player) =>
        player.Family?.AuthorityOf(player.CharacterId) switch
        {
            null => null,
            FamilyAuthority.Head => Game18NConstString.Familyhead,
            FamilyAuthority.Assistant => Game18NConstString.Familydeputy,
            FamilyAuthority.Manager => Game18NConstString.Familykeeper,
            _ => Game18NConstString.Member
        };

    public static FmiPacket? GenerateFmi(this PlayerComponentBundle player)
    {
        var family = player.Family;
        if (family == null)
        {
            return null;
        }

        return new FmiPacket
        {
            Entries = family.Quests.Select(s => (FmiSubPacket?)new FmiSubPacket
            {
                Kind = s.Quest.Kind,
                QuestId = s.Quest.QuestId,
                State = s.Progress.CompletedAt == null ? FamilyQuestState.InProgress : FamilyQuestState.Completed,
                Value = s.Progress.CompletedAt is { } completedAt ? CompletionDate(completedAt) : s.Progress.Progress,
                TotalCompletions = s.Quest.Kind == FamilyQuestKind.Mission ? s.Progress.TotalCompletions : 0
            }).ToList()
        };
    }

    public static FmpPacket? GenerateFmp(this PlayerComponentBundle player, Instant now)
    {
        if (player.Family is not { } family)
        {
            return null;
        }

        var entries = family.ActiveRewards
            .Select(s => (FmpSubPacket?)new FmpSubPacket { ItemVNum = s, Value = (short)FamilyRewardState.Active })
            .ToList();
        if (player.StaticBonusList.FirstOrDefault(s => s.StaticBonusType == StaticBonusType.FamilyExperienceBooster)?.DateEnd is { } end && end > now)
        {
            entries.Add(new FmpSubPacket { ItemVNum = ExperienceBoosterReward, Value = (short)Math.Min((end - now).TotalHours, short.MaxValue) });
        }

        return new FmpPacket { Entries = entries };
    }

    private static int CompletionDate(Instant completedAt)
    {
        var date = ServerCalendar.Local.DayOf(completedAt);
        return date.Year * 10000 + date.Month * 100 + date.Day;
    }

    public static GInfoPacket? GenerateGInfo(this PlayerComponentBundle player,
        IFamilyExperienceService familyExperienceService)
    {
        var family = player.Family;
        if (family == null)
        {
            return null;
        }

        return new GInfoPacket
        {
            FamilyName = family.Name,
            CharacterName = family.HeadCharacterName,
            FamilyHeadGenderType = family.FamilyHeadGender,
            FamilyLevel = family.FamilyLevel,
            FamilyXp = family.FamilyExperience,
            MaxFamilyXp = familyExperienceService.GetFamilyExperience(family.FamilyLevel),
            MembersCount = (ushort)family.Members.Count,
            MembersCapacity = family.MaxSize,
            CharacterFamilyAuthority = (Packets.Enumerations.FamilyAuthority)family.AuthorityOf(player.CharacterId),
            FamilyManagerCanInvit = family.ManagerCanInvite,
            FamilyManagerCanNotice = family.ManagerCanNotice,
            FamilyManagerCanShout = family.ManagerCanShout,
            FamilyManagerCanGetHistory = family.ManagerCanGetHistory,
            FamilyManagerAuthorityType = family.ManagerAuthorityType,
            FamilyMemberCanGetHistory = family.MemberCanGetHistory,
            FamilyMemberAuthorityType = family.MemberAuthorityType,
            FamilyMessage = family.FamilyMessage
        };
    }

    // A member playing on this channel may have levelled since the database row was last saved.
    public static GmbrPacket GenerateGmbr(this Family family, IEnumerable<CharacterDto> characters,
        IReadOnlySet<long> connectedCharacterIds, Func<long, PlayerComponentBundle?> playing, Instant now)
    {
        var byId = characters.ToDictionary(s => s.CharacterId);
        return new GmbrPacket
        {
            Members = family.Members
                .Where(s => byId.ContainsKey(s.CharacterId))
                .Select(member =>
                {
                    var character = byId[member.CharacterId];
                    var live = playing(member.CharacterId);
                    return (GmbrSubPacket?)new GmbrSubPacket
                    {
                        CharacterId = member.CharacterId,
                        JoinedAt = member.JoinedAt is { } joinedAt ? HourOf(joinedAt) : 0,
                        Name = character.Name,
                        Level = live?.Level ?? character.Level,
                        Class = live?.Class ?? character.Class,
                        Authority = (Packets.Enumerations.FamilyAuthority)member.Authority,
                        Rank = (Packets.Enumerations.FamilyMemberRank)member.Rank,
                        IsConnected = connectedCharacterIds.Contains(member.CharacterId),
                        HeroLevel = live?.HeroLevel ?? character.HeroLevel,
                        HoursOffline = character.LastOnlineAt is { } lastOnlineAt ? (int)(now - lastOnlineAt).TotalHours : -1
                    };
                }).ToList()
        };
    }

    private static int HourOf(Instant instant)
    {
        var local = ServerCalendar.Local.At(instant);
        return local.Year % 100 * 1_000_000 + local.Month * 10_000 + local.Day * 100 + local.Hour;
    }

    public static GmsgPacket GenerateGmsg(this Family family) => new()
    {
        Entries = family.Members
            .Select(s => (GmsgSubPacket?)new GmsgSubPacket { CharacterId = s.CharacterId, Message = s.DailyMessage })
            .ToList()
    };

    public static GexpPacket GenerateGexp(this Family family) => new()
    {
        Entries = family.Members
            .Select(s => (GexpSubPacket?)new GexpSubPacket { CharacterId = s.CharacterId, Experience = s.Experience })
            .ToList()
    };

    public static GhisPacket GenerateGhis(this IEnumerable<FamilyLogDto> history, Instant now) => new()
    {
        Entries = history.Select(s => (GhisSubPacket?)new GhisSubPacket
        {
            Type = s.FamilyLogType == FamilyLogType.MissionCompleted
                ? Packets.Enumerations.FamilyLogType.MissionCompleted
                : (Packets.Enumerations.FamilyLogType)s.FamilyLogType,
            FirstArgument = s.FirstArgument,
            SecondArgument = s.SecondArgument,
            ThirdArgument = s.ThirdArgument,
            FourthArgument = s.FourthArgument,
            HoursAgo = (int)(now - s.Timestamp).TotalHours
        }).ToList()
    };

    public static FrankStcPacket GenerateFrank(this IEnumerable<FamilyRankingEntry> ranking, FamilyRankingType type) => new()
    {
        Type = FamilyRankingTypeExtensions.Tab(type),
        Entries = ranking.Select(s => (FrankStcSubPacket?)new FrankStcSubPacket
        {
            Rank = s.Rank,
            FamilyName = s.FamilyName,
            FamilyLevel = s.FamilyLevel,
            Value = s.Value
        }).ToList()
    };
}
