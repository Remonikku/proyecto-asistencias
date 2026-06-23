using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using GestionAsistenciasWeb.Models;
using GestionAsistenciasWeb.Data;
using System.Threading.Tasks;

namespace GestionAsistenciasWeb.Controllers;

public class HomeController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    public HomeController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    public async Task<IActionResult> Dashboard()
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }
        string userRole = Request.Cookies["UserRole"] ?? "";
        if (string.IsNullOrEmpty(userRole))
        {
            return RedirectToAction("Login", "Account");
        }

        // Fetch dashboard statistics
        var stats = await _dbHelper.GetDashboardStatsAsync();
        ViewBag.TotalAlumnos = stats["total_alumnos"];
        ViewBag.TotalCursos = stats["total_cursos"];
        ViewBag.TotalProfesores = stats["total_profesores"];
        ViewBag.AsistenciaPromedio = Math.Round((double)stats["asistencia_promedio"], 1);

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
