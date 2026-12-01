using System.Globalization;

using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Pages.Admin.Reservations;

/// <summary>Raw form values; the rules live in the reservations module.</summary>
public sealed class ReservationForm
{
    public string? GuestFirstName { get; set; }

    public string? GuestLastName { get; set; }

    public string? ConfirmationCode { get; set; }

    public DateTime? CheckInLocal { get; set; }

    public DateTime? CheckOutLocal { get; set; }

    public string? Notes { get; set; }

    /// <summary>Shown next to the dates; not posted back.</summary>
    public string? Timezone { get; set; }

    public static ReservationForm From(ReservationDto reservation, string timezone) => new()
    {
        GuestFirstName = reservation.GuestFirstName,
        GuestLastName = reservation.GuestLastName,
        ConfirmationCode = reservation.ConfirmationCode,
        CheckInLocal = reservation.CheckInLocal,
        CheckOutLocal = reservation.CheckOutLocal,
        Notes = reservation.Notes,
        Timezone = timezone,
    };

    public ReservationInput ToInput() => new(
        GuestFirstName ?? "",
        GuestLastName ?? "",
        ConfirmationCode ?? "",
        CheckInLocal ?? default,
        CheckOutLocal ?? default,
        Notes);
}

/// <summary>Spanish labels for what the panel shows.</summary>
public static class ReservationLabels
{
    public const string DateTimeFormat = "dd/MM/yyyy HH:mm";

    public static string Phase(ReservationPhase phase) => phase switch
    {
        ReservationPhase.Upcoming => "Próxima",
        ReservationPhase.Active => "Activa",
        ReservationPhase.Expired => "Vencida",
        ReservationPhase.Cancelled => "Cancelada",
        _ => "Completada",
    };

    public static string PhaseBadge(ReservationPhase phase) => phase switch
    {
        ReservationPhase.Upcoming => "badge badge-upcoming",
        ReservationPhase.Active => "badge badge-active",
        ReservationPhase.Cancelled => "badge badge-cancelled",
        _ => "badge",
    };

    public static string Status(ReservationStatus status) => status switch
    {
        ReservationStatus.Confirmed => "Confirmada",
        ReservationStatus.Cancelled => "Cancelada",
        _ => "Completada",
    };

    public static string Field(string field) => field switch
    {
        nameof(Reservation.GuestFirstName) => "Nombre",
        nameof(Reservation.GuestLastName) => "Apellido",
        nameof(Reservation.ConfirmationCode) => "Código",
        nameof(Reservation.CheckIn) => "Llegada",
        nameof(Reservation.CheckOut) => "Salida",
        nameof(Reservation.Notes) => "Observaciones",
        nameof(Reservation.Status) => "Estado",
        _ => field,
    };

    public static string Date(DateTime local) => local.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Last access in the property's local time, or "Sin ingresar" when there is none.</summary>
    public static string LastAccess(GuestAccessSummary? access, string timezone) =>
        access is null ? "Sin ingresar" : Date(PropertyTime.ToLocal(access.LastAccessAt, timezone));

    /// <summary>History values are stored as text; dates and statuses are shown the way the host reads them.</summary>
    public static string ChangeValue(string field, string? value, string timezone)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "—";
        }

        if (field is nameof(Reservation.CheckIn) or nameof(Reservation.CheckOut)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            return Date(PropertyTime.ToLocal(instant, timezone));
        }

        if (field == nameof(Reservation.Status))
        {
            return value switch
            {
                "CONFIRMED" => "Confirmada",
                "CANCELLED" => "Cancelada",
                "COMPLETED" => "Completada",
                _ => value,
            };
        }

        return value;
    }
}
