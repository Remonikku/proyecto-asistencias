using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using GestionAsistenciasWeb.Data;

namespace GestionAsistenciasWeb.Controllers;

/// <summary>
/// Modelo de datos para gestionar la asistencia individual de cada estudiante en la vista.
/// </summary>
public class AttendanceStudentViewModel
{
    public int IdAlumno { get; set; }
    public string Rut { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public bool Presente { get; set; }
    
    // Métricas por asignatura
    public int DiasPresente { get; set; }
    public int DiasTotal { get; set; }
    public double PromedioSemanal { get; set; }
    public double PorcentajeAsistencia { get; set; }
    
    // Métricas generales
    public int DiasPresenteGeneral { get; set; }
    public int DiasTotalGeneral { get; set; }
    public double PorcentajeAsistenciaGeneral { get; set; }
}

/// <summary>
/// Controlador para registrar la asistencia real de los alumnos en la base de datos SQL.
/// </summary>
public class AsistenciaController : Controller
{
    private readonly DataBaseHelper _dbHelper;
    private readonly string _connectionString;

    public AsistenciaController(DataBaseHelper dbHelper, IConfiguration configuration)
    {
        _dbHelper = dbHelper;
        _connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\bdregistro.mdf;Integrated Security=True;Connect Timeout=30";
    }

    /// <summary>
    /// RUTA: GET /Asistencia/ControlAsistencia
    /// Muestra la pantalla para tomar asistencia con filtros dinámicos basados en la BD.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ControlAsistencia(int? curso, int? asignatura)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        var listaAlumnos = await PrepareAttendanceDataAsync(curso, asignatura);
        if (listaAlumnos == null)
        {
            TempData["Error"] = "Inicie sesión para acceder al control de asistencia.";
            return RedirectToAction("Login", "Account");
        }

        return View(listaAlumnos);
    }

    /// <summary>
    /// RUTA: GET /Asistencia/ReporteAsistencias
    /// Muestra el reporte de cantidad de asistencias de los estudiantes con filtros de búsqueda.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ReporteAsistencias(int? curso, int? asignatura)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        var listaAlumnos = await PrepareAttendanceDataAsync(curso, asignatura);
        if (listaAlumnos == null)
        {
            TempData["Error"] = "Inicie sesión para acceder al reporte de asistencias.";
            return RedirectToAction("Login", "Account");
        }

