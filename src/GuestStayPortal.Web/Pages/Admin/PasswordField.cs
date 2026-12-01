namespace GuestStayPortal.Web.Pages.Admin;

/// <summary>A password input with the show/hide button. Never re-rendered with a value.</summary>
public sealed record PasswordField(string Name, string Label, string Autocomplete, string? Hint = null, bool Autofocus = false)
{
    public string Id => Name.Replace('.', '_');
}
