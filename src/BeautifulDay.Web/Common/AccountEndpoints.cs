using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace BeautifulDay.Web.Common;

public static class AccountEndpoints
{
    /// <summary><c>POST /account/logout</c>: a plain form post from the admin layout; antiforgery is checked here because no component owns the form.</summary>
    public static void MapAccountEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/account/logout", async (HttpContext context, IAntiforgery antiforgery, SignInManager<IdentityUser> signIn) =>
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest();
            }
            await signIn.SignOutAsync();
            return Results.Redirect(AdminDefaults.LoginPath);
        }).DisableAntiforgery();
}
