namespace Proyecto.ViewModels;

public sealed record CasoComunicacion(int Id, string Nombre, bool Cerrado);

public sealed record MensajeComunicacion(int Id, bool Personal, string Contenido, DateTime Fecha);

public sealed record ComunicacionViewModel(
    IReadOnlyList<CasoComunicacion> Casos,
    CasoComunicacion? Caso,
    IReadOnlyList<MensajeComunicacion> Mensajes,
    bool Personal);
