using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Text;

namespace GuestStayPortal.Web.Modules.Reservations.Domain;

public static class ReservationRules
{
    public const int MaxName = 100;
    public const int MaxCode = 50;
    public const int MaxNotes = 2000;

    /// <summary>Field name → message. Empty when the input is valid.</summary>
    public static IReadOnlyDictionary<string, string> Validate(ReservationInput input)
    {
        var errors = new Dictionary<string, string>();

        // A value that normalizes to nothing (spaces, lone accents) could never be matched by the guest.
        if (!IsUsable(input.GuestFirstName, MaxName, Normalizer.Name))
        {
            errors[nameof(ReservationInput.GuestFirstName)] = $"Escribe el nombre (máximo {MaxName} caracteres).";
        }

        if (!IsUsable(input.GuestLastName, MaxName, Normalizer.Name))
        {
            errors[nameof(ReservationInput.GuestLastName)] = $"Escribe el apellido (máximo {MaxName} caracteres).";
        }

        if (!IsUsable(input.ConfirmationCode, MaxCode, Normalizer.Code))
        {
            errors[nameof(ReservationInput.ConfirmationCode)] = $"Escribe el código de confirmación (máximo {MaxCode} caracteres).";
        }

        if (input.Notes is { Length: > MaxNotes })
        {
            errors[nameof(ReservationInput.Notes)] = $"Las observaciones admiten hasta {MaxNotes} caracteres.";
        }

        if (input.CheckInLocal == default)
        {
            errors[nameof(ReservationInput.CheckInLocal)] = "Indica la fecha y hora de llegada.";
        }

        if (input.CheckOutLocal == default)
        {
            errors[nameof(ReservationInput.CheckOutLocal)] = "Indica la fecha y hora de salida.";
        }
        else if (input.CheckInLocal != default && input.CheckOutLocal <= input.CheckInLocal)
        {
            errors[nameof(ReservationInput.CheckOutLocal)] = "La salida debe ser posterior a la llegada.";
        }

        return errors;
    }

    private static bool IsUsable(string? value, int max, Func<string, string> normalize)
    {
        var trimmed = value?.Trim() ?? "";
        return trimmed.Length > 0 && trimmed.Length <= max && normalize(trimmed).Length > 0;
    }
}

/// <summary>The only place where the status of a reservation changes.</summary>
public static class ReservationTransitions
{
    public static void Cancel(Reservation reservation, DateTimeOffset now)
    {
        if (reservation.Status != ReservationStatus.Confirmed)
        {
            throw new AppError(ErrorCode.BusinessRule, "Solo se puede cancelar una reserva confirmada.");
        }

        reservation.Status = ReservationStatus.Cancelled;
        reservation.UpdatedAt = now;
    }
}

public static class ReservationPhases
{
    public static ReservationPhase Of(ReservationStatus status, DateTimeOffset checkIn, DateTimeOffset checkOut, DateTimeOffset now) =>
        status switch
        {
            ReservationStatus.Cancelled => ReservationPhase.Cancelled,
            ReservationStatus.Completed => ReservationPhase.Completed,
            _ when now < checkIn => ReservationPhase.Upcoming,
            _ when now < checkOut => ReservationPhase.Active,
            _ => ReservationPhase.Expired,
        };
}
