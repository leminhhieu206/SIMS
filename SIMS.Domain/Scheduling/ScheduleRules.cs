namespace SIMS.Domain.Scheduling;

public static class ScheduleRules
{
    public static bool Overlaps(int dayA, int startA, int endA, DateTime fromA, DateTime toA,
        int dayB, int startB, int endB, DateTime fromB, DateTime toB)
    {
        if (dayA != dayB || startA >= endB || startB >= endA) return false;
        var from = fromA.Date > fromB.Date ? fromA.Date : fromB.Date;
        var to = toA.Date < toB.Date ? toA.Date : toB.Date;
        var offset = (dayA - IsoDay(from) + 7) % 7;
        return from <= to && (to - from).Days >= offset;
    }
    public static int IsoDay(DateTime date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
    public static DateTime Monday(DateTime date) => date.Date.AddDays(1 - IsoDay(date));
    public static string DayName(int day) => day == 7 ? "Chủ nhật" : $"Thứ {day + 1}";
    public static string Time(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
