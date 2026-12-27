//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.BattleService.Model;

// What the cards an entity holds do to its hits of one element.
public readonly record struct ElementBoost(int Points, int Percent, bool IsNullified);

public readonly record struct ElementBoosts(ElementBoost Fire, ElementBoost Water, ElementBoost Light, ElementBoost Dark)
{
    public ElementBoost Of(byte element) => element switch
    {
        1 => Fire,
        2 => Water,
        3 => Light,
        4 => Dark,
        _ => default,
    };
}
