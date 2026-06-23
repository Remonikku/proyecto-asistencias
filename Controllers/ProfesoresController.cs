using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;
using BCrypt.Net;

namespace GestionAsistenciasWeb.Controllers;

public class TeacherViewModel
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int IdRol { get; set; }
}

/// <summary>
/// Controlador para administrar Profesores (Docentes) conectándose a la base de datos real.
/// </summary>
public class ProfesoresController : Controller
{
    private readonly DataBaseHelper _dbHelper;
    private readonly Services.IEmailSender _emailSender;

    public ProfesoresController(DataBaseHelper dbHelper, Services.IEmailSender emailSender)
    {
        _dbHelper = dbHelper;
        _emailSender = emailSender;
    }

    /// <summary>
    /// RUTA: GET /Profesores/AdministrarProfesores
    /// Muestra la lista de profesores y alimenta el formulario de registro.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AdministrarProfesores()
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

        ViewData["Title"] = "Administrar Profesores";

        // 2. Cargamos roles desde la BD para alimentar el ComboBox/Select
        var rolesDb = await _dbHelper.GetRolesAsync();
        ViewBag.Roles = rolesDb;

        // 3. Cargamos los profesores con sus roles de la BD
        var profesoresDb = await _dbHelper.GetProfesoresAsync();
        var listaProfesores = new List<TeacherViewModel>();

        foreach (var p in profesoresDb)
        {
            listaProfesores.Add(new TeacherViewModel
            {
                Id = (int)p["id_profesor"],
                Nombre = p["nombre"]?.ToString() ?? "",
                Apellido = p["apellido"]?.ToString() ?? "",
                Usuario = p["usuario"]?.ToString() ?? "",
                Rol = p["nombre_rol"]?.ToString() ?? "",
                Email = p["email"]?.ToString() ?? "",
                IdRol = (int)p["fk_id_rol"]
            });
        }

        return View(listaProfesores);
    }

    /// <summary>
    /// RUTA: POST /Profesores/Agregar
    /// Registra un nuevo profesor con contraseña cifrada (BCrypt).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Agregar(string txtNombre, string txtApellido, string txtEmail, int cmbRol)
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

        if (string.IsNullOrWhiteSpace(txtNombre) || string.IsNullOrWhiteSpace(txtApellido) || string.IsNullOrWhiteSpace(txtEmail) || cmbRol <= 0)
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return RedirectToAction("AdministrarProfesores");
        }

        if (!txtEmail.Contains("@"))
        {
            TempData["Error"] = "El correo electrónico debe ser válido (contener '@').";
            return RedirectToAction("AdministrarProfesores");
        }

        try
        {
            // Generar contraseña aleatoria
            string tempPassword = GenerateRandomPassword();
            string passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword);

            // Insertar en la BD
            int result = await _dbHelper.InsertProfesorAsync(txtNombre, txtApellido, txtEmail, passwordHash, cmbRol, true);
            if (result > 0)
            {
                string usuarioGen = txtNombre.ToLower().Substring(0, 1) + txtApellido.ToLower();
                
                // Intentar enviar correo (real o simulado)
                var emailResult = await _emailSender.SendPasswordEmailAsync(txtEmail, $"{txtNombre} {txtApellido}", usuarioGen, tempPassword);
                
                string mailInfo = emailResult.success 
                    ? $" Se envió la contraseña temporal a su correo." 
                    : $" Correo guardado localmente (Simulado). Contraseña temporal: '{tempPassword}'.";

                TempData["Success"] = $"Profesor registrado exitosamente. Usuario generado: '{usuarioGen}'.{mailInfo}";
            }
            else
            {
                TempData["Error"] = "No se pudo registrar al profesor.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar: {ex.Message}";
        }

        return RedirectToAction("AdministrarProfesores");
    }

    private string GenerateRandomPassword()
    {
        const string validChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890";
        var random = new Random();
        var chars = new char[8];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = validChars[random.Next(validChars.Length)];
        }
        return new string(chars);
    }

    /// <summary>
    /// RUTA: POST /Profesores/Eliminar
    /// Elimina un profesor.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Eliminar(int idProfesor)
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
            int result = await _dbHelper.DeleteProfesorAsync(idProfesor);
            if (result > 0)
            {
                TempData["Success"] = "Profesor eliminado correctamente de la base de datos.";
            }
            else
            {
                TempData["Error"] = "No se pudo encontrar o eliminar al profesor.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al eliminar en la base de datos: {ex.Message}";
        }

        return RedirectToAction("AdministrarProfesores");
    }

    /// <summary>
    /// RUTA: POST /Profesores/Editar
    /// Actualiza los datos de un profesor.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Editar(int idProfesor, string txtNombre, string txtApellido, string txtEmail, int cmbRol)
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

        if (idProfesor <= 0 || string.IsNullOrWhiteSpace(txtNombre) || string.IsNullOrWhiteSpace(txtApellido) || string.IsNullOrWhiteSpace(txtEmail) || cmbRol <= 0)
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return RedirectToAction("AdministrarProfesores");
        }

        if (!txtEmail.Contains("@"))
        {
            TempData["Error"] = "El correo electrónico debe ser válido (contener '@').";
            return RedirectToAction("AdministrarProfesores");
        }

        try
        {
            int result = await _dbHelper.UpdateProfesorAsync(idProfesor, txtNombre, txtApellido, txtEmail, cmbRol);
            if (result > 0)
            {
                TempData["Success"] = "Datos del profesor actualizados correctamente.";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar al profesor.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar: {ex.Message}";
        }

        return RedirectToAction("AdministrarProfesores");
    }

    /// <summary>
    /// RUTA: POST /Profesores/RestablecerPassword
    /// Restablece la contraseña a una aleatoria y la envía por correo.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> RestablecerPassword(int idProfesor, string txtNombreCompleto, string txtUsuario, string txtEmail)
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

        if (idProfesor <= 0 || string.IsNullOrWhiteSpace(txtEmail))
        {
            TempData["Error"] = "Datos inválidos para el restablecimiento.";
            return RedirectToAction("AdministrarProfesores");
        }

        try
        {
            string tempPassword = GenerateRandomPassword();
            string passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword);

            // Cambiar contraseña y forzar cambio al primer acceso
            int result = await _dbHelper.UpdateProfesorPasswordAsync(idProfesor, passwordHash, true);
            if (result > 0)
            {
                var emailResult = await _emailSender.SendPasswordEmailAsync(txtEmail, txtNombreCompleto, txtUsuario, tempPassword);
                
                string mailInfo = emailResult.success 
                    ? $" Se envió la nueva contraseña al correo." 
                    : $" Correo guardado localmente (Simulado). Contraseña temporal: '{tempPassword}'.";

                TempData["Success"] = $"Contraseña restablecida exitosamente para {txtNombreCompleto}.{mailInfo}";
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar la contraseña.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al restablecer contraseña: {ex.Message}";
        }

        return RedirectToAction("AdministrarProfesores");
    }
}
