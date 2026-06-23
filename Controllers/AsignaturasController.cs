using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;

namespace GestionAsistenciasWeb.Controllers;

public class SubjectViewModel
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Codigo { get; set; } = string.Empty;
    public int HorasSemanales { get; set; }
    public string HoraInicio { get; set; } = string.Empty;
    public string HoraFin { get; set; } = string.Empty;

    public string DuracionClase
    {
        get
        {
            if (TimeSpan.TryParse(HoraInicio, out var start) && TimeSpan.TryParse(HoraFin, out var end))
            {
                var diff = end - start;
                if (diff < TimeSpan.Zero)
                {
                    diff = diff.Add(TimeSpan.FromDays(1));
                }
                int totalMinutes = (int)diff.TotalMinutes;
                int hours = totalMinutes / 60;
                int minutes = totalMinutes % 60;
                if (hours > 0 && minutes > 0)
                    return $"{hours}h {minutes}m";
                else if (hours > 0)
                    return $"{hours}h";
                else
                    return $"{minutes}m";
            }
            return "N/A";
        }
    }
}

/// <summary>
/// Controlador para administrar Asignaturas con persistencia en la base de datos SQL.
/// </summary>
public class AsignaturasController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    public AsignaturasController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    /// <summary>
    /// RUTA: GET /Asignaturas/AdministrarAsignaturas
    /// Muestra el listado de asignaturas.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AdministrarAsignaturas()
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Control de autorización
        if (Request.Cookies["UserRole"] != "1")
        {
            TempData["Error"] = "Acceso denegado: Se requieren permisos de Administrador.";
            return RedirectToAction("Dashboard", "Home");
        }

        ViewData["Title"] = "Administrar Asignaturas";

        // 2. Cargamos desde la base de datos
        var asignaturasDb = await _dbHelper.GetAsignaturasAsync();
        var listaAsignaturas = new List<SubjectViewModel>();
        
        foreach (var asig in asignaturasDb)
        {
            int id = (int)asig["id_asignatura"];
            string nombre = asig["nombre_asignatura"].ToString()!;
            
            string hInicio = "08:00";
            string hFin = "09:30";
            if (asig.ContainsKey("hora_inicio") && asig["hora_inicio"] != null)
            {
                if (asig["hora_inicio"] is TimeSpan ts)
                    hInicio = ts.ToString(@"hh\:mm");
                else
                    hInicio = asig["hora_inicio"].ToString()!;
            }
            if (asig.ContainsKey("hora_fin") && asig["hora_fin"] != null)
            {
                if (asig["hora_fin"] is TimeSpan ts)
                    hFin = ts.ToString(@"hh\:mm");
                else
                    hFin = asig["hora_fin"].ToString()!;
            }

            // Calculamos un código de asignatura didáctico
            string codigo = nombre.Length >= 3 ? $"{nombre.Substring(0, 3).ToUpper()}-101" : $"ASG-{id}";

            int horasSemanales = 4;
            if (asig.ContainsKey("horas_semanales") && asig["horas_semanales"] != null)
            {
                horasSemanales = Convert.ToInt32(asig["horas_semanales"]);
            }

            listaAsignaturas.Add(new SubjectViewModel
            {
                Id = id,
                Nombre = nombre,
                Codigo = codigo,
                HorasSemanales = horasSemanales,
                HoraInicio = hInicio,
                HoraFin = hFin
            });
        }

        return View(listaAsignaturas);
    }

    /// <summary>
    /// RUTA: POST /Asignaturas/Agregar
    /// Inserta una nueva asignatura.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Agregar(string txtAsignaturaNombre, int numHorasSemanales = 4)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Control de autorización
        if (Request.Cookies["UserRole"] != "1")
        {
            TempData["Error"] = "Acceso denegado: Se requieren permisos de Administrador.";
            return RedirectToAction("Dashboard", "Home");
        }

        if (string.IsNullOrWhiteSpace(txtAsignaturaNombre))
        {
            TempData["Error"] = "El nombre de la asignatura es obligatorio.";
            return RedirectToAction("AdministrarAsignaturas");
        }

        try
        {
            // 2. Insertar en la BD
            int result = await _dbHelper.InsertAsignaturaAsync(txtAsignaturaNombre, numHorasSemanales);
            if (result > 0)
            {
                TempData["Success"] = "Asignatura registrada correctamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo registrar la asignatura.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarAsignaturas");
    }

    /// <summary>
    /// RUTA: POST /Asignaturas/Eliminar
    /// Elimina una asignatura.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Eliminar(int idAsignatura)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Control de autorización
        if (Request.Cookies["UserRole"] != "1")
        {
            TempData["Error"] = "Acceso denegado: Se requieren permisos de Administrador.";
            return RedirectToAction("Dashboard", "Home");
        }

        try
        {
            // 2. Eliminar en la BD
            int result = await _dbHelper.DeleteAsignaturaAsync(idAsignatura);
            if (result > 0)
            {
                TempData["Success"] = "Asignatura eliminada correctamente.";
            }
            else
            {
                TempData["Error"] = "No se pudo encontrar o eliminar la asignatura.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al eliminar en la base de datos (Verifique si la asignatura está asignada a alguna Carga Académica): {ex.Message}";
        }

        return RedirectToAction("AdministrarAsignaturas");
    }

    /// <summary>
    /// RUTA: POST /Asignaturas/Editar
    /// Actualiza una asignatura.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Editar(int idAsignatura, string txtAsignaturaNombre, string txtHoraInicio, string txtHoraFin, int numHorasSemanales)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Control de autorización
        if (Request.Cookies["UserRole"] != "1")
        {
            TempData["Error"] = "Acceso denegado: Se requieren permisos de Administrador.";
            return RedirectToAction("Dashboard", "Home");
        }

        if (idAsignatura <= 0 || string.IsNullOrWhiteSpace(txtAsignaturaNombre))
        {
            TempData["Error"] = "El nombre de la asignatura es obligatorio.";
            return RedirectToAction("AdministrarAsignaturas");
        }

        try
        {
            int result = await _dbHelper.UpdateAsignaturaAsync(idAsignatura, txtAsignaturaNombre, txtHoraInicio, txtHoraFin, numHorasSemanales);
            if (result > 0)
            {
                TempData["Success"] = "Asignatura actualizada correctamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar la asignatura.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarAsignaturas");
    }
}
