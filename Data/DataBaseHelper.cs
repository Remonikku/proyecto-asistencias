using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace GestionAsistenciasWeb.Data;

public class DataBaseHelper
{
    private readonly string _connectionString;

    public DataBaseHelper(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\bdregistro.mdf;Integrated Security=True;Connect Timeout=30";
    }

    private SqlConnection GetConnection()
    {
        return new SqlConnection(_connectionString);
    }

    /// <summary>
    /// Método de autoreparación y semilla (Self-Healing & Database Seeding).
    /// Detecta si la base de datos está vacía en tablas clave y las puebla de forma automática.
    /// También corrige los hashes de contraseña no compatibles para asegurar el login correcto.
    /// </summary>
    public async Task SeedDatabaseIfNeededAsync()
    {
        using var conn = GetConnection();
        await conn.OpenAsync();

        // (Las eliminaciones en cascada complejas se manejan mediante transacciones en los métodos Delete de DataBaseHelper para cumplir con las restricciones de SQL Server sin causar múltiples rutas de cascada).

        // 0. Alterar tabla asignaturas para agregar campos de horario (tipo TIME) y horas_semanales si no existen
        using (var cmd = new SqlCommand(@"
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('asignaturas') AND name = 'hora_inicio')
            BEGIN
                ALTER TABLE asignaturas ADD hora_inicio TIME NULL, hora_fin TIME NULL;
            END
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('asignaturas') AND name = 'horas_semanales')
            BEGIN
                ALTER TABLE asignaturas ADD horas_semanales INT NOT NULL DEFAULT 4;
            END", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Alterar tabla profesores para agregar campos de email y debe_cambiar_password si no existen
        using (var cmd = new SqlCommand(@"
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('profesores') AND name = 'email')
            BEGIN
                ALTER TABLE profesores ADD email VARCHAR(100) NULL;
            END
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('profesores') AND name = 'debe_cambiar_password')
            BEGIN
                ALTER TABLE profesores ADD debe_cambiar_password BIT NOT NULL DEFAULT 0;
            END", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Alterar tabla cargas_academicas para agregar ON DELETE CASCADE si no está configurada
        using (var cmd = new SqlCommand(@"
            IF EXISTS (
                SELECT 1 
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'cargas_academicas'
                  AND rt.name = 'profesores'
                  AND c.name = 'fk_id_profesor'
                  AND fk.delete_referential_action <> 1
            )
            OR NOT EXISTS (
                SELECT 1 
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'cargas_academicas'
                  AND rt.name = 'profesores'
                  AND c.name = 'fk_id_profesor'
            )
            BEGIN
                DECLARE @ConstraintName NVARCHAR(200);
                SELECT TOP 1 @ConstraintName = fk.name
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'cargas_academicas'
                  AND rt.name = 'profesores'
                  AND c.name = 'fk_id_profesor';

                IF @ConstraintName IS NOT NULL
                BEGIN
                    DECLARE @DropSql NVARCHAR(1000) = 'ALTER TABLE cargas_academicas DROP CONSTRAINT ' + QUOTENAME(@ConstraintName);
                    EXEC sp_executesql @DropSql;
                END

                ALTER TABLE cargas_academicas
                ADD CONSTRAINT FK_cargas_academicas_profesores
                FOREIGN KEY (fk_id_profesor) REFERENCES profesores(id_profesor)
                ON DELETE CASCADE;
            END", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Alterar tabla asistencias para agregar ON DELETE CASCADE si no está configurada
        using (var cmd = new SqlCommand(@"
            IF EXISTS (
                SELECT 1 
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'asistencias'
                  AND rt.name = 'cargas_academicas'
                  AND c.name = 'fk_id_carga'
                  AND fk.delete_referential_action <> 1
            )
            OR NOT EXISTS (
                SELECT 1 
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'asistencias'
                  AND rt.name = 'cargas_academicas'
                  AND c.name = 'fk_id_carga'
            )
            BEGIN
                DECLARE @AsistenciaConstraintName NVARCHAR(200);
                SELECT TOP 1 @AsistenciaConstraintName = fk.name
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                INNER JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                INNER JOIN sys.tables rt ON fk.referenced_object_id = rt.object_id
                WHERE t.name = 'asistencias'
                  AND rt.name = 'cargas_academicas'
                  AND c.name = 'fk_id_carga';

                IF @AsistenciaConstraintName IS NOT NULL
                BEGIN
                    DECLARE @DropAsistenciaSql NVARCHAR(1000) = 'ALTER TABLE asistencias DROP CONSTRAINT ' + QUOTENAME(@AsistenciaConstraintName);
                    EXEC sp_executesql @DropAsistenciaSql;
                END

                ALTER TABLE asistencias
                ADD CONSTRAINT FK_asistencias_cargas_academicas
                FOREIGN KEY (fk_id_carga) REFERENCES cargas_academicas(id_carga)
                ON DELETE CASCADE;
            END", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Actualizar horarios predeterminados para las asignaturas semilla en tipo TIME
        using (var cmd = new SqlCommand(@"
            UPDATE asignaturas SET hora_inicio = '08:00', hora_fin = '09:30' WHERE nombre_asignatura LIKE '%Matemática%' AND hora_inicio IS NULL;
            UPDATE asignaturas SET hora_inicio = '09:45', hora_fin = '11:15' WHERE nombre_asignatura LIKE '%Lenguaje%' AND hora_inicio IS NULL;
            UPDATE asignaturas SET hora_inicio = '11:30', hora_fin = '13:00' WHERE nombre_asignatura LIKE '%Historia%' AND hora_inicio IS NULL;
            UPDATE asignaturas SET hora_inicio = '14:00', hora_fin = '15:30' WHERE nombre_asignatura LIKE '%Ciencias%' AND hora_inicio IS NULL;
            UPDATE asignaturas SET hora_inicio = '15:45', hora_fin = '17:15' WHERE nombre_asignatura LIKE '%Artes%' AND hora_inicio IS NULL;
            UPDATE asignaturas SET hora_inicio = '08:00', hora_fin = '09:30' WHERE hora_inicio IS NULL;
        ", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        string adminBCrypt = BCrypt.Net.BCrypt.HashPassword("admin123");
        using (var cmd = new SqlCommand("UPDATE profesores SET password_hash = @hash WHERE usuario = 'admin' AND password_hash = 'temp_hash'", conn))
        {
            cmd.Parameters.AddWithValue("@hash", adminBCrypt);
            await cmd.ExecuteNonQueryAsync();
        }

        string jperezBCrypt = BCrypt.Net.BCrypt.HashPassword("profesor123");
        using (var cmd = new SqlCommand(@"
            IF NOT EXISTS (SELECT 1 FROM profesores WHERE usuario IN ('jperez', 'jpérez'))
            BEGIN
                INSERT INTO profesores (nombre, apellido, usuario, email, password_hash, fk_id_rol, debe_cambiar_password)
                VALUES ('Juan', 'Pérez', 'jperez', 'jperez@asistencias.cl', @hash, 2, 0);
            END
            ELSE
            BEGIN
                UPDATE profesores SET password_hash = @hash WHERE usuario IN ('jperez', 'jpérez');
            END", conn))
        {
            cmd.Parameters.AddWithValue("@hash", jperezBCrypt);
            await cmd.ExecuteNonQueryAsync();
        }

        using (var cmd = new SqlCommand(@"
            UPDATE profesores SET email = 'admin@asistencias.cl', debe_cambiar_password = 0 WHERE usuario = 'admin' AND email IS NULL;
            UPDATE profesores SET email = 'jperez@asistencias.cl', debe_cambiar_password = 0 WHERE usuario IN ('jperez', 'jpérez') AND email IS NULL;
        ", conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        int asigCount = 0;
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM asignaturas", conn))
        {
            asigCount = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        if (asigCount == 0)
        {
            string[] subjects = {
                "Matemática",
                "Lenguaje y Comunicación",
                "Historia, Geografía y Cs. Sociales",
                "Ciencias Naturales",
                "Artes Visuales"
            };
            foreach (var s in subjects)
            {
                using (var cmd = new SqlCommand("INSERT INTO asignaturas (nombre_asignatura) VALUES (@name)", conn))
                {
                    cmd.Parameters.AddWithValue("@name", s);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        int alumCount = 0;
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM alumnos", conn))
        {
            alumCount = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        if (alumCount == 0)
        {
            var validCourseIds = new List<int>();
            using (var cmd = new SqlCommand("SELECT id_curso FROM cursos ORDER BY id_curso", conn))
            {
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    validCourseIds.Add(reader.GetInt32(0));
                }
            }

            if (validCourseIds.Count > 0)
            {
                int c4 = validCourseIds.Contains(4) ? 4 : validCourseIds[0];
                int c5 = validCourseIds.Contains(5) ? 5 : validCourseIds[0];
                int c8 = validCourseIds.Contains(8) ? 8 : validCourseIds[0];
                int c7 = validCourseIds.Contains(7) ? 7 : (validCourseIds.Count > 1 ? validCourseIds[1] : validCourseIds[0]);

                var students = new[]
                {
                    new { Nombre = "Nicolás", Apellido = "Alvarado", Rut = "19.345.678-K", Fecha = new DateTime(2008, 4, 12), Curso = c4 },
                    new { Nombre = "María Paz", Apellido = "González", Rut = "20.123.456-7", Fecha = new DateTime(2009, 11, 23), Curso = c8 },
                    new { Nombre = "Benjamín", Apellido = "Torres", Rut = "19.876.543-2", Fecha = new DateTime(2008, 8, 5), Curso = c4 },
                    new { Nombre = "Sofía", Apellido = "Muñoz", Rut = "20.987.654-3", Fecha = new DateTime(2009, 2, 17), Curso = c7 },
                    new { Nombre = "Mateo", Apellido = "Vargas", Rut = "19.555.666-8", Fecha = new DateTime(2008, 10, 30), Curso = c5 }
                };

                foreach (var st in students)
                {
                    using (var cmd = new SqlCommand("INSERT INTO alumnos (rut, nombre, apellido, fecha_nacimiento, fk_id_curso) VALUES (@rut, @nom, @ape, @fecha, @curso)", conn))
                    {
                        cmd.Parameters.AddWithValue("@rut", st.Rut);
                        cmd.Parameters.AddWithValue("@nom", st.Nombre);
                        cmd.Parameters.AddWithValue("@ape", st.Apellido);
                        cmd.Parameters.AddWithValue("@fecha", st.Fecha);
                        cmd.Parameters.AddWithValue("@curso", st.Curso);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
        }

        int loadsCount = 0;
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM cargas_academicas", conn))
        {
            loadsCount = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        if (loadsCount == 0)
        {
            int jperezId = 1;
            using (var cmd = new SqlCommand("SELECT id_profesor FROM profesores WHERE usuario IN ('jperez', 'jpérez')", conn))
            {
                var val = await cmd.ExecuteScalarAsync();
                if (val != null) jperezId = Convert.ToInt32(val);
            }

            var courseIds = new List<int>();
            using (var cmd = new SqlCommand("SELECT TOP 3 id_curso FROM cursos ORDER BY id_curso", conn))
            {
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    courseIds.Add(reader.GetInt32(0));
                }
            }

            if (courseIds.Count >= 3)
            {
                var loads = new[]
                {
                    new { Prof = jperezId, Asig = 1, Curso = courseIds[0] },
                    new { Prof = jperezId, Asig = 2, Curso = courseIds[1] },
                    new { Prof = jperezId, Asig = 3, Curso = courseIds[2] }
                };

                foreach (var ld in loads)
                {
                    using (var cmd = new SqlCommand("INSERT INTO cargas_academicas (fk_id_profesor, fk_id_asignatura, fk_id_curso) VALUES (@prof, @asig, @curso)", conn))
                    {
                        cmd.Parameters.AddWithValue("@prof", ld.Prof);
                        cmd.Parameters.AddWithValue("@asig", ld.Asig);
                        cmd.Parameters.AddWithValue("@curso", ld.Curso);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
        }
    }

    public async Task<List<Dictionary<string, object>>> GetCursosAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand("SELECT id_curso, nivel, letra, año_lectivo FROM cursos ORDER BY nivel, letra", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_curso", reader.GetInt32(0) },
                { "nivel", reader.GetInt32(1) },
                { "letra", reader.GetString(2) },
                { "año_lectivo", reader.GetInt32(3) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetAsignaturasAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand("SELECT id_asignatura, nombre_asignatura, hora_inicio, hora_fin, horas_semanales FROM asignaturas ORDER BY nombre_asignatura", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_asignatura", reader.GetInt32(0) },
                { "nombre_asignatura", reader.GetString(1) },
                { "hora_inicio", reader.IsDBNull(2) ? (object)null! : reader.GetValue(2) },
                { "hora_fin", reader.IsDBNull(3) ? (object)null! : reader.GetValue(3) },
                { "horas_semanales", reader.IsDBNull(4) ? 4 : reader.GetInt32(4) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetAlumnosAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT a.id_alumno, a.rut, a.nombre, a.apellido, a.fecha_nacimiento, 
                   c.id_curso, c.nivel, c.letra, c.año_lectivo
            FROM alumnos a
            LEFT JOIN cursos c ON a.fk_id_curso = c.id_curso
            ORDER BY c.nivel, c.letra, a.apellido, a.nombre", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_alumno", reader.GetInt32(0) },
                { "rut", reader.GetString(1) },
                { "nombre", reader.GetString(2) },
                { "apellido", reader.GetString(3) },
                { "fecha_nacimiento", reader.GetDateTime(4) },
                { "id_curso", reader.IsDBNull(5) ? 0 : reader.GetInt32(5) },
                { "nivel", reader.IsDBNull(6) ? 0 : reader.GetInt32(6) },
                { "letra", reader.IsDBNull(7) ? "" : reader.GetString(7) },
                { "año_lectivo", reader.IsDBNull(8) ? 0 : reader.GetInt32(8) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetProfesoresAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT p.id_profesor, p.nombre, p.apellido, p.usuario, p.fk_id_rol, r.nombre_rol, p.email, p.debe_cambiar_password
            FROM profesores p
            LEFT JOIN roles r ON p.fk_id_rol = r.id_rol
            ORDER BY p.apellido, p.nombre", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_profesor", reader.GetInt32(0) },
                { "nombre", reader.GetString(1) },
                { "apellido", reader.GetString(2) },
                { "usuario", reader.IsDBNull(3) ? "" : reader.GetString(3) },
                { "fk_id_rol", reader.GetInt32(4) },
                { "nombre_rol", reader.IsDBNull(5) ? "" : reader.GetString(5) },
                { "email", reader.IsDBNull(6) ? "" : reader.GetString(6) },
                { "debe_cambiar_password", reader.IsDBNull(7) ? false : reader.GetBoolean(7) }
            });
        }
        return list;
    }

    // List all academic loads (cargas_academicas)
    public async Task<List<Dictionary<string, object>>> GetCargasAcademicasAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT ca.id_carga, 
                   p.id_profesor, p.nombre + ' ' + p.apellido AS nombre_profesor,
                   a.id_asignatura, a.nombre_asignatura,
                   c.id_curso, CAST(c.nivel AS VARCHAR) + '° Medio ' + c.letra AS curso_completo
            FROM cargas_academicas ca
            INNER JOIN profesores p ON ca.fk_id_profesor = p.id_profesor
            INNER JOIN asignaturas a ON ca.fk_id_asignatura = a.id_asignatura
            INNER JOIN cursos c ON ca.fk_id_curso = c.id_curso
            ORDER BY c.nivel, c.letra, a.nombre_asignatura", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_carga", reader.GetInt32(0) },
                { "id_profesor", reader.GetInt32(1) },
                { "nombre_profesor", reader.GetString(2) },
                { "id_asignatura", reader.GetInt32(3) },
                { "nombre_asignatura", reader.GetString(4) },
                { "id_curso", reader.GetInt32(5) },
                { "curso_completo", reader.GetString(6) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetRolesAsync()
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand("SELECT id_rol, nombre_rol FROM roles ORDER BY nombre_rol", conn);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_rol", reader.GetInt32(0) },
                { "nombre_rol", reader.GetString(1) }
            });
        }
        return list;
    }

    public async Task<int> InsertAsignaturaAsync(string nombreAsignatura, int horasSemanales = 4)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO asignaturas (nombre_asignatura, hora_inicio, hora_fin, horas_semanales) VALUES (@nombreAsignatura, '08:00', '09:30', @horasSemanales)", conn);
        cmd.Parameters.AddWithValue("@nombreAsignatura", nombreAsignatura);
        cmd.Parameters.AddWithValue("@horasSemanales", horasSemanales);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> InsertCursoAsync(int nivel, string letra, int añoLectivo)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO cursos(nivel, letra, año_lectivo) values (@nivel, @letra, @año_lectivo)", conn);
        cmd.Parameters.AddWithValue("@nivel", nivel);
        cmd.Parameters.AddWithValue("@letra", letra);
        cmd.Parameters.AddWithValue("@año_lectivo", añoLectivo);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> InsertAlumnoAsync(string rut, string nombre, string apellido, DateTime fechaNacimiento, int fkIdCurso)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO alumnos (rut, nombre, apellido, fecha_nacimiento, fk_id_curso) values (@rut, @nombre, @apellido, @fecha_nacimiento, @fk_id_curso)", conn);
        cmd.Parameters.AddWithValue("@rut", rut);
        cmd.Parameters.AddWithValue("@nombre", nombre);
        cmd.Parameters.AddWithValue("@apellido", apellido);
        cmd.Parameters.AddWithValue("@fecha_nacimiento", fechaNacimiento);
        cmd.Parameters.AddWithValue("@fk_id_curso", fkIdCurso);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> InsertProfesorAsync(string nombre, string apellido, string email, string passwordHash, int idRol, bool debeCambiarPassword = true)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO profesores (nombre, apellido, email, password_hash, fk_id_rol, debe_cambiar_password) values (@nombre, @apellido, @email, @passwordHash, @idRol, @debeCambiarPassword)", conn);
        cmd.Parameters.AddWithValue("@nombre", nombre);
        cmd.Parameters.AddWithValue("@apellido", apellido);
        cmd.Parameters.AddWithValue("@email", email);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("@idRol", idRol);
        cmd.Parameters.AddWithValue("@debeCambiarPassword", debeCambiarPassword ? 1 : 0);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    // Insert an academic load
    public async Task<int> InsertCargaAcademicaAsync(int profesorId, int asignaturaId, int cursoId)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO cargas_academicas (fk_id_profesor, fk_id_asignatura, fk_id_curso) VALUES (@profesorId, @asignaturaId, @cursoId)", conn);
        cmd.Parameters.AddWithValue("@profesorId", profesorId);
        cmd.Parameters.AddWithValue("@asignaturaId", asignaturaId);
        cmd.Parameters.AddWithValue("@cursoId", cursoId);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    // Insert attendance
    public async Task<int> InsertAsistenciaAsync(DateTime fecha, int estado, int idCarga, int idAlumno)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("INSERT INTO asistencias (fecha, estado, fk_id_carga, fk_id_alumno) VALUES (@fecha, @estado, @idCarga, @idAlumno)", conn);
        cmd.Parameters.AddWithValue("@fecha", fecha);
        cmd.Parameters.AddWithValue("@estado", estado);
        cmd.Parameters.AddWithValue("@idCarga", idCarga);
        cmd.Parameters.AddWithValue("@idAlumno", idAlumno);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }


    public async Task<int> DeleteAlumnoAsync(int idAlumno)
    {
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();
        try
        {
            // Primero eliminamos los registros de asistencia para evitar errores de clave foránea
            using (var cmdAsis = new SqlCommand("DELETE FROM asistencias WHERE fk_id_alumno = @idAlumno", conn, transaction))
            {
                cmdAsis.Parameters.AddWithValue("@idAlumno", idAlumno);
                await cmdAsis.ExecuteNonQueryAsync();
            }

            // Luego eliminamos al alumno
            using (var cmdAlum = new SqlCommand("DELETE FROM alumnos WHERE id_alumno = @idAlumno", conn, transaction))
            {
                cmdAlum.Parameters.AddWithValue("@idAlumno", idAlumno);
                int result = await cmdAlum.ExecuteNonQueryAsync();
                await transaction.CommitAsync();
                return result;
            }
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<int> DeleteCursoAsync(int idCurso)
    {
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();
        try
        {
            // 1. Eliminar asistencias asociadas a los alumnos de este curso
            using (var cmdAsisAlum = new SqlCommand("DELETE FROM asistencias WHERE fk_id_alumno IN (SELECT id_alumno FROM alumnos WHERE fk_id_curso = @idCurso)", conn, transaction))
            {
                cmdAsisAlum.Parameters.AddWithValue("@idCurso", idCurso);
                await cmdAsisAlum.ExecuteNonQueryAsync();
            }

            // 2. Eliminar asistencias asociadas a las cargas académicas de este curso
            using (var cmdAsisCargas = new SqlCommand("DELETE FROM asistencias WHERE fk_id_carga IN (SELECT id_carga FROM cargas_academicas WHERE fk_id_curso = @idCurso)", conn, transaction))
            {
                cmdAsisCargas.Parameters.AddWithValue("@idCurso", idCurso);
                await cmdAsisCargas.ExecuteNonQueryAsync();
            }

            // 3. Eliminar cargas académicas asociadas al curso
            using (var cmdCargas = new SqlCommand("DELETE FROM cargas_academicas WHERE fk_id_curso = @idCurso", conn, transaction))
            {
                cmdCargas.Parameters.AddWithValue("@idCurso", idCurso);
                await cmdCargas.ExecuteNonQueryAsync();
            }

            // 4. Eliminar alumnos de este curso
            using (var cmdAlum = new SqlCommand("DELETE FROM alumnos WHERE fk_id_curso = @idCurso", conn, transaction))
            {
                cmdAlum.Parameters.AddWithValue("@idCurso", idCurso);
                await cmdAlum.ExecuteNonQueryAsync();
            }

            // 5. Eliminar el curso
            using (var cmdCurso = new SqlCommand("DELETE FROM cursos WHERE id_curso = @idCurso", conn, transaction))
            {
                cmdCurso.Parameters.AddWithValue("@idCurso", idCurso);
                int result = await cmdCurso.ExecuteNonQueryAsync();
                await transaction.CommitAsync();
                return result;
            }
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<int> DeleteAsignaturaAsync(int idAsignatura)
    {
        using var conn = GetConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();
        try
        {
            // 1. Eliminar asistencias asociadas a las cargas académicas de esta asignatura
            using (var cmdAsis = new SqlCommand("DELETE FROM asistencias WHERE fk_id_carga IN (SELECT id_carga FROM cargas_academicas WHERE fk_id_asignatura = @idAsignatura)", conn, transaction))
            {
                cmdAsis.Parameters.AddWithValue("@idAsignatura", idAsignatura);
                await cmdAsis.ExecuteNonQueryAsync();
            }

            // 2. Eliminar cargas académicas asociadas a la asignatura
            using (var cmdCargas = new SqlCommand("DELETE FROM cargas_academicas WHERE fk_id_asignatura = @idAsignatura", conn, transaction))
            {
                cmdCargas.Parameters.AddWithValue("@idAsignatura", idAsignatura);
                await cmdCargas.ExecuteNonQueryAsync();
            }

            // 3. Eliminar la asignatura
            using (var cmdAsig = new SqlCommand("DELETE FROM asignaturas WHERE id_asignatura = @idAsignatura", conn, transaction))
            {
                cmdAsig.Parameters.AddWithValue("@idAsignatura", idAsignatura);
                int result = await cmdAsig.ExecuteNonQueryAsync();
                await transaction.CommitAsync();
                return result;
            }
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<int> DeleteProfesorAsync(int idProfesor)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("DELETE FROM profesores WHERE id_profesor = @idProfesor", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> DeleteCargaAcademicaAsync(int idCarga)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("DELETE FROM cargas_academicas WHERE id_carga = @idCarga", conn);
        cmd.Parameters.AddWithValue("@idCarga", idCarga);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }


    public async Task<Dictionary<string, object>?> GetProfesorByUsuarioAsync(string usuario)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("SELECT id_profesor, nombre, apellido, password_hash, fk_id_rol, debe_cambiar_password, email FROM profesores WHERE usuario = @usuario", conn);
        cmd.Parameters.AddWithValue("@usuario", usuario);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new Dictionary<string, object>
            {
                { "id_profesor", reader.GetInt32(0) },
                { "nombre", reader.GetString(1) },
                { "apellido", reader.GetString(2) },
                { "password_hash", reader.IsDBNull(3) ? "" : reader.GetString(3) },
                { "fk_id_rol", reader.GetInt32(4) },
                { "debe_cambiar_password", reader.IsDBNull(5) ? false : reader.GetBoolean(5) },
                { "email", reader.IsDBNull(6) ? "" : reader.GetString(6) }
            };
        }
        return null;
    }

    public async Task<List<Dictionary<string, object>>> GetCursosByProfesorAsync(int idProfesor)
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT DISTINCT c.id_curso, CAST(c.nivel AS VARCHAR) + '° Medio ' + c.letra AS curso_completo
            FROM cursos c
            INNER JOIN cargas_academicas ca ON c.id_curso = ca.fk_id_curso
            WHERE ca.fk_id_profesor = @idProfesor
            ORDER BY curso_completo", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_curso", reader.GetInt32(0) },
                { "curso_completo", reader.GetString(1) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetAsignaturasByProfesorAndCursoAsync(int idProfesor, int idCurso)
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            CREATE TABLE #TempAsigProf (id_asignatura INT, nombre_asignatura VARCHAR(100), id_carga INT, hora_inicio TIME, hora_fin TIME);
            
            INSERT INTO #TempAsigProf
            SELECT DISTINCT a.id_asignatura, a.nombre_asignatura, ca.id_carga, ISNULL(a.hora_inicio, '08:00'), ISNULL(a.hora_fin, '09:30')
            FROM asignaturas a
            INNER JOIN cargas_academicas ca ON a.id_asignatura = ca.fk_id_asignatura
            WHERE ca.fk_id_profesor = @idProfesor AND ca.fk_id_curso = @idCurso;
            
            SELECT id_asignatura, nombre_asignatura, id_carga, hora_inicio, hora_fin FROM #TempAsigProf ORDER BY nombre_asignatura;
            DROP TABLE #TempAsigProf;", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        cmd.Parameters.AddWithValue("@idCurso", idCurso);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_asignatura", reader.GetInt32(0) },
                { "nombre_asignatura", reader.GetString(1) },
                { "id_carga", reader.GetInt32(2) },
                { "hora_inicio", reader.GetValue(3) },
                { "hora_fin", reader.GetValue(4) }
            });
        }
        return list;
    }

    public async Task<List<Dictionary<string, object>>> GetAlumnosByCursoAsync(int idCurso)
    {
        var list = new List<Dictionary<string, object>>();
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT id_alumno, rut, nombre, apellido
            FROM alumnos
            WHERE fk_id_curso = @idCurso
            ORDER BY apellido, nombre", conn);
        cmd.Parameters.AddWithValue("@idCurso", idCurso);
        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Dictionary<string, object>
            {
                { "id_alumno", reader.GetInt32(0) },
                { "rut", reader.GetString(1) },
                { "nombre", reader.GetString(2) },
                { "apellido", reader.GetString(3) }
            });
        }
        return list;
    }

    public async Task<int> GetCargaIdAsync(int idProfesor, int idCurso)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand(@"
            SELECT TOP 1 id_carga
            FROM cargas_academicas
            WHERE fk_id_profesor = @idProfesor AND fk_id_curso = @idCurso", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        cmd.Parameters.AddWithValue("@idCurso", idCurso);
        await conn.OpenAsync();
        var result = await cmd.ExecuteScalarAsync();
        return result != null ? Convert.ToInt32(result) : -1;
    }

    public async Task<int> UpdateAsignaturaAsync(int idAsignatura, string nombreAsignatura, string horaInicio, string horaFin, int horasSemanales)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE asignaturas SET nombre_asignatura = @nombreAsignatura, hora_inicio = @horaInicio, hora_fin = @horaFin, horas_semanales = @horasSemanales WHERE id_asignatura = @idAsignatura", conn);
        cmd.Parameters.AddWithValue("@idAsignatura", idAsignatura);
        cmd.Parameters.AddWithValue("@nombreAsignatura", nombreAsignatura);
        cmd.Parameters.AddWithValue("@horasSemanales", horasSemanales);

        if (TimeSpan.TryParse(horaInicio, out var tsInicio))
            cmd.Parameters.AddWithValue("@horaInicio", tsInicio);
        else
            cmd.Parameters.AddWithValue("@horaInicio", DBNull.Value);

        if (TimeSpan.TryParse(horaFin, out var tsFin))
            cmd.Parameters.AddWithValue("@horaFin", tsFin);
        else
            cmd.Parameters.AddWithValue("@horaFin", DBNull.Value);

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> UpdateCursoAsync(int idCurso, int nivel, string letra, int añoLectivo)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE cursos SET nivel = @nivel, letra = @letra, año_lectivo = @añoLectivo WHERE id_curso = @idCurso", conn);
        cmd.Parameters.AddWithValue("@idCurso", idCurso);
        cmd.Parameters.AddWithValue("@nivel", nivel);
        cmd.Parameters.AddWithValue("@letra", letra);
        cmd.Parameters.AddWithValue("@añoLectivo", añoLectivo);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> UpdateAlumnoAsync(int idAlumno, string rut, string nombre, string apellido, DateTime fechaNacimiento, int fkIdCurso)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE alumnos SET rut = @rut, nombre = @nombre, apellido = @apellido, fecha_nacimiento = @fecha_nacimiento, fk_id_curso = @fk_id_curso WHERE id_alumno = @idAlumno", conn);
        cmd.Parameters.AddWithValue("@idAlumno", idAlumno);
        cmd.Parameters.AddWithValue("@rut", rut);
        cmd.Parameters.AddWithValue("@nombre", nombre);
        cmd.Parameters.AddWithValue("@apellido", apellido);
        cmd.Parameters.AddWithValue("@fecha_nacimiento", fechaNacimiento);
        cmd.Parameters.AddWithValue("@fk_id_curso", fkIdCurso);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> UpdateProfesorAsync(int idProfesor, string nombre, string apellido, string email, int idRol)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE profesores SET nombre = @nombre, apellido = @apellido, email = @email, fk_id_rol = @idRol WHERE id_profesor = @idProfesor", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        cmd.Parameters.AddWithValue("@nombre", nombre);
        cmd.Parameters.AddWithValue("@apellido", apellido);
        cmd.Parameters.AddWithValue("@email", email);
        cmd.Parameters.AddWithValue("@idRol", idRol);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> UpdateCargaAcademicaAsync(int idCarga, int profesorId, int asignaturaId, int cursoId)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE cargas_academicas SET fk_id_profesor = @profesorId, fk_id_asignatura = @asignaturaId, fk_id_curso = @cursoId WHERE id_carga = @idCarga", conn);
        cmd.Parameters.AddWithValue("@idCarga", idCarga);
        cmd.Parameters.AddWithValue("@profesorId", profesorId);
        cmd.Parameters.AddWithValue("@asignaturaId", asignaturaId);
        cmd.Parameters.AddWithValue("@cursoId", cursoId);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> UpdateProfesorPasswordAsync(int idProfesor, string passwordHash, bool debeCambiarPassword = false)
    {
        using var conn = GetConnection();
        using var cmd = new SqlCommand("UPDATE profesores SET password_hash = @passwordHash, debe_cambiar_password = @debeCambiarPassword WHERE id_profesor = @idProfesor", conn);
        cmd.Parameters.AddWithValue("@idProfesor", idProfesor);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("@debeCambiarPassword", debeCambiarPassword ? 1 : 0);
        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Dictionary<string, object>> GetDashboardStatsAsync()
    {
        var stats = new Dictionary<string, object>
        {
            { "total_alumnos", 0 },
            { "total_cursos", 0 },
            { "total_profesores", 0 },
            { "asistencia_promedio", 100.0 }
        };

        using var conn = GetConnection();
        await conn.OpenAsync();

        // 1. Estudiantes Totales
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM alumnos", conn))
        {
            stats["total_alumnos"] = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        // 2. Cursos Activos
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM cursos", conn))
        {
            stats["total_cursos"] = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        // 3. Profesores Registrados (rol 2)
        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM profesores WHERE fk_id_rol = 2", conn))
        {
            stats["total_profesores"] = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        }

        // 4. Asistencia Promedio General
        using (var cmd = new SqlCommand(@"
            SELECT 
                CASE 
                    WHEN COUNT(*) > 0 THEN (SUM(CASE WHEN estado = 1 THEN 1.0 ELSE 0.0 END) / COUNT(*)) * 100.0
                    ELSE 100.0
                END
            FROM asistencias", conn))
        {
            stats["asistencia_promedio"] = Convert.ToDouble(await cmd.ExecuteScalarAsync() ?? 100.0);
        }

        return stats;
    }
}