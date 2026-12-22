using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Services;

namespace Projekt_Luksik_T4_PRG
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllers();
            builder.Services.AddDbContext<ShopDb>(options =>
                options.UseSqlite(builder.Configuration.GetConnectionString("Shop")));
            builder.Services.AddScoped<IRepository, Repository>();
            builder.Services.AddSingleton<Calculator>();
            builder.Services.AddScoped<OrderService>();
            builder.Services.AddScoped<UserService>();

            builder.Services
                .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.SameSite = SameSiteMode.Strict;

                    options.Events.OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    };
                    options.Events.OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    };
                });
            builder.Services.AddAuthorization();

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                scope.ServiceProvider.GetRequiredService<ShopDb>().CreateAndSeed();
            }

            app.Use(async (context, next) =>
            {
                try
                {
                    await next(context);
                }
                catch (ShopError ex)
                {
                    await Results.Problem(detail: ex.Message, statusCode: ex.StatusCode).ExecuteAsync(context);
                }
            });

            app.UseDefaultFiles();
            app.UseStaticFiles();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();

            app.Run();
        }
    }
}
