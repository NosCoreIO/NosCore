//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using NosCore.ReplyComparison;

if (args is not [var officialFolder, var recordedFolder, var reportFile])
{
    Console.Error.WriteLine("Usage: NosCore.ReplyComparison <official captures folder> <recorded exchanges folder> <report file>");
    return 1;
}

var names = new PacketNames();
File.WriteAllText(reportFile, Report.Write(RatesOf(officialFolder), RatesOf(recordedFolder)));
return 0;

ReplyRates RatesOf(string folder)
{
    var rates = new ReplyRates(names);
    foreach (var capture in Capture.ReadFolder(folder))
    {
        rates.Add(capture);
    }

    return rates;
}
