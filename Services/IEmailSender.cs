using System.Threading.Tasks;

namespace GestionAsistenciasWeb.Services;

public interface IEmailSender
{
    Task<(bool success, string method, string details)> SendPasswordEmailAsync(
        string recipientEmail, 
        string teacherName, 
        string username, 
        string tempPassword);
}
