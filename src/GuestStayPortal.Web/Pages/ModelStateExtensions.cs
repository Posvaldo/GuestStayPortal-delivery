using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace GuestStayPortal.Web.Pages;

public static class ModelStateExtensions
{
    /// <summary>Rewrites every error already in the form (validation attributes, service messages) in the guest's language.</summary>
    public static void TranslateErrors(this ModelStateDictionary state, IText text)
    {
        foreach (var entry in state.Values)
        {
            var messages = entry.Errors.Select(e => text.Error(e.ErrorMessage)).ToList();
            entry.Errors.Clear();
            foreach (var message in messages)
            {
                entry.Errors.Add(message);
            }
        }
    }

    /// <summary>
    /// Shows an <see cref="AppError"/> in the form: each field error next to its input
    /// (<c>Input.&lt;Field&gt;</c>), and the message itself as a general error when there are none.
    /// </summary>
    public static void AddAppError(this ModelStateDictionary state, AppError error, string prefix = "Input")
    {
        if (error.Fields is not { Count: > 0 })
        {
            state.AddModelError(string.Empty, error.Message);
            return;
        }

        foreach (var (field, message) in error.Fields)
        {
            state.AddModelError($"{prefix}.{field}", message);
        }
    }
}