        return View(listaAlumnos);
    }

    /// <summary>
    /// Método auxiliar privado para preparar y computar las estadísticas y registros de asistencia
    /// de un curso y asignatura de forma dinámica.
    /// </summary>
    private async Task<List<AttendanceStudentViewModel>?> PrepareAttendanceDataAsync(int? curso, int? asignatura)
    {
        // 1. Validar sesión
        string userRole = Request.Cookies["UserRole"] ?? "";
        string userIdStr = Request.Cookies["UserId"] ?? "";
        
        if (string.IsNullOrEmpty(userRole) || string.IsNullOrEmpty(userIdStr))
        {
            return null;
        }

        int idProfesor = int.Parse(userIdStr);

        // 2. Cargar cursos permitidos según el rol
        List<Dictionary<string, object>> cursos = new();
        if (userRole == "2") // Profesor: solo ve sus cursos asignados
        {
            cursos = await _dbHelper.GetCursosByProfesorAsync(idProfesor);
        }
        else // Administrador (rol 1): ve todos los cursos
        {
            cursos = await _dbHelper.GetCursosAsync();
        }

        if (cursos.Count == 0)
        {
            ViewBag.Cursos = new List<Dictionary<string, object>>();
            ViewBag.Asignaturas = new List<Dictionary<string, object>>();
            return new List<AttendanceStudentViewModel>();
        }

        // Resolver curso seleccionado (por defecto el primero de la lista)
        int selectedCursoId = curso ?? (int)cursos[0]["id_curso"];
        ViewBag.SelectedCursoId = selectedCursoId;
        ViewBag.Cursos = cursos;

        // 3. Cargar asignaturas/cargas disponibles para el curso seleccionado
        List<Dictionary<string, object>> asignaturas = new();
        if (userRole == "2") // Profesor
        {
            asignaturas = await _dbHelper.GetAsignaturasByProfesorAndCursoAsync(idProfesor, selectedCursoId);
        }
        else // Administrador
        {
            // Consultamos asignaturas ligadas al curso usando una TABLA TEMPORAL con tipos TIME
            using (var conn = new SqlConnection(_connectionString))
            {
                string sql = @"
                    CREATE TABLE #TempAsigAdmin (id_asignatura INT, nombre_asignatura VARCHAR(100), hora_inicio TIME, hora_fin TIME);
                    
                    INSERT INTO #TempAsigAdmin
                    SELECT DISTINCT a.id_asignatura, a.nombre_asignatura, a.hora_inicio, a.hora_fin
                    FROM asignaturas a
                    INNER JOIN cargas_academicas ca ON a.id_asignatura = ca.fk_id_asignatura
                    WHERE ca.fk_id_curso = @idCurso;
                    
                    SELECT id_asignatura, nombre_asignatura, hora_inicio, hora_fin FROM #TempAsigAdmin ORDER BY nombre_asignatura;
                    DROP TABLE #TempAsigAdmin;";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@idCurso", selectedCursoId);
                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            asignaturas.Add(new Dictionary<string, object>
                            {
                                { "id_asignatura", reader.GetInt32(0) },
                                { "nombre_asignatura", reader.GetString(1) },
                                { "hora_inicio", reader.GetValue(2) },
                                { "hora_fin", reader.GetValue(3) }
                            });
                        }
                    }
                }
            }
        }

        if (asignaturas.Count == 0)
        {
            ViewBag.Asignaturas = new List<Dictionary<string, object>>();
            return new List<AttendanceStudentViewModel>();
        }

        // Resolver asignatura seleccionada (por defecto la primera, o si no pertenece al curso seleccionado)
        int selectedAsignaturaId = asignatura ?? (int)asignaturas[0]["id_asignatura"];
        bool asignaturaValida = false;
        foreach (var a in asignaturas)
        {
            if ((int)a["id_asignatura"] == selectedAsignaturaId)
            {
                asignaturaValida = true;
                break;
            }
        }
        if (!asignaturaValida)
        {
            selectedAsignaturaId = (int)asignaturas[0]["id_asignatura"];
        }
        ViewBag.SelectedAsignaturaId = selectedAsignaturaId;
        ViewBag.Asignaturas = asignaturas;

        // Guardamos los nombres para pintar la información de estado
        string nombreCurso = "";
        foreach (var c in cursos)
        {
            if ((int)c["id_curso"] == selectedCursoId)
            {
                nombreCurso = c.ContainsKey("curso_completo") ? c["curso_completo"].ToString()! : $"{c["nivel"]}° Medio {c["letra"]}";
                break;
            }
        }
        string nombreAsignatura = "";
        foreach (var a in asignaturas)
        {
            if ((int)a["id_asignatura"] == selectedAsignaturaId)
            {
                nombreAsignatura = a["nombre_asignatura"].ToString()!;
                break;
            }
        }
        ViewBag.SelectedCursoNombre = nombreCurso;
        ViewBag.SelectedAsignaturaNombre = nombreAsignatura;

        // 4. Cargar la lista de estudiantes inscritos en el curso
        var alumnosDb = await _dbHelper.GetAlumnosByCursoAsync(selectedCursoId);
        var listaAlumnos = new List<AttendanceStudentViewModel>();

        // 5. Obtener Carga ID y verificar si ya se tomó asistencia hoy para mostrar los estados actuales
        List<int> presentesHoy = new();
        int idCarga = await ObtenerCargaId(selectedCursoId, selectedAsignaturaId, userRole, idProfesor);
        if (idCarga > 0)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                string sql = "SELECT fk_id_alumno FROM asistencias WHERE fk_id_carga = @idCarga AND estado = 1 AND CAST(fecha AS DATE) = CAST(GETDATE() AS DATE)";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@idCarga", idCarga);
                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            presentesHoy.Add(reader.GetInt32(0));
                        }
                    }
                }
            }
        }

        // Obtener estadísticas de asistencia por alumno para este curso/asignatura y a nivel general
        var statsAsignatura = new Dictionary<int, (int presente, int total)>();
        var statsGeneral = new Dictionary<int, (int presente, int total)>();

        using (var conn = new SqlConnection(_connectionString))
        {
            await conn.OpenAsync();
            
            if (idCarga > 0)
            {
                string sqlAsig = @"
                    SELECT fk_id_alumno, 
                           SUM(CASE WHEN estado = 1 THEN 1 ELSE 0 END) AS presente, 
                           COUNT(*) AS total 
                    FROM asistencias 
                    WHERE fk_id_carga = @idCarga 
                    GROUP BY fk_id_alumno";
                using (var cmd = new SqlCommand(sqlAsig, conn))
                {
                    cmd.Parameters.AddWithValue("@idCarga", idCarga);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            statsAsignatura[reader.GetInt32(0)] = (reader.GetInt32(1), reader.GetInt32(2));
                        }
                    }
                }
            }

            string sqlGen = @"
                SELECT fk_id_alumno, 
                       SUM(CASE WHEN estado = 1 THEN 1 ELSE 0 END) AS presente, 
                       COUNT(*) AS total 
                FROM asistencias 
                GROUP BY fk_id_alumno";
            using (var cmd = new SqlCommand(sqlGen, conn))
            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    statsGeneral[reader.GetInt32(0)] = (reader.GetInt32(1), reader.GetInt32(2));
                }
            }
        }

        foreach (var a in alumnosDb)
        {
            int idAlumno = (int)a["id_alumno"];
            
            int asigPresente = 0, asigTotal = 0;
            if (statsAsignatura.TryGetValue(idAlumno, out var asigStat))
            {
                asigPresente = asigStat.presente;
                asigTotal = asigStat.total;
            }

            int genPresente = 0, genTotal = 0;
            if (statsGeneral.TryGetValue(idAlumno, out var genStat))
            {
                genPresente = genStat.presente;
                genTotal = genStat.total;
            }

            double promSemanal = Math.Round((double)asigPresente / 18.0, 2);
            double pctAsig = asigTotal > 0 ? Math.Round((double)asigPresente / asigTotal * 100, 1) : 100.0;
            double pctGen = genTotal > 0 ? Math.Round((double)genPresente / genTotal * 100, 1) : 100.0;

            listaAlumnos.Add(new AttendanceStudentViewModel
            {
                IdAlumno = idAlumno,
                Rut = a["rut"]?.ToString() ?? "",
                Nombre = a["nombre"]?.ToString() ?? "",
                Apellido = a["apellido"]?.ToString() ?? "",
                Curso = nombreCurso,
                Presente = presentesHoy.Contains(idAlumno),
                
                DiasPresente = asigPresente,
                DiasTotal = asigTotal,
                PromedioSemanal = promSemanal,
                PorcentajeAsistencia = pctAsig,
                
                DiasPresenteGeneral = genPresente,
                DiasTotalGeneral = genTotal,
                PorcentajeAsistenciaGeneral = pctGen
            });
        }

        // Cargar historial de asistencia para los modales individuales de los estudiantes
        var studentLogs = new Dictionary<int, List<Dictionary<string, object>>>();
        if (idCarga > 0)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                string sqlLogs = @"
                    SELECT a.fecha, a.estado, a.fk_id_alumno, asig.nombre_asignatura 
                    FROM asistencias a 
                    INNER JOIN cargas_academicas ca ON a.fk_id_carga = ca.id_carga
                    INNER JOIN asignaturas asig ON ca.fk_id_asignatura = asig.id_asignatura
                    WHERE ca.fk_id_curso = @idCurso
                    ORDER BY a.fecha DESC";
                using (var cmd = new SqlCommand(sqlLogs, conn))
                {
                    cmd.Parameters.AddWithValue("@idCurso", selectedCursoId);
                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            int idAlumno = reader.GetInt32(2);
                            if (!studentLogs.ContainsKey(idAlumno))
                            {
                                studentLogs[idAlumno] = new List<Dictionary<string, object>>();
                            }
                            studentLogs[idAlumno].Add(new Dictionary<string, object>
                            {
                                { "fecha", reader.GetDateTime(0) },
                                { "estado", reader.GetBoolean(1) },
                                { "asignatura", reader.GetString(3) }
                            });
                        }
                    }
                }
            }
        }
        ViewBag.StudentLogs = studentLogs;

        // 6. Cargar historial de asistencia para este curso y asignatura
        var historial = new List<Dictionary<string, object>>();
        if (idCarga > 0)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                string sql = @"
                    SELECT CAST(fecha AS DATE) AS fecha_dia,
                           SUM(CASE WHEN estado = 1 THEN 1 ELSE 0 END) AS presentes,
                           SUM(CASE WHEN estado = 0 THEN 1 ELSE 0 END) AS ausentes,
                           COUNT(*) AS total
                    FROM asistencias
                    WHERE fk_id_carga = @idCarga
                    GROUP BY CAST(fecha AS DATE)
                    ORDER BY fecha_dia DESC";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@idCarga", idCarga);
                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            historial.Add(new Dictionary<string, object>
                            {
                                { "fecha", reader.GetDateTime(0) },
                                { "presentes", reader.GetInt32(1) },
                                { "ausentes", reader.GetInt32(2) },
                                { "total", reader.GetInt32(3) }
                            });
                        }
                    }
                }
            }
        }
        ViewBag.Historial = historial;

        // 7. Cargar el registro detallado de asistencia (para la exportación a Excel, PDF, CSV)
        var detalleAsistencia = new List<Dictionary<string, object>>();
        if (idCarga > 0)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                string sqlDetalle = @"
                    SELECT a.fecha, al.rut, al.nombre, al.apellido, a.estado
                    FROM asistencias a
                    INNER JOIN alumnos al ON a.fk_id_alumno = al.id_alumno
                    WHERE a.fk_id_carga = @idCarga
                    ORDER BY a.fecha DESC, al.apellido, al.nombre";
                using (var cmd = new SqlCommand(sqlDetalle, conn))
                {
                    cmd.Parameters.AddWithValue("@idCarga", idCarga);
                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            detalleAsistencia.Add(new Dictionary<string, object>
                            {
                                { "fecha", reader.GetDateTime(0) },
                                { "rut", reader.GetString(1) },
                                { "nombre", reader.GetString(2) },
                                { "apellido", reader.GetString(3) },
                                { "estado", reader.GetBoolean(4) }
                            });
                        }
                    }
                }
            }
        }
        ViewBag.DetalleAsistencia = detalleAsistencia;

        return listaAlumnos;
    }

    /// <summary>
    /// RUTA: POST /Asistencia/Registrar
    /// Recibe la toma de asistencia y la persiste en la base de datos SQL.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Registrar(int idCurso, int idAsignatura, List<int> presentStudents)
    {
        if (Request.Cookies["MustChangePassword"] == "1")
        {
            return RedirectToAction("CambiarPassword", "Account");
        }

        // 1. Validar sesión
        string userRole = Request.Cookies["UserRole"] ?? "";
        string userIdStr = Request.Cookies["UserId"] ?? "";
        
        if (string.IsNullOrEmpty(userRole) || string.IsNullOrEmpty(userIdStr))
        {
            TempData["Error"] = "Inicie sesión para guardar asistencia.";
            return RedirectToAction("Login", "Account");
        }

        int idProfesor = int.Parse(userIdStr);

        if (idCurso <= 0 || idAsignatura <= 0)
        {
            TempData["Error"] = "Filtros inválidos para el registro.";
            return RedirectToAction("ControlAsistencia");
        }

        try
        {
            // 2. Obtener la Carga Académica id vinculante (filtrando por profesor si es docente)
            int idCarga = await ObtenerCargaId(idCurso, idAsignatura, userRole, idProfesor);
            if (idCarga <= 0)
            {
                TempData["Error"] = "No existe una Carga Académica para la combinación de Curso y Asignatura seleccionada. Por favor, solicite al Administrador registrar la Carga Académica primero.";
                return RedirectToAction("ControlAsistencia", new { curso = idCurso, asignatura = idAsignatura });
            }

            // 3. Obtener todos los alumnos del curso para registrar su estado
            var alumnos = await _dbHelper.GetAlumnosByCursoAsync(idCurso);

            using (var conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // 4. Limpiar asistencias del mismo día para evitar duplicados (única asistencia diaria)
                        string deleteSql = "DELETE FROM asistencias WHERE fk_id_carga = @idCarga AND CAST(fecha AS DATE) = CAST(GETDATE() AS DATE)";
                        using (var deleteCmd = new SqlCommand(deleteSql, conn, transaction))
                        {
                            deleteCmd.Parameters.AddWithValue("@idCarga", idCarga);
                            await deleteCmd.ExecuteNonQueryAsync();
                        }

                        // 5. Insertar los nuevos estados
                        string insertSql = "INSERT INTO asistencias (fecha, estado, fk_id_carga, fk_id_alumno) VALUES (@fecha, @estado, @idCarga, @idAlumno)";
                        
                        foreach (var alumno in alumnos)
                        {
                            int idAlumno = (int)alumno["id_alumno"];
                            bool presente = presentStudents != null && presentStudents.Contains(idAlumno);

                            using (var insertCmd = new SqlCommand(insertSql, conn, transaction))
                            {
                                insertCmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                                insertCmd.Parameters.AddWithValue("@estado", presente ? 1 : 0);
                                insertCmd.Parameters.AddWithValue("@idCarga", idCarga);
                                insertCmd.Parameters.AddWithValue("@idAlumno", idAlumno);
                                await insertCmd.ExecuteNonQueryAsync();
                            }
                        }

                        transaction.Commit();
                        TempData["Success"] = "Asistencia registrada exitosamente en la base de datos para el día de hoy.";
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        throw new Exception($"Error en la transacción SQL: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar asistencia en la base de datos: {ex.Message}";
        }

        return RedirectToAction("ControlAsistencia", new { curso = idCurso, asignatura = idAsignatura });
    }

    // Método auxiliar para buscar el ID de carga de forma directa por curso y asignatura (filtrando por profesor si es docente)
    private async Task<int> ObtenerCargaId(int idCurso, int idAsignatura, string userRole, int idProfesor)
    {
        using (var conn = new SqlConnection(_connectionString))
        {
            string sql;
            if (userRole == "2") // Profesor: restringir a sus propias cargas
            {
                sql = "SELECT TOP 1 id_carga FROM cargas_academicas WHERE fk_id_curso = @idCurso AND fk_id_asignatura = @idAsignatura AND fk_id_profesor = @idProfesor";
            }
            else // Administrador: cargar cualquier carga
            {
                sql = "SELECT TOP 1 id_carga FROM cargas_academicas WHERE fk_id_curso = @idCurso AND fk_id_asignatura = @idAsignatura";
            }

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@idCurso", idCurso);
                cmd.Parameters.AddWithValue("@idAsignatura", idAsignatura);
                if (userRole == "2")
                {
                    cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
                }
                await conn.OpenAsync();
                var res = await cmd.ExecuteScalarAsync();
                return res != null ? Convert.ToInt32(res) : -1;
            }
        }
    }
}
