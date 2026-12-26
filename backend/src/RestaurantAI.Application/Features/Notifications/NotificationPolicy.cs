using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Features.Notifications;

public record DeliveryResult(NotificationState State, int? HttpStatus = null, string? MessageId = null);

public static class NotificationCalendar
{
    public static DateTime Local(Restaurant restaurant, DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId));

    // Apply destination windows in addition to the restaurant's own quiet hours.
    public static bool SmsOpen(Restaurant r, string phone, DateTime utc)
    {
        var hour = Local(r,utc).Hour;
        if (r.QuietStart < r.QuietEnd ? hour >= r.QuietStart && hour < r.QuietEnd :
            r.QuietStart > r.QuietEnd && (hour >= r.QuietStart || hour < r.QuietEnd)) return false;
        bool InZone(string zone, int first, int last)
        {
            var time = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(zone));
            return time.Hour >= first && time.Hour < last;
        }
        if (phone.StartsWith("+55"))
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(utc,TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"));
            return local.DayOfWeek != DayOfWeek.Sunday && local.Hour >= 10 &&
                local.Hour < (local.DayOfWeek == DayOfWeek.Saturday ? 14 : 20);
        }
        if (phone.StartsWith("+84"))
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(utc,TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));
            return local.Hour is >= 9 and < 11 or >= 15 and < 21;
        }
        if (phone.StartsWith("+1")) return InZone("Pacific/Honolulu",8,20) && InZone("America/St_Johns",8,20);
        if (phone.StartsWith("+91")) return InZone("Asia/Kolkata",10,21);
        if (phone.StartsWith("+33")) return InZone("Europe/Paris",8,21);
        if (phone.StartsWith("+57")) return InZone("America/Bogota",8,21);
        if (phone.StartsWith("+971")) return InZone("Asia/Dubai",7,21);
        if (phone.StartsWith("+966")) return InZone("Asia/Riyadh",8,22);
        if (phone.StartsWith("+7")) return InZone("Asia/Almaty",9,21);
        if (phone.StartsWith("+212")) return InZone("Africa/Casablanca",10,20);
        return true;
    }

    public static DateTime? ReminderSlot(Restaurant r, string phone, DateOnly date)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(r.TimeZoneId);
        var local = date.ToDateTime(new TimeOnly(r.SendHour,0));
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(-30);
        var requested = TimeZoneInfo.ConvertTimeToUtc(local,zone);
        for (var slot = requested; slot >= requested.AddDays(-3); slot = slot.AddMinutes(-30))
            if (SmsOpen(r,phone,slot)) return slot;
        return null;
    }

    public static (DateOnly Target, bool IncludeLeapDay) BirthdayWindow(DateOnly today, int lead)
    {
        var target = today.AddDays(lead);
        return (target, target.Month == 2 && target.Day == 28 && !DateTime.IsLeapYear(target.Year));
    }
}
