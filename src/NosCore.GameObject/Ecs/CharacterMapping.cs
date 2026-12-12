//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;

namespace NosCore.GameObject.Ecs;

// The one place a character row meets the player's components, in both directions. The copy is
// generated from [RowMapping] on PlayerComponentBundle: a column with the same name as a bundle
// member needs nothing, and every column lives in a component, so a save writes the whole row.
public static class CharacterMapping
{
    public static void Load(CharacterDto row, PlayerComponentBundle player) => player.Load(row);

    public static CharacterDto Save(PlayerComponentBundle player) => player.ToCharacterDto();
}
