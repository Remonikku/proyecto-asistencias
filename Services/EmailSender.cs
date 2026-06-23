using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace GestionAsistenciasWeb.Services;

public class EmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly string _contentRootPath;

    public EmailSender(IConfiguration configuration, IWebHostEnvironment env)
    {
        _configuration = configuration;
        _contentRootPath = env.ContentRootPath;
    }

    /// <summary>
    /// Envía un correo con las credenciales temporales utilizando MailKit. 
    /// Si SMTP no está configurado o falla, guarda el correo como un archivo HTML local.
    /// </summary>
    public async Task<(bool success, string method, string details)> SendPasswordEmailAsync(
        string recipientEmail,
        string teacherName,
        string username,
        string tempPassword)
    {
        string emailSubject = "Se ha registrado su cuenta en el sistema de asistencias";
        string emailBody = $@"<html>
<head>
    <style>
        body {{ font-family: 'Outfit', sans-serif; color: #333; line-height: 1.6; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 12px; background-color: #f9f9f9; }}
        .header {{ background-color: #1a237e; color: #ffffff; padding: 15px; text-align: center; border-radius: 8px 8px 0 0; }}
        .content {{ padding: 20px; background-color: #ffffff; border-radius: 0 0 8px 8px; }}
        .btn {{ display: inline-block; padding: 10px 20px; color: #ffffff; background-color: #1a237e; text-decoration: none; border-radius: 6px; font-weight: bold; margin-top: 15px; }}
        .footer {{ text-align: center; font-size: 0.8rem; color: #777; margin-top: 20px; }}
        .credentials {{ background-color: #f1f3f9; padding: 15px; border-radius: 6px; margin: 15px 0; border-left: 4px solid #1a237e; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h2 style='margin:0;'>Gestión de Asistencias</h2>
        </div>
        <div class='content'>
            <p>Estimado/a <strong>{teacherName}</strong>,</p>
            <p>Se ha registrado su cuenta en el Sistema de Gestión de Asistencias Escolar.</p>
            <p>A continuación se detallan sus credenciales de acceso temporal:</p>
            <div class='credentials'>
                <strong>Usuario:</strong> <code>{username}</code><br/>
                <strong>Contraseña Temporal:</strong> <code>{tempPassword}</code>
            </div>
            <p>Al iniciar sesión por primera vez, el sistema le solicitará cambiar esta contraseña obligatoriamente por una de su elección.</p>
            <p>Atentamente,<br/>Administración</p>
        </div>
        <div class='footer'>
            Este es un correo automático, por favor no responda a este mensaje.
        </div>
    </div>
</body>
</html>";

        var smtpServer = _configuration["SmtpSettings:Server"];
        var portStr = _configuration["SmtpSettings:Port"];
        var senderEmail = _configuration["SmtpSettings:SenderEmail"];
        var senderName = _configuration["SmtpSettings:SenderName"];
        var usernameCfg = _configuration["SmtpSettings:Username"];
        var passwordCfg = _configuration["SmtpSettings:Password"];
        var enableSslStr = _configuration["SmtpSettings:EnableSsl"];

        bool hasCredentials = !string.IsNullOrEmpty(usernameCfg) && !string.IsNullOrEmpty(passwordCfg);

        if (hasCredentials && !string.IsNullOrEmpty(smtpServer) && int.TryParse(portStr, out int port))
        {
            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(senderName ?? "Servicio de asistencias", senderEmail ?? "noreply.servicioasistencia@gmail.com"));
                message.To.Add(new MailboxAddress(teacherName, recipientEmail));
                message.Subject = emailSubject;

                var bodyBuilder = new BodyBuilder { HtmlBody = emailBody };
                message.Body = bodyBuilder.ToMessageBody();

                bool.TryParse(enableSslStr, out bool enableSsl);

                using (var client = new SmtpClient())
                {
                    // By default Gmail with 587 uses STARTTLS
                    var socketOption = enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;

                    if (port == 465)
                    {
                        socketOption = SecureSocketOptions.SslOnConnect;
                    }

                    await client.ConnectAsync(smtpServer!, port, socketOption);
                    await client.AuthenticateAsync(usernameCfg!, passwordCfg!);
                    await client.SendAsync(message);
                    await client.DisconnectAsync(true);
                }

                return (true, "Real (MailKit)", $"Enviado exitosamente a {recipientEmail}");
            }
            catch (Exception ex)
            {
                string mockDetails = await WriteMockEmailAsync(recipientEmail, teacherName, username, tempPassword, emailBody, $"Fallo SMTP real ({ex.Message})");
                return (false, "Simulado (Fallo de Envío Real)", mockDetails);
            }
        }
        else
        {
            string mockDetails = await WriteMockEmailAsync(recipientEmail, teacherName, username, tempPassword, emailBody, "Credenciales SMTP no configuradas correctamente en appsettings.json.");
            return (false, "Simulado", mockDetails);
        }
    }

    private async Task<string> WriteMockEmailAsync(
        string recipientEmail,
        string teacherName,
        string username,
        string tempPassword,
        string htmlBody,
        string reason)
    {
        string emailsFolder = Path.Combine(_contentRootPath, "wwwroot", "emails");
        if (!Directory.Exists(emailsFolder))
        {
            Directory.CreateDirectory(emailsFolder);
        }

        string fileName = $"correo_{username}_{DateTime.Now:yyyyMMdd_HHmmss}.html";
        string filePath = Path.Combine(emailsFolder, fileName);

        string fileContent = $@"<!-- RAZON DE SIMULACION: {reason} -->
<!-- PARA: {recipientEmail} -->
<!-- FECHA: {DateTime.Now} -->
" + htmlBody;

        await File.WriteAllTextAsync(filePath, fileContent);
        return $"/emails/{fileName}";
    }
}
