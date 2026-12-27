//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.DataAttributes;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ClientMapType = NosCore.Packets.Enumerations.MapType;

namespace NosCore.Database.Entities
{
    [StaticMetaData(LoadedMessage = LogLanguageKey.MAPS_LOADED, EmptyMessage = LogLanguageKey.NO_MAP)]
    public class Map : IStaticEntity
    {
        public Map()
        {
            Character = new HashSet<Character>();
            Drops = new HashSet<Drop>();
            MapMonster = new HashSet<MapMonster>();
            MapNpc = new HashSet<MapNpc>();
            Portal = new HashSet<Portal>();
            Portal1 = new HashSet<Portal>();
            ScriptedInstance = new HashSet<ScriptedInstance>();
            Teleporter = new HashSet<Teleporter>();
            MapTypeMap = new HashSet<MapTypeMap>();
            Respawn = new HashSet<Respawn>();
            RespawnMapType = new HashSet<RespawnMapType>();
        }

        // The client refuses miniland signposts outside NosVille.
        public bool AllowsSignposts { get; set; }

        public ArenaType Arena { get; set; }

        public virtual ICollection<Character> Character { get; set; }

        public required byte[] Data { get; set; }

        public virtual ICollection<Drop> Drops { get; set; }

        // The map whose grid the client loads for this one, when the server shows a grid under several
        // ids, each its own map with its own NPCs (the soulstone rooms 2107 and 2112 share grid 2107).
        // The at packet names the grid, c_map names this map. Empty for a map with its own grid.
        public short? GridMapId { get; set; }

        // The champion levels the area lets in. Without a maximum, anyone from the minimum up.
        public byte MinimumHeroLevel { get; set; }

        public byte? MaximumHeroLevel { get; set; }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short MapId { get; set; }

        public virtual ICollection<MapMonster> MapMonster { get; set; }

        public virtual ICollection<MapNpc> MapNpc { get; set; }

        public ClientMapType MapType { get; set; }

        public virtual ICollection<MapTypeMap> MapTypeMap { get; set; }

        public int Music { get; set; }

        [Required]
        [MaxLength(255)]
        [I18NKey(typeof(I18NMapIdData))]
        public required string Name { get; set; }

        public virtual ICollection<Portal> Portal { get; set; }

        public virtual ICollection<Portal> Portal1 { get; set; }

        public virtual ICollection<Respawn> Respawn { get; set; }

        public virtual ICollection<RespawnMapType> RespawnMapType { get; set; }

        public virtual ICollection<ScriptedInstance> ScriptedInstance { get; set; }

        public bool ShopAllowed { get; set; }

        public virtual ICollection<Teleporter> Teleporter { get; set; }
    }
}
