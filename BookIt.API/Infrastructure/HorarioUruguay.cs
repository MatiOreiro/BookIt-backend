using System.Globalization;

namespace BookIt.API.Infrastructure;

/// <summary>Las fechas y horas de los eventos son siempre las de Uruguay, sin importar dónde esté el usuario.</summary>
public static class HorarioUruguay
{
    // Los servidores Windows sin ICU solo conocen el nombre propio de Windows.
    private static readonly TimeZoneInfo Zona =
        TimeZoneInfo.TryFindSystemTimeZoneById("America/Montevideo", out var zona)
            ? zona
            : TimeZoneInfo.FindSystemTimeZoneById("Montevideo Standard Time");

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);

    public static string ToHoraLocal(DateTime utc) => ToLocal(utc).ToString("HH:mm", CultureInfo.InvariantCulture);

    public static DateTime ToUtcSlot(DateOnly fecha, TimeOnly hora)
    {
        if (hora.Minute % 30 != 0 || hora.Second != 0 || hora.Millisecond != 0)
            throw new ArgumentException("El horario debe ser en punto o y media.");

        return TimeZoneInfo.ConvertTimeToUtc(fecha.ToDateTime(hora), Zona);
    }
}
