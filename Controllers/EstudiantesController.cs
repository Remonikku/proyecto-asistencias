using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;

namespace GestionAsistenciasWeb.Controllers;

/// <summary>
/// Modelo de datos que representa a un Estudiante (Alumno) para la vista.
/// </summary>
public class StudentViewModel
{
    public int IdAlumno { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Rut { get; set; } = string.Empty;
    public string FechaNacimiento { get; set; } = string.Empty;
    public string Nivel { get; set; } = string.Empty;
    public string Letra { get; set; } = string.Empty;
    public string AnioLectivo { get; set; } = string.Empty;
    public int IdCurso { get; set; }
}

/// <summary>
/// Controlador para administrar Estudiantes con conexión a la base de datos real.
/// </summary>
public class EstudiantesController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    public EstudiantesController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    /// <summary>
    /// RUTA: GET /Estudiantes/AdministrarEstudiantes
    /// Muestra la página principal con el listado de estudiantes desde la BD.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AdministrarEstudiantes()
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Control de autorización: Solo administradores (rol 1) pueden entrar
        if (Request.Cookies["UserRole"] != "1")
        {
            TempData["Error"] = "Acceso denegado: Se requieren permisos de Administrador.";
            return RedirectToAction("Dashboard", "Home");
        }

        ViewData["Title"] = "Administrar Estudiantes";

        // 2. Cargamos cursos de la BD para alimentar el ComboBox/Select del formulario
        var cursosDb = await _dbHelper.GetCursosAsync();
        ViewBag.Cursos = cursosDb;

        // 3. Cargamos los estudiantes con su correspondiente curso usando el helper
        var alumnosDb = await _dbHelper.GetAlumnosAsync();
        var listaEstudiantes = new List<StudentViewModel>();
        
        foreach (var alumno in alumnosDb)
        {
            listaEstudiantes.Add(new StudentViewModel
            {
                IdAlumno = (int)alumno["id_alumno"],
                Nombre = alumno["nombre"]?.ToString() ?? "",
                Apellido = alumno["apellido"]?.ToString() ?? "",
                Rut = alumno["rut"]?.ToString() ?? "",
                FechaNacimiento = alumno["fecha_nacimiento"] is DateTime dt ? dt.ToString("yyyy-MM-dd") : "",
                Nivel = alumno["nivel"]?.ToString() ?? "",
                Letra = alumno["letra"]?.ToString() ?? "",
                AnioLectivo = alumno["año_lectivo"]?.ToString() ?? "",
                IdCurso = alumno["id_curso"] is int idc ? idc : 0
            });
        }

        return View(listaEstudiantes);
    }

    /// <summary>
    /// RUTA: POST /Estudiantes/Agregar
    /// Recibe los datos enviados desde el formulario HTML para registrar un nuevo alumno en la BD.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Agregar(string txtNombre, string txtApellidos, string txtRut, string clndFechaNacimiento, int cmbCurso)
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

        // Validación básica
        if (string.IsNullOrWhiteSpace(txtNombre) || string.IsNullOrWhiteSpace(txtApellidos) || string.IsNullOrWhiteSpace(txtRut) || cmbCurso <= 0)
        {
            TempData["Error"] = "Todos los campos (incluyendo el curso) son obligatorios.";
            return RedirectToAction("AdministrarEstudiantes");
        }

        // Intentar parsear la fecha de nacimiento
        DateTime fechaNac = DateTime.Today;
        if (!string.IsNullOrEmpty(clndFechaNacimiento))
        {
            DateTime.TryParse(clndFechaNacimiento, out fechaNac);
        }

        try
        {
            // 2. Insertamos el alumno en la base de datos
            int result = await _dbHelper.InsertAlumnoAsync(txtRut, txtNombre, txtApellidos, fechaNac, cmbCurso);
            
            if (result > 0)
            {
                TempData["Success"] = "Estudiante registrado exitosamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo registrar al estudiante en la base de datos.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarEstudiantes");
    }

    /// <summary>
    /// RUTA: POST /Estudiantes/Eliminar
    /// Elimina un estudiante de la base de datos a partir de su ID.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Eliminar(int idAlumno)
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
            // 2. Eliminamos de la base de datos
            int result = await _dbHelper.DeleteAlumnoAsync(idAlumno);
            
            if (result > 0)
            {
                TempData["Success"] = "Estudiante eliminado correctamente de la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo encontrar o eliminar al estudiante.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al eliminar en la base de datos (Verifique si el alumno posee registros de asistencia): {ex.Message}";
        }

        return RedirectToAction("AdministrarEstudiantes");
    }

    /// <summary>
    /// RUTA: POST /Estudiantes/Editar
    /// Actualiza los datos de un estudiante en la base de datos.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Editar(int idAlumno, string txtRut, string txtNombre, string txtApellidos, string clndFechaNacimiento, int cmbCurso)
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

        // Validación básica
        if (idAlumno <= 0 || string.IsNullOrWhiteSpace(txtNombre) || string.IsNullOrWhiteSpace(txtApellidos) || string.IsNullOrWhiteSpace(txtRut) || cmbCurso <= 0)
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return RedirectToAction("AdministrarEstudiantes");
        }

        // Intentar parsear la fecha de nacimiento
        DateTime fechaNac = DateTime.Today;
        if (!string.IsNullOrEmpty(clndFechaNacimiento))
        {
            DateTime.TryParse(clndFechaNacimiento, out fechaNac);
        }

        try
        {
            int result = await _dbHelper.UpdateAlumnoAsync(idAlumno, txtRut, txtNombre, txtApellidos, fechaNac, cmbCurso);
            if (result > 0)
            {
                TempData["Success"] = "Estudiante actualizado exitosamente en la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar el estudiante en la base de datos.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarEstudiantes");
    }
}
