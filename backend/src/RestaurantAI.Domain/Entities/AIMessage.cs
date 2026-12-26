using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Individual message in an AI menu chat conversation. Must never store customer PII (phone, email, full name).
/// </summary>
public sealed class AIMessage : TenantBaseEntity
{
    private AIMessage() { }

    public AIMessage(
        Guid tenantId,
        Guid aiConversationId,
        AIMessageRole role,
        string content,
        IReadOnlyList<Guid>? referencedMenuItemIds = null,
        bool needsServerConfirmation = false)
    {
        SetTenant(tenantId);

        if (aiConversationId == Guid.Empty)
            throw new DomainException("AIConversationId is required.");
        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("Message content is required.");

        AIConversationId = aiConversationId;
        Role = role;
        Content = content.Trim();
        ReferencedMenuItemIds = referencedMenuItemIds?.ToList() ?? [];
        NeedsServerConfirmation = needsServerConfirmation;
    }

    public Guid AIConversationId { get; private set; }
    public AIMessageRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public List<Guid> ReferencedMenuItemIds { get; private set; } = [];
    public bool NeedsServerConfirmation { get; private set; }

    public AIConversation? Conversation { get; private set; }
}
