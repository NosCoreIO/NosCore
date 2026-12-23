//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Audit;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace NosCore.WebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/v1/player-actions")]
    public class PlayerActionLogController(IPlayerActionLogSearch search, IDao<AccountDto, long> accountDao)
        : Controller
    {
        private const AuthorityType RequiredAuthority = AuthorityType.GameMaster;

        [HttpGet]
        public async Task<IActionResult> SearchAsync([FromQuery] PlayerActionLogQuery query)
        {
            // Read from the database rather than the token, so a demotion takes effect before the token expires.
            var accountName = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var account = accountName == null ? null : await accountDao.FirstOrDefaultAsync(a => a.Name == accountName);
            if (account == null || account.Authority < RequiredAuthority)
            {
                return Forbid();
            }

            var entries = await search.SearchAsync(new PlayerActionLogFilter
            {
                CharacterId = query.CharacterId,
                CharacterName = query.CharacterName,
                From = query.From is { } from ? Instant.FromDateTimeOffset(from) : null,
                To = query.To is { } to ? Instant.FromDateTimeOffset(to) : null,
                Types = query.Type,
                ItemVNum = query.ItemVNum,
                ItemInstanceId = query.ItemInstanceId,
                Skip = query.Skip,
                Take = query.Take ?? PlayerActionLogSearch.DefaultPageSize
            });

            return Ok(entries.Select(PlayerActionLogRow.From).ToList());
        }
    }

    public class PlayerActionLogQuery
    {
        public long? CharacterId { get; set; }

        public string? CharacterName { get; set; }

        public DateTimeOffset? From { get; set; }

        public DateTimeOffset? To { get; set; }

        public List<PlayerActionType>? Type { get; set; }

        public short? ItemVNum { get; set; }

        public Guid? ItemInstanceId { get; set; }

        public int Skip { get; set; }

        public int? Take { get; set; }
    }

    public sealed record PlayerActionLogRow(
        long Id,
        DateTimeOffset Time,
        PlayerActionType Action,
        long CharacterId,
        string? CharacterName,
        long? OtherCharacterId,
        string? OtherCharacterName,
        short MapId,
        short? ItemVNum,
        Guid? ItemInstanceId,
        short? Amount,
        long? Gold,
        string? Command,
        UpgradePacketType? UpgradeKind,
        WarehouseType? Warehouse)
    {
        public static PlayerActionLogRow From(PlayerActionLogEntry entry)
        {
            var a = entry.Action;
            return new PlayerActionLogRow(a.PlayerActionLogId, a.Time.ToDateTimeOffset(), a.PlayerActionType,
                a.CharacterId, entry.CharacterName, a.OtherCharacterId, entry.OtherCharacterName, a.MapId,
                a.ItemVNum, a.ItemInstanceId, a.Amount, a.Gold, a.Command, a.UpgradeKind, a.Warehouse);
        }
    }
}
