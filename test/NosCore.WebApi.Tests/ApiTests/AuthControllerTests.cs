//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Dao;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Encryption;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.WebApi.Authentication;
using NosCore.WebApi.Controllers;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace NosCore.WebApi.Tests.ApiTests
{
    [TestClass]
    public class AuthControllerTests
    {
        private TestWorld World;
        private AuthController Controller;
        private ClientSession Session;
        private Mock<ILogger<AuthController>> Logger;
        private IAuthCodeService AuthCodeService;
        private IActionResult Result;

        [TestInitialize]
        public async Task Setup()
        {
            World = await TestWorld.CreateAsync();
            AuthCodeService = new AuthCodeService(World.Clock);
            Session = await World.CreateSessionAsync();
            Logger = new Mock<ILogger<AuthController>>();
            Controller = CreateController(new AuthHub(AuthCodeService, new NosCore.GameObject.InterChannelCommunication.MasterClientList(), World.Clock));
        }

        private AuthController CreateController(IAuthHub authHub) =>
            new(new JwtSigning(), World.AccountDao, Logger.Object, new Sha512Hasher(), World.LogLanguageLocalizer, authHub,
                new PasswordSignInService(World.AccountDao, World.Create<IDaoTransactionScope>(), authHub, NullLogger<PasswordSignInService>.Instance, World.LogLanguageLocalizer),
                World.Create<IDaoTransactionScope>(), World.Clock);

        [TestMethod]
        public async Task ConnectUserKeepsWhatAPlaySessionSavedMeanwhile()
        {
            await new Spec("Connect user keeps what a play session saved while the password was being checked")
                .Given(APlaySessionBanks_GoldDuringThePasswordCheck, 3000L)
                .WhenAsync(UserConnectsWithValidCredentials)
                .Then(SuccessShouldBeLogged)
                .AndAsync(TheStoredBankShouldHold_Gold, 3000L)
                .ExecuteAsync();
        }

        private void APlaySessionBanks_GoldDuringThePasswordCheck(long gold)
        {
            var authHub = new Mock<IAuthHub>().WithoutGuessLimit();
            authHub.Setup(s => s.ClearPasswordGuessesAsync(It.IsAny<string>(), It.IsAny<string>()))
                .Returns(async () =>
                {
                    var stored = (await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId)).NotNull();
                    stored.BankMoney = gold;
                    await World.AccountDao.TryInsertOrUpdateAsync(stored).OrThrowAsync();
                });
            Controller = CreateController(authHub.Object);
        }

        private async Task TheStoredBankShouldHold_Gold(long gold)
        {
            var stored = await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId);
            Assert.AreEqual(gold, stored.NotNull().BankMoney);
        }

        [TestMethod]
        public async Task ConnectUserShouldLogSuccess()
        {
            await new Spec("Connect user should log success")
                .WhenAsync(UserConnectsWithValidCredentials)
                .Then(SuccessShouldBeLogged)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithValidCredentials()
        {
            await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Password = "test",
                Locale = "en-GB"
            });
        }

        private bool IsSuccessLog(object? state)
        {
            var template = ((IReadOnlyList<KeyValuePair<string, object?>>)state.NotNull()).Single(v => v.Key == "{OriginalFormat}").Value;
            return Equals(template, World.LogLanguageLocalizer[LogLanguageKey.AUTH_API_SUCCESS].Value);
        }

        private void SuccessShouldBeLogged()
        {
            Logger.Verify(
                x => x.Log(
                    LogLevel.Information,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((o, t) => IsSuccessLog(o)),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        [TestMethod]
        public async Task ConnectUserWithInvalidPasswordShouldFail()
        {
            await new Spec("Connect user with invalid password should fail")
                .WhenAsync(UserConnectsWithInvalidPassword)
                .Then(ShouldReturnAuthIncorrectError)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithInvalidPassword()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test2"
            });
        }

        private void ShouldReturnAuthIncorrectError()
        {
            Assert.AreEqual(JsonSerializer.Serialize(new BadRequestObjectResult(World.LogLanguageLocalizer[LogLanguageKey.AUTH_INCORRECT])), JsonSerializer.Serialize((BadRequestObjectResult)Result));
        }

        [TestMethod]
        public async Task ConnectUserWithUnknownAccountGetsTheSameAnswerAsAWrongPassword()
        {
            await new Spec("Connect user with unknown account gets the same answer as a wrong password")
                .WhenAsync(UserConnectsWithInvalidAccount)
                .Then(ShouldReturnAuthIncorrectError)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithInvalidAccount()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name + "abc",
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test"
            });
        }

        [TestMethod]
        public async Task ConnectUserWithInvalidMfaShouldFail()
        {
            await new Spec("Connect user with invalid MFA should fail")
                .GivenAsync(UserHasMfaEnabled)
                .WhenAsync(UserConnectsWithInvalidMfaCode)
                .Then(ShouldReturnMfaIncorrectError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AValidMfaCodeIsRefusedOnceTheAccountsTriesAreSpent()
        {
            await new Spec("A valid MFA code is refused once the account's tries are spent")
                .GivenAsync(UserHasMfaEnabled)
                .AndAsync(UserGuessesWrongMfaCodesUntilTheTriesAreSpent)
                .WhenAsync(UserConnectsWithValidMfaCode)
                .Then(ShouldReturnMfaIncorrectError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnMfaCodeIsAcceptedOnlyOnce()
        {
            await new Spec("An MFA code is accepted only once")
                .GivenAsync(UserHasMfaEnabled)
                .AndAsync(UserConnectsWithValidMfaCode)
                .And(ShouldReturnAToken)
                .WhenAsync(UserConnectsWithValidMfaCode)
                .Then(ShouldReturnMfaIncorrectError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRightPasswordIsRefusedOnceTheGuessesAreSpent()
        {
            await new Spec("The right password is refused once the guesses are spent")
                .GivenAsync(UserGuessesWrongPasswordsUntilTheGuessesAreSpent)
                .WhenAsync(UserConnectsWithoutMfa)
                .Then(ShouldReturnAuthIncorrectError)
                .ExecuteAsync();
        }

        private async Task UserGuessesWrongPasswordsUntilTheGuessesAreSpent()
        {
            for (var i = 0; i < GuessLimit.WrongAnswersPerWindow; i++)
            {
                await UserConnectsWithInvalidPassword();
            }
        }

        private async Task UserGuessesWrongMfaCodesUntilTheTriesAreSpent()
        {
            for (var i = 0; i < GuessLimit.WrongAnswersPerWindow; i++)
            {
                await UserConnectsWithInvalidMfaCode();
            }
        }


        private async Task UserHasMfaEnabled()
        {
            Session.Account.MfaSecret = TestMfa.CreateSecret();
            await World.AccountDao.TryInsertOrUpdateAsync(Session.Account).OrThrowAsync();
        }

        private async Task UserConnectsWithInvalidMfaCode()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test",
                Mfa = TestMfa.CodeAt(string.Concat(Session.Account.MfaSecret.NotNull().Reverse()), World.Clock.GetCurrentInstant()),
            });
        }

        private void ShouldReturnMfaIncorrectError()
        {
            Assert.AreEqual(JsonSerializer.Serialize(new BadRequestObjectResult(World.LogLanguageLocalizer[LogLanguageKey.MFA_INCORRECT])), JsonSerializer.Serialize((BadRequestObjectResult)Result));
        }

        [TestMethod]
        public async Task ConnectUserWithWrongPasswordIsRefusedBeforeMfaIsChecked()
        {
            await new Spec("Connect user with wrong password is refused before MFA is checked")
                .GivenAsync(UserHasMfaEnabled)
                .WhenAsync(UserConnectsWithWrongPasswordAndInvalidMfaCode)
                .Then(ShouldReturnAuthIncorrectError)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithWrongPasswordAndInvalidMfaCode()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test2",
                Mfa = TestMfa.CodeAt(string.Concat(Session.Account.MfaSecret.NotNull().Reverse()), World.Clock.GetCurrentInstant()),
            });
        }

        [TestMethod]
        public async Task ConnectUserWithoutMfaShouldSucceed()
        {
            await new Spec("Connect user without MFA should succeed")
                .WhenAsync(UserConnectsWithoutMfa)
                .Then(ConnectionShouldSucceed)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithoutMfa()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test"
            });
        }

        private void ConnectionShouldSucceed()
        {
            Assert.IsInstanceOfType<OkObjectResult>(Result);
        }

        [TestMethod]
        public async Task ConnectUserWithValidMfaShouldSucceed()
        {
            await new Spec("Connect user with valid MFA should succeed")
                .GivenAsync(UserHasMfaEnabled)
                .WhenAsync(UserConnectsWithValidMfaCode)
                .Then(ConnectionShouldSucceed)
                .ExecuteAsync();
        }

        private async Task UserConnectsWithValidMfaCode()
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Locale = "en-GB",
                Password = "test",
                Mfa = CurrentCode,
            });
        }

        // Taken once, so a test that offers it twice offers the same code even across a time slice.
        private string CurrentCode => _currentCode ??= TestMfa.CodeAt(Session.Account.MfaSecret.NotNull(), World.Clock.GetCurrentInstant());
        private string? _currentCode;

        [TestMethod]
        public async Task GetAuthCodeShouldGenerateCodeWhenValidIdentity()
        {
            await new Spec("Get auth code should generate code when valid identity")
                .Given(ControllerHasValidIdentity)
                .WhenAsync(GettingAuthCodeAsync)
                .Then(ShouldReturnValidGuid)
                .ExecuteAsync();
        }

        private void ControllerHasValidIdentity()
        {
            var claims = new List<Claim>()
            {
                new(ClaimTypes.Sid, "123"),
                new(ClaimTypes.NameIdentifier, Session.Account.Name),
            };
            var identity = new ClaimsIdentity(claims, "TestAuthType");
            Controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }

        private async Task GettingAuthCodeAsync()
        {
            Result = await Controller.GetAuthCodeAsync(new ApiPlatformGameAccount
            {
                PlatformGameAccountId = "123"
            });
        }

        private void ShouldReturnValidGuid()
        {
            var okResult = (OkObjectResult)Result;
            Assert.IsNotNull(okResult.Value);
            var codeProperty = okResult.Value.GetType().GetProperty("code");
            Assert.IsNotNull(codeProperty);
            var codeValue = codeProperty.GetValue(okResult.Value);
            Assert.IsTrue(Guid.TryParse(codeValue?.ToString(), out _));
        }

        [TestMethod]
        public async Task GetAuthCodeShouldFailWhenInvalidIdentity()
        {
            await new Spec("Get auth code should fail when invalid identity")
                .Given(ControllerHasInvalidIdentity)
                .WhenAsync(GettingAuthCodeAsync)
                .Then(ShouldReturnAuthIncorrectError)
                .ExecuteAsync();
        }

        private void ControllerHasInvalidIdentity()
        {
            var claims = new List<Claim>()
            {
                new(ClaimTypes.Sid, "124"),
                new(ClaimTypes.NameIdentifier, Session.Account.Name),
            };
            var identity = new ClaimsIdentity(claims, "TestAuthType");
            Controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }

        [TestMethod]
        public async Task HasMfaEnabledShouldReturnTrueWhenMfaSecretExists()
        {
            await new Spec("Has MFA enabled should return true when MFA secret exists")
                .GivenAsync(UserHasMfaSecret)
                .WhenAsync(CheckingIfMfaEnabled)
                .Then(ShouldReturnTrueValue)
                .ExecuteAsync();
        }

        private async Task UserHasMfaSecret()
        {
            Session.Account.MfaSecret = "12345";
            await World.AccountDao.TryInsertOrUpdateAsync(Session.Account).OrThrowAsync();
        }

        private async Task CheckingIfMfaEnabled()
        {
            Result = await Controller.HasMfaEnabled(Session.Account.Name);
        }

        private void ShouldReturnTrueValue()
        {
            Assert.AreEqual(true, ((OkObjectResult)Result).Value);
        }

        [TestMethod]
        public async Task HasMfaEnabledShouldReturnFalseWhenNoMfaSecret()
        {
            await new Spec("Has MFA enabled should return false when no MFA secret")
                .WhenAsync(CheckingIfMfaEnabled)
                .Then(ShouldReturnFalseValue)
                .ExecuteAsync();
        }

        private void ShouldReturnFalseValue()
        {
            Assert.AreEqual(false, ((OkObjectResult)Result).Value);
        }

        [TestMethod]
        public async Task HasMfaEnabledShouldReturnFalseForAnUnknownAccount()
        {
            await new Spec("Has MFA enabled should return false for an unknown account")
                .WhenAsync(CheckingIfMfaEnabledFor_, "nobody")
                .Then(ShouldReturnFalseValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectUserWithASaltedPasswordShouldSucceed()
        {
            await new Spec("Connect user with a salted password should succeed")
                .GivenAsync(TheAccountOnlyHasASaltedPassword)
                .WhenAsync(UserConnectsWithLanguage_, "EN")
                .Then(ShouldReturnAToken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectUserStoresTheChosenLanguage()
        {
            await new Spec("Connect user stores the chosen language")
                .WhenAsync(UserConnectsWithLanguage_, "fr")
                .ThenAsync(TheAccountLanguageShouldBe_, RegionType.FR)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectUserWithAnUnknownLanguageIsRefused()
        {
            await new Spec("Connect user with an unknown language is refused")
                .WhenAsync(UserConnectsWithLanguage_, "XX")
                .Then(ShouldReturnAuthError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectUserWithANumericLanguageOutsideTheListIsRefused()
        {
            await new Spec("Connect user with a numeric language outside the list is refused")
                .WhenAsync(UserConnectsWithLanguage_, "999")
                .Then(ShouldReturnAuthError)
                .ExecuteAsync();
        }

        private async Task CheckingIfMfaEnabledFor_(string name)
        {
            Result = await Controller.HasMfaEnabled(name);
        }

        private async Task TheAccountOnlyHasASaltedPassword()
        {
            var hasher = new Sha512Hasher();
            Session.Account.Password = null;
            Session.Account.NewAuthSalt = "salt";
            Session.Account.NewAuthPassword = hasher.Hash("test", "salt");
            await World.AccountDao.TryInsertOrUpdateAsync(Session.Account).OrThrowAsync();
        }

        private async Task UserConnectsWithLanguage_(string language)
        {
            Result = await Controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = language,
                Locale = "en-GB",
                Password = "test"
            });
        }

        private void ShouldReturnAToken()
        {
            Assert.IsInstanceOfType<OkObjectResult>(Result);
        }

        private async Task TheAccountLanguageShouldBe_(RegionType language)
        {
            var account = await World.AccountDao.FirstOrDefaultAsync(a => a.Name == Session.Account.Name);
            Assert.AreEqual(language, account.NotNull().Language);
        }

        private void ShouldReturnAuthError()
        {
            Assert.AreEqual(World.LogLanguageLocalizer[LogLanguageKey.AUTH_ERROR].ToString(), ((BadRequestObjectResult)Result).Value?.ToString());
        }
    }
}
