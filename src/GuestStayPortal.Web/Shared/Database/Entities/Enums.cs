namespace GuestStayPortal.Web.Shared.Database.Entities;

public enum ReservationStatus
{
    Confirmed,
    Cancelled,
    Completed,
}

public enum ReservationSource
{
    ManualExternal,
}

public enum ServiceType
{
    ElectricityContribution,
    LateCheckout,
}

public enum OrderStatus
{
    PendingPayment,
    Paid,
    Cancelled,
}

public enum PaymentStatus
{
    Created,
    Approved,
    Captured,
    Failed,
}

public enum PaymentProvider
{
    Paypal,
}

public enum WebhookProcessingStatus
{
    Received,
    Processed,
    Failed,
    Ignored,
}

public enum ActorType
{
    Admin,
    Guest,
    System,
}
