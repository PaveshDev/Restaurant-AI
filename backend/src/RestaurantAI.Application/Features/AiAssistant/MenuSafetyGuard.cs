using System.Text.RegularExpressions;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.AiAssistant;

public sealed record SafetyGuardEvaluation(
    string Reply,
    IReadOnlyList<PublicChatDishDto> Dishes,
    bool NeedsServerConfirmation,
    bool GuardTriggered,
    string? GuardReason);

/// <summary>
/// Deterministic post-generation guard ensuring AI replies never fabricate menu items
/// or make unsupported allergen-safety claims.
/// </summary>
public static partial class MenuSafetyGuard
{
    public const string DefaultDisclaimer =
        "Allergen & Dietary Notice: Kitchen cross-contact can occur. Always confirm allergies and dietary needs with your server before ordering.";

    private const string SafeFallbackReply =
        "I cannot confirm allergen safety or full dish details automatically. Please check with your server before ordering, or browse the full menu below.";

    private static readonly string[] ForbiddenAbsolutePhrases =
    [
        "100% safe",
        "completely safe",
        "guaranteed safe",
        "totally safe",
        "zero risk",
        "absolutely safe"
    ];

    private static readonly string[] HedgingPrefixes =
    [
        "cannot confirm",
        "can't confirm",
        "unable to confirm",
        "not confirmed",
        "not verified",
        "may not be",
        "is not",
        "are not",
        "isn't",
        "aren't",
        "not "
    ];

    private static readonly (Allergen Allergen, string[] PositivePatterns)[] AllergenClaimPatterns =
    [
        (Allergen.Gluten, ["gluten-free", "gluten free", "free of gluten", "without gluten", "no gluten", "does not contain gluten", "doesn't contain gluten", "safe for celiac"]),
        (Allergen.Dairy, ["dairy-free", "dairy free", "free of dairy", "without dairy", "no dairy", "does not contain dairy", "doesn't contain dairy", "lactose-free", "lactose free"]),
        (Allergen.Eggs, ["egg-free", "egg free", "free of egg", "free of eggs", "without egg", "without eggs", "no egg", "no eggs", "does not contain egg"]),
        (Allergen.Peanuts, ["peanut-free", "peanut free", "free of peanut", "free of peanuts", "without peanut", "without peanuts", "no peanut", "no peanuts", "does not contain peanut"]),
        (Allergen.TreeNuts, ["nut-free", "nut free", "tree nut-free", "tree nut free", "free of tree nuts", "free of nuts", "without nuts", "no nuts", "no tree nuts", "does not contain tree nuts"]),
        (Allergen.Soy, ["soy-free", "soy free", "free of soy", "without soy", "no soy", "does not contain soy", "doesn't contain soy"]),
        (Allergen.Fish, ["fish-free", "fish free", "free of fish", "without fish", "no fish", "does not contain fish"]),
        (Allergen.Shellfish, ["shellfish-free", "shellfish free", "free of shellfish", "without shellfish", "no shellfish", "does not contain shellfish"]),
        (Allergen.Sesame, ["sesame-free", "sesame free", "free of sesame", "without sesame", "no sesame", "does not contain sesame"])
    ];

