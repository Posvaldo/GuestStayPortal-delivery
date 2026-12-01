using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages;

/// <summary>There is no public home yet: the guest portal arrives in a later stage.</summary>
public class IndexModel : PageModel
{
    public IActionResult OnGet() => LocalRedirect("/admin");
}
