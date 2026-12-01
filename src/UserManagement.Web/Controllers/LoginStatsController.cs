using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserManagement.Web.Models;
using UserManagement.Web.Services;
using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Controllers;

/// <summary>Login Statistics: who signed in, when, for how long, and when they signed out. Admins only.</summary>
[Authorize(Roles = nameof(UserRole.Admin))]
public class LoginStatsController(ILoginSessionService sessions) : Controller
{
    // GET /LoginStats?search=&status=&from=&to=&sortBy=&sortDir=&page=&pageSize=
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] LoginStatsQuery query)
    {
        query.Page = Math.Max(1, query.Page);
        query.PageSize = LoginStatsViewModel.PageSizes.Contains(query.PageSize) ? query.PageSize : 10;
        if (!LoginStatsSortColumns.All.Contains(query.SortBy)) query.SortBy = LoginStatsSortColumns.Login;
        query.SortDir = query.Descending ? "desc" : "asc";
        if (query.From is { } f && query.To is { } t && f > t) (query.From, query.To) = (t, f);

        var (items, total) = await sessions.QueryAsync(query, HttpContext.RequestAborted);

        var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)query.PageSize));
        if (query.Page > lastPage)
        {
            query.Page = lastPage;
            (items, total) = await sessions.QueryAsync(query, HttpContext.RequestAborted);
        }

        return View(new LoginStatsViewModel
        {
            Query = query,
            Rows = items,
            TotalCount = total,
            CurrentSessionId = User.GetSessionId()
        });
    }
}
