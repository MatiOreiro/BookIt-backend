using BookIt.API.Infrastructure;

namespace BookIt.API.Models;

public enum EstadoInvitacion
{
    Abierta,
    Cerrada,
    Pausada,
    Finalizada
}

public static class InvitacionReglas
{
    /// <summary>Requiere tener cargada la propuesta con sus elementos y reservas.</summary>
    public static EstadoInvitacion GetEstado(this Invitacion invitacion, DateTime ahoraUtc)
    {
        var propuesta = invitacion.Propuesta!;

        if (propuesta.FechaEvento < DateOnly.FromDateTime(HorarioUruguay.ToLocal(ahoraUtc)))
            return EstadoInvitacion.Finalizada;
        if (propuesta.GetEstado() != EstadoPropuesta.Confirmada)
            return EstadoInvitacion.Pausada;
        return invitacion.Abierta ? EstadoInvitacion.Abierta : EstadoInvitacion.Cerrada;
    }

    /// <summary>Explicación para el invitado, o null si puede responder.</summary>
    public static string? GetMensaje(this EstadoInvitacion estado) => estado switch
    {
        EstadoInvitacion.Cerrada => "El organizador cerró las confirmaciones.",
        EstadoInvitacion.Pausada => "El organizador está actualizando los datos del evento.",
        EstadoInvitacion.Finalizada => "Este evento ya terminó.",
        _ => null
    };
}
