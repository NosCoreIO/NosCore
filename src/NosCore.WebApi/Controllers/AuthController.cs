//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using TwoFactorAuthNet;

namespace NosCore.WebApi.Controllers
{
    [ApiController]
    [Route("api/v1/auth/thin")]
    [Route("api/[controller]")]
    public class AuthController(IOptions<WebApiConfiguration> apiConfiguration, IDao<AccountDto, long> accountDao,
            ILogger<AuthController> logger, IHasher hasher, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IAuthHub authHub)
        : Controller
    {
        [AllowAnonymous]
        [HttpPost("sessions")]
        [HttpPost("/api/v1/auth/sessions")]
        public async Task<IActionResult> ConnectUserAsync(ApiSession session)
        {
            if (!ModelState.IsValid
                || !Enum.TryParse<RegionType>(session.GfLang, true, out var language)
                || !Enum.IsDefined(language))
            {
                return BadRequest(logLanguage[LogLanguageKey.AUTH_ERROR]);
            }

            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == session.Identity);
            if (account == null
                || (account.Password?.ToLower(CultureInfo.CurrentCulture) != (hasher.Hash(session.Password))
                    && account.NewAuthPassword?.ToLower(CultureInfo.CurrentCulture) != (hasher.Hash(session.Password, account.NewAuthSalt))))
            {
                return BadRequest(logLanguage[LogLanguageKey.AUTH_INCORRECT]);
            }

            var tfa = new TwoFactorAuth();
            if (!string.IsNullOrEmpty(account.MfaSecret) && !tfa.VerifyCode(account.MfaSecret, session.Mfa))
            {
                return BadRequest(logLanguage[LogLanguageKey.MFA_INCORRECT]);
            }

            account.Language = language;

            account = await accountDao.TryInsertOrUpdateAsync(account);
            var platformGameAccountId = Guid.NewGuid();
            var claims = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, session.Identity),
                new Claim(ClaimTypes.Sid, platformGameAccountId.ToString()),
                new Claim(ClaimTypes.Role, account.Authority.ToString())
            });
            var password = hasher.Hash(apiConfiguration.Value.Password ?? throw new InvalidOperationException("The web API password is not configured."), apiConfiguration.Value.Salt);

            var keyByteArray = Encoding.Default.GetBytes(password);
            var signinKey = new SymmetricSecurityKey(keyByteArray);
            var handler = new JwtSecurityTokenHandler();
            var securityToken = handler.CreateToken(new SecurityTokenDescriptor
            {
                Subject = claims,
                Issuer = "Issuer",
                Audience = "Audience",
                SigningCredentials = new SigningCredentials(signinKey, SecurityAlgorithms.HmacSha256Signature)
            });
            logger.LogInformation(logLanguage[LogLanguageKey.AUTH_API_SUCCESS],
                session.Identity, platformGameAccountId, session.Locale);
            return Ok(new
            {
                token = handler.WriteToken(securityToken),
                platformGameAccountId
            });
        }

        [Authorize]
        [HttpPost("codes")]
        public async Task<IActionResult> GetAuthCodeAsync(ApiPlatformGameAccount platformGameAccount)
        {
            var identity = (ClaimsIdentity?)User.Identity;
            if (identity?.Claims.Any(s =>
                (s.Type == ClaimTypes.Sid) && (s.Value == platformGameAccount.PlatformGameAccountId)) != true)
            {
                return BadRequest(logLanguage[LogLanguageKey.AUTH_INCORRECT]);
            }

            var authCode = Guid.NewGuid();
            // Push via the AuthHub so the code lands in the shared
            // auth-code store on MasterServer — LoginServer reads from the
            // same store when validating NoS0577's AuthToken.
            await authHub.StoreAuthCodeAsync(authCode.ToString(),
                identity.Claims.First(s => s.Type == ClaimTypes.NameIdentifier).Value);

            return Ok(new { code = authCode });
        }

        [HttpGet("MfaEnabled")]
        [AllowAnonymous]
        public async Task<IActionResult> HasMfaEnabled(string? username)
        {
            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == username);
            if (account == null || account.MfaSecret == null)
            {
                return Ok(false);
            }

            return Ok(true);
        }

    }

    [Serializable]
    public class ApiSession
    {
        [Required]
        public required string GfLang { get; set; }
        [Required]
        public required string Identity { get; set; }
        [Required]
        public required string Locale { get; set; }
        [Required]
        public required string Password { get; set; }
        public string? Mfa { get; set; }
    }

    [Serializable]
    public class ApiPlatformGameAccount
    {
        public string? PlatformGameAccountId { get; set; }
    }
}
