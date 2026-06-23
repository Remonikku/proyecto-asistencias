using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;

namespace GestionAsistenciasWeb.Controllers;

public class LoadViewModel
{
    public int Id { get; set; }
    public string Profesor { get; set; } = string.Empty;
    public string Asignatura { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int IdProfesor { get; set; }
    public int IdAsignatura { get; set; }
    public int IdCurso { get; set; }
}

/// <summary>
/// Controlador para administrar Cargas Académicas en la base de datos real.
/// </summary>
public class CargasController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    public CargasController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    /// <summary>
    /// RUTA: GET /Cargas/AdministrarCargas
    /// Carga la lista de asignaciones y alimenta los selectores del formulario.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AdministrarCargas()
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

        ViewData["Title"] = "Cargas Académicas";

        // 2. Cargamos las listas auxiliares para el formulario desde la BD
        // Profesores que son Docentes (rol 2)
        var todosProfesores = await _dbHelper.GetProfesoresAsync();
        var listaDocentes = new List<Dictionary<string, object>>();
        foreach (var p in todosProfesores)
        {
            if ((int)p["fk_id_rol"] == 2)
            {
                listaDocentes.Add(p);
            }
        }
        ViewBag.Profesores = listaDocentes;

        // Asignaturas
        ViewBag.Asignaturas = await _dbHelper.GetAsignaturasAsync();

        // Cursos
        ViewBag.Cursos = await _dbHelper.GetCursosAsync();

        // 3. Cargamos las cargas académicas existentes
        var cargasDb = await _dbHelper.GetCargasAcademicasAsync();
        var listaCargas = new List<LoadViewModel>();

        foreach (var ca in cargasDb)
        {
            listaCargas.Add(new LoadViewModel
            {
                Id = (int)ca["id_carga"],
                Profesor = ca["nombre_profesor"]?.ToString() ?? "",
                Asignatura = ca["nombre_asignatura"]?.ToString() ?? "",
                Curso = ca["curso_completo"]?.ToString() ?? "",
                IdProfesor = (int)ca["id_profesor"],
                IdAsignatura = (int)ca["id_asignatura"],
                IdCurso = (int)ca["id_curso"]
            });
        }

        return View(listaCargas);
    }

    /// <summary>
    /// RUTA: POST /Cargas/Agregar
    /// Asigna una carga académica en la BD.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Agregar(int selDocente, int selAsignatura, int selCurso)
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

        if (selDocente <= 0 || selAsignatura <= 0 || selCurso <= 0)
        {
            TempData["Error"] = "Todos los campos de la asignación son obligatorios.";
            return RedirectToAction("AdministrarCargas");
        }

        try
        {
            // 2. Registramos en la BD
            int result = await _dbHelper.InsertCargaAcademicaAsync(selDocente, selAsignatura, selCurso);
            if (result > 0)
            {
                TempData["Success"] = "Carga académica asignada exitosamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo asignar la carga académica.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar la asignación en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarCargas");
    }

    /// <summary>
    /// RUTA: POST /Cargas/Eliminar
    /// Elimina una carga académica.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Eliminar(int idCarga)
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
            // 2. Eliminamos de la BD
            int result = await _dbHelper.DeleteCargaAcademicaAsync(idCarga);
            if (result > 0)
            {
                TempData["Success"] = "Carga académica eliminada correctamente.";
            }
            else
            {
                TempData["Error"] = "No se pudo encontrar o eliminar la carga académica.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al eliminar en la base de datos (Verifique si la carga posee registros de asistencia asociados): {ex.Message}";
        }

        return RedirectToAction("AdministrarCargas");
    }

    /// <summary>
    /// RUTA: POST /Cargas/Editar
    /// Actualiza una asignación de carga académica.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Editar(int idCarga, int selDocente, int selAsignatura, int selCurso)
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

        if (idCarga <= 0 || selDocente <= 0 || selAsignatura <= 0 || selCurso <= 0)
        {
            TempData["Error"] = "Todos los campos de la asignación son obligatorios.";
            return RedirectToAction("AdministrarCargas");
        }

        try
        {
            int result = await _dbHelper.UpdateCargaAcademicaAsync(idCarga, selDocente, selAsignatura, selCurso);
            if (result > 0)
            {
                TempData["Success"] = "Carga académica actualizada correctamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar la carga académica.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarCargas");
    }
}