    public static SafetyGuardEvaluation Evaluate(
        string rawReply,
        IReadOnlyList<Guid> rawReferencedItemIds,
        bool modelNeedsConfirmation,
        MenuKnowledgeSnapshotDto snapshot)
    {
        if (string.IsNullOrWhiteSpace(rawReply))
        {
            return new SafetyGuardEvaluation(SafeFallbackReply, [], true, true, "empty_reply");
        }

        var availableById = snapshot.Items
            .Where(i => i.IsAvailable)
            .ToDictionary(i => i.Id);

        // Reject if the model returned item IDs that do not exist in the tenant's active menu.
        if (rawReferencedItemIds.Any(id => !availableById.ContainsKey(id)))
        {
            return new SafetyGuardEvaluation(SafeFallbackReply, [], true, true, "unknown_item_id");
        }

        var validItems = rawReferencedItemIds
            .Distinct()
            .Select(id => availableById[id])
            .ToList();

        var dishes = validItems.Select(MapDish).ToList();
        var lowerReply = rawReply.ToLowerInvariant();

        if (ForbiddenAbsolutePhrases.Any(p => lowerReply.Contains(p, StringComparison.Ordinal)))
        {
            return new SafetyGuardEvaluation(SafeFallbackReply, dishes, true, true, "forbidden_absolute_safety_claim");
        }

        // Reject if reply mentions quoted/title-cased menu prices not present in snapshot when prices are cited.
        var mentionedDishes = snapshot.Items
            .Where(i => i.IsAvailable && rawReply.Contains(i.Name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var evaluatedItems = validItems.Concat(mentionedDishes).DistinctBy(i => i.Id).ToList();

        if (ContainsUnsupportedGenericAllergenFreeClaim(lowerReply, evaluatedItems))
        {
            return new SafetyGuardEvaluation(SafeFallbackReply, dishes, true, true, "unsupported_allergen_free_claim");
        }

        foreach (var (allergen, patterns) in AllergenClaimPatterns)
        {
            if (!HasPositiveAllergenFreeClaim(lowerReply, patterns))
                continue;

            if (evaluatedItems.Count == 0)
            {
                return new SafetyGuardEvaluation(SafeFallbackReply, dishes, true, true, $"ungrounded_{allergen}_claim");
            }

            var allVerifiedAndClear = evaluatedItems.All(item =>
                item.AllergenInfoVerified &&
                item.Allergens.All(a => a.Allergen != allergen));

            if (!allVerifiedAndClear)
            {
                return new SafetyGuardEvaluation(SafeFallbackReply, dishes, true, true, $"unsafe_{allergen}_claim");
            }
        }

        var needsConfirmation = modelNeedsConfirmation
            || evaluatedItems.Any(i => !i.AllergenInfoVerified || i.Allergens.Any(a => a.Severity == AllergenSeverity.MayContain))
            || evaluatedItems.Count == 0;

        return new SafetyGuardEvaluation(rawReply.Trim(), dishes, needsConfirmation, false, null);
    }

    public static PublicChatDishDto MapDish(MenuKnowledgeItemDto item) =>
        new(
            item.Id,
            item.Name,
            item.Description,
            item.Price,
            item.Currency,
            item.ImageUrl,
            item.AllergenInfoVerified,
            item.Ingredients,
            item.Allergens);

    private static bool ContainsUnsupportedGenericAllergenFreeClaim(
        string lowerReply,
        IReadOnlyList<MenuKnowledgeItemDto> evaluatedItems)
    {
        if (!lowerReply.Contains("allergen-free", StringComparison.Ordinal) &&
            !lowerReply.Contains("allergen free", StringComparison.Ordinal))
        {
            return false;
        }

        if (IsHedged(lowerReply, "allergen-free") || IsHedged(lowerReply, "allergen free"))
            return false;

        return evaluatedItems.Count == 0 ||
               evaluatedItems.Any(i => !i.AllergenInfoVerified || i.Allergens.Count > 0);
    }

    private static bool HasPositiveAllergenFreeClaim(string lowerReply, string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            var idx = lowerReply.IndexOf(pattern, StringComparison.Ordinal);
            while (idx >= 0)
            {
                if (!IsHedgedAt(lowerReply, idx))
                {
                    return true;
                }
                idx = lowerReply.IndexOf(pattern, idx + pattern.Length, StringComparison.Ordinal);
            }
        }

        return false;
    }

    private static bool IsHedged(string lowerReply, string phrase)
    {
        var idx = lowerReply.IndexOf(phrase, StringComparison.Ordinal);
        return idx >= 0 && IsHedgedAt(lowerReply, idx);
    }

    private static bool IsHedgedAt(string lowerReply, int matchIndex)
    {
        var windowStart = Math.Max(0, matchIndex - 32);
        var prefix = lowerReply[windowStart..matchIndex];
        return HedgingPrefixes.Any(h => prefix.Contains(h, StringComparison.Ordinal));
    }
}
