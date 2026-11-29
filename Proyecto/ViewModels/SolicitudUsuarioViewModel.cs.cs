namespace Proyecto.ViewModels
{
    // Solicitud tal como la ve el usuario dueño de la misma.
    // No incluye cédulas ni datos internos del personal.
    public class SolicitudUsuarioViewModel
    {
        public int IdSolicitud { get; set; }
        public string Codigo { get; set; } = "";
        public string Fecha { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Estado { get; set; } = "";
        public string Clave { get; set; } = "";
        public bool TieneProfesional { get; set; }
        public string Profesional { get; set; } = "";
        public string AsignadoEl { get; set; } = "";
    }
}