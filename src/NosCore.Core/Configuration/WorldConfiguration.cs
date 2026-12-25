//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Core.Configuration
{
    public class WorldConfiguration : ServerConfiguration
    {
        [Required]
        public required WebApiConfiguration MasterCommunication { get; set; }

        [Required]
        public required SqlConnectionConfiguration Database { get; set; }

        [Range(1, short.MaxValue)]
        public short ConnectedAccountLimit { get; set; }

        public byte ServerId { get; set; }

#pragma warning disable CA2227 // Collection properties should be read only
        // The lines of the notice board the client shows on entering the game, at most ten.
        [MaxLength(10)]
        public List<string> NoticeBoard { get; set; } = new();
#pragma warning restore CA2227 // Collection properties should be read only

        public bool SceneOnCreate { get; set; }

        public string? DisplayHost { get; set; }

        public int? DisplayPort { get; set; }

        public bool StartInMaintenance { get; set; }

        // This world is the Act 4 channel: it hosts Glacernon and stays out of the channel list.
        public bool Act4Channel { get; set; }

        // End-to-end tests only: the clock can be moved forward from standard input.
        public bool TestClock { get; set; }

        [Required]
        public string? ServerName { get; set; }

        public short MaxItemAmount { get; set; }

        public byte BackpackSize { get; set; }

        // The Etc pocket is this much larger than Main and Equipment.
        public byte EtcAdditionalSlots { get; set; } = 36;

#pragma warning disable CA2227 // Collection properties should be read only
        // Main, Equipment and Etc take BackpackSize instead.
        public Dictionary<NoscorePocketType, byte> PocketSizes { get; set; } = new()
        {
            [NoscorePocketType.Miniland] = 50,
            [NoscorePocketType.Specialist] = 45,
            [NoscorePocketType.Costume] = 60,
            [NoscorePocketType.Mount] = 20,
            [NoscorePocketType.Raid] = 49,
        };
#pragma warning restore CA2227 // Collection properties should be read only

        // A box was seen full at 20 parcels, but it may already have held one or two when counting began.
        public byte ParcelBoxSize { get; set; } = 20;

        public long MaxGoldAmount { get; set; }

        public long MaxBankGoldAmount { get; set; }

        public int MaxSpPoints { get; set; }

        public int MaxAdditionalSpPoints { get; set; }

        public bool AllClassAvailableOnCreate { get; set; }

        // How long one instance script trigger, or one of its effects, may take before the run is
        // failed and its players sent back.
        public TimeSpan InstanceScriptTimeout { get; set; } = TimeSpan.FromSeconds(30);

#pragma warning disable CA2227 // Collection properties should be read only
        public Dictionary<string, Dictionary<StarterOrigin, List<BasicEquipment>>> BasicEquipments { get; set; } = new();

        public Dictionary<string, Dictionary<StarterOrigin, List<short>>> BasicSkills { get; set; } = new();

        public Dictionary<string, Dictionary<StarterOrigin, StartingStory>> StartingStories { get; set; } = new();

        public List<ScheduledEventConfiguration> Events { get; set; } = new();

#pragma warning restore CA2227 // Collection properties should be read only

        // A Martial Artist starts at level 81 whether or not every class is open.
        public StarterOrigin CreationOrigin(CharacterClassType characterClass) => characterClass switch
        {
            CharacterClassType.Adventurer => StarterOrigin.CreateAndUpgrade,
            CharacterClassType.MartialArtist => StarterOrigin.Create56,
            _ => AllClassAvailableOnCreate ? StarterOrigin.Create81 : StarterOrigin.Create56,
        };

        public StartingStory? CreationStory(CharacterClassType characterClass) =>
            StartingStories.GetValueOrDefault(characterClass.ToString())?.GetValueOrDefault(CreationOrigin(characterClass));
    }

    public enum StarterOrigin : byte
    {
        CreateAndUpgrade,
        Create56,
        Create81
    }

    public class StartingStory
    {
        public byte Chapter { get; set; }

        public List<short> Quests { get; set; } = [];

        // Null leaves the character at the default place of Act 1.
        public StartingPlace? Place { get; set; }

        public long Reputation { get; set; }

        public bool ClearsTimeSpacesBelowLevel { get; set; }
    }

    public class StartingPlace
    {
        public short MapId { get; set; }

        public short MinX { get; set; }

        public short MaxX { get; set; }

        public short MinY { get; set; }

        public short MaxY { get; set; }
    }

    public class BasicEquipment
    {
        public short VNum { get; set; }

        public short Amount { get; set; }

        public NoscorePocketType NoscorePocketType { get; set; }

        public sbyte Rare { get; set; }

        public byte Upgrade { get; set; }

        // Specialist cards only; 0 leaves the card at its first level.
        public byte SpLevel { get; set; }

        public bool IsLimited { get; set; }

        public bool IsBound { get; set; }
    }
}
