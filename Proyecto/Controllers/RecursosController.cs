using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Proyecto.Controllers;

[AllowAnonymous]
public sealed class RecursosController : Controller
{
    [HttpGet("/recursos-de-ayuda")]
    public IActionResult Index() => View();
}
