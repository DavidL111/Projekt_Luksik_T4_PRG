using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;

namespace Projekt_Luksik_T4_PRG.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class UserController(UserService user_service) : ControllerBase
    {
        [HttpPost("register")]
        public async Task<UserInfo> Register(LoginData credentials) =>
            await SignInAsync(await user_service.RegisterAsync(credentials));

        [HttpPost("login")]
        public async Task<UserInfo> Login(LoginData credentials) =>
            await SignInAsync(await user_service.LoginAsync(credentials));

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync();
            return NoContent();
        }

        [HttpGet("me")]
        [Authorize]
        public UserInfo Me() => new(User.Identity!.Name!, User.FindFirstValue(ClaimTypes.Role)!);

        private async Task<UserInfo> SignInAsync(User user)
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.UserName),
                    new Claim(ClaimTypes.Role, user.Role)
                ],
                CookieAuthenticationDefaults.AuthenticationScheme);

            await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
            return new UserInfo(user.UserName, user.Role);
        }
    }
}
