using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Tables;

public static class TableValidators
{
    public static void ValidateCreate(CreateTableRequest request)
    {
        if (request.RestaurantBranchId == Guid.Empty)
            throw new DomainException("Branch ID is required.");

        ValidateLabel(request.Label);
    }

    public static void ValidateUpdate(UpdateTableRequest request)
    {
        ValidateLabel(request.Label);
    }

    private static void ValidateLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("Table label is required.");

        var trimmed = label.Trim();
        if (trimmed.Length > 60)
            throw new DomainException("Table label must be 60 characters or fewer.");
    }
}
