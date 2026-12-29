//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using NosCore.Data.Enumerations.I18N;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.Parser
{
    public class Parser(
        ImportFactory factory,
        ILogger<Parser> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        ParserCliOptions cli,
        IHostApplicationLifetime lifetime)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var stopAfterImport = cli.HasFolder;
            try
            {
                if (cli.HasFolder)
                {
                    await RunNonInteractiveAsync(cli.Folder, stoppingToken);
                }
                else
                {
                    await RunInteractiveAsync(stoppingToken);
                }

                logger.LogInformation(logLanguage[LogLanguageKey.DONE]);
            }
            catch (IncompleteShopStockException)
            {
                Environment.ExitCode = 1;
                stopAfterImport = true;
            }
            catch (FileNotFoundException e)
            {
                logger.LogError(logLanguage[LogLanguageKey.INPUT_FILE_MISSING], e.FileName);
                Environment.ExitCode = 1;
            }
            catch (Exception)
            {
                // The host still stops cleanly, so without this a half-filled database looks like a success.
                Environment.ExitCode = 1;
                throw;
            }
            finally
            {
                if (stopAfterImport)
                {
                    lifetime.StopApplication();
                }
            }
        }

        private async Task RunNonInteractiveAsync(string folder, CancellationToken stoppingToken)
        {
            logger.LogInformation(logLanguage[LogLanguageKey.PARSING_FOLDER], folder);
            factory.SetFolder(folder);
            await factory.ImportPacketsAsync();
            await RunFullImportAsync();
        }

        private async Task RunInteractiveAsync(CancellationToken stoppingToken)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.ENTER_PATH]);
            var folder = Console.ReadLine();
            var inputRedirected = Console.IsInputRedirected;
            logger.LogInformation(logLanguage[LogLanguageKey.ASK_YES_NO], logLanguage[LogLanguageKey.PARSE_ALL]);
            var key = default(ConsoleKeyInfo);
            if (!inputRedirected)
            {
                key = Console.ReadKey(true);
            }

            factory.SetFolder(folder ?? string.Empty);
            await factory.ImportPacketsAsync();

            if (inputRedirected || key.KeyChar != 'n')
            {
                await RunFullImportAsync();
                await Task.Delay(5000, stoppingToken);
                return;
            }

            await RunPromptedImportsAsync();
            await Task.Delay(5000, stoppingToken);
        }

        private async Task RunFullImportAsync()
        {
            foreach (var step in factory.Steps)
            {
                await step.ImportAsync();
            }
        }

        private async Task RunPromptedImportsAsync()
        {
            foreach (var step in factory.Steps)
            {
                logger.LogInformation(logLanguage[LogLanguageKey.ASK_YES_NO], logLanguage[step.Prompt]);
                if (Console.ReadKey(true).KeyChar != 'n')
                {
                    await step.ImportAsync();
                }
            }
        }
    }
}
