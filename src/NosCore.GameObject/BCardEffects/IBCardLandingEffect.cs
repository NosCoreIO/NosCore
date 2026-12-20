//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.BCardEffects;

// What happens when a card line lands on its target, before the card itself is stored.
public interface IBCardLandingEffect
{
    Task Handle(BCardLandedEvent evt);
}
