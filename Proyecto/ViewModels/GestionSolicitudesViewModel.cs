namespace Proyecto.ViewModels
{
    public class GestionSolicitudesViewModel
    {
        public List<SolicitudFilaViewModel> Solicitudes { get; set; } = new();
        public List<SolicitudEstadoViewModel> Estados { get; set; } = new();
        public List<SolicitudSinCasoViewModel> SolicitudesSinCaso { get; set; } = new();
        public int Pagina { get; set; } = 1;
        public int TotalPaginas { get; set; } = 1;
        public int Total { get; set; }
        public int TotalGeneral { get; set; }
        public int? EstadoSeleccionado { get; set; }
        public string? Busqueda { get; set; }
        public string? Desde { get; set; }
        public string? Hasta { get; set; }
        public string? ErrorCarga { get; set; }
    }

    public class SolicitudFilaViewModel
    {
        public int IdSolicitud { get; set; }
        public string Codigo { get; set; } = "";
        public string FechaCorta { get; set; } = "";
        public string Fecha { get; set; } = "";
        public string Hora { get; set; } = "";
        public string Usuario { get; set; } = "";
        public string Iniciales { get; set; } = "";
        public string CedulaParcial { get; set; } = "";
        public string Motivo { get; set; } = "";
        public string Estado { get; set; } = "";
        public string Clave { get; set; } = "";
        public string ClaseEstado { get; set; } = "";
        public string CodigoCaso { get; set; } = "";
        public string Profesional { get; set; } = "";
        public string ProfesionalDesde { get; set; } = "";
    }

    public class SolicitudEstadoViewModel
    {
        public int IdEstadoSolicitud { get; set; }
        public string Nombre { get; set; } = "";
        public string Clave { get; set; } = "";
        public int Total { get; set; }
    }

    public class SolicitudSinCasoViewModel
    {
        public int IdSolicitud { get; set; }
        public string Texto { get; set; } = "";
    }

    public class SolicitudDetalleViewModel
    {
        public int IdSolicitud { get; set; }
        public string Codigo { get; set; } = "";
        public string Usuario { get; set; } = "";
        public string Cedula { get; set; } = "";
        public string FechaEnvio { get; set; } = "";
        public string Estado { get; set; } = "";
        public string Clave { get; set; } = "";
        public string ClaseEstado { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public bool TieneCaso { get; set; }
        public string CodigoCaso { get; set; } = "";
        public string Profesional { get; set; } = "";
        public string AsignadoEl { get; set; } = "";
        public List<string> AccionesPermitidas { get; set; } = new();
    }
}