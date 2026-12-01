using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserManagement.Web.Models;
using UserManagement.Web.Services;
using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Controllers;

[Authorize(Roles = nameof(UserRole.Admin))]
public class LoginStatsController(ILoginSessionService sessions) : Controller
{
    // GET /LoginStats?userId=&from=&to=&search=&status=&sortBy=&sortDir=&page=&pageSize=
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] LoginStatsQuery query)
    {
        query.Page = Math.Max(1, query.Page);
        query.PageSize = LoginStatsViewModel.PageSizes.Contains(query.PageSize) ? query.PageSize : 10;
        if (!LoginStatsSortColumns.All.Contains(query.SortBy)) query.SortBy = LoginStatsSortColumns.Login;
        query.SortDir = query.Descending ? "desc" : "asc";

        return View(await sessions.GetStatsAsync(query, User.GetSessionId(), HttpContext.RequestAborted));
    }
}
