namespace BookIt.API.Models;

public enum EstadoItem
{
    SinReservar,
    Solicitado,
    Aceptado,
    Rechazado
}

public enum EstadoPropuesta
{
    Borrador,
    Solicitada,
    Confirmada
}

/// <summary>
/// Los estados se calculan a partir de las reservas para que no se desincronicen.
/// Requieren tener cargada la reserva de cada elemento.
/// </summary>
public static class PropuestaEstados
{
    public static EstadoItem GetEstado(this PropuestaItem item) => item switch
    {
        { Reserva.Confirmada: true } => EstadoItem.Aceptado,
        { Reserva: not null } => EstadoItem.Solicitado,
        { FechaRechazo: not null } => EstadoItem.Rechazado,
        _ => EstadoItem.SinReservar
    };

    public static EstadoPropuesta GetEstado(this Propuesta propuesta) =>
        propuesta.Items.Any(i => i.EsSalon && i.GetEstado() == EstadoItem.Aceptado) ? EstadoPropuesta.Confirmada
        : propuesta.TieneFechaFija() ? EstadoPropuesta.Solicitada
        : EstadoPropuesta.Borrador;

    /// <summary>La fecha no se puede cambiar mientras haya algo solicitado o aceptado.</summary>
    public static bool TieneFechaFija(this Propuesta propuesta) => propuesta.Items.Any(i => i.Reserva != null);
}
