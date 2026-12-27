//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Core.Encryption;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.Tests.Shared;
using NosCore.WebApi.Authentication;
using NosCore.WebApi.Controllers;
using SpecLight;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace NosCore.WebApi.Tests.Authentication
{
    [TestClass]
    public class ConfigureJwtBearerOptionsTests
    {
        private TestWorld World;
        private ClientSession Session;
        private JwtBearerOptions Options = new();
        private string Token = string.Empty;
        private ClaimsPrincipal? Principal;
        private Exception? Failure;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Options = new JwtBearerOptions();
        }

        [TestMethod]
        public async Task ATokenTheApiIssuedIsAccepted()
        {
            await new Spec("A token the api issued is accepted")
                .GivenAsync(ATokenIsIssuedAsync)
                .When(TheBearerSchemeIsConfigured)
                .And(TheTokenIsValidated)
                .Then(TheTokenIsAcceptedForTheAccount)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATokenIssuedBeforeARestartIsRefused()
        {
            await new Spec("A token issued before a restart is refused")
                .GivenAsync(ATokenIsIssuedAsync)
                .When(TheBearerSchemeIsConfiguredAfterARestart)
                .And(TheTokenIsValidated)
                .Then(TheSignatureIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATokenSignedWithTheMasterPasswordIsRefused()
        {
            await new Spec("A token signed with the master password is refused")
                .Given(ATokenIsSignedWithTheDefaultMasterPassword)
                .When(TheBearerSchemeIsConfigured)
                .And(TheTokenIsValidated)
                .Then(TheSignatureIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATokenIsRefusedOnceItHasExpired()
        {
            await new Spec("A token is refused once it has expired")
                .Given(AnExpiredTokenIsSigned)
                .When(TheBearerSchemeIsConfigured)
                .And(TheTokenIsValidated)
                .Then(TheLifetimeIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherSchemeIsLeftAlone()
        {
            await new Spec("Another scheme is left alone")
                .When(AnotherSchemeIsConfigured)
                .Then(NoTokenRuleIsSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnnamedConfigurationTargetsTheBearerScheme()
        {
            await new Spec("Unnamed configuration targets the bearer scheme")
                .When(TheOptionsAreConfiguredWithoutAName)
                .Then(TheBearerRulesAreSet)
                .ExecuteAsync();
        }


        private readonly JwtSigning Signing = new();

        private async Task ATokenIsIssuedAsync()
        {
            var authHub = new AuthHub(new AuthCodeService(World.Clock), new MasterClientList(), World.Clock);
            World.Inject<IAuthHub>(authHub);
            var controller = new AuthController(Signing, World.AccountDao, new Mock<ILogger<AuthController>>().Object,
                new Sha512Hasher(), World.LogLanguageLocalizer, authHub, World.Create<PasswordSignInService>(), World.Create<IDaoTransactionScope>(), World.Clock);
            var result = (OkObjectResult)await controller.ConnectUserAsync(new ApiSession
            {
                Identity = Session.Account.Name,
                GfLang = "EN",
                Password = "test",
                Locale = "en-GB"
            });
            var value = result.Value.NotNull();
            Token = value.GetType().GetProperty("token").NotNull().GetValue(value).NotNull().ToString().NotNull();
        }

        private void ATokenIsSignedWithTheDefaultMasterPassword() =>
            Token = SignedToken(new SymmetricSecurityKey(Encoding.Default.GetBytes(new Sha512Hasher().Hash("NosCorePassword", null))),
                new DateTime(2999, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        private void AnExpiredTokenIsSigned() =>
            Token = SignedToken(Signing.Key, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        private string SignedToken(SecurityKey key, DateTime expires)
        {
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Session.Account.Name)]),
                Issuer = JwtSigning.Issuer,
                Audience = JwtSigning.Audience,
                NotBefore = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IssuedAt = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Expires = expires,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256Signature)
            }));
        }

        private void TheBearerSchemeIsConfigured() =>
            new ConfigureJwtBearerOptions(Signing).Configure(JwtBearerDefaults.AuthenticationScheme, Options);

        private void TheBearerSchemeIsConfiguredAfterARestart() =>
            new ConfigureJwtBearerOptions(new JwtSigning()).Configure(JwtBearerDefaults.AuthenticationScheme, Options);

        private void AnotherSchemeIsConfigured() => new ConfigureJwtBearerOptions(Signing).Configure("Cookies", Options);

        private void TheOptionsAreConfiguredWithoutAName() => new ConfigureJwtBearerOptions(Signing).Configure(Options);


        private void TheTokenIsValidated()
        {
            try
            {
                Principal = new JwtSecurityTokenHandler().ValidateToken(Token, Options.TokenValidationParameters, out _);
            }
            catch (Exception e)
            {
                Failure = e;
            }
        }

        private void TheTokenIsAcceptedForTheAccount()
        {
            Assert.IsNull(Failure);
            Assert.AreEqual(Session.Account.Name, Principal.NotNull().FindFirst(ClaimTypes.NameIdentifier).NotNull().Value);
        }

        private void TheSignatureIsRefused() => Assert.IsInstanceOfType<SecurityTokenSignatureKeyNotFoundException>(Failure);

        private void TheLifetimeIsRefused() => Assert.IsInstanceOfType<SecurityTokenExpiredException>(Failure);

        private void NoTokenRuleIsSet()
        {
            Assert.IsNull(Options.TokenValidationParameters.IssuerSigningKey);
            Assert.IsNull(Options.TokenValidationParameters.ValidIssuer);
            Assert.IsTrue(Options.RequireHttpsMetadata);
        }

        private void TheBearerRulesAreSet()
        {
            var parameters = Options.TokenValidationParameters;
            Assert.IsFalse(Options.RequireHttpsMetadata);
            Assert.IsTrue(Options.SaveToken);
            Assert.AreEqual(JwtSigning.Issuer, parameters.ValidIssuer);
            Assert.AreEqual(JwtSigning.Audience, parameters.ValidAudience);
            Assert.IsTrue(parameters.ValidateIssuerSigningKey);
            Assert.IsTrue(parameters.ValidateLifetime);
            Assert.IsNotNull(parameters.IssuerSigningKey);
        }

    }
}
