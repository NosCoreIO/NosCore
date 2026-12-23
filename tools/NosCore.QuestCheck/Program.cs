//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using NosCore.Database;
using NosCore.QuestCheck;

if (args is not [var connectionString, var instancesFolder, var reportFile])
{
    Console.Error.WriteLine("Usage: NosCore.QuestCheck <connection string> <instances folder> <report file>");
    return 1;
}

await using var services = new ServiceCollection().AddLogging().AddNosCoreContext(connectionString).BuildServiceProvider();
await using var scope = services.CreateAsyncScope();
var database = scope.ServiceProvider.GetRequiredService<NosCoreContext>();

var rules = new QuestRules(await QuestWorld.LoadAsync(database, instancesFolder));
File.WriteAllText(reportFile, Report.Write(await QuestWorld.LoadQuestsAsync(database), rules, await QuestWorld.LoadNamesAsync(database)));
return 0;
