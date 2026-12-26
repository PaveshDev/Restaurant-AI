namespace RestaurantAI.Application.Interfaces;

public interface IPhoneVerification
{
    Task Request(string token, string phone, bool consent, CancellationToken ct);
    Task<bool> Verify(QrResolvedTable table, string phone, string? code, CancellationToken ct);
}
