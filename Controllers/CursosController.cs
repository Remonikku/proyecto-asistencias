using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;

namespace GestionAsistenciasWeb.Controllers;

public class CourseViewModel
{
    public int Id { get; set; }
    public string Nivel { get; set; } = string.Empty;
    public string Letra { get; set; } = string.Empty;
    public string AnioLectivo { get; set; } = string.Empty;
    public int Cupo { get; set; }
    public int CantidadEstudiantes { get; set; }
    public List<StudentViewModel> Estudiantes { get; set; } = new List<StudentViewModel>();
}

/// <summary>
/// Controlador para administrar Cursos con base de datos real.
/// </summary>
public class CursosController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    public CursosController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    /// <summary>
    /// RUTA: GET /Cursos/AdministrarCursos
    /// Muestra el listado de cursos.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AdministrarCursos()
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

        ViewData["Title"] = "Administrar Cursos";

        // 2. Cargamos cursos de la BD y agrupamos los estudiantes por curso
        var cursosDb = await _dbHelper.GetCursosAsync();
        var alumnosDb = await _dbHelper.GetAlumnosAsync();
        var listaCursos = new List<CourseViewModel>();

        foreach (var c in cursosDb)
        {
            int cursoId = (int)c["id_curso"];
            
            // Filtrar los estudiantes que pertenecen a este curso
            var estudiantesCurso = new List<StudentViewModel>();
            foreach (var alumno in alumnosDb)
            {
                int idCursoAlumno = alumno.ContainsKey("id_curso") && alumno["id_curso"] is int idc ? idc : 0;
                if (idCursoAlumno == cursoId)
                {
                    estudiantesCurso.Add(new StudentViewModel
                    {
                        IdAlumno = (int)alumno["id_alumno"],
                        Nombre = alumno["nombre"]?.ToString() ?? "",
                        Apellido = alumno["apellido"]?.ToString() ?? "",
                        Rut = alumno["rut"]?.ToString() ?? "",
                        FechaNacimiento = alumno["fecha_nacimiento"] is DateTime dt ? dt.ToString("yyyy-MM-dd") : "",
                        Nivel = alumno["nivel"]?.ToString() ?? "",
                        Letra = alumno["letra"]?.ToString() ?? "",
                        AnioLectivo = alumno["año_lectivo"]?.ToString() ?? "",
                        IdCurso = idCursoAlumno
                    });
                }
            }

            listaCursos.Add(new CourseViewModel
            {
                Id = cursoId,
                Nivel = c["nivel"]?.ToString() ?? "",
                Letra = c["letra"]?.ToString() ?? "",
                AnioLectivo = c["año_lectivo"]?.ToString() ?? "",
                Cupo = 30, // Cupo por defecto didáctico
                CantidadEstudiantes = estudiantesCurso.Count,
                Estudiantes = estudiantesCurso
            });
        }

        return View(listaCursos);
    }

    /// <summary>
    /// RUTA: POST /Cursos/Agregar
    /// Registra un nuevo curso.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Agregar(int selNivel, string txtLetra)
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

        if (selNivel <= 0 || string.IsNullOrWhiteSpace(txtLetra))
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return RedirectToAction("AdministrarCursos");
        }

        try
        {
            int añoLectivo = DateTime.Now.Year;
            // 2. Insertamos en la BD
            int result = await _dbHelper.InsertCursoAsync(selNivel, txtLetra.Trim().ToUpper(), añoLectivo);
            if (result > 0)
            {
                TempData["Success"] = "Curso registrado correctamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo registrar el curso.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar el curso: {ex.Message}";
        }

        return RedirectToAction("AdministrarCursos");
    }

    /// <summary>
    /// RUTA: POST /Cursos/Eliminar
    /// Elimina un curso.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Eliminar(int idCurso)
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
            // 2. Eliminamos en la BD
            int result = await _dbHelper.DeleteCursoAsync(idCurso);
            if (result > 0)
            {
                TempData["Success"] = "Curso eliminado correctamente.";
            }
            else
            {
                TempData["Error"] = "No se pudo encontrar o eliminar el curso.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al eliminar en la base de datos (Verifique si el curso posee alumnos asignados o cargas académicas): {ex.Message}";
        }

        return RedirectToAction("AdministrarCursos");
    }

    /// <summary>
    /// RUTA: POST /Cursos/Editar
    /// Actualiza un curso en la base de datos.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Editar(int idCurso, int selNivel, string txtLetra, int txtAnioLectivo)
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

        if (idCurso <= 0 || selNivel <= 0 || string.IsNullOrWhiteSpace(txtLetra) || txtAnioLectivo <= 0)
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return RedirectToAction("AdministrarCursos");
        }

        try
        {
            int result = await _dbHelper.UpdateCursoAsync(idCurso, selNivel, txtLetra.Trim().ToUpper(), txtAnioLectivo);
            if (result > 0)
            {
                TempData["Success"] = "Curso actualizado correctamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar el curso.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarCursos");
    }
}
