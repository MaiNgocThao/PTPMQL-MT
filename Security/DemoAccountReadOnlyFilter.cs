using DemoMVC1.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DemoMVC1.Security;

public sealed class DemoAccountReadOnlyFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> AllowedAccountActions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Login",
            "DemoLogin",
            "Logout"
        };

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (!user.HasClaim(DemoAccountService.DemoClaimType, "true"))
        {
            await next();
            return;
        }

        var controller = Convert.ToString(context.RouteData.Values["controller"]);
        var action = Convert.ToString(context.RouteData.Values["action"]);
        if (string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase) &&
            action is not null &&
            AllowedAccountActions.Contains(action))
        {
            await next();
            return;
        }

        var isUnsafeMethod = !HttpMethods.IsGet(context.HttpContext.Request.Method) &&
            !HttpMethods.IsHead(context.HttpContext.Request.Method) &&
            !HttpMethods.IsOptions(context.HttpContext.Request.Method);
        var isDeleteGet = HttpMethods.IsGet(context.HttpContext.Request.Method) &&
            string.Equals(action, "Delete", StringComparison.OrdinalIgnoreCase);
        var isIdentityMutationGet = HttpMethods.IsGet(context.HttpContext.Request.Method) &&
            string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(action, "ConfirmEmail", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(action, "ConfirmEmailChange", StringComparison.OrdinalIgnoreCase));

        if (isUnsafeMethod || isDeleteGet || isIdentityMutationGet)
        {
            context.Result = new ForbidResult();
            return;
        }

        await next();
    }
}
