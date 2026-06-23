using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using GestionAsistenciasWeb.Data;
using BCrypt.Net;

namespace GestionAsistenciasWeb.Controllers;

/// <summary>
/// Controlador para gestionar el inicio y cierre de sesión de usuarios (Autenticación).
/// </summary>
public class AccountController : Controller
{
    private readonly DataBaseHelper _dbHelper;

    // Inyectamos el DataBaseHelper mediante el constructor
    public AccountController(DataBaseHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    /// <summary>
    /// RUTA: GET /Account/Login
    /// Carga la vista del formulario de Login.
    /// </summary>
    [HttpGet]
    public IActionResult Login()
    {
        // Al ingresar al Login, aseguramos limpiar cualquier cookie de sesión anterior
        Response.Cookies.Delete("UserId");
        Response.Cookies.Delete("UserRole");
        Response.Cookies.Delete("UserName");
        ViewData["Title"] = "Iniciar Sesión";
        return View();
    }

    /// <summary>
    /// RUTA: POST /Account/Login
    /// Recibe las credenciales desde la vista del login y valida si son correctas.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Login(string txtUsuario, string txtPassword)
    {
        // 1. Intentamos obtener el usuario desde la base de datos
        var profesor = await _dbHelper.GetProfesorByUsuarioAsync(txtUsuario);

        if (profesor != null)
        {
            string passwordHash = profesor["password_hash"]?.ToString() ?? "";
            
            // 2. Verificamos la contraseña con BCrypt contra el hash de la base de datos
            bool esValida = false;
            try
            {
                esValida = BCrypt.Net.BCrypt.Verify(txtPassword, passwordHash);
            }
            catch
            {
                // En caso de que no tenga hash o falle la verificación de hash
                esValida = false;
            }

            if (esValida)
            {
                string idProfesor = profesor["id_profesor"].ToString()!;
                string rol = profesor["fk_id_rol"].ToString()!;
                string nombreCompleto = $"{profesor["nombre"]} {profesor["apellido"]}";
                bool debeCambiar = profesor.ContainsKey("debe_cambiar_password") && Convert.ToBoolean(profesor["debe_cambiar_password"]);

                // 3. Guardamos los datos de sesión didáctica en cookies simples
                Response.Cookies.Append("UserId", idProfesor);
                Response.Cookies.Append("UserRole", rol); // 1 = Administrador, 2 = Profesor
                Response.Cookies.Append("UserName", nombreCompleto);

                if (debeCambiar)
                {
                    Response.Cookies.Append("MustChangePassword", "1");
                    TempData["Warning"] = "Debe cambiar su contraseña por defecto antes de continuar.";
                    return RedirectToAction("CambiarPassword");
                }

                TempData["Success"] = $"¡Bienvenido al sistema, {nombreCompleto}!";

                // Redireccionamos según el rol
                if (rol == "2") // Profesor
                {
                    return RedirectToAction("ControlAsistencia", "Asistencia");
                }
                else // Administrador (u otros)
                {
                    return RedirectToAction("Dashboard", "Home");
                }
            }
        }
        else if (txtUsuario == "admin" && txtPassword == "admin123")
        {
            // Fallback didáctico en caso de que no se encuentre en la base de datos
            Response.Cookies.Append("UserId", "0");
            Response.Cookies.Append("UserRole", "1");
            Response.Cookies.Append("UserName", "Administrador");

            TempData["Success"] = "¡Bienvenido, Administrador (Acceso alternativo)!";
            return RedirectToAction("Dashboard", "Home");
        }

        // Si las credenciales no son válidas, guardamos un mensaje de error en TempData.
        TempData["Error"] = "Nombre de usuario o contraseña incorrectos.";
        
        // Redireccionamos de vuelta a la página de Login.
        return RedirectToAction("Login");
    }

    /// <summary>
    /// RUTA: GET /Account/Logout
    /// Cierra la sesión borrando las cookies creadas.
    /// </summary>
    [HttpGet]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("UserId");
        Response.Cookies.Delete("UserRole");
        Response.Cookies.Delete("UserName");
        Response.Cookies.Delete("MustChangePassword");
        
        TempData["Success"] = "Sesión cerrada correctamente.";
        return RedirectToAction("Login");
    }

    /// <summary>
    /// RUTA: GET /Account/CambiarPassword
    /// Formulario para forzar el cambio de contraseña.
    /// </summary>
    [HttpGet]
    public IActionResult CambiarPassword()
    {
        string userIdStr = Request.Cookies["UserId"] ?? "";
        if (string.IsNullOrEmpty(userIdStr))
        {
            return RedirectToAction("Login");
        }

        ViewData["Title"] = "Cambiar Contraseña";
        return View();
    }

    /// <summary>
    /// RUTA: POST /Account/CambiarPassword
    /// Actualiza la contraseña en la base de datos si cumple los estándares de seguridad.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CambiarPassword(string txtNuevaPassword, string txtConfirmarPassword)
    {
        string userIdStr = Request.Cookies["UserId"] ?? "";
        if (string.IsNullOrEmpty(userIdStr))
        {
            return RedirectToAction("Login");
        }

        int idProfesor = int.Parse(userIdStr);

        if (string.IsNullOrWhiteSpace(txtNuevaPassword) || string.IsNullOrWhiteSpace(txtConfirmarPassword))
        {
            TempData["Error"] = "Todos los campos son obligatorios.";
            return View();
        }

        if (txtNuevaPassword != txtConfirmarPassword)
        {
            TempData["Error"] = "Las contraseñas no coinciden.";
            return View();
        }

        // Estándares de seguridad: min 8 caracteres, 1 mayúscula, 1 minúscula, 1 número, 1 especial
        if (txtNuevaPassword.Length < 8)
        {
            TempData["Error"] = "La contraseña debe tener al menos 8 caracteres.";
            return View();
        }

        bool hasUpper = false;
        bool hasLower = false;
        bool hasDigit = false;
        bool hasSpecial = false;

        foreach (char c in txtNuevaPassword)
        {
            if (char.IsUpper(c)) hasUpper = true;
            else if (char.IsLower(c)) hasLower = true;
            else if (char.IsDigit(c)) hasDigit = true;
            else if ("@$!%*?&._-".Contains(c)) hasSpecial = true;
        }

        if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
        {
            TempData["Error"] = "La contraseña debe tener al menos una mayúscula, una minúscula, un número y un carácter especial (@$!%*?&._-).";
            return View();
        }

        try
        {
            string hash = BCrypt.Net.BCrypt.HashPassword(txtNuevaPassword);
            int result = await _dbHelper.UpdateProfesorPasswordAsync(idProfesor, hash, false);

            if (result > 0)
            {
                Response.Cookies.Delete("MustChangePassword");
                TempData["Success"] = "Contraseña cambiada exitosamente. Bienvenido/a al sistema.";
                
                string rol = Request.Cookies["UserRole"] ?? "";
                if (rol == "2")
                {
                    return RedirectToAction("ControlAsistencia", "Asistencia");
                }
                else
                {
                    return RedirectToAction("Dashboard", "Home");
                }
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar la contraseña en la base de datos.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al cambiar contraseña: {ex.Message}";
        }

        return View();
    }
}
