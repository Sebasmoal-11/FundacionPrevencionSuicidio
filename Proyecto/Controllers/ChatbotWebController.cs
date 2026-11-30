using Microsoft.AspNetCore.Mvc;
using Proyecto.Autenticacion;

namespace Proyecto.Controllers
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class ChatbotWebController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            if (User.Identity?.IsAuthenticated == true
                && (!User.HasClaim(Cuentas.Tipo, "usuario") || !User.IsInRole(Cuentas.RolUsuario)))
                return Forbid();

            return View();
        }
    }
}
