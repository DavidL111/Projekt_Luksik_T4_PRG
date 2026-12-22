using Microsoft.AspNetCore.Identity;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;

namespace Projekt_Luksik_T4_PRG.Services
{
    public class UserService(IRepository repository)
    {
        private readonly PasswordHasher<User> _hasher = new();

        public async Task<User> RegisterAsync(LoginData credentials)
        {
            var user_name = Normalize(credentials.UserName);
            var password = credentials.Password ?? "";

            if (user_name.Length is < 3 or > 30)
            {
                throw new ShopError(400, "Uživatelské jméno musí mít 3 až 30 znaků.");
            }

            if (password.Length < 8)
            {
                throw new ShopError(400, "Heslo musí mít alespoň 8 znaků.");
            }

            if (await repository.FindUserAsync(user_name) is not null)
            {
                throw new ShopError(409, "Uživatelské jméno je už obsazené.");
            }

            var user = new User { UserName = user_name, Role = Roles.Customer };
            user.PasswordHash = _hasher.HashPassword(user, password);
            await repository.AddUserAsync(user);
            return user;
        }

        public async Task<User> LoginAsync(LoginData credentials)
        {
            var user = await repository.FindUserAsync(Normalize(credentials.UserName));

            if (user is null ||
                _hasher.VerifyHashedPassword(user, user.PasswordHash, credentials.Password ?? "") == PasswordVerificationResult.Failed)
            {
                throw new ShopError(401, "Nesprávné jméno nebo heslo.");
            }

            return user;
        }

        private static string Normalize(string? user_name) => (user_name ?? "").Trim().ToLowerInvariant();
    }
}
